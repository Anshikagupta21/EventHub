namespace EventHub.Application.Events;

public enum EventError
{
    None,
    NotFound,
    Forbidden,
    Validation
}

public sealed record EventResult<T>(
    bool Succeeded,
    T? Value,
    EventError Error,
    IReadOnlyDictionary<string, string[]>? ValidationErrors)
{
    public static EventResult<T> Success(T value)
    {
        return new EventResult<T>(true, value, EventError.None, null);
    }

    public static EventResult<T> Failure(
        EventError error,
        IReadOnlyDictionary<string, string[]>? validationErrors = null)
    {
        if (error == EventError.None)
        {
            throw new ArgumentOutOfRangeException(nameof(error));
        }

        if (error == EventError.Validation && validationErrors is null)
        {
            throw new ArgumentNullException(nameof(validationErrors));
        }

        return new EventResult<T>(false, default, error, validationErrors);
    }
}
