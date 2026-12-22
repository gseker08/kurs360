using Kurs360.Api.Auth;
using Kurs360.Api.Contracts;
using Kurs360.Domain.Entities;
using Kurs360.Domain.Services;
using Kurs360.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Kurs360.Api.Controllers;

[ApiController]
[Route("api/campaigns")]
[Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Staff)}")]
public class CampaignsController(Kurs360DbContext db, CurrentUser user, TimeProvider clock) : ControllerBase
{
    private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    [HttpGet]
    public async Task<List<CampaignDto>> List([FromQuery] CampaignStatus? status, CancellationToken ct)
    {
        var all = await LoadAsync(null, ct);
        return status is { } s ? all.Where(c => c.Status == s).ToList() : all;
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CampaignDto>> Get(Guid id, CancellationToken ct) =>
        (await LoadAsync(id, ct)).FirstOrDefault() is { } dto ? dto : NotFound();

    /// <summary>Bir kurs için bugün uygulanabilir kampanyalar (kayıt ekranında seçilir).</summary>
    [HttpGet("applicable")]
    public async Task<List<CampaignDto>> Applicable([FromQuery] Guid courseId, CancellationToken ct) =>
        (await LoadAsync(null, ct)).Where(c => c.Status == CampaignStatus.Active && (c.CourseIds.Count == 0 || c.CourseIds.Contains(courseId))).ToList();

    [HttpPost]
    [Authorize(Roles = nameof(UserRole.Admin))]
    public async Task<ActionResult<CampaignDto>> Create(SaveCampaignRequest req, CancellationToken ct)
    {
        if (await Validate(req, ct) is { } invalid) return invalid;
        var c = new Campaign { InstitutionId = user.InstitutionId!.Value, Name = req.Name.Trim() };
        Apply(c, req);
        db.Campaigns.Add(c);
        await db.SaveChangesAsync(ct);
        return (await LoadAsync(c.Id, ct)).First();
    }

    /// <summary>Kampanyayı günceller. Kapatmak için IsEnabled=false gönderin; kullanılmış kampanya silinmez.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = nameof(UserRole.Admin))]
    public async Task<ActionResult<CampaignDto>> Update(Guid id, SaveCampaignRequest req, CancellationToken ct)
    {
        var c = await db.Campaigns.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c is null) return NotFound();
        if (await Validate(req, ct) is { } invalid) return invalid;
        Apply(c, req);
        await db.SaveChangesAsync(ct);
        return (await LoadAsync(c.Id, ct)).First();
    }

    /// <summary>Tüm kampanyaların etkisi: kayıt, gelir, verilen indirim, tahsilat.</summary>
    [HttpGet("report")]
    public async Task<List<CampaignReportDto>> Report(CancellationToken ct)
    {
        var campaigns = await db.Campaigns.AsNoTracking().ToListAsync(ct);
        var rows = await db.Enrollments.AsNoTracking()
            .Where(e => e.CampaignId != null)
            .Select(e => new { CampaignId = e.CampaignId!.Value, e.Status, e.ListPrice, e.DiscountAmount, Paid = e.Installments.Select(i => i.PaidAmount).ToList() })
            .ToListAsync(ct);

        var today = Today;
        return campaigns.Select(c =>
        {
            var mine = rows.Where(r => r.CampaignId == c.Id).ToList();
            var live = mine.Where(r => r.Status != EnrollmentStatus.Cancelled).ToList();
            var list = live.Sum(r => r.ListPrice);
            var discount = live.Sum(r => r.DiscountAmount);
            var avg = list > 0 ? Math.Round(discount / list * 100m, 1) : 0m;
            return new CampaignReportDto(c.Id, c.Name, c.GetStatus(today, mine.Count), mine.Count, live.Count,
                list, discount, list - discount, live.Sum(r => r.Paid.Sum()), avg);
        }).OrderByDescending(r => r.NetRevenue).ThenBy(r => r.Name).ToList();
    }

    /// <summary>Boş kontenjanı olan ve aktif kampanyası olmayan kurslar için kampanya önerileri.</summary>
    [HttpGet("suggestions")]
    public async Task<List<CampaignSuggestionDto>> Suggestions(CancellationToken ct)
    {
        var settings = await db.Institutions.AsNoTracking().Where(i => i.Id == user.InstitutionId)
            .Select(i => i.Settings.CampaignSuggestionsEnabled).FirstAsync(ct);
        if (!settings) return [];

        var today = Today;
        var courses = await db.Courses.AsNoTracking().Where(c => c.Capacity > 0).ToListAsync(ct);
        var enrolled = await db.Enrollments.AsNoTracking().Where(e => e.Status == EnrollmentStatus.Active)
            .GroupBy(e => e.CourseId).Select(g => new { CourseId = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.CourseId, x => x.Count, ct);
        var activeCampaigns = (await LoadAsync(null, ct)).Where(c => c.Status == CampaignStatus.Active).ToList();
        var now = clock.GetUtcNow().UtcDateTime;
        var nextSessions = await db.LessonSessions.AsNoTracking()
            .Where(s => s.Status == SessionStatus.Planned && s.StartsAt >= now)
            .GroupBy(s => s.CourseId).Select(g => new { CourseId = g.Key, Next = g.Min(s => s.StartsAt) })
            .ToDictionaryAsync(x => x.CourseId, x => x.Next, ct);

        return courses
            .Select(c => (Course: c, Suggestion: EmptySeatAdvisor.Suggest(c, enrolled.GetValueOrDefault(c.Id), today,
                activeCampaigns.Any(a => a.CourseIds.Count == 0 || a.CourseIds.Contains(c.Id)))))
            .Where(x => x.Suggestion is not null)
            .OrderByDescending(x => x.Suggestion!.FreeSeats).ThenBy(x => x.Course.Name)
            .Select(x => new CampaignSuggestionDto(x.Course.Id, x.Course.Name, x.Suggestion!.Capacity, x.Suggestion.Enrolled,
                x.Suggestion.FreeSeats, x.Suggestion.SuggestedPercent, x.Course.StartDate, nextSessions.TryGetValue(x.Course.Id, out var n) ? n : null))
            .ToList();
    }

    private static void Apply(Campaign c, SaveCampaignRequest req)
    {
        c.Name = req.Name.Trim();
        c.Kind = req.Kind;
        c.DiscountType = req.DiscountType;
        c.Value = req.Value;
        c.StartDate = req.StartDate;
        c.EndDate = req.EndDate;
        c.CourseIds = req.CourseIds?.Distinct().ToList() ?? [];
        c.MaxUses = req.MaxUses;
        c.IsEnabled = req.IsEnabled;
    }

    private async Task<ActionResult?> Validate(SaveCampaignRequest req, CancellationToken ct)
    {
        if (req.DiscountType == DiscountType.Percentage && req.Value is <= 0 or > 100)
            return BadRequest(new { error = "invalid_value", message = "Yüzde indirim 0 ile 100 arasında olmalı." });
        if (req.DiscountType == DiscountType.FixedAmount && req.Value <= 0)
            return BadRequest(new { error = "invalid_value", message = "İndirim tutarı sıfırdan büyük olmalı." });
        if (req.EndDate < req.StartDate)
            return BadRequest(new { error = "invalid_dates", message = "Bitiş tarihi başlangıçtan önce olamaz." });
        if (req.CourseIds is { Count: > 0 })
        {
            var ids = req.CourseIds.Distinct().ToList();
            if (await db.Courses.CountAsync(c => ids.Contains(c.Id), ct) != ids.Count)
                return BadRequest(new { error = "unknown_course", message = "Seçilen kurslardan biri bulunamadı." });
        }
        return null;
    }

    private async Task<List<CampaignDto>> LoadAsync(Guid? id, CancellationToken ct)
    {
        var q = db.Campaigns.AsNoTracking();
        if (id is { } i) q = q.Where(c => c.Id == i);
        var campaigns = await q.OrderByDescending(c => c.StartDate).ThenBy(c => c.Name).ToListAsync(ct);
        var used = await db.Enrollments.AsNoTracking().Where(e => e.CampaignId != null)
            .GroupBy(e => e.CampaignId!.Value).Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count, ct);
        var today = Today;
        return campaigns.Select(c =>
        {
            var count = used.GetValueOrDefault(c.Id);
            return new CampaignDto(c.Id, c.Name, c.Kind, c.DiscountType, c.Value, c.StartDate, c.EndDate,
                c.CourseIds, c.MaxUses, c.IsEnabled, c.GetStatus(today, count), count);
        }).ToList();
    }
}
