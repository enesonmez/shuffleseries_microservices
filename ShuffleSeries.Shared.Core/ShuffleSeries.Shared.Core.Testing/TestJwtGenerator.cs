using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using ShuffleSeries.Shared.Core.Domain.Constants;

namespace ShuffleSeries.Shared.Core.Testing;

/// <summary>Signs access tokens with the claims that Identity writes.</summary>
public static class TestJwtGenerator
{
    private const string Secret = "integration-test-placeholder-not-a-real-secret";
    private const string Issuer = "ShuffleSeries.Identity";
    private const string Audience = "ShuffleSeries.Microservices";

    /// <summary>
    /// Makes the service under test accept these tokens and skip Vault. Has to run before the host is built, because
    /// Program.cs reads the values before the test configuration is applied.
    /// </summary>
    public static void ConfigureEnvironment()
    {
        Environment.SetEnvironmentVariable("Jwt__Secret", Secret);
        Environment.SetEnvironmentVariable("Jwt__Issuer", Issuer);
        Environment.SetEnvironmentVariable("Jwt__Audience", Audience);
        Environment.SetEnvironmentVariable("Vault__Enabled", "false");
        Environment.SetEnvironmentVariable("Vault__Optional", "true");
    }

    /// <summary>Without <paramref name="permissions"/> the token carries every permission of the system.</summary>
    public static string GenerateToken(
        Guid? userId = null,
        string role = SystemRoles.Admin,
        IEnumerable<string>? permissions = null,
        bool isGuest = false)
    {
        Claim[] claims =
        [
            new(JwtRegisteredClaimNames.Sub, (userId ?? Guid.NewGuid()).ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new("is_guest", isGuest ? "true" : "false"),
            new(ClaimTypes.Role, role),
            .. (permissions ?? SystemPermissions.All).Select(permission => new Claim("permission", permission))
        ];

        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(2),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret)),
                SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
