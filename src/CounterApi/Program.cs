using System.Security.Claims;
using System.Text;
using CounterApi.Auth;
using CounterApi.Data;
using CounterApi.Models;
using CounterApi.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

// Database configuration: PostgreSQL when configured, InMemory fallback for local dev/tests.
var dbProvider = builder.Configuration["Database:Provider"];
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
var useInMemory = string.Equals(dbProvider, "InMemory", StringComparison.OrdinalIgnoreCase)
                  || string.IsNullOrWhiteSpace(connectionString);

if (useInMemory)
{
    var inMemoryName = builder.Configuration["Database:InMemoryName"] ?? "CounterApiDb";
    builder.Services.AddDbContext<CounterDbContext>(options =>
        options.UseInMemoryDatabase(inMemoryName));
}
else
{
    builder.Services.AddDbContext<CounterDbContext>(options =>
        options.UseNpgsql(connectionString));
}

// Authentication: Keycloak OIDC JWT Bearer or local Dev JWT mode.
var authMode = builder.Configuration["Authentication:Mode"];
var keycloakAuthority = builder.Configuration["Authentication:Keycloak:Authority"];
var useKeycloak = string.Equals(authMode, "Keycloak", StringComparison.OrdinalIgnoreCase)
                  && !string.IsNullOrWhiteSpace(keycloakAuthority);

var devIssuer = builder.Configuration["Authentication:Dev:Issuer"] ?? DevTokenGenerator.DefaultDevIssuer;
var devAudience = builder.Configuration["Authentication:Dev:Audience"] ?? DevTokenGenerator.DefaultDevAudience;
var devSigningKey = builder.Configuration["Authentication:Dev:SigningKey"] ?? DevTokenGenerator.DefaultDevSigningKey;

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        if (useKeycloak)
        {
            options.Authority = keycloakAuthority;
            options.Audience = builder.Configuration["Authentication:Keycloak:Audience"] ?? "counter-api";
            options.RequireHttpsMetadata = builder.Configuration.GetValue("Authentication:Keycloak:RequireHttpsMetadata", false);
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateAudience = builder.Configuration.GetValue("Authentication:Keycloak:ValidateAudience", false),
                NameClaimType = "preferred_username",
                RoleClaimType = ClaimTypes.Role
            };
        }
        else
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = devIssuer,
                ValidateAudience = true,
                ValidAudience = devAudience,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(devSigningKey)),
                ValidateLifetime = true,
                NameClaimType = "preferred_username",
                RoleClaimType = ClaimTypes.Role
            };
        }
    });

builder.Services.AddTransient<IClaimsTransformation, KeycloakRoleClaimsTransformation>();
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("OperatorOrSupervisor", policy => policy.RequireRole(AppRoles.Operator, AppRoles.Supervisor))
    .AddPolicy("SupervisorOnly", policy => policy.RequireRole(AppRoles.Supervisor));

builder.Services.AddScoped<ICountSyncService, CountSyncService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<CounterDbContext>();
    await db.Database.EnsureCreatedAsync();
    await SeedData.EnsureSeededAsync(db);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new
{
    status = "healthy",
    service = "CounterApi",
    authMode = useKeycloak ? "Keycloak" : "Dev",
    database = useInMemory ? "InMemory" : "PostgreSQL",
    timestamp = DateTimeOffset.UtcNow
})).AllowAnonymous();

if (!useKeycloak)
{
    app.MapPost("/api/auth/dev-token", (DevTokenRequest request) =>
    {
        var normalizedRole = request.Role.Trim().ToLowerInvariant();
        if (normalizedRole is not (AppRoles.Operator or AppRoles.Supervisor))
        {
            return Results.BadRequest(new { error = "Role must be 'operator' or 'supervisor'." });
        }

        if (string.IsNullOrWhiteSpace(request.Username))
        {
            return Results.BadRequest(new { error = "Username is required." });
        }

        var token = DevTokenGenerator.GenerateToken(
            request.Username.Trim(),
            normalizedRole,
            devIssuer,
            devAudience,
            devSigningKey);

        return Results.Ok(token);
    }).AllowAnonymous();
}

app.MapGet("/api/products", [Authorize(Policy = "OperatorOrSupervisor")] async (
    string? search,
    string? barcode,
    ICountSyncService service,
    CancellationToken ct) =>
{
    var products = await service.GetProductsAsync(search, barcode, ct);
    return Results.Ok(products);
});

app.MapGet("/api/products/{sku}", [Authorize(Policy = "OperatorOrSupervisor")] async (
    string sku,
    ICountSyncService service,
    CancellationToken ct) =>
{
    var product = await service.GetProductBySkuAsync(sku, ct);
    return product is null ? Results.NotFound(new { error = $"SKU '{sku}' not found." }) : Results.Ok(product);
});

app.MapPost("/api/sync/counts", [Authorize(Policy = "OperatorOrSupervisor")] async (
    SyncCountsRequest request,
    ClaimsPrincipal user,
    ICountSyncService service,
    CancellationToken ct) =>
{
    if (request.Events is null || request.Events.Count == 0)
    {
        return Results.BadRequest(new { error = "At least one count event is required." });
    }

    var operatorId = ResolveOperatorId(user);
    var operatorRole = ResolveOperatorRole(user);

    var response = await service.SyncBatchAsync(request, operatorId, operatorRole, ct);
    return Results.Ok(response);
});

app.MapGet("/api/conflicts", [Authorize(Policy = "OperatorOrSupervisor")] async (
    string? status,
    ICountSyncService service,
    CancellationToken ct) =>
{
    var conflicts = await service.GetConflictsAsync(status, ct);
    return Results.Ok(conflicts);
});

app.MapPost("/api/conflicts/{id:guid}/resolve", [Authorize(Policy = "SupervisorOnly")] async (
    Guid id,
    ResolveConflictRequest request,
    ClaimsPrincipal user,
    ICountSyncService service,
    CancellationToken ct) =>
{
    var supervisorId = ResolveOperatorId(user);
    var supervisorRole = ResolveOperatorRole(user);

    var (conflict, error) = await service.ResolveConflictAsync(id, request, supervisorId, supervisorRole, ct);
    if (error is not null)
    {
        return error == "Conflict not found."
            ? Results.NotFound(new { error })
            : Results.BadRequest(new { error });
    }

    return Results.Ok(conflict);
});

app.MapGet("/api/audit", [Authorize(Policy = "SupervisorOnly")] async (
    string? sku,
    ICountSyncService service,
    CancellationToken ct) =>
{
    var entries = await service.GetAuditEntriesAsync(sku, ct);
    return Results.Ok(entries);
});

app.Run();

static string ResolveOperatorId(ClaimsPrincipal user) =>
    user.FindFirstValue("preferred_username")
    ?? user.FindFirstValue(ClaimTypes.Name)
    ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
    ?? "unknown-operator";

static string ResolveOperatorRole(ClaimsPrincipal user) =>
    user.IsInRole(AppRoles.Supervisor) ? AppRoles.Supervisor : AppRoles.Operator;

public partial class Program { }
