namespace EventHub.Application.Events;

public static class EventValidator
{
    public static IReadOnlyDictionary<string, string[]> Validate(
        EventWriteRequest request,
        DateTimeOffset now)
    {
        var errors = new Dictionary<string, string[]>();

        ValidateText(request.Title, "title", 200, errors);
        ValidateText(request.Description, "description", 5000, errors);
        ValidateText(request.Location, "location", 200, errors);
        ValidateText(request.Category, "category", 100, errors);

        if (request.EventDate <= now)
        {
            errors["eventDate"] = ["Event date must be in the future."];
        }

        if (request.Capacity <= 0)
        {
            errors["capacity"] = ["Capacity must be greater than zero."];
        }

        if (request.TicketPrice < 0)
        {
            errors["ticketPrice"] = ["Ticket price cannot be negative."];
        }

        return errors;
    }

    private static void ValidateText(
        string? value,
        string field,
        int maximumLength,
        IDictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors[field] = [$"{char.ToUpperInvariant(field[0])}{field[1..]} is required."];
        }
        else if (value.Trim().Length > maximumLength)
        {
            errors[field] = [$"{char.ToUpperInvariant(field[0])}{field[1..]} cannot exceed {maximumLength} characters."];
        }
    }
}
