using EventHub.Application.Entities;

namespace EventHub.Application.Events;

public sealed record EventWriteRequest(
    string? Title,
    string? Description,
    string? Location,
    DateTimeOffset EventDate,
    int Capacity,
    decimal TicketPrice,
    string? Category);

public sealed record EventDto(
    int Id,
    string Title,
    string Description,
    string Location,
    DateTimeOffset EventDate,
    int Capacity,
    decimal TicketPrice,
    string Category,
    string Status,
    DateTimeOffset CreatedAt)
{
    public static EventDto FromEntity(Event eventEntity)
    {
        return new EventDto(
            eventEntity.Id,
            eventEntity.Title,
            eventEntity.Description,
            eventEntity.Location,
            AsUtcOffset(eventEntity.EventDate),
            eventEntity.Capacity,
            eventEntity.TicketPrice,
            eventEntity.Category,
            eventEntity.Status,
            AsUtcOffset(eventEntity.CreatedAt));
    }

    private static DateTimeOffset AsUtcOffset(DateTime value)
    {
        return new DateTimeOffset(
            DateTime.SpecifyKind(value, DateTimeKind.Utc));
    }
}
