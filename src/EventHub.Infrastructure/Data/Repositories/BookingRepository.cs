using EventHub.Application.Abstractions.Persistence;
using EventHub.Application.Entities;
using Microsoft.EntityFrameworkCore;
using System.Linq;

namespace EventHub.Infrastructure.Data.Repositories;

public sealed class BookingRepository(ApplicationDbContext dbContext) : IBookingRepository
{
    public Task<Booking?> GetByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Bookings
            .AsNoTracking()
            .FirstOrDefaultAsync(booking => booking.Id == id, cancellationToken);
    }

    public Task<Booking?> GetByIdForUpdateAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Bookings
            .FirstOrDefaultAsync(booking => booking.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Booking>> GetByEventIdAsync(
        int eventId,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Bookings
            .AsNoTracking()
            .Where(booking => booking.EventId == eventId)
            .OrderBy(booking => booking.BookingDate)
            .ThenBy(booking => booking.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Booking>> GetByParticipantIdAsync(
        string participantId,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Bookings
            .AsNoTracking()
            .Where(booking => booking.ParticipantId == participantId)
            .OrderByDescending(booking => booking.BookingDate)
            .ThenByDescending(booking => booking.Id)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> HasActiveBookingAsync(
        int eventId,
        string participantId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Bookings.AnyAsync(
            booking =>
                booking.EventId == eventId &&
                booking.ParticipantId == participantId &&
                (booking.Status == Booking.ConfirmedStatus ||
                 booking.Status == Booking.WaitlistedStatus),
            cancellationToken);
    }

    public Task<int> CountConfirmedByEventIdAsync(
        int eventId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Bookings.CountAsync(
            booking =>
                booking.EventId == eventId &&
                booking.Status == Booking.ConfirmedStatus,
            cancellationToken);
    }

    public Task<Booking?> GetEarliestEligibleWaitlistedAsync(
        int eventId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Bookings
            .Where(booking =>
                booking.EventId == eventId &&
                booking.Status == Booking.WaitlistedStatus)
            .Where(waitlisted => !dbContext.Bookings.Any(other =>
                other.EventId == eventId &&
                other.ParticipantId == waitlisted.ParticipantId &&
                other.Status == Booking.ConfirmedStatus))
            .OrderBy(booking => booking.BookingDate)
            .ThenBy(booking => booking.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task AddAsync(
        Booking booking,
        CancellationToken cancellationToken = default)
    {
        await dbContext.Bookings.AddAsync(booking, cancellationToken);
    }

    public void Update(Booking booking)
    {
        dbContext.Bookings.Update(booking);
    }

    public void Remove(Booking booking)
    {
        dbContext.Bookings.Remove(booking);
    }
}
