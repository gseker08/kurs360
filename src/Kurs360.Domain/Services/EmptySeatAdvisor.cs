using Kurs360.Domain.Entities;

namespace Kurs360.Domain.Services;

public sealed record EmptySeatSuggestion(
    Guid CourseId, string CourseName, int Capacity, int Enrolled, int FreeSeats, decimal SuggestedPercent);

/// <summary>Kontenjanı boş kalan kurslar için kampanya önerir.</summary>
public static class EmptySeatAdvisor
{
    public const int MinFreeSeats = 3;
    public const double MaxOccupancy = 0.7;
    public const double DeepDiscountBelowOccupancy = 0.4;

    public static EmptySeatSuggestion? Suggest(Course course, int enrolled, DateOnly today, bool hasActiveCampaign)
    {
        if (course.Capacity <= 0 || hasActiveCampaign) return null;
        if (course.EndDate is { } end && end < today) return null;

        var free = course.Capacity - enrolled;
        var occupancy = (double)enrolled / course.Capacity;
        if (free < MinFreeSeats || occupancy >= MaxOccupancy) return null;

        var percent = occupancy < DeepDiscountBelowOccupancy ? 15m : 10m;
        return new EmptySeatSuggestion(course.Id, course.Name, course.Capacity, enrolled, free, percent);
    }
}
