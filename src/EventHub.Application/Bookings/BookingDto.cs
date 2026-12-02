using EventHub.Application.Entities;

namespace EventHub.Application.Bookings;

public sealed record BookingDto(
    int Id,
    int EventId,
    DateTimeOffset BookingDate,
    string Status,
    bool IsAttended)
{
    public static BookingDto FromEntity(Booking booking)
    {
        return new BookingDto(
            booking.Id,
            booking.EventId,
            new DateTimeOffset(
                DateTime.SpecifyKind(booking.BookingDate, DateTimeKind.Utc)),
            booking.Status,
            booking.IsAttended);
    }
}
