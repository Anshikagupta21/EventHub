using System.ComponentModel.DataAnnotations;
using EventHub.Application.Events;

namespace EventHub.Web.Models;

public sealed class EventFormModel
{
    [Required]
    [StringLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(5000)]
    public string Description { get; set; } = string.Empty;

    [Required]
    [StringLength(200)]
    public string Location { get; set; } = string.Empty;

    [CustomValidation(typeof(EventFormModel), nameof(ValidateFutureDate))]
    public DateTime EventDateLocal { get; set; } = DateTime.Now.AddDays(1);

    [Range(1, int.MaxValue)]
    public int Capacity { get; set; } = 1;

    [Range(typeof(decimal), "0", "9999999999999999")]
    public decimal TicketPrice { get; set; }

    [Required]
    [StringLength(100)]
    public string Category { get; set; } = string.Empty;

    public EventWriteRequest ToRequest()
    {
        var localEventDate = DateTime.SpecifyKind(
            EventDateLocal,
            DateTimeKind.Local);

        return new EventWriteRequest(
            Title,
            Description,
            Location,
            new DateTimeOffset(localEventDate),
            Capacity,
            TicketPrice,
            Category);
    }

    public static EventFormModel FromEvent(EventDto eventDto)
    {
        return new EventFormModel
        {
            Title = eventDto.Title,
            Description = eventDto.Description,
            Location = eventDto.Location,
            EventDateLocal = eventDto.EventDate.LocalDateTime,
            Capacity = eventDto.Capacity,
            TicketPrice = eventDto.TicketPrice,
            Category = eventDto.Category
        };
    }

    public static ValidationResult? ValidateFutureDate(
        DateTime value,
        ValidationContext context)
    {
        return value > DateTime.Now
            ? ValidationResult.Success
            : new ValidationResult("Choose a date and time in the future.");
    }
}
