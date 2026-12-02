using System.Security.Claims;
using EventHub.API.Auth;
using EventHub.Application.Events;

namespace EventHub.API.Events;

public static class EventEndpoints
{
    public static IEndpointRouteBuilder MapEventEndpoints(
        this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/events");
        var management = group.MapGroup("/manage")
            .RequireAuthorization(policy =>
                policy.RequireRole(RoleNames.EventOrganiser, RoleNames.SuperAdmin));

        group.MapGet("/", async (
            IEventService eventService,
            CancellationToken cancellationToken) =>
            ToHttpResult(await eventService.GetPublishedAsync(cancellationToken)));

        group.MapGet("/{id:int}", async (
            int id,
            IEventService eventService,
            CancellationToken cancellationToken) =>
            ToHttpResult(await eventService.GetPublishedByIdAsync(id, cancellationToken)));

        management.MapGet("/", async (
            HttpContext httpContext,
            IEventService eventService,
            CancellationToken cancellationToken) =>
            ToHttpResult(await eventService.GetManageableAsync(
                GetUserId(httpContext.User),
                IsSuperAdmin(httpContext.User),
                cancellationToken)));

        management.MapGet("/{id:int}", async (
            int id,
            HttpContext httpContext,
            IEventService eventService,
            CancellationToken cancellationToken) =>
            ToHttpResult(await eventService.GetManageableByIdAsync(
                id,
                GetUserId(httpContext.User),
                IsSuperAdmin(httpContext.User),
                cancellationToken)));

        group.MapPost("/", async (
            EventWriteRequest request,
            HttpContext httpContext,
            IEventService eventService,
            CancellationToken cancellationToken) =>
        {
            var result = await eventService.CreateAsync(
                request,
                GetUserId(httpContext.User),
                cancellationToken);

            if (!result.Succeeded)
            {
                return ToHttpResult(result);
            }

            var createdEvent = result.Value
                ?? throw new InvalidOperationException("A successful create result must contain an event.");
            return Results.Created($"/api/events/{createdEvent.Id}", createdEvent);
        }).RequireAuthorization(policy =>
            policy.RequireRole(RoleNames.EventOrganiser, RoleNames.SuperAdmin));

        group.MapPut("/{id:int}", async (
            int id,
            EventWriteRequest request,
            HttpContext httpContext,
            IEventService eventService,
            CancellationToken cancellationToken) =>
            ToHttpResult(await eventService.UpdateAsync(
                id,
                request,
                GetUserId(httpContext.User),
                IsSuperAdmin(httpContext.User),
                cancellationToken)))
            .RequireAuthorization(policy =>
                policy.RequireRole(RoleNames.EventOrganiser, RoleNames.SuperAdmin));

        group.MapPost("/{id:int}/publish", async (
            int id,
            HttpContext httpContext,
            IEventService eventService,
            CancellationToken cancellationToken) =>
            ToHttpResult(await eventService.PublishAsync(
                id,
                GetUserId(httpContext.User),
                IsSuperAdmin(httpContext.User),
                cancellationToken)))
            .RequireAuthorization(policy =>
                policy.RequireRole(RoleNames.EventOrganiser, RoleNames.SuperAdmin));

        group.MapPost("/{id:int}/cancel", async (
            int id,
            HttpContext httpContext,
            IEventService eventService,
            CancellationToken cancellationToken) =>
            ToHttpResult(await eventService.CancelAsync(
                id,
                GetUserId(httpContext.User),
                IsSuperAdmin(httpContext.User),
                cancellationToken)))
            .RequireAuthorization(policy =>
                policy.RequireRole(RoleNames.EventOrganiser, RoleNames.SuperAdmin));

        return app;
    }

    private static string? GetUserId(ClaimsPrincipal user)
    {
        return user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    }

    private static bool IsSuperAdmin(ClaimsPrincipal user)
    {
        return user.IsInRole(RoleNames.SuperAdmin);
    }

    private static IResult ToHttpResult<T>(EventResult<T> result)
    {
        if (result.Succeeded)
        {
            return Results.Ok(result.Value);
        }

        return result.Error switch
        {
            EventError.NotFound => Results.NotFound(),
            EventError.Forbidden => Results.Forbid(),
            EventError.Validation when result.ValidationErrors is not null =>
                Results.ValidationProblem(result.ValidationErrors),
            EventError.Validation =>
                throw new InvalidOperationException("Validation failures must include field errors."),
            _ => throw new InvalidOperationException(
                $"Unexpected event operation result: {result.Error}.")
        };
    }
}
