using EventHub.Application.Abstractions.Persistence;
using EventHub.Application.Entities;

namespace EventHub.Application.Events;

public sealed class EventService(
    IEventRepository eventRepository,
    IUnitOfWork unitOfWork) : IEventService
{
    public async Task<EventResult<IReadOnlyList<EventDto>>> GetPublishedAsync(
        CancellationToken cancellationToken = default)
    {
        var events = await eventRepository.GetPublishedAsync(cancellationToken);
        return EventResult<IReadOnlyList<EventDto>>.Success(
            events.Select(EventDto.FromEntity).ToArray());
    }

    public async Task<EventResult<EventDto>> GetPublishedByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var eventEntity = await eventRepository.GetByIdAsync(id, cancellationToken);
        if (eventEntity is null ||
            eventEntity.Status != Event.PublishedStatus)
        {
            return EventResult<EventDto>.Failure(EventError.NotFound);
        }

        return EventResult<EventDto>.Success(EventDto.FromEntity(eventEntity));
    }

    public async Task<EventResult<IReadOnlyList<EventDto>>> GetManageableAsync(
        string? userId,
        bool isSuperAdmin,
        CancellationToken cancellationToken = default)
    {
        if (!isSuperAdmin && string.IsNullOrWhiteSpace(userId))
        {
            return EventResult<IReadOnlyList<EventDto>>.Failure(EventError.Forbidden);
        }

        var events = isSuperAdmin
            ? await eventRepository.GetAllAsync(cancellationToken)
            : await eventRepository.GetByOrganizerIdAsync(userId!, cancellationToken);

        return EventResult<IReadOnlyList<EventDto>>.Success(
            events.Select(EventDto.FromEntity).ToArray());
    }

    public async Task<EventResult<EventDto>> GetManageableByIdAsync(
        int id,
        string? userId,
        bool isSuperAdmin,
        CancellationToken cancellationToken = default)
    {
        var eventEntity = await eventRepository.GetByIdAsync(id, cancellationToken);
        if (eventEntity is null)
        {
            return EventResult<EventDto>.Failure(EventError.NotFound);
        }

        if (!CanManage(eventEntity, userId, isSuperAdmin))
        {
            return EventResult<EventDto>.Failure(EventError.Forbidden);
        }

        return EventResult<EventDto>.Success(EventDto.FromEntity(eventEntity));
    }

    public async Task<EventResult<EventDto>> CreateAsync(
        EventWriteRequest request,
        string? userId,
        CancellationToken cancellationToken = default)
    {
        var validationErrors = EventValidator.Validate(request, DateTimeOffset.UtcNow);
        if (validationErrors.Count > 0)
        {
            return EventResult<EventDto>.Failure(
                EventError.Validation,
                validationErrors);
        }

        if (string.IsNullOrWhiteSpace(userId))
        {
            return EventResult<EventDto>.Failure(EventError.Forbidden);
        }

        var eventEntity = new Event
        {
            OrganizerId = userId,
            Title = request.Title!.Trim(),
            Description = request.Description!.Trim(),
            Location = request.Location!.Trim(),
            EventDate = request.EventDate.UtcDateTime,
            Capacity = request.Capacity,
            TicketPrice = request.TicketPrice,
            Category = request.Category!.Trim(),
            Status = Event.DraftStatus,
            CreatedAt = DateTime.UtcNow
        };

        await eventRepository.AddAsync(eventEntity, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return EventResult<EventDto>.Success(EventDto.FromEntity(eventEntity));
    }

    public async Task<EventResult<EventDto>> UpdateAsync(
        int id,
        EventWriteRequest request,
        string? userId,
        bool isSuperAdmin,
        CancellationToken cancellationToken = default)
    {
        var eventEntity = await GetForManagementAsync(
            id,
            userId,
            isSuperAdmin,
            cancellationToken);
        if (!eventEntity.Succeeded)
        {
            return CopyFailure<EventDto>(eventEntity);
        }

        var validationErrors = EventValidator.Validate(request, DateTimeOffset.UtcNow);
        if (validationErrors.Count > 0)
        {
            return EventResult<EventDto>.Failure(
                EventError.Validation,
                validationErrors);
        }

        var entity = eventEntity.Value!;
        entity.Title = request.Title!.Trim();
        entity.Description = request.Description!.Trim();
        entity.Location = request.Location!.Trim();
        entity.EventDate = request.EventDate.UtcDateTime;
        entity.Capacity = request.Capacity;
        entity.TicketPrice = request.TicketPrice;
        entity.Category = request.Category!.Trim();

        eventRepository.Update(entity);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return EventResult<EventDto>.Success(EventDto.FromEntity(entity));
    }

    public async Task<EventResult<EventDto>> PublishAsync(
        int id,
        string? userId,
        bool isSuperAdmin,
        CancellationToken cancellationToken = default)
    {
        var result = await GetForManagementAsync(
            id,
            userId,
            isSuperAdmin,
            cancellationToken);
        if (!result.Succeeded)
        {
            return CopyFailure<EventDto>(result);
        }

        var eventEntity = result.Value!;
        if (eventEntity.Status == Event.CancelledStatus)
        {
            return EventResult<EventDto>.Failure(
                EventError.Validation,
                new Dictionary<string, string[]>
                {
                    ["status"] = ["Cancelled events cannot be published."]
                });
        }

        eventEntity.Status = Event.PublishedStatus;
        eventRepository.Update(eventEntity);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return EventResult<EventDto>.Success(EventDto.FromEntity(eventEntity));
    }

    public async Task<EventResult<EventDto>> CancelAsync(
        int id,
        string? userId,
        bool isSuperAdmin,
        CancellationToken cancellationToken = default)
    {
        var result = await GetForManagementAsync(
            id,
            userId,
            isSuperAdmin,
            cancellationToken);
        if (!result.Succeeded)
        {
            return CopyFailure<EventDto>(result);
        }

        var eventEntity = result.Value!;
        eventEntity.Status = Event.CancelledStatus;
        eventRepository.Update(eventEntity);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return EventResult<EventDto>.Success(EventDto.FromEntity(eventEntity));
    }

    private async Task<EventResult<Event>> GetForManagementAsync(
        int id,
        string? userId,
        bool isSuperAdmin,
        CancellationToken cancellationToken)
    {
        var eventEntity = await eventRepository.GetByIdForUpdateAsync(
            id,
            cancellationToken);
        if (eventEntity is null)
        {
            return EventResult<Event>.Failure(EventError.NotFound);
        }

        if (!CanManage(eventEntity, userId, isSuperAdmin))
        {
            return EventResult<Event>.Failure(EventError.Forbidden);
        }

        return EventResult<Event>.Success(eventEntity);
    }

    private static bool CanManage(Event eventEntity, string? userId, bool isSuperAdmin)
    {
        return isSuperAdmin ||
               (!string.IsNullOrWhiteSpace(userId) &&
                eventEntity.OrganizerId == userId);
    }

    private static EventResult<T> CopyFailure<T>(EventResult<Event> result)
    {
        return EventResult<T>.Failure(
            result.Error,
            result.ValidationErrors);
    }
}
