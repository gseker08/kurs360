using System.Globalization;
using Kurs360.Api.Auth;
using Kurs360.Api.Contracts;
using Kurs360.Api.Messaging;
using Kurs360.Domain.Entities;
using Kurs360.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Kurs360.Api.Controllers;

/// <summary>Personelin tetiklediği WhatsApp hatırlatmaları. Mesajlar yalnızca bu uç noktalar çağrılınca gider.</summary>
[ApiController]
[Route("api")]
[Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Staff)}")]
public class RemindersController(Kurs360DbContext db, CurrentUser user, IWhatsAppGateway whatsApp, TimeProvider clock) : ControllerBase
{
    private static readonly TimeSpan PaymentCooldown = TimeSpan.FromHours(24);
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    private async Task<ActionResult?> PreconditionsAsync(CancellationToken ct)
    {
        var inst = await db.Institutions.AsNoTracking().FirstAsync(i => i.Id == user.InstitutionId, ct);
        if (!inst.Settings.WhatsAppNotificationsEnabled)
            return StatusCode(403, new { error = "whatsapp_disabled", message = "Kurum WhatsApp bildirimlerini açmamış." });
        if (!whatsApp.IsConfigured)
            return StatusCode(503, new { error = "whatsapp_not_configured", message = "WhatsApp henüz yapılandırılmamış." });
        return null;
    }

    /// <summary>Geciken ya da bekleyen taksit için veliye ödeme hatırlatması gönderir (24 saatte bir).</summary>
    [HttpPost("installments/{id:guid}/whatsapp-reminder")]
    public async Task<ActionResult<ReminderResultDto>> PaymentReminder(Guid id, CancellationToken ct)
    {
        if (await PreconditionsAsync(ct) is { } blocked) return blocked;

        var installment = await db.Installments.AsNoTracking()
            .Include(i => i.Enrollment!).ThenInclude(e => e.Student!).ThenInclude(s => s.Guardian)
            .Include(i => i.Enrollment!).ThenInclude(e => e.Course)
            .FirstOrDefaultAsync(i => i.Id == id, ct);
        if (installment is null) return NotFound();
        if (installment.IsPaid) return Conflict(new { error = "already_paid", message = "Bu taksit zaten ödenmiş." });

        var student = installment.Enrollment!.Student!;
        var number = PhoneNumbers.ToWhatsAppNumber(student.Guardian?.Phone ?? student.Phone);
        if (number is null)
            return BadRequest(new { error = "no_phone", message = "Veli ya da öğrenci için geçerli bir cep telefonu kayıtlı değil." });

        var now = clock.GetUtcNow().UtcDateTime;
        var since = now - PaymentCooldown;
        if (await db.WhatsAppMessages.AnyAsync(m => m.InstallmentId == id && m.Status == MessageStatus.Sent && m.CreatedAt > since, ct))
            return Conflict(new { error = "recently_sent", message = "Bu taksit için son 24 saatte hatırlatma gönderilmiş." });

        var parameters = new[]
        {
            student.Guardian?.FullName ?? student.FullName, student.FullName, installment.Enrollment.Course!.Name,
            installment.Remaining.ToString("N2", Tr) + " ₺", installment.DueDate.ToString("dd.MM.yyyy", Tr)
        };
        var res = await whatsApp.SendTemplateAsync(number, whatsApp.PaymentTemplate, parameters, ct);
        db.WhatsAppMessages.Add(Log(ReminderKind.PaymentReminder, number, res, now, installmentId: id));
        await db.SaveChangesAsync(ct);
        if (res.Success) return new ReminderResultDto(1, 0, 0, null);
        return StatusCode(502, new { error = "whatsapp_failed", message = $"WhatsApp mesajı gönderilemedi: {res.Error}" });
    }

    /// <summary>Planlı bir dersin öğrencilerinin velilerine ders hatırlatması gönderir. Aynı numaraya aynı ders için tekrar gitmez.</summary>
    [HttpPost("sessions/{id:guid}/whatsapp-reminder")]
    public async Task<ActionResult<ReminderResultDto>> LessonReminder(Guid id, CancellationToken ct)
    {
        if (await PreconditionsAsync(ct) is { } blocked) return blocked;

        var session = await db.LessonSessions.AsNoTracking().Include(s => s.Course).Include(s => s.Classroom).FirstOrDefaultAsync(s => s.Id == id, ct);
        if (session is null) return NotFound();
        if (session.Status != SessionStatus.Planned)
            return Conflict(new { error = "session_not_planned", message = "Yalnızca planlı dersler için hatırlatma gönderilir." });

        var students = await db.Students.AsNoTracking().Include(s => s.Guardian)
            .Where(s => db.Enrollments.Any(e => e.StudentId == s.Id && e.CourseId == session.CourseId && e.Status == EnrollmentStatus.Active))
            .ToListAsync(ct);
        var alreadySent = (await db.WhatsAppMessages.AsNoTracking()
            .Where(m => m.LessonSessionId == id && m.Status == MessageStatus.Sent).Select(m => m.Phone).ToListAsync(ct)).ToHashSet();

        var now = clock.GetUtcNow().UtcDateTime;
        int sent = 0, failed = 0, skipped = 0;
        string? lastError = null;
        var when = session.StartsAt.ToString("dd.MM.yyyy HH:mm", Tr);
        foreach (var student in students)
        {
            var number = PhoneNumbers.ToWhatsAppNumber(student.Guardian?.Phone ?? student.Phone);
            if (number is null || alreadySent.Contains(number)) { skipped++; continue; }

            var res = await whatsApp.SendTemplateAsync(number, whatsApp.LessonTemplate,
                [student.Guardian?.FullName ?? student.FullName, student.FullName, session.Course!.Name, when, session.Classroom!.Name], ct);
            db.WhatsAppMessages.Add(Log(ReminderKind.LessonReminder, number, res, now, sessionId: id));
            if (res.Success) { sent++; alreadySent.Add(number); } else { failed++; lastError = res.Error; }
        }
        await db.SaveChangesAsync(ct);
        return new ReminderResultDto(sent, failed, skipped, lastError);
    }

    private WhatsAppMessageLog Log(ReminderKind kind, string number, WhatsAppSendResult res, DateTime now, Guid? installmentId = null, Guid? sessionId = null) => new()
    {
        InstitutionId = user.InstitutionId!.Value, Kind = kind, Phone = number, InstallmentId = installmentId, LessonSessionId = sessionId,
        Status = res.Success ? MessageStatus.Sent : MessageStatus.Failed, ProviderMessageId = res.MessageId, Error = res.Error,
        SentByUserId = user.UserId, CreatedAt = now
    };
}
