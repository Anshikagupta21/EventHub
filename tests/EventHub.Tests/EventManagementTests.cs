using EventHub.Application.Abstractions.Persistence;
using EventHub.Application.Entities;
using EventHub.Application.Events;

namespace EventHub.Tests;

public class EventManagementTests
{
    [Fact]
    public void ValidatorRejectsPastDatesInvalidCapacityAndNegativePrices()
    {
        var now = DateTimeOffset.UtcNow;
        var request = new EventWriteRequest(
            "Title",
            "Description",
            "Location",
            now.AddMinutes(-1),
            0,
            -1,
            "Category");

        var errors = EventValidator.Validate(request, now);

        Assert.Contains("eventDate", errors.Keys);
        Assert.Contains("capacity", errors.Keys);
        Assert.Contains("ticketPrice", errors.Keys);
    }

    [Fact]
    public void ValidatorRequiresEventTextFields()
    {
        var request = new EventWriteRequest(
            " ",
            "",
            null,
            DateTimeOffset.UtcNow.AddDays(1),
            1,
            0,
            " ");

        var errors = EventValidator.Validate(request, DateTimeOffset.UtcNow);

        Assert.Contains("title", errors.Keys);
        Assert.Contains("description", errors.Keys);
        Assert.Contains("location", errors.Keys);
        Assert.Contains("category", errors.Keys);
    }

    [Fact]
    public async Task CreateAssignsOrganizerFromAuthenticatedIdentityAndStartsDraft()
    {
        var repository = new FakeEventRepository();
        var service = new EventService(repository, new FakeUnitOfWork());
        var request = ValidRequest();

        var result = await service.CreateAsync(request, "organizer-1");

        Assert.True(result.Succeeded);
        var created = Assert.Single(repository.Events);
        Assert.Equal("organizer-1", created.OrganizerId);
        Assert.Equal(Event.DraftStatus, created.Status);
        Assert.DoesNotContain(
            typeof(EventWriteRequest).GetProperties(),
            property => property.Name == nameof(Event.OrganizerId));
    }

    [Fact]
    public async Task OrganizerCannotManageAnotherOrganizersOrUnownedEvents()
    {
        var otherOrganizerEvent = NewEvent(1, "organizer-2");
        var unownedEvent = NewEvent(2, null);
        var repository = new FakeEventRepository(otherOrganizerEvent, unownedEvent);
        var service = new EventService(repository, new FakeUnitOfWork());

        var foreignResult = await service.UpdateAsync(
            1,
            ValidRequest(),
            "organizer-1",
            isSuperAdmin: false);
        var unownedResult = await service.CancelAsync(
            2,
            "organizer-1",
            isSuperAdmin: false);

        Assert.Equal(EventError.Forbidden, foreignResult.Error);
        Assert.Equal(EventError.Forbidden, unownedResult.Error);
        Assert.Equal("Title 1", otherOrganizerEvent.Title);
        Assert.Equal(Event.DraftStatus, unownedEvent.Status);
    }

    [Fact]
    public async Task SuperAdminCanManageUnownedEvent()
    {
        var unownedEvent = NewEvent(1, null);
        var repository = new FakeEventRepository(unownedEvent);
        var service = new EventService(repository, new FakeUnitOfWork());

        var result = await service.PublishAsync(
            1,
            "admin-1",
            isSuperAdmin: true);

        Assert.True(result.Succeeded);
        Assert.Equal(Event.PublishedStatus, unownedEvent.Status);
    }

    [Fact]
    public async Task OrganizerCanUpdatePublishAndCancelTheirOwnEvent()
    {
        var eventEntity = NewEvent(1, "organizer-1");
        var service = new EventService(
            new FakeEventRepository(eventEntity),
            new FakeUnitOfWork());
        var updatedRequest = ValidRequest() with { Title = "Updated event" };

        var updateResult = await service.UpdateAsync(
            1,
            updatedRequest,
            "organizer-1",
            isSuperAdmin: false);
        var publishResult = await service.PublishAsync(
            1,
            "organizer-1",
            isSuperAdmin: false);
        var cancelResult = await service.CancelAsync(
            1,
            "organizer-1",
            isSuperAdmin: false);

        Assert.True(updateResult.Succeeded);
        Assert.True(publishResult.Succeeded);
        Assert.True(cancelResult.Succeeded);
        Assert.Equal("Updated event", eventEntity.Title);
        Assert.Equal(Event.CancelledStatus, eventEntity.Status);
    }

    [Fact]
    public async Task PublicReadsExposeOnlyPublishedEvents()
    {
        var publishedEvent = NewEvent(1, "organizer-1");
        publishedEvent.Status = Event.PublishedStatus;
        var draftEvent = NewEvent(2, "organizer-1");
        var cancelledEvent = NewEvent(3, "organizer-1");
        cancelledEvent.Status = Event.CancelledStatus;
        var service = new EventService(
            new FakeEventRepository(publishedEvent, draftEvent, cancelledEvent),
            new FakeUnitOfWork());

        var listResult = await service.GetPublishedAsync();
        var draftResult = await service.GetPublishedByIdAsync(draftEvent.Id);
        var publishedResult = await service.GetPublishedByIdAsync(publishedEvent.Id);

        Assert.True(listResult.Succeeded);
        Assert.Equal(new[] { publishedEvent.Id }, listResult.Value!.Select(item => item.Id));
        Assert.Equal(EventError.NotFound, draftResult.Error);
        Assert.True(publishedResult.Succeeded);
    }

    [Fact]
    public async Task CancelledEventCannotBePublishedAgain()
    {
        var cancelledEvent = NewEvent(1, "organizer-1");
        cancelledEvent.Status = Event.CancelledStatus;
        var service = new EventService(
            new FakeEventRepository(cancelledEvent),
            new FakeUnitOfWork());

        var result = await service.PublishAsync(
            1,
            "organizer-1",
            isSuperAdmin: false);

        Assert.Equal(EventError.Validation, result.Error);
        Assert.Equal(Event.CancelledStatus, cancelledEvent.Status);
    }

    private static EventWriteRequest ValidRequest()
    {
        return new EventWriteRequest(
            "  Test Event  ",
            "  Description  ",
            "  Location  ",
            DateTimeOffset.UtcNow.AddDays(1),
            10,
            0,
            "  Category  ");
    }

    private static Event NewEvent(int id, string? organizerId)
    {
        return new Event
        {
            Id = id,
            OrganizerId = organizerId,
            Title = $"Title {id}",
            Description = "Description",
            Location = "Location",
            EventDate = DateTime.UtcNow.AddDays(1),
            Capacity = 10,
            TicketPrice = 10,
            Category = "Category",
            Status = Event.DraftStatus
        };
    }

    private sealed class FakeEventRepository(params Event[] events) : IEventRepository
    {
        public List<Event> Events { get; } = [.. events];

        public Task<IReadOnlyList<Event>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<Event>>(Events);
        }

        public Task<IReadOnlyList<Event>> GetPublishedAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<Event>>(
                Events.Where(eventEntity =>
                    eventEntity.Status == Event.PublishedStatus).ToArray());
        }

        public Task<IReadOnlyList<Event>> GetByOrganizerIdAsync(
            string organizerId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<Event>>(
                Events.Where(eventEntity =>
                    eventEntity.OrganizerId == organizerId).ToArray());
        }

        public Task<Event?> GetByIdAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Events.FirstOrDefault(eventEntity =>
                eventEntity.Id == id));
        }

        public Task<Event?> GetByIdForUpdateAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            return GetByIdAsync(id, cancellationToken);
        }

        public Task<Event?> GetByIdForBookingAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            return GetByIdAsync(id, cancellationToken);
        }

        public Task AddAsync(
            Event eventEntity,
            CancellationToken cancellationToken = default)
        {
            eventEntity.Id = Events.Count == 0 ? 1 : Events.Max(item => item.Id) + 1;
            Events.Add(eventEntity);
            return Task.CompletedTask;
        }

        public void Update(Event eventEntity)
        {
        }

        public void Remove(Event eventEntity)
        {
            Events.Remove(eventEntity);
        }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(1);
        }

        public Task<T> ExecuteSerializableAsync<T>(
            Func<CancellationToken, Task<T>> operation,
            CancellationToken cancellationToken = default)
        {
            return operation(cancellationToken);
        }
    }
}
