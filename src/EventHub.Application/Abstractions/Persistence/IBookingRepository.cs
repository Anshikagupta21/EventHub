using EventHub.Application.Entities;

namespace EventHub.Application.Abstractions.Persistence;

public interface IBookingRepository
{
    Task<Booking?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<Booking?> GetByIdForUpdateAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Booking>> GetByEventIdAsync(
        int eventId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Booking>> GetByParticipantIdAsync(
        string participantId,
        CancellationToken cancellationToken = default);

    Task<bool> HasActiveBookingAsync(
        int eventId,
        string participantId,
        CancellationToken cancellationToken = default);

    Task<int> CountConfirmedByEventIdAsync(
        int eventId,
        CancellationToken cancellationToken = default);

    Task<Booking?> GetEarliestEligibleWaitlistedAsync(
        int eventId,
        CancellationToken cancellationToken = default);

    Task AddAsync(Booking booking, CancellationToken cancellationToken = default);

    void Update(Booking booking);

    void Remove(Booking booking);
}
