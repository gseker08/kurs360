using Kurs360.Api.Auth;
using Kurs360.Api.Contracts;
using Kurs360.Domain.Entities;
using Kurs360.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Kurs360.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Staff)}")]
public class PeopleController(Kurs360DbContext db, CurrentUser user, IPasswordHasher<AppUser> hasher) : ControllerBase
{
    [HttpGet("guardians")]
    public async Task<List<GuardianDto>> Guardians(CancellationToken ct) =>
        await db.Guardians.AsNoTracking().OrderBy(x => x.FullName).Select(x => new GuardianDto(x.Id, x.FullName, x.Phone, x.Email, db.Users.Any(u => u.GuardianId == x.Id))).ToListAsync(ct);

    [HttpPost("guardians")]
    public async Task<GuardianDto> CreateGuardian(SaveGuardianRequest req, CancellationToken ct)
    {
        var e = new Guardian { InstitutionId = user.InstitutionId!.Value, FullName = req.FullName.Trim(), Phone = req.Phone.Trim(), Email = req.Email };
        db.Guardians.Add(e);
        await db.SaveChangesAsync(ct);
        return new GuardianDto(e.Id, e.FullName, e.Phone, e.Email);
    }

    [HttpPut("guardians/{id:guid}")]
    public async Task<ActionResult<GuardianDto>> UpdateGuardian(Guid id, SaveGuardianRequest req, CancellationToken ct)
    {
        var e = await db.Guardians.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return NotFound();
        e.FullName = req.FullName.Trim(); e.Phone = req.Phone.Trim(); e.Email = req.Email;
        var account = await db.Users.FirstOrDefaultAsync(u => u.GuardianId == id, ct);
        if (account is not null) account.FullName = e.FullName; // uygulamadaki karşılama adı da değişsin
        await db.SaveChangesAsync(ct);
        return new GuardianDto(e.Id, e.FullName, e.Phone, e.Email, account is not null);
    }

    /// <summary>Veliyi ve varsa giriş hesabını siler. Bağlı öğrencisi olan veli silinmez.</summary>
    [HttpDelete("guardians/{id:guid}")]
    public async Task<IActionResult> DeleteGuardian(Guid id, CancellationToken ct)
    {
        var e = await db.Guardians.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return NotFound();
        if (await db.Students.AnyAsync(s => s.GuardianId == id, ct))
            return Conflict(new { error = "in_use", message = "Bu veliye bağlı öğrenciler var, silinemez. Önce öğrencilerin velisini değiştirin." });
        db.Users.RemoveRange(await db.Users.Where(u => u.GuardianId == id).ToListAsync(ct));
        db.Guardians.Remove(e);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("students")]
    public async Task<List<StudentDto>> Students(CancellationToken ct) =>
        await db.Students.AsNoTracking().OrderBy(x => x.FullName)
            .Select(x => new StudentDto(x.Id, x.FullName, x.BirthDate, x.Phone, x.GuardianId, x.Guardian!.FullName, db.Users.Any(u => u.StudentId == x.Id))).ToListAsync(ct);

    [HttpPost("students")]
    public async Task<ActionResult<StudentDto>> CreateStudent(SaveStudentRequest req, CancellationToken ct)
    {
        string? guardianName = null;
        if (req.GuardianId is { } gid)
        {
            guardianName = await db.Guardians.Where(g => g.Id == gid).Select(g => g.FullName).FirstOrDefaultAsync(ct);
            if (guardianName is null)
                return BadRequest(new { error = "unknown_guardian", message = "Veli bulunamadı." });
        }
        var e = new Student
        {
            InstitutionId = user.InstitutionId!.Value, FullName = req.FullName.Trim(),
            BirthDate = req.BirthDate, Phone = req.Phone, GuardianId = req.GuardianId
        };
        db.Students.Add(e);
        await db.SaveChangesAsync(ct);
        return new StudentDto(e.Id, e.FullName, e.BirthDate, e.Phone, e.GuardianId, guardianName);
    }

    [HttpPut("students/{id:guid}")]
    public async Task<ActionResult<StudentDto>> UpdateStudent(Guid id, SaveStudentRequest req, CancellationToken ct)
    {
        var e = await db.Students.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return NotFound();
        string? guardianName = null;
        if (req.GuardianId is { } gid)
        {
            guardianName = await db.Guardians.Where(g => g.Id == gid).Select(g => g.FullName).FirstOrDefaultAsync(ct);
            if (guardianName is null)
                return BadRequest(new { error = "unknown_guardian", message = "Veli bulunamadı." });
        }
        e.FullName = req.FullName.Trim(); e.BirthDate = req.BirthDate; e.Phone = req.Phone; e.GuardianId = req.GuardianId;
        var account = await db.Users.FirstOrDefaultAsync(u => u.StudentId == id, ct);
        if (account is not null) account.FullName = e.FullName;
        await db.SaveChangesAsync(ct);
        return new StudentDto(e.Id, e.FullName, e.BirthDate, e.Phone, e.GuardianId, guardianName, account is not null);
    }

    /// <summary>Öğrenciyi ve varsa giriş hesabını siler. Kurs kaydı (dolayısıyla ödeme geçmişi) olan öğrenci silinmez.</summary>
    [HttpDelete("students/{id:guid}")]
    public async Task<IActionResult> DeleteStudent(Guid id, CancellationToken ct)
    {
        var e = await db.Students.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return NotFound();
        if (await db.Enrollments.AnyAsync(x => x.StudentId == id, ct))
            return Conflict(new { error = "in_use", message = "Bu öğrencinin kurs kaydı ve ödeme geçmişi var, silinemez." });
        db.Users.RemoveRange(await db.Users.Where(u => u.StudentId == id).ToListAsync(ct));
        db.Students.Remove(e);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>Velinin mobil uygulamaya giriş yapabileceği hesabı oluşturur (kurumun veli erişimi ayrıca açık olmalı).</summary>
    [HttpPost("guardians/{id:guid}/account")]
    public async Task<ActionResult<AccountDto>> CreateGuardianAccount(Guid id, CreateAccountRequest req, CancellationToken ct)
    {
        var g = await db.Guardians.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (g is null) return NotFound();
        if (await db.Users.AnyAsync(u => u.GuardianId == id, ct))
            return Conflict(new { error = "account_exists", message = "Bu veli için zaten hesap var." });
        return await CreateAccountAsync(g.FullName, req, UserRole.Guardian, guardianId: id, studentId: null, ct);
    }

    /// <summary>Öğrencinin kendi giriş hesabını oluşturur.</summary>
    [HttpPost("students/{id:guid}/account")]
    public async Task<ActionResult<AccountDto>> CreateStudentAccount(Guid id, CreateAccountRequest req, CancellationToken ct)
    {
        var s = await db.Students.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (s is null) return NotFound();
        if (await db.Users.AnyAsync(u => u.StudentId == id, ct))
            return Conflict(new { error = "account_exists", message = "Bu öğrenci için zaten hesap var." });
        return await CreateAccountAsync(s.FullName, req, UserRole.Student, guardianId: null, studentId: id, ct);
    }

    /// <summary>Şifresini unutan veliye yeni şifre verir; açık oturumları düşer. Yanıtta giriş e-postası da döner.</summary>
    [HttpPost("guardians/{id:guid}/account/reset-password")]
    public async Task<ActionResult<AccountDto>> ResetGuardianPassword(Guid id, ResetPasswordRequest req, CancellationToken ct) =>
        await ResetPasswordAsync(await db.Users.FirstOrDefaultAsync(u => u.GuardianId == id && u.Role == UserRole.Guardian, ct), req, ct);

    /// <summary>Şifresini unutan öğrenciye yeni şifre verir; açık oturumları düşer.</summary>
    [HttpPost("students/{id:guid}/account/reset-password")]
    public async Task<ActionResult<AccountDto>> ResetStudentPassword(Guid id, ResetPasswordRequest req, CancellationToken ct) =>
        await ResetPasswordAsync(await db.Users.FirstOrDefaultAsync(u => u.StudentId == id && u.Role == UserRole.Student, ct), req, ct);

    private async Task<ActionResult<AccountDto>> ResetPasswordAsync(AppUser? account, ResetPasswordRequest req, CancellationToken ct)
    {
        if (account is null) return NotFound(new { error = "no_account", message = "Giriş hesabı bulunamadı." });
        hasher.ChangePassword(account, req.Password);
        await db.SaveChangesAsync(ct);
        return new AccountDto(account.Id, account.Email, account.Role.ToString());
    }

    private async Task<ActionResult<AccountDto>> CreateAccountAsync(string fullName, CreateAccountRequest req, UserRole role, Guid? guardianId, Guid? studentId, CancellationToken ct)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        if (await db.Users.IgnoreQueryFilters().AnyAsync(u => u.Email == email, ct))
            return Conflict(new { error = "email_taken", message = "Bu e-posta zaten kayıtlı." });
        var account = new AppUser
        {
            InstitutionId = user.InstitutionId!.Value, Email = email, FullName = fullName, Role = role,
            GuardianId = guardianId, StudentId = studentId
        };
        account.PasswordHash = hasher.HashPassword(account, req.Password);
        db.Users.Add(account);
        await db.SaveChangesAsync(ct);
        return new AccountDto(account.Id, account.Email, role.ToString());
    }
}
