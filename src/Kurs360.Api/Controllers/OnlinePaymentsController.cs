using System.Net;
using System.Text.RegularExpressions;
using Kurs360.Api.Auth;
using Kurs360.Api.Contracts;
using Kurs360.Api.Payments;
using Kurs360.Domain.Entities;
using Kurs360.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Kurs360.Api.Controllers;

[ApiController]
[Route("api")]
public class OnlinePaymentsController(
    Kurs360DbContext db, CurrentUser user, IPaymentGateway gateway, TimeProvider clock, ILogger<OnlinePaymentsController> log) : ControllerBase
{
    /// <summary>
    /// Veli/öğrenci, taksitin kalan tutarı için sağlayıcının ödeme sayfasını başlatır.
    /// Dönen adres tarayıcıda açılır; sonuç sağlayıcı callback'iyle işlenir.
    /// </summary>
    [HttpPost("installments/{id:guid}/online-payment")]
    [Authorize(Roles = $"{nameof(UserRole.Guardian)},{nameof(UserRole.Student)}")]
    public async Task<ActionResult<StartOnlinePaymentResponse>> Start(Guid id, CancellationToken ct)
    {
        var institution = await db.Institutions.AsNoTracking().FirstAsync(i => i.Id == user.InstitutionId, ct);
        if (!institution.Settings.OnlinePaymentEnabled)
            return StatusCode(403, new { error = "online_payment_disabled", message = "Kurum online ödemeyi açmamış." });
        if (!gateway.IsConfigured)
            return StatusCode(503, new { error = "online_payment_not_configured", message = "Online ödeme henüz yapılandırılmamış." });

        var me = await db.Users.AsNoTracking().FirstAsync(u => u.Id == user.UserId, ct);
        var installment = await db.Installments.Include(i => i.Enrollment!).ThenInclude(e => e.Student).Include(i => i.Enrollment!).ThenInclude(e => e.Course)
            .FirstOrDefaultAsync(i => i.Id == id, ct);
        var student = installment?.Enrollment?.Student;
        var owns = student is not null &&
            (me.Role == UserRole.Guardian ? student.GuardianId != null && student.GuardianId == me.GuardianId : student.Id == me.StudentId);
        if (installment is null || !owns || installment.Enrollment!.Status == EnrollmentStatus.Cancelled) return NotFound();
        if (installment.IsPaid)
            return Conflict(new { error = "already_paid", message = "Bu taksit zaten ödenmiş." });

        var guardian = me.GuardianId is { } gid ? await db.Guardians.AsNoTracking().FirstOrDefaultAsync(g => g.Id == gid, ct) : null;
        var (first, last) = SplitName(me.FullName);
        var buyer = new GatewayBuyer(me.Id.ToString(), first, last, me.Email, NormalizePhone(guardian?.Phone ?? student!.Phone),
            HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1");

        var attemptId = Guid.NewGuid();
        var start = await gateway.StartAsync(new CheckoutRequest(
            attemptId.ToString(), installment.Remaining, gateway.CallbackUrl, buyer, installment.Id.ToString(),
            $"{installment.Enrollment.Course!.Name} - {installment.Number}. taksit"), ct);
        if (!start.Success || start.Token is null || start.PaymentPageUrl is null)
        {
            log.LogWarning("Online ödeme başlatılamadı (taksit {Installment}): {Error}", installment.Id, start.Error);
            return StatusCode(502, new { error = "gateway_error", message = "Ödeme sayfası açılamadı. Lütfen sonra tekrar deneyin." });
        }

        db.OnlinePaymentAttempts.Add(new OnlinePaymentAttempt
        {
            Id = attemptId, InstitutionId = installment.InstitutionId, InstallmentId = installment.Id, RequestedByUserId = me.Id,
            Token = start.Token, Amount = installment.Remaining, CreatedAt = clock.GetUtcNow().UtcDateTime
        });
        await db.SaveChangesAsync(ct);
        return new StartOnlinePaymentResponse(attemptId, start.PaymentPageUrl, installment.Remaining);
    }

    /// <summary>
    /// Sağlayıcının tarayıcıyı yönlendirdiği adres (form post, kimlik doğrulamasız). Belirteç gelen değere
    /// güvenmeden sağlayıcıdan sorgulanır; tutar ve konuşma kimliği kayıtla eşleşmezse ödeme işlenmez.
    /// </summary>
    [HttpPost("online-payments/callback")]
    [AllowAnonymous]
    [Consumes("application/x-www-form-urlencoded")]
    public async Task<ContentResult> Callback([FromForm] string? token, CancellationToken ct)
    {
        var attempt = string.IsNullOrWhiteSpace(token) ? null
            : await db.OnlinePaymentAttempts.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.Token == token, ct);
        if (attempt is null) return Page("Ödeme bulunamadı", "Bu ödeme kaydı geçersiz.", false, 404);
        if (attempt.IsFinal) return Result(attempt);

        CheckoutResult res;
        try { res = await gateway.RetrieveAsync(attempt.Token, ct); }
        catch (Exception ex)
        {
            log.LogError(ex, "Ödeme sorgulanamadı (deneme {Attempt})", attempt.Id);
            return Page("Ödeme doğrulanamadı", "Sonucu şu an doğrulayamadık. Taksitiniz güncellenmezse kurumla iletişime geçin.", false, 502);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var verified = res.Success && res.PaidAmount == attempt.Amount && res.ConversationId == attempt.Id.ToString();
        var next = verified ? OnlinePaymentStatus.Succeeded : OnlinePaymentStatus.Failed;
        var reason = verified ? null : res.Success ? "Tutar ya da konuşma kimliği eşleşmedi." : res.Error;

        // Aynı anda iki callback gelirse yalnızca biri kaydı "sahiplenir"; ödeme bir kez işlenir.
        var claimed = await db.OnlinePaymentAttempts.IgnoreQueryFilters()
            .Where(a => a.Id == attempt.Id && a.Status == OnlinePaymentStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, next).SetProperty(a => a.FailureReason, reason).SetProperty(a => a.CompletedAt, now), ct);
        db.ChangeTracker.Clear();
        attempt = await db.OnlinePaymentAttempts.IgnoreQueryFilters().AsNoTracking().FirstAsync(a => a.Id == attempt.Id, ct);
        if (claimed == 0 || !verified) return Result(attempt);

        var installment = await db.Installments.IgnoreQueryFilters().FirstAsync(i => i.Id == attempt.InstallmentId, ct);
        try
        {
            db.Payments.Add(installment.Pay(attempt.Amount, PaymentMethod.OnlineLink, attempt.RequestedByUserId, now));
            await db.SaveChangesAsync(ct);
        }
        catch (InvalidOperationException)
        {
            // Para sağlayıcıda çekildi ama taksit bu arada kapandı (örn. kasada nakit alındı): elle mutabakat gerekir.
            log.LogError("Online ödeme alındı ama taksite uygulanamadı: deneme {Attempt}, taksit {Installment}", attempt.Id, installment.Id);
            await db.OnlinePaymentAttempts.IgnoreQueryFilters().Where(a => a.Id == attempt.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.FailureReason, "Ödeme alındı ancak taksite uygulanamadı; mutabakat gerekli."), ct);
        }
        return Result(attempt);
    }

    private ContentResult Result(OnlinePaymentAttempt a) => a.Status == OnlinePaymentStatus.Succeeded
        ? Page("Ödeme alındı", "Teşekkürler, ödemeniz kaydedildi. Uygulamaya dönebilirsiniz.", true, 200)
        : Page("Ödeme tamamlanamadı", "Ödeme alınamadı. Kartınızdan çekim yapılmadıysa uygulamadan tekrar deneyebilirsiniz.", false, 200);

    private ContentResult Page(string title, string message, bool ok, int status) => new()
    {
        StatusCode = status,
        ContentType = "text/html; charset=utf-8",
        Content = $"""
            <!doctype html><html lang="tr"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
            <title>{WebUtility.HtmlEncode(title)}</title></head>
            <body style="font-family:system-ui,sans-serif;text-align:center;padding:48px 24px;color:#1A1D23">
            <div style="font-size:48px">{(ok ? "✓" : "!")}</div><h2>{WebUtility.HtmlEncode(title)}</h2><p>{WebUtility.HtmlEncode(message)}</p></body></html>
            """
    };

    private static (string First, string Last) SplitName(string full)
    {
        var parts = full.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length < 2 ? (parts.FirstOrDefault() ?? "Veli", "Veli") : (string.Join(' ', parts[..^1]), parts[^1]);
    }

    /// <summary>iyzico +90 5xx... biçimini bekler; yerel yazımları dönüştürür.</summary>
    internal static string NormalizePhone(string? phone)
    {
        var digits = Regex.Replace(phone ?? "", @"\D", "");
        if (digits.StartsWith("90") && digits.Length == 12) return "+" + digits;
        if (digits.StartsWith('0') && digits.Length == 11) return "+9" + digits;
        if (digits.Length == 10) return "+90" + digits;
        return "+905000000000";
    }
}
