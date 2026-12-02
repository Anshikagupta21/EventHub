namespace EventHub.Application.Bookings;

public enum BookingError
{
    None,
    NotFound,
    Forbidden,
    Conflict,
    Validation
}

public sealed record BookingResult<T>(
    bool Succeeded,
    T? Value,
    BookingError Error,
    string? Message,
    IReadOnlyDictionary<string, string[]>? ValidationErrors)
{
    public static BookingResult<T> Success(T value)
    {
        return new BookingResult<T>(true, value, BookingError.None, null, null);
    }

    public static BookingResult<T> Failure(
        BookingError error,
        string? message = null,
        IReadOnlyDictionary<string, string[]>? validationErrors = null)
    {
        if (error == BookingError.None)
        {
            throw new ArgumentOutOfRangeException(nameof(error));
        }

        if (error == BookingError.Validation && validationErrors is null)
        {
            throw new ArgumentNullException(nameof(validationErrors));
        }

        return new BookingResult<T>(
            false,
            default,
            error,
            message,
            validationErrors);
    }
}
