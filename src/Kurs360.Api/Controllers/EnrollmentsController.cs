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
[Route("api/enrollments")]
[Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Staff)}")]
public class EnrollmentsController(Kurs360DbContext db, CurrentUser user, TimeProvider clock) : ControllerBase
{
    /// <summary>Öğrenciyi kursa kaydeder, kampanya indirimini uygular ve taksit planını oluşturur.</summary>
    [HttpPost]
    public async Task<ActionResult<EnrollmentDto>> Enroll(EnrollRequest req, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

        var student = await db.Students.AsNoTracking().FirstOrDefaultAsync(s => s.Id == req.StudentId, ct);
        if (student is null) return BadRequest(new { error = "unknown_student", message = "Öğrenci bulunamadı." });
        var course = await db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == req.CourseId, ct);
        if (course is null) return BadRequest(new { error = "unknown_course", message = "Kurs bulunamadı." });

        if (await db.Enrollments.AnyAsync(e => e.StudentId == student.Id && e.CourseId == course.Id && e.Status == EnrollmentStatus.Active, ct))
            return Conflict(new { error = "already_enrolled", message = "Öğrenci bu kursa zaten kayıtlı." });

        var taken = await db.Enrollments.CountAsync(e => e.CourseId == course.Id && e.Status == EnrollmentStatus.Active, ct);
        if (course.Capacity > 0 && taken >= course.Capacity)
            return Conflict(new { error = "course_full", message = "Kurs kontenjanı dolu." });

        Campaign? campaign = null;
        if (req.CampaignId is { } cid)
        {
            campaign = await db.Campaigns.AsNoTracking().FirstOrDefaultAsync(c => c.Id == cid, ct);
            if (campaign is null) return BadRequest(new { error = "unknown_campaign", message = "Kampanya bulunamadı." });
            var used = await db.Enrollments.CountAsync(e => e.CampaignId == cid, ct);
            if (!campaign.CanApply(course.Id, today, used))
                return Conflict(new { error = "campaign_not_applicable", message = "Kampanya bu kayıt için geçerli değil (tarih, kurs ya da kullanım hakkı)." });
        }

        var enrollment = new Enrollment
        {
            InstitutionId = user.InstitutionId!.Value, StudentId = student.Id, CourseId = course.Id,
            CampaignId = campaign?.Id, ListPrice = course.Price,
            DiscountAmount = campaign?.CalculateDiscount(course.Price) ?? 0,
            EnrolledAt = clock.GetUtcNow().UtcDateTime
        };
        enrollment.Installments = InstallmentPlanner.Create(enrollment, req.InstallmentCount, req.FirstDueDate);

        db.Enrollments.Add(enrollment);
        await db.SaveChangesAsync(ct);
        return Ok(await Load(enrollment.Id, today, ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<EnrollmentDto>> Get(Guid id, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var dto = await Load(id, today, ct);
        return dto is null ? NotFound() : dto;
    }

    private async Task<EnrollmentDto?> Load(Guid id, DateOnly today, CancellationToken ct)
    {
        var e = await db.Enrollments.AsNoTracking()
            .Include(x => x.Student).Include(x => x.Course).Include(x => x.Campaign).Include(x => x.Installments)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        return e is null ? null : new EnrollmentDto(e.Id, e.StudentId, e.Student!.FullName, e.CourseId, e.Course!.Name,
            e.CampaignId, e.Campaign?.Name, e.ListPrice, e.DiscountAmount, e.NetPrice, e.Status,
            e.Installments.OrderBy(i => i.Number).Select(i => PaymentsController.ToDto(i, today)).ToList());
    }
}
