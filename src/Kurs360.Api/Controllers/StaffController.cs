using Kurs360.Api.Auth;
using Kurs360.Api.Contracts;
using Kurs360.Domain.Entities;
using Kurs360.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Kurs360.Api.Controllers;

/// <summary>Personel hesapları. Yalnızca yönetici yönetir; yönetici hesapları buradan görünmez ve değiştirilemez.</summary>
[ApiController]
[Route("api/staff")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class StaffController(Kurs360DbContext db, CurrentUser user, IPasswordHasher<AppUser> hasher) : ControllerBase
{
    [HttpGet]
    public async Task<List<StaffDto>> List(CancellationToken ct) =>
        await db.Users.AsNoTracking().Where(u => u.Role == UserRole.Staff).OrderBy(u => u.FullName)
            .Select(u => new StaffDto(u.Id, u.FullName, u.Email, u.IsActive)).ToListAsync(ct);

    [HttpPost]
    public async Task<ActionResult<StaffDto>> Create(CreateStaffRequest req, CancellationToken ct)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        if (await db.Users.IgnoreQueryFilters().AnyAsync(u => u.Email == email, ct))
            return Conflict(new { error = "email_taken", message = "Bu e-posta zaten kayıtlı." });
        var e = new AppUser { InstitutionId = user.InstitutionId!.Value, Email = email, FullName = req.FullName.Trim(), Role = UserRole.Staff };
        e.PasswordHash = hasher.HashPassword(e, req.Password);
        db.Users.Add(e);
        await db.SaveChangesAsync(ct);
        return ToDto(e);
    }

    /// <summary>Adı günceller, hesabı kapatır ya da yeniden açar. Kapatılan hesabın açık oturumu da hemen düşer.</summary>
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<StaffDto>> Update(Guid id, UpdateStaffRequest req, CancellationToken ct)
    {
        var e = await db.Users.FirstOrDefaultAsync(u => u.Id == id && u.Role == UserRole.Staff, ct);
        if (e is null) return NotFound();
        e.FullName = req.FullName.Trim();
        e.IsActive = req.IsActive;
        await db.SaveChangesAsync(ct);
        return ToDto(e);
    }

    /// <summary>Şifresini unutan personele yeni şifre verir; açık oturumları düşer.</summary>
    [HttpPost("{id:guid}/reset-password")]
    public async Task<ActionResult<AccountDto>> ResetPassword(Guid id, ResetPasswordRequest req, CancellationToken ct)
    {
        var e = await db.Users.FirstOrDefaultAsync(u => u.Id == id && u.Role == UserRole.Staff, ct);
        if (e is null) return NotFound();
        hasher.ChangePassword(e, req.Password);
        await db.SaveChangesAsync(ct);
        return new AccountDto(e.Id, e.Email, e.Role.ToString());
    }

    private static StaffDto ToDto(AppUser u) => new(u.Id, u.FullName, u.Email, u.IsActive);
}
