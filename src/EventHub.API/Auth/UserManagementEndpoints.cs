using System.Net.Mail;
using EventHub.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;

namespace EventHub.API.Auth;

public static class UserManagementEndpoints
{
    public static IEndpointRouteBuilder MapUserManagementEndpoints(
        this IEndpointRouteBuilder app)
    {
        app.MapPost(
                "/api/admin/users/event-organiser",
                AssignEventOrganiserAsync)
            .RequireAuthorization("SuperAdminOnly");

        return app;
    }

    public static async Task<IResult> AssignEventOrganiserAsync(
        AssignEventOrganiserRequest request,
        UserManager<ApplicationUser> userManager)
    {
        var email = request.Email?.Trim();
        if (string.IsNullOrWhiteSpace(email) ||
            !MailAddress.TryCreate(email, out _))
        {
            return Results.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["email"] = ["A valid email address is required."]
                });
        }

        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            return Results.NotFound(new
            {
                message = "No registered user was found with that email."
            });
        }

        if (await userManager.IsInRoleAsync(user, RoleNames.EventOrganiser))
        {
            return Results.Ok(new RoleAssignmentResponse(
                RoleNames.EventOrganiser,
                Assigned: false,
                "User is already an EventOrganiser."));
        }

        var result = await userManager.AddToRoleAsync(
            user,
            RoleNames.EventOrganiser);
        if (!result.Succeeded)
        {
            var errors = result.Errors
                .GroupBy(error => error.Code)
                .ToDictionary(
                    group => group.Key,
                    group => group.Select(error => error.Description).ToArray());
            return Results.ValidationProblem(errors);
        }

        return Results.Ok(new RoleAssignmentResponse(
            RoleNames.EventOrganiser,
            Assigned: true,
            "EventOrganiser role assigned."));
    }
}
