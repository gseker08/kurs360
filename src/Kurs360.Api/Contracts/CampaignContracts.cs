using System.ComponentModel.DataAnnotations;
using Kurs360.Domain.Entities;
using Kurs360.Domain.Services;

namespace Kurs360.Api.Contracts;

public record CampaignDto(
    Guid Id, string Name, CampaignKind Kind, DiscountType DiscountType, decimal Value,
    DateOnly StartDate, DateOnly? EndDate, List<Guid> CourseIds, int? MaxUses, bool IsEnabled,
    CampaignStatus Status, int UsedCount);

public record SaveCampaignRequest(
    [Required, StringLength(200)] string Name,
    CampaignKind Kind,
    DiscountType DiscountType,
    decimal Value,
    DateOnly StartDate,
    DateOnly? EndDate,
    List<Guid>? CourseIds,
    [Range(1, 100000)] int? MaxUses,
    bool IsEnabled = true);

/// <summary>Kampanya etki raporu. İptal edilen kayıtlar gelir ve indirimden düşülür; kullanım hakkı onları da sayar.</summary>
public record CampaignReportDto(
    Guid CampaignId, string Name, CampaignStatus Status, int UsedCount, int EnrollmentCount,
    decimal ListRevenue, decimal DiscountGiven, decimal NetRevenue, decimal Collected, decimal AverageDiscountPercent);

public record CampaignSuggestionDto(
    Guid CourseId, string CourseName, int Capacity, int Enrolled, int FreeSeats, decimal SuggestedPercent,
    DateOnly CourseStartDate, DateTime? NextSessionAt);

public record CampaignBriefDto(Guid Id, string Name, DiscountType DiscountType, decimal Value, DateOnly? EndDate, int UsedCount);

public record DashboardSessionDto(
    Guid Id, string CourseName, DateTime StartsAt, DateTime EndsAt, string ClassroomName, string InstructorName,
    int Enrolled, int Capacity, SessionStatus Status);

public record DashboardDto(
    DateOnly Date, int TodaySessionCount, List<DashboardSessionDto> TodaySessions,
    decimal OverdueAmount, int OverdueCount, List<OverdueItemDto> TopOverdue,
    int OccupancyPercent, List<CampaignBriefDto> ActiveCampaigns);
