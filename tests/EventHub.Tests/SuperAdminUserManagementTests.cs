using EventHub.API.Auth;
using EventHub.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging.Abstractions;

namespace EventHub.Tests;

public class SuperAdminUserManagementTests
{
    [Fact]
    public async Task AssignEventOrganiserEndpointRequiresSuperAdminPolicy()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddScoped<UserManager<ApplicationUser>>(
            _ => new StubUserManager());
        await using var app = builder.Build();
        app.MapUserManagementEndpoints();

        var endpoint = Assert.Single(
            ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>(),
            item => item.RoutePattern.RawText == "/api/admin/users/event-organiser");
        var authorization = Assert.Single(
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>());

        Assert.Equal("SuperAdminOnly", authorization.Policy);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("not-an-email")]
    public async Task InvalidEmailIsRejectedWithoutLookingUpAUser(string? email)
    {
        using var userManager = new StubUserManager();

        var result = await UserManagementEndpoints.AssignEventOrganiserAsync(
            new AssignEventOrganiserRequest(email),
            userManager);

        Assert.Equal(400, Assert.IsAssignableFrom<IStatusCodeHttpResult>(result).StatusCode);
        Assert.Equal(0, userManager.FindByEmailCallCount);
    }

    [Fact]
    public async Task UnknownUserReturnsNotFound()
    {
        using var userManager = new StubUserManager();

        var result = await UserManagementEndpoints.AssignEventOrganiserAsync(
            new AssignEventOrganiserRequest("missing@example.com"),
            userManager);

        Assert.Equal(404, Assert.IsAssignableFrom<IStatusCodeHttpResult>(result).StatusCode);
        Assert.Equal("missing@example.com", userManager.LookedUpEmail);
    }

    [Fact]
    public async Task ExistingUserReceivesEventOrganiserRole()
    {
        using var userManager = new StubUserManager
        {
            User = new ApplicationUser { Email = "organiser@example.com" }
        };

        var result = await UserManagementEndpoints.AssignEventOrganiserAsync(
            new AssignEventOrganiserRequest("organiser@example.com"),
            userManager);

        var response = Assert.IsType<Ok<RoleAssignmentResponse>>(result);
        Assert.NotNull(response.Value);
        Assert.Equal(RoleNames.EventOrganiser, response.Value.Role);
        Assert.True(response.Value.Assigned);
        Assert.Equal("EventOrganiser role assigned.", response.Value.Message);
        Assert.Equal(1, userManager.AddToRoleCallCount);
    }

    [Fact]
    public async Task AlreadyOrganiserReturnsClearResponseWithoutReassigning()
    {
        using var userManager = new StubUserManager
        {
            User = new ApplicationUser { Email = "organiser@example.com" },
            IsAlreadyOrganiser = true
        };

        var result = await UserManagementEndpoints.AssignEventOrganiserAsync(
            new AssignEventOrganiserRequest("organiser@example.com"),
            userManager);

        var response = Assert.IsType<Ok<RoleAssignmentResponse>>(result);
        Assert.NotNull(response.Value);
        Assert.False(response.Value.Assigned);
        Assert.Equal("User is already an EventOrganiser.", response.Value.Message);
        Assert.Equal(0, userManager.AddToRoleCallCount);
    }

    [Fact]
    public async Task RepeatedAssignmentAddsRoleOnlyOnce()
    {
        using var userManager = new StubUserManager
        {
            User = new ApplicationUser { Email = "organiser@example.com" }
        };

        var firstResult = await UserManagementEndpoints.AssignEventOrganiserAsync(
            new AssignEventOrganiserRequest("organiser@example.com"),
            userManager);
        var secondResult = await UserManagementEndpoints.AssignEventOrganiserAsync(
            new AssignEventOrganiserRequest("organiser@example.com"),
            userManager);

        var firstResponse = Assert.IsType<Ok<RoleAssignmentResponse>>(firstResult).Value;
        Assert.NotNull(firstResponse);
        Assert.True(firstResponse.Assigned);
        var secondResponse = Assert.IsType<Ok<RoleAssignmentResponse>>(secondResult).Value;
        Assert.NotNull(secondResponse);
        Assert.False(secondResponse.Assigned);
        Assert.Equal(1, userManager.AddToRoleCallCount);
    }

    [Fact]
    public async Task IdentityErrorsAreReturnedToTheCaller()
    {
        using var userManager = new StubUserManager
        {
            User = new ApplicationUser { Email = "organiser@example.com" },
            AddToRoleResult = IdentityResult.Failed(
                new IdentityError { Code = "RoleFailure", Description = "Role assignment failed." })
        };

        var result = await UserManagementEndpoints.AssignEventOrganiserAsync(
            new AssignEventOrganiserRequest("organiser@example.com"),
            userManager);

        Assert.Equal(400, Assert.IsAssignableFrom<IStatusCodeHttpResult>(result).StatusCode);
    }

    private sealed class StubUserManager : UserManager<ApplicationUser>
    {
        public StubUserManager()
            : base(
                new StubUserStore(),
                Microsoft.Extensions.Options.Options.Create(new IdentityOptions()),
                new PasswordHasher<ApplicationUser>(),
                Array.Empty<IUserValidator<ApplicationUser>>(),
                Array.Empty<IPasswordValidator<ApplicationUser>>(),
                new UpperInvariantLookupNormalizer(),
                new IdentityErrorDescriber(),
                new ServiceCollection().BuildServiceProvider(),
                NullLogger<UserManager<ApplicationUser>>.Instance)
        {
        }

        public ApplicationUser? User { get; init; }

        public bool IsAlreadyOrganiser { get; set; }

        public IdentityResult AddToRoleResult { get; init; } = IdentityResult.Success;

        public int FindByEmailCallCount { get; private set; }

        public int AddToRoleCallCount { get; private set; }

        public string? LookedUpEmail { get; private set; }

        public override Task<ApplicationUser?> FindByEmailAsync(string email)
        {
            FindByEmailCallCount++;
            LookedUpEmail = email;
            return Task.FromResult(
                string.Equals(User?.Email, email, StringComparison.OrdinalIgnoreCase)
                    ? User
                    : null);
        }

        public override Task<bool> IsInRoleAsync(
            ApplicationUser user,
            string roleName)
        {
            Assert.Equal(RoleNames.EventOrganiser, roleName);
            return Task.FromResult(IsAlreadyOrganiser);
        }

        public override Task<IdentityResult> AddToRoleAsync(
            ApplicationUser user,
            string roleName)
        {
            AddToRoleCallCount++;
            Assert.Equal(RoleNames.EventOrganiser, roleName);
            if (AddToRoleResult.Succeeded)
            {
                IsAlreadyOrganiser = true;
            }

            return Task.FromResult(AddToRoleResult);
        }
    }

    private sealed class StubUserStore : IUserStore<ApplicationUser>
    {
        public Task<IdentityResult> CreateAsync(
            ApplicationUser user,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<IdentityResult> UpdateAsync(
            ApplicationUser user,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<IdentityResult> DeleteAsync(
            ApplicationUser user,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<string> GetUserIdAsync(
            ApplicationUser user,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<string?> GetUserNameAsync(
            ApplicationUser user,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task SetUserNameAsync(
            ApplicationUser user,
            string? userName,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<string?> GetNormalizedUserNameAsync(
            ApplicationUser user,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task SetNormalizedUserNameAsync(
            ApplicationUser user,
            string? normalizedName,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<ApplicationUser?> FindByIdAsync(
            string userId,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<ApplicationUser?> FindByNameAsync(
            string normalizedUserName,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public void Dispose()
        {
        }
    }
}
