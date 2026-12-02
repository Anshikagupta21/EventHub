using System.Net;
using EventHub.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;

namespace EventHub.API.Auth;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth");

        group.MapPost("/register", RegisterAsync);
        group.MapPost("/login", LoginAsync);
        group.MapGet("/me", MeAsync).RequireAuthorization();
        group.MapGet("/super-admin", () => Results.Ok("SuperAdmin access granted"))
            .RequireAuthorization("SuperAdminOnly");
        group.MapGet("/event-organiser", () => Results.Ok("EventOrganiser access granted"))
            .RequireAuthorization("EventOrganiserOnly");
        group.MapGet("/participant", () => Results.Ok("Participant access granted"))
            .RequireAuthorization("ParticipantOnly");

        return app;
    }

    private static async Task<IResult> RegisterAsync(
        RegisterRequest request,
        UserManager<ApplicationUser> userManager)
    {
        var validationError = ValidateRegistration(request);
        if (validationError is not null)
        {
            return validationError;
        }

        var existingUser = await userManager.FindByEmailAsync(request.Email.Trim());
        if (existingUser is not null)
        {
            return Results.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["email"] = ["An account with this email already exists."]
                },
                statusCode: (int)HttpStatusCode.Conflict);
        }

        var user = new ApplicationUser
        {
            FullName = request.FullName.Trim(),
            Email = request.Email.Trim(),
            UserName = request.Email.Trim()
        };

        var creationResult = await userManager.CreateAsync(user, request.Password);
        if (!creationResult.Succeeded)
        {
            return IdentityErrors(creationResult);
        }

        var roleResult = await userManager.AddToRoleAsync(user, RoleNames.Participant);
        if (!roleResult.Succeeded)
        {
            await userManager.DeleteAsync(user);
            return IdentityErrors(roleResult);
        }

        return Results.Ok(new
        {
            message = "Registration successful.",
            role = RoleNames.Participant
        });
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request,
        UserManager<ApplicationUser> userManager,
        JwtTokenService tokenService)
    {
        if (string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return Results.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["email"] = string.IsNullOrWhiteSpace(request.Email)
                        ? ["Email is required."]
                        : [],
                    ["password"] = string.IsNullOrWhiteSpace(request.Password)
                        ? ["Password is required."]
                        : []
                });
        }

        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            return Results.Unauthorized();
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return Results.Json(
                new { message = "This account is temporarily locked." },
                statusCode: (int)HttpStatusCode.TooManyRequests);
        }

        var passwordValid = await userManager.CheckPasswordAsync(user, request.Password);
        if (!passwordValid)
        {
            await userManager.AccessFailedAsync(user);
            if (await userManager.IsLockedOutAsync(user))
            {
                return Results.Json(
                    new { message = "This account is temporarily locked." },
                    statusCode: (int)HttpStatusCode.TooManyRequests);
            }

            return Results.Unauthorized();
        }

        var roles = (await userManager.GetRolesAsync(user)).ToArray();
        var token = tokenService.CreateToken(user, roles);

        return Results.Ok(new AuthResponse(
            token.AccessToken,
            token.ExpiresAt,
            user.Id,
            user.Email ?? string.Empty,
            roles));
    }

    private static async Task<IResult> MeAsync(
        HttpContext httpContext,
        UserManager<ApplicationUser> userManager)
    {
        var userId = httpContext.User.FindFirst(
            System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return Results.Unauthorized();
        }

        var roles = await userManager.GetRolesAsync(user);
        return Results.Ok(new
        {
            user.Id,
            user.FullName,
            Email = user.Email,
            Roles = roles
        });
    }

    private static IResult? ValidateRegistration(RegisterRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.FullName))
        {
            errors["fullName"] = ["Full name is required."];
        }
        else if (request.FullName.Trim().Length > 100)
        {
            errors["fullName"] = ["Full name cannot exceed 100 characters."];
        }

        if (string.IsNullOrWhiteSpace(request.Email))
        {
            errors["email"] = ["Email is required."];
        }
        else if (!System.Net.Mail.MailAddress.TryCreate(request.Email.Trim(), out _))
        {
            errors["email"] = ["A valid email address is required."];
        }

        if (string.IsNullOrWhiteSpace(request.Password))
        {
            errors["password"] = ["Password is required."];
        }

        return errors.Count == 0
            ? null
            : Results.ValidationProblem(errors);
    }

    private static IResult IdentityErrors(IdentityResult result)
    {
        var errors = result.Errors
            .GroupBy(error => error.Code)
            .ToDictionary(
                group => group.Key,
                group => group.Select(error => error.Description).ToArray());

        return Results.ValidationProblem(errors);
    }
}
