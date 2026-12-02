namespace EventHub.Application.Bookings;

public interface IBookingService
{
    Task<BookingResult<BookingDto>> CreateAsync(
        int eventId,
        string? participantId,
        CancellationToken cancellationToken = default);

    Task<BookingResult<IReadOnlyList<BookingDto>>> GetMineAsync(
        string? participantId,
        CancellationToken cancellationToken = default);

    Task<BookingResult<BookingDto>> GetMineByIdAsync(
        int bookingId,
        string? participantId,
        CancellationToken cancellationToken = default);

    Task<BookingResult<BookingDto>> CancelAsync(
        int bookingId,
        string? participantId,
        CancellationToken cancellationToken = default);

    Task<BookingResult<IReadOnlyList<BookingDto>>> GetForManagedEventAsync(
        int eventId,
        string? userId,
        bool isSuperAdmin,
        CancellationToken cancellationToken = default);
}
