using EventHub.Application.Abstractions.Persistence;
using EventHub.Application.Entities;
using EventHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventHub.Infrastructure.Data.Repositories;

public sealed class EventRepository(ApplicationDbContext dbContext) : IEventRepository
{
    public async Task<IReadOnlyList<Event>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Events
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Event>> GetPublishedAsync(
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Events
            .AsNoTracking()
            .Where(eventEntity => eventEntity.Status == Event.PublishedStatus)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Event>> GetByOrganizerIdAsync(
        string organizerId,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Events
            .AsNoTracking()
            .Where(eventEntity => eventEntity.OrganizerId == organizerId)
            .ToListAsync(cancellationToken);
    }

    public Task<Event?> GetByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Events
            .AsNoTracking()
            .FirstOrDefaultAsync(eventEntity => eventEntity.Id == id, cancellationToken);
    }

    public Task<Event?> GetByIdForUpdateAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Events
            .FirstOrDefaultAsync(eventEntity => eventEntity.Id == id, cancellationToken);
    }

    public Task<Event?> GetByIdForBookingAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Events
            .FromSqlInterpolated(
                $"SELECT * FROM [Events] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {id}")
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task AddAsync(
        Event eventEntity,
        CancellationToken cancellationToken = default)
    {
        await dbContext.Events.AddAsync(eventEntity, cancellationToken);
    }

    public void Update(Event eventEntity)
    {
        dbContext.Events.Update(eventEntity);
    }

    public void Remove(Event eventEntity)
    {
        dbContext.Events.Remove(eventEntity);
    }
}
