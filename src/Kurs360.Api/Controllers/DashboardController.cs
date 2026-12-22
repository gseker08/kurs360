using Kurs360.Api.Auth;
using Kurs360.Api.Contracts;
using Kurs360.Api.Reports;
using Kurs360.Domain.Entities;
using Kurs360.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Kurs360.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize]
public class DashboardController(Kurs360DbContext db, TimeProvider clock) : ControllerBase
{
    private DateOnly UtcToday => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    /// <summary>
    /// Yönetici ana ekranı. Mobil istemci, kurumun yerel gününü <c>date</c> ile gönderir
    /// (verilmezse UTC günü kullanılır).
    /// </summary>
    [HttpGet("dashboard")]
    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Staff)}")]
    public async Task<DashboardDto> Dashboard([FromQuery] DateOnly? date, CancellationToken ct)
    {
        var day = date ?? UtcToday;
        var from = day.ToDateTime(TimeOnly.MinValue);
        var to = from.AddDays(1);

        var courses = await db.Courses.AsNoTracking().ToListAsync(ct);
        var enrolled = await db.Enrollments.AsNoTracking().Where(e => e.Status == EnrollmentStatus.Active)
            .GroupBy(e => e.CourseId).Select(g => new { CourseId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CourseId, x => x.Count, ct);

        var sessions = await db.LessonSessions.AsNoTracking()
            .Where(s => s.StartsAt >= from && s.StartsAt < to)
            .OrderBy(s => s.StartsAt)
            .Select(s => new { s.Id, s.CourseId, CourseName = s.Course!.Name, s.StartsAt, s.EndsAt, Room = s.Classroom!.Name, Teacher = s.Instructor!.FullName, s.Status })
            .ToListAsync(ct);
        var capacity = courses.ToDictionary(c => c.Id, c => c.Capacity);
        var todays = sessions.Select(s => new DashboardSessionDto(s.Id, s.CourseName, s.StartsAt, s.EndsAt, s.Room, s.Teacher,
            enrolled.GetValueOrDefault(s.CourseId), capacity.GetValueOrDefault(s.CourseId), s.Status)).ToList();

        var overdue = await OverdueReport.GetAsync(db, day, ct);

        var open = courses.Where(c => c.Capacity > 0 && (c.EndDate is null || c.EndDate >= day)).ToList();
        var seats = open.Sum(c => c.Capacity);
        var taken = open.Sum(c => Math.Min(enrolled.GetValueOrDefault(c.Id), c.Capacity));
        var occupancy = seats == 0 ? 0 : (int)Math.Round(taken * 100.0 / seats, MidpointRounding.AwayFromZero);

        var used = await db.Enrollments.AsNoTracking().Where(e => e.CampaignId != null)
            .GroupBy(e => e.CampaignId!.Value).Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count, ct);
        var campaigns = (await db.Campaigns.AsNoTracking().ToListAsync(ct))
            .Where(c => c.GetStatus(day, used.GetValueOrDefault(c.Id)) == CampaignStatus.Active)
            .OrderByDescending(c => used.GetValueOrDefault(c.Id)).ThenBy(c => c.Name).Take(5)
            .Select(c => new CampaignBriefDto(c.Id, c.Name, c.DiscountType, c.Value, c.EndDate, used.GetValueOrDefault(c.Id))).ToList();

        return new DashboardDto(day, todays.Count(s => s.Status != SessionStatus.Cancelled), todays.Take(10).ToList(),
            overdue.Sum(o => o.Remaining), overdue.Count, overdue.Take(3).ToList(), occupancy, campaigns);
    }

    /// <summary>Veli ve öğrenci ana ekranındaki "size özel kampanya": şu an geçerli kampanyalar.</summary>
    [HttpGet("me/campaigns")]
    [Authorize(Roles = $"{nameof(UserRole.Guardian)},{nameof(UserRole.Student)}")]
    public async Task<List<CampaignBriefDto>> MyCampaigns(CancellationToken ct)
    {
        var today = UtcToday;
        var used = await db.Enrollments.AsNoTracking().Where(e => e.CampaignId != null)
            .GroupBy(e => e.CampaignId!.Value).Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count, ct);
        return (await db.Campaigns.AsNoTracking().ToListAsync(ct))
            .Where(c => c.GetStatus(today, used.GetValueOrDefault(c.Id)) == CampaignStatus.Active)
            .OrderBy(c => c.EndDate ?? DateOnly.MaxValue).ThenBy(c => c.Name)
            .Select(c => new CampaignBriefDto(c.Id, c.Name, c.DiscountType, c.Value, c.EndDate, used.GetValueOrDefault(c.Id))).ToList();
    }
}
