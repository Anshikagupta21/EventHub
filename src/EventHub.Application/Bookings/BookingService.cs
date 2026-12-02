using EventHub.Application.Abstractions.Persistence;
using EventHub.Application.Entities;
using EventHub.Application.Events;

namespace EventHub.Application.Bookings;

public sealed class BookingService(
    IBookingRepository bookingRepository,
    IEventRepository eventRepository,
    IEventService eventService,
    IUnitOfWork unitOfWork) : IBookingService
{
    public async Task<BookingResult<BookingDto>> CreateAsync(
        int eventId,
        string? participantId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(participantId))
        {
            return BookingResult<BookingDto>.Failure(BookingError.Forbidden);
        }

        return await unitOfWork.ExecuteSerializableAsync(async transactionToken =>
        {
            var eventEntity = await eventRepository.GetByIdForBookingAsync(
                eventId,
                transactionToken);
            if (eventEntity is null)
            {
                return BookingResult<BookingDto>.Failure(BookingError.NotFound);
            }

            if (eventEntity.Status != Event.PublishedStatus)
            {
                return BookingResult<BookingDto>.Failure(
                    BookingError.Conflict,
                    "Only published events can be booked.");
            }

            if (AsUtc(eventEntity.EventDate) <= DateTime.UtcNow)
            {
                return BookingResult<BookingDto>.Failure(
                    BookingError.Conflict,
                    "Bookings are not allowed for events that have already started.");
            }

            if (await bookingRepository.HasActiveBookingAsync(
                    eventId,
                    participantId,
                    transactionToken))
            {
                return BookingResult<BookingDto>.Failure(
                    BookingError.Conflict,
                    "You already have an active booking or waitlist entry for this event.");
            }

            var confirmedCount = await bookingRepository.CountConfirmedByEventIdAsync(
                eventId,
                transactionToken);
            var booking = new Booking
            {
                EventId = eventId,
                ParticipantId = participantId,
                BookingDate = DateTime.UtcNow,
                Status = confirmedCount < eventEntity.Capacity
                    ? Booking.ConfirmedStatus
                    : Booking.WaitlistedStatus
            };

            await bookingRepository.AddAsync(booking, transactionToken);
            await unitOfWork.SaveChangesAsync(transactionToken);

            return BookingResult<BookingDto>.Success(
                BookingDto.FromEntity(booking));
        }, cancellationToken);
    }

    public async Task<BookingResult<IReadOnlyList<BookingDto>>> GetMineAsync(
        string? participantId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(participantId))
        {
            return BookingResult<IReadOnlyList<BookingDto>>.Failure(
                BookingError.Forbidden);
        }

        var bookings = await bookingRepository.GetByParticipantIdAsync(
            participantId,
            cancellationToken);
        return BookingResult<IReadOnlyList<BookingDto>>.Success(
            bookings.Select(BookingDto.FromEntity).ToArray());
    }

    public async Task<BookingResult<BookingDto>> GetMineByIdAsync(
        int bookingId,
        string? participantId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(participantId))
        {
            return BookingResult<BookingDto>.Failure(BookingError.Forbidden);
        }

        var booking = await bookingRepository.GetByIdAsync(
            bookingId,
            cancellationToken);
        if (booking is null || booking.ParticipantId != participantId)
        {
            return BookingResult<BookingDto>.Failure(BookingError.NotFound);
        }

        return BookingResult<BookingDto>.Success(BookingDto.FromEntity(booking));
    }

    public async Task<BookingResult<BookingDto>> CancelAsync(
        int bookingId,
        string? participantId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(participantId))
        {
            return BookingResult<BookingDto>.Failure(BookingError.Forbidden);
        }

        var initialBooking = await bookingRepository.GetByIdAsync(
            bookingId,
            cancellationToken);
        if (initialBooking is null || initialBooking.ParticipantId != participantId)
        {
            return BookingResult<BookingDto>.Failure(BookingError.NotFound);
        }

        return await unitOfWork.ExecuteSerializableAsync(async transactionToken =>
        {
            var eventEntity = await eventRepository.GetByIdForBookingAsync(
                initialBooking.EventId,
                transactionToken);
            if (eventEntity is null)
            {
                return BookingResult<BookingDto>.Failure(BookingError.NotFound);
            }

            var booking = await bookingRepository.GetByIdForUpdateAsync(
                bookingId,
                transactionToken);
            if (booking is null ||
                booking.ParticipantId != participantId ||
                booking.EventId != eventEntity.Id)
            {
                return BookingResult<BookingDto>.Failure(BookingError.NotFound);
            }

            if (booking.Status == Booking.CancelledStatus)
            {
                return BookingResult<BookingDto>.Failure(
                    BookingError.Conflict,
                    "This booking has already been cancelled.");
            }

            if (booking.Status != Booking.ConfirmedStatus &&
                booking.Status != Booking.WaitlistedStatus)
            {
                return BookingResult<BookingDto>.Failure(
                    BookingError.Conflict,
                    "This booking cannot be cancelled.");
            }

            var wasConfirmed = booking.Status == Booking.ConfirmedStatus;
            var confirmedCount = wasConfirmed
                ? await bookingRepository.CountConfirmedByEventIdAsync(
                    eventEntity.Id,
                    transactionToken)
                : 0;

            booking.Status = Booking.CancelledStatus;
            bookingRepository.Update(booking);

            if (wasConfirmed &&
                eventEntity.Status == Event.PublishedStatus &&
                AsUtc(eventEntity.EventDate) > DateTime.UtcNow)
            {
                if (confirmedCount - 1 < eventEntity.Capacity)
                {
                    var waitlisted = await bookingRepository
                        .GetEarliestEligibleWaitlistedAsync(
                            eventEntity.Id,
                            transactionToken);
                    if (waitlisted is not null)
                    {
                        waitlisted.Status = Booking.ConfirmedStatus;
                        bookingRepository.Update(waitlisted);
                    }
                }
            }

            await unitOfWork.SaveChangesAsync(transactionToken);
            return BookingResult<BookingDto>.Success(
                BookingDto.FromEntity(booking));
        }, cancellationToken);
    }

    public async Task<BookingResult<IReadOnlyList<BookingDto>>> GetForManagedEventAsync(
        int eventId,
        string? userId,
        bool isSuperAdmin,
        CancellationToken cancellationToken = default)
    {
        var eventResult = await eventService.GetManageableByIdAsync(
            eventId,
            userId,
            isSuperAdmin,
            cancellationToken);
        if (!eventResult.Succeeded)
        {
            return BookingResult<IReadOnlyList<BookingDto>>.Failure(
                eventResult.Error == EventError.Forbidden
                    ? BookingError.Forbidden
                    : BookingError.NotFound);
        }

        var bookings = await bookingRepository.GetByEventIdAsync(
            eventId,
            cancellationToken);
        return BookingResult<IReadOnlyList<BookingDto>>.Success(
            bookings.Select(BookingDto.FromEntity).ToArray());
    }

    private static DateTime AsUtc(DateTime value)
    {
        return DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
}
