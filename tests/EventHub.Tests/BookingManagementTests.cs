using EventHub.Application.Abstractions.Persistence;
using EventHub.Application.Bookings;
using EventHub.Application.Entities;
using EventHub.Application.Events;

namespace EventHub.Tests;

public class BookingManagementTests
{
    [Fact]
    public async Task ParticipantCanBookPublishedEventAndViewOwnHistory()
    {
        var (service, bookings, _) = CreateService(NewEvent(1, 2));

        var createResult = await service.CreateAsync(1, "participant-1");
        var historyResult = await service.GetMineAsync("participant-1");
        var otherHistory = await service.GetMineAsync("participant-2");

        Assert.True(createResult.Succeeded);
        Assert.Equal(Booking.ConfirmedStatus, createResult.Value!.Status);
        Assert.Single(historyResult.Value!);
        Assert.Empty(otherHistory.Value!);
        Assert.Equal("participant-1", Assert.Single(bookings.Bookings).ParticipantId);
    }

    [Fact]
    public async Task FullEventCreatesWaitlistedBookingWithoutExceedingCapacity()
    {
        var confirmed = NewBooking(1, 1, "participant-1", Booking.ConfirmedStatus);
        var (service, bookings, _) = CreateService(
            NewEvent(1, 1),
            confirmed);

        var result = await service.CreateAsync(1, "participant-2");

        Assert.True(result.Succeeded);
        Assert.Equal(Booking.WaitlistedStatus, result.Value!.Status);
        Assert.Equal(1, bookings.Bookings.Count(item =>
            item.Status == Booking.ConfirmedStatus));
        Assert.Equal(2, bookings.Bookings.Count);
    }

    [Fact]
    public async Task DuplicateActiveBookingIsRejected()
    {
        var (service, bookings, _) = CreateService(NewEvent(1, 2));

        var firstResult = await service.CreateAsync(1, "participant-1");
        var duplicateResult = await service.CreateAsync(1, "participant-1");

        Assert.True(firstResult.Succeeded);
        Assert.Equal(BookingError.Conflict, duplicateResult.Error);
        Assert.Single(bookings.Bookings);
    }

    [Fact]
    public async Task ConcurrentBookingsCannotExceedCapacity()
    {
        var (service, bookings, _) = CreateService(NewEvent(1, 1));

        var results = await Task.WhenAll(
            service.CreateAsync(1, "participant-1"),
            service.CreateAsync(1, "participant-2"));

        Assert.All(results, result => Assert.True(result.Succeeded));
        Assert.Single(bookings.Bookings, item =>
            item.Status == Booking.ConfirmedStatus);
        Assert.Single(bookings.Bookings, item =>
            item.Status == Booking.WaitlistedStatus);
    }

    [Fact]
    public async Task BookingIsRejectedForUnpublishedOrPastEvent()
    {
        var unpublished = NewEvent(1, 2);
        unpublished.Status = Event.DraftStatus;
        var past = NewEvent(2, 2);
        past.EventDate = DateTime.UtcNow.AddMinutes(-1);
        var (service, bookings, _) = CreateService(
            new FakeEventRepository(unpublished, past));

        var unpublishedResult = await service.CreateAsync(1, "participant-1");
        var pastResult = await service.CreateAsync(2, "participant-1");

        Assert.Equal(BookingError.Conflict, unpublishedResult.Error);
        Assert.Equal(BookingError.Conflict, pastResult.Error);
        Assert.Empty(bookings.Bookings);
    }

    [Fact]
    public async Task CancellingConfirmedBookingPromotesEarliestEligibleWaitlistedBooking()
    {
        var confirmed = NewBooking(1, 1, "participant-1", Booking.ConfirmedStatus);
        var laterWaitlisted = NewBooking(
            2,
            1,
            "participant-2",
            Booking.WaitlistedStatus,
            DateTime.UtcNow.AddMinutes(-2));
        var earliestWaitlisted = NewBooking(
            3,
            1,
            "participant-3",
            Booking.WaitlistedStatus,
            DateTime.UtcNow.AddMinutes(-5));
        var (service, bookings, _) = CreateService(
            NewEvent(1, 1),
            confirmed,
            laterWaitlisted,
            earliestWaitlisted);

        var result = await service.CancelAsync(confirmed.Id, confirmed.ParticipantId);

        Assert.True(result.Succeeded);
        Assert.Equal(Booking.CancelledStatus, confirmed.Status);
        Assert.Equal(Booking.WaitlistedStatus, laterWaitlisted.Status);
        Assert.Equal(Booking.ConfirmedStatus, earliestWaitlisted.Status);
        Assert.Equal(1, bookings.Bookings.Count(item =>
            item.Status == Booking.ConfirmedStatus));
    }

    [Fact]
    public async Task ParticipantCannotReadOrCancelAnotherParticipantsBooking()
    {
        var booking = NewBooking(1, 1, "participant-1", Booking.ConfirmedStatus);
        var (service, _, _) = CreateService(NewEvent(1, 2), booking);

        var readResult = await service.GetMineByIdAsync(booking.Id, "participant-2");
        var cancelResult = await service.CancelAsync(booking.Id, "participant-2");

        Assert.Equal(BookingError.NotFound, readResult.Error);
        Assert.Equal(BookingError.NotFound, cancelResult.Error);
        Assert.Equal(Booking.ConfirmedStatus, booking.Status);
    }

    [Fact]
    public async Task OrganiserCanOnlyViewBookingsForEventsTheyManage()
    {
        var booking = NewBooking(1, 1, "participant-1", Booking.ConfirmedStatus);
        var (service, _, _) = CreateService(
            NewEvent(1, 2, "organizer-1"),
            booking);

        var deniedResult = await service.GetForManagedEventAsync(
            1,
            "organizer-2",
            isSuperAdmin: false);
        var allowedResult = await service.GetForManagedEventAsync(
            1,
            "organizer-1",
            isSuperAdmin: false);

        Assert.Equal(BookingError.Forbidden, deniedResult.Error);
        Assert.True(allowedResult.Succeeded);
        Assert.Single(allowedResult.Value!);
    }

    private static (BookingService Service, FakeBookingRepository Bookings, FakeUnitOfWork UnitOfWork)
        CreateService(Event eventEntity, params Booking[] existingBookings)
    {
        return CreateService(
            new FakeEventRepository(eventEntity),
            existingBookings);
    }

    private static (BookingService Service, FakeBookingRepository Bookings, FakeUnitOfWork UnitOfWork)
        CreateService(
            FakeEventRepository eventRepository,
            params Booking[] existingBookings)
    {
        var bookingRepository = new FakeBookingRepository(existingBookings);
        var unitOfWork = new FakeUnitOfWork();
        var eventService = new EventService(eventRepository, unitOfWork);
        var service = new BookingService(
            bookingRepository,
            eventRepository,
            eventService,
            unitOfWork);
        return (service, bookingRepository, unitOfWork);
    }

    private static Event NewEvent(int id, int capacity, string? organizerId = "organizer-1")
    {
        return new Event
        {
            Id = id,
            OrganizerId = organizerId,
            Title = $"Event {id}",
            Description = "Description",
            Location = "Location",
            EventDate = DateTime.UtcNow.AddDays(1),
            Capacity = capacity,
            TicketPrice = 10,
            Category = "Category",
            Status = Event.PublishedStatus
        };
    }

    private static Booking NewBooking(
        int id,
        int eventId,
        string participantId,
        string status,
        DateTime? bookingDate = null)
    {
        return new Booking
        {
            Id = id,
            EventId = eventId,
            ParticipantId = participantId,
            Status = status,
            BookingDate = bookingDate ?? DateTime.UtcNow,
            IsAttended = false
        };
    }

    private sealed class FakeEventRepository(params Event[] events) : IEventRepository
    {
        private readonly List<Event> _events = [.. events];

        public Task<IReadOnlyList<Event>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<Event>>(_events);
        }

        public Task<IReadOnlyList<Event>> GetPublishedAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<Event>>(
                _events.Where(eventEntity =>
                    eventEntity.Status == Event.PublishedStatus).ToArray());
        }

        public Task<IReadOnlyList<Event>> GetByOrganizerIdAsync(
            string organizerId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<Event>>(
                _events.Where(eventEntity =>
                    eventEntity.OrganizerId == organizerId).ToArray());
        }

        public Task<Event?> GetByIdAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_events.FirstOrDefault(eventEntity =>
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
            _events.Add(eventEntity);
            return Task.CompletedTask;
        }

        public void Update(Event eventEntity)
        {
        }

        public void Remove(Event eventEntity)
        {
            _events.Remove(eventEntity);
        }
    }

    private sealed class FakeBookingRepository(params Booking[] bookings)
        : IBookingRepository
    {
        public List<Booking> Bookings { get; } = [.. bookings];

        public Task<Booking?> GetByIdAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Bookings.FirstOrDefault(booking =>
                booking.Id == id));
        }

        public Task<Booking?> GetByIdForUpdateAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            return GetByIdAsync(id, cancellationToken);
        }

        public Task<IReadOnlyList<Booking>> GetByEventIdAsync(
            int eventId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<Booking>>(
                Bookings.Where(booking => booking.EventId == eventId)
                    .OrderBy(booking => booking.BookingDate)
                    .ThenBy(booking => booking.Id)
                    .ToArray());
        }

        public Task<IReadOnlyList<Booking>> GetByParticipantIdAsync(
            string participantId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<Booking>>(
                Bookings.Where(booking => booking.ParticipantId == participantId)
                    .OrderByDescending(booking => booking.BookingDate)
                    .ThenByDescending(booking => booking.Id)
                    .ToArray());
        }

        public Task<bool> HasActiveBookingAsync(
            int eventId,
            string participantId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Bookings.Any(booking =>
                booking.EventId == eventId &&
                booking.ParticipantId == participantId &&
                (booking.Status == Booking.ConfirmedStatus ||
                 booking.Status == Booking.WaitlistedStatus)));
        }

        public Task<int> CountConfirmedByEventIdAsync(
            int eventId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Bookings.Count(booking =>
                booking.EventId == eventId &&
                booking.Status == Booking.ConfirmedStatus));
        }

        public Task<Booking?> GetEarliestEligibleWaitlistedAsync(
            int eventId,
            CancellationToken cancellationToken = default)
        {
            var candidate = Bookings
                .Where(booking =>
                    booking.EventId == eventId &&
                    booking.Status == Booking.WaitlistedStatus &&
                    !Bookings.Any(other =>
                        other.EventId == eventId &&
                        other.ParticipantId == booking.ParticipantId &&
                        other.Status == Booking.ConfirmedStatus))
                .OrderBy(booking => booking.BookingDate)
                .ThenBy(booking => booking.Id)
                .FirstOrDefault();
            return Task.FromResult(candidate);
        }

        public Task AddAsync(
            Booking booking,
            CancellationToken cancellationToken = default)
        {
            booking.Id = Bookings.Count == 0
                ? 1
                : Bookings.Max(item => item.Id) + 1;
            Bookings.Add(booking);
            return Task.CompletedTask;
        }

        public void Update(Booking booking)
        {
        }

        public void Remove(Booking booking)
        {
            Bookings.Remove(booking);
        }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        private readonly SemaphoreSlim _transactionLock = new(1, 1);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(1);
        }

        public async Task<T> ExecuteSerializableAsync<T>(
            Func<CancellationToken, Task<T>> operation,
            CancellationToken cancellationToken = default)
        {
            await _transactionLock.WaitAsync(cancellationToken);
            try
            {
                return await operation(cancellationToken);
            }
            finally
            {
                _transactionLock.Release();
            }
        }
    }
}
