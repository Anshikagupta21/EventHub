
namespace EventHub.Application.Entities;

public class Event
{
    public const string DraftStatus = "Draft";
    public const string PublishedStatus = "Published";
    public const string CancelledStatus = "Cancelled";

    public int Id { get; set; }

    public string? OrganizerId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Location { get; set; } = string.Empty;

    public DateTime EventDate { get; set; }

    public int Capacity { get; set; }

    public decimal TicketPrice { get; set; }

    public string Category { get; set; } = string.Empty;

    public string Status { get; set; } = DraftStatus;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
