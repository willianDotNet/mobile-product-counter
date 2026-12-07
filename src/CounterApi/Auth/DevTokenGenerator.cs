using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CounterApi.Models;
using Microsoft.IdentityModel.Tokens;

namespace CounterApi.Auth;

public static class DevTokenGenerator
{
    public const string DefaultDevIssuer = "counter-api-dev";
    public const string DefaultDevAudience = "counter-api";
    public const string DefaultDevSigningKey = "dev-only-super-secret-signing-key-32-chars-min!";

    public static DevTokenResponse GenerateToken(
        string username,
        string role,
        string issuer = DefaultDevIssuer,
        string audience = DefaultDevAudience,
        string signingKey = DefaultDevSigningKey,
        int expiresInSeconds = 3600)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, username),
            new Claim("preferred_username", username),
            new Claim(ClaimTypes.Name, username),
            new Claim(ClaimTypes.Role, role)
        };

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddSeconds(expiresInSeconds),
            signingCredentials: credentials);

        var jwt = new JwtSecurityTokenHandler().WriteToken(token);
        return new DevTokenResponse(jwt, "Bearer", expiresInSeconds, username, role);
    }
}
