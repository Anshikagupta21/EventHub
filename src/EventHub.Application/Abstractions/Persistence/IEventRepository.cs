using EventHub.Application.Entities;

namespace EventHub.Application.Abstractions.Persistence;

public interface IEventRepository
{
    Task<IReadOnlyList<Event>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Event>> GetPublishedAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Event>> GetByOrganizerIdAsync(
        string organizerId,
        CancellationToken cancellationToken = default);

    Task<Event?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<Event?> GetByIdForUpdateAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<Event?> GetByIdForBookingAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task AddAsync(Event eventEntity, CancellationToken cancellationToken = default);

    void Update(Event eventEntity);

    void Remove(Event eventEntity);
}
