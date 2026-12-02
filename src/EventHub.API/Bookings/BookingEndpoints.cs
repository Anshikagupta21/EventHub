using System.Security.Claims;
using EventHub.API.Auth;
using EventHub.Application.Bookings;
using EventHub.Application.Entities;

namespace EventHub.API.Bookings;

public static class BookingEndpoints
{
    public static IEndpointRouteBuilder MapBookingEndpoints(
        this IEndpointRouteBuilder app)
    {
        var participant = app.MapGroup("/api/bookings")
            .RequireAuthorization("ParticipantOnly");

        participant.MapGet("/mine", async (
            HttpContext httpContext,
            IBookingService bookingService,
            CancellationToken cancellationToken) =>
            ToHttpResult(await bookingService.GetMineAsync(
                GetUserId(httpContext.User),
                cancellationToken)));

        participant.MapGet("/{bookingId:int}", async (
            int bookingId,
            HttpContext httpContext,
            IBookingService bookingService,
            CancellationToken cancellationToken) =>
            ToHttpResult(await bookingService.GetMineByIdAsync(
                bookingId,
                GetUserId(httpContext.User),
                cancellationToken)));

        participant.MapPost("/{bookingId:int}/cancel", async (
            int bookingId,
            HttpContext httpContext,
            IBookingService bookingService,
            CancellationToken cancellationToken) =>
            ToHttpResult(await bookingService.CancelAsync(
                bookingId,
                GetUserId(httpContext.User),
                cancellationToken)));

        app.MapPost("/api/events/{eventId:int}/bookings", async (
            int eventId,
            HttpContext httpContext,
            IBookingService bookingService,
            CancellationToken cancellationToken) =>
        {
            var result = await bookingService.CreateAsync(
                eventId,
                GetUserId(httpContext.User),
                cancellationToken);
            if (!result.Succeeded)
            {
                return ToHttpResult(result);
            }

            var booking = result.Value
                ?? throw new InvalidOperationException("A successful booking result must contain a booking.");
            var location = $"/api/bookings/{booking.Id}";

            return booking.Status == Booking.WaitlistedStatus
                ? Results.Accepted(location, booking)
                : Results.Created(location, booking);
        }).RequireAuthorization("ParticipantOnly");

        app.MapGet("/api/events/{eventId:int}/bookings", async (
            int eventId,
            HttpContext httpContext,
            IBookingService bookingService,
            CancellationToken cancellationToken) =>
            ToHttpResult(await bookingService.GetForManagedEventAsync(
                eventId,
                GetUserId(httpContext.User),
                httpContext.User.IsInRole(RoleNames.SuperAdmin),
                cancellationToken)))
            .RequireAuthorization(policy =>
                policy.RequireRole(RoleNames.EventOrganiser, RoleNames.SuperAdmin));

        return app;
    }

    private static string? GetUserId(ClaimsPrincipal user)
    {
        return user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    }

    private static IResult ToHttpResult<T>(BookingResult<T> result)
    {
        if (result.Succeeded)
        {
            return Results.Ok(result.Value);
        }

        return result.Error switch
        {
            BookingError.NotFound => Results.NotFound(),
            BookingError.Forbidden => Results.Forbid(),
            BookingError.Conflict => Results.Conflict(new { message = result.Message }),
            BookingError.Validation when result.ValidationErrors is not null =>
                Results.ValidationProblem(result.ValidationErrors),
            BookingError.Validation =>
                throw new InvalidOperationException("Validation failures must include field errors."),
            _ => throw new InvalidOperationException(
                $"Unexpected booking operation result: {result.Error}.")
        };
    }
}
