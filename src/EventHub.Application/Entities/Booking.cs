
namespace EventHub.Application.Entities;

public class Booking
{
    public const string ConfirmedStatus = "Confirmed";
    public const string WaitlistedStatus = "Waitlisted";
    public const string CancelledStatus = "Cancelled";

    public int Id { get; set; }

    public int EventId { get; set; }

    public string ParticipantId { get; set; } = string.Empty;

    public DateTime BookingDate { get; set; } = DateTime.UtcNow;

    public string Status { get; set; } = ConfirmedStatus;

    public bool IsAttended { get; set; }

    // Navigation property
    public Event? Event { get; set; }
}
