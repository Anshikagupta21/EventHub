using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using EventHub.API.Auth;
using EventHub.Infrastructure.Identity;
using Microsoft.Extensions.Configuration;

namespace EventHub.Tests;

public class AuthenticationTests
{
    [Fact]
    public void JwtTokenContainsUserAndRoleClaims()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "This-is-a-development-only-test-key-123456",
                ["Jwt:Issuer"] = "EventHub.Tests",
                ["Jwt:Audience"] = "EventHub.Tests.Users",
                ["Jwt:AccessTokenMinutes"] = "30"
            })
            .Build();

        var service = new JwtTokenService(configuration);
        var user = new ApplicationUser
        {
            Id = "test-user-id",
            Email = "participant@example.com",
            FullName = "Test Participant"
        };

        var result = service.CreateToken(
            user,
            new[] { RoleNames.Participant });

        var token = new JwtSecurityTokenHandler().ReadJwtToken(result.AccessToken);

        Assert.Equal("test-user-id", token.Subject);
        Assert.Contains(
            token.Claims,
            claim => claim.Type == ClaimTypes.Role &&
                     claim.Value == RoleNames.Participant);
        Assert.Equal("EventHub.Tests", token.Issuer);
    }

    [Fact]
    public void PublicRegistrationDtoDoesNotExposeRoleSelection()
    {
        var properties = typeof(RegisterRequest).GetProperties();

        Assert.DoesNotContain(properties,
            property => property.Name.Equals("Role", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(properties,
            property => property.Name.Equals("Roles", StringComparison.OrdinalIgnoreCase));
    }
}
