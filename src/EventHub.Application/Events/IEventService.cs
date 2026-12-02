namespace EventHub.Application.Events;

public interface IEventService
{
    Task<EventResult<IReadOnlyList<EventDto>>> GetPublishedAsync(
        CancellationToken cancellationToken = default);

    Task<EventResult<EventDto>> GetPublishedByIdAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<EventResult<IReadOnlyList<EventDto>>> GetManageableAsync(
        string? userId,
        bool isSuperAdmin,
        CancellationToken cancellationToken = default);

    Task<EventResult<EventDto>> GetManageableByIdAsync(
        int id,
        string? userId,
        bool isSuperAdmin,
        CancellationToken cancellationToken = default);

    Task<EventResult<EventDto>> CreateAsync(
        EventWriteRequest request,
        string? userId,
        CancellationToken cancellationToken = default);

    Task<EventResult<EventDto>> UpdateAsync(
        int id,
        EventWriteRequest request,
        string? userId,
        bool isSuperAdmin,
        CancellationToken cancellationToken = default);

    Task<EventResult<EventDto>> PublishAsync(
        int id,
        string? userId,
        bool isSuperAdmin,
        CancellationToken cancellationToken = default);

    Task<EventResult<EventDto>> CancelAsync(
        int id,
        string? userId,
        bool isSuperAdmin,
        CancellationToken cancellationToken = default);
}
