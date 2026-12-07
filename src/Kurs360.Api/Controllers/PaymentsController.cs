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
[Route("api")]
[Authorize]
public class PaymentsController(Kurs360DbContext db, CurrentUser user, TimeProvider clock) : ControllerBase
{
    private const string StaffRoles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Staff)}";
    private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    public static InstallmentDto ToDto(Installment i, DateOnly today) =>
        new(i.Id, i.EnrollmentId, i.Number, i.DueDate, i.Amount, i.PaidAmount, i.Remaining, i.IsOverdue(today), i.DaysOverdue(today));

    /// <summary>Taksit için tahsilat girer. Kalan borçtan fazla tutar reddedilir.</summary>
    [HttpPost("installments/{id:guid}/payments")]
    [Authorize(Roles = StaffRoles)]
    public async Task<ActionResult<PaymentDto>> Pay(Guid id, PayRequest req, CancellationToken ct)
    {
        var installment = await db.Installments.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (installment is null) return NotFound();
        if (installment.IsPaid)
            return Conflict(new { error = "already_paid", message = "Bu taksit zaten ödenmiş." });

        Payment payment;
        try
        {
            payment = installment.Pay(req.Amount, req.Method, user.UserId, clock.GetUtcNow().UtcDateTime);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = "amount_exceeds_remaining", message = ex.Message, remaining = installment.Remaining });
        }

        db.Payments.Add(payment);
        await db.SaveChangesAsync(ct);
        return new PaymentDto(payment.Id, installment.Id, payment.Amount, payment.Method, payment.PaidAt, ToDto(installment, Today));
    }

    /// <summary>Tahsilat asistanı: geciken taksitler, riske göre (yüksekten düşüğe), sonra gecikme gününe göre.</summary>
    [HttpGet("payments/overdue")]
    [Authorize(Roles = StaffRoles)]
    public async Task<List<OverdueItemDto>> Overdue(CancellationToken ct)
    {
        var today = Today;
        // SQLite decimal sıralama/toplama desteklemediği için tutar süzmesi ve sıralama bellekte yapılır.
        var rows = await db.Installments.AsNoTracking()
            .Where(i => i.DueDate < today)
            .Select(i => new
            {
                i.Id, i.Number, i.DueDate, i.Amount, i.PaidAmount,
                Count = i.Enrollment!.Installments.Count,
                StudentId = i.Enrollment.StudentId,
                StudentName = i.Enrollment.Student!.FullName,
                GuardianPhone = i.Enrollment.Student.Guardian != null ? i.Enrollment.Student.Guardian.Phone : null,
                CourseName = i.Enrollment.Course!.Name
            }).ToListAsync(ct);

        return rows.Where(r => r.Amount - r.PaidAmount > 0)
            .Select(r =>
            {
                var days = today.DayNumber - r.DueDate.DayNumber;
                return new OverdueItemDto(r.Id, r.StudentId, r.StudentName, r.GuardianPhone, r.CourseName,
                    r.Number, r.Count, r.DueDate, r.Amount - r.PaidAmount, days, PaymentRiskScorer.Score(days));
            })
            .OrderByDescending(x => x.Risk).ThenByDescending(x => x.DaysOverdue).ThenByDescending(x => x.Remaining)
            .ToList();
    }

    /// <summary>Ay özeti. month verilmezse içinde bulunulan ay.</summary>
    [HttpGet("payments/summary")]
    [Authorize(Roles = StaffRoles)]
    public async Task<ActionResult<PaymentSummaryDto>> Summary([FromQuery] string? month, CancellationToken ct)
    {
        var today = Today;
        var first = new DateOnly(today.Year, today.Month, 1);
        if (month is not null && !DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", out first))
            return BadRequest(new { error = "invalid_month", message = "Ay biçimi yyyy-MM olmalı." });
        var next = first.AddMonths(1);

        var inMonth = await db.Installments.AsNoTracking().Where(i => i.DueDate >= first && i.DueDate < next)
            .Select(i => new { i.Amount, i.PaidAmount, i.DueDate }).ToListAsync(ct);
        var overdue = await db.Installments.AsNoTracking().Where(i => i.DueDate < today)
            .Select(i => new { i.Amount, i.PaidAmount }).ToListAsync(ct);
        var overdueOpen = overdue.Where(i => i.Amount - i.PaidAmount > 0).ToList();

        var expected = inMonth.Sum(i => i.Amount);
        var collected = inMonth.Sum(i => i.PaidAmount);
        var pending = inMonth.Where(i => i.DueDate >= today).Sum(i => i.Amount - i.PaidAmount);
        return new PaymentSummaryDto($"{first:yyyy-MM}", expected, collected, pending,
            overdueOpen.Sum(i => i.Amount - i.PaidAmount), overdueOpen.Count);
    }

    /// <summary>Öğrencinin taksitleri (yönetici ve personel).</summary>
    [HttpGet("students/{studentId:guid}/installments")]
    [Authorize(Roles = StaffRoles)]
    public async Task<List<MyInstallmentDto>> StudentInstallments(Guid studentId, CancellationToken ct) =>
        await Mine(db.Students.Where(s => s.Id == studentId).Select(s => s.Id), ct);

    /// <summary>Veli ya da öğrencinin kendi (ve çocuklarının) borç özeti.</summary>
    [HttpGet("me/installments")]
    [Authorize(Roles = $"{nameof(UserRole.Guardian)},{nameof(UserRole.Student)}")]
    public async Task<List<MyInstallmentDto>> MyInstallments(CancellationToken ct)
    {
        var me = await db.Users.AsNoTracking().FirstAsync(u => u.Id == user.UserId, ct);
        var students = me.Role == UserRole.Guardian
            ? db.Students.Where(s => s.GuardianId != null && s.GuardianId == me.GuardianId).Select(s => s.Id)
            : db.Students.Where(s => s.Id == me.StudentId).Select(s => s.Id);
        return await Mine(students, ct);
    }

    private async Task<List<MyInstallmentDto>> Mine(IQueryable<Guid> studentIds, CancellationToken ct)
    {
        var today = Today;
        var enrollments = await db.Enrollments.AsNoTracking()
            .Where(e => e.Status != EnrollmentStatus.Cancelled && studentIds.Contains(e.StudentId))
            .Include(e => e.Student).Include(e => e.Course).Include(e => e.Installments)
            .ToListAsync(ct);
        return enrollments
            .SelectMany(e => e.Installments.Select(i => new MyInstallmentDto(
                e.StudentId, e.Student!.FullName, e.Course!.Name, e.Installments.Count, ToDto(i, today))))
            .OrderBy(x => x.Installment.DueDate).ThenBy(x => x.StudentName)
            .ToList();
    }
}
