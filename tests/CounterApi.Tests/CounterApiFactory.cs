using CounterApi.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace CounterApi.Tests;

public sealed class CounterApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = $"CounterApiTestDb-{Guid.NewGuid()}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Provider"] = "InMemory",
                ["Database:InMemoryName"] = _dbName,
                ["ConnectionStrings:DefaultConnection"] = string.Empty,
                ["Authentication:Mode"] = "Dev"
            });
        });
    }

    public static string CreateToken(string username, string role) =>
        DevTokenGenerator.GenerateToken(username, role).AccessToken;
}
