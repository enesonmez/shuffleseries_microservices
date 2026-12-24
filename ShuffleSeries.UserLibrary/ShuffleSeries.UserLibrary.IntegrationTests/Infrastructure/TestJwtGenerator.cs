using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace ShuffleSeries.UserLibrary.IntegrationTests.Infrastructure;

public static class TestJwtGenerator
{
    public const string TestSecret = "DefaultDevelopmentJwtSecretKeyMustBeLongAndSecureEnough123!";
    public const string TestIssuer = "ShuffleSeries.Identity";
    public const string TestAudience = "ShuffleSeries.Microservices";

    /// <summary>Without permissions on purpose: the library needs only a signed-in user.</summary>
    public static string GenerateToken(Guid userId, string role = SystemRoles.Standard)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSecret));
        var token = new JwtSecurityToken(
            issuer: TestIssuer,
            audience: TestAudience,
            claims:
            [
                new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
                new Claim(ClaimTypes.Role, role)
            ],
            expires: DateTime.UtcNow.AddHours(2),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
