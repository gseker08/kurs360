using Kurs360.Api.Auth;
using Kurs360.Api.Contracts;
using Kurs360.Domain.Entities;
using Kurs360.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Kurs360.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(Kurs360DbContext db, IPasswordHasher<AppUser> hasher, TokenService tokens) : ControllerBase
{
    private static readonly string[] DefaultCourseTypes = ["Dil kursu", "Sınav hazırlık", "Müzik", "Sanat atölyesi", "Spor / yoga"];

    /// <summary>Yeni kurum ve ilk yönetici hesabını oluşturur.</summary>
    [HttpPost("register-institution")]
    public async Task<ActionResult<AuthResponse>> RegisterInstitution(RegisterInstitutionRequest req, CancellationToken ct)
    {
        var email = req.AdminEmail.Trim().ToLowerInvariant();
        if (await db.Users.IgnoreQueryFilters().AnyAsync(u => u.Email == email, ct))
            return Conflict(new { error = "email_taken", message = "Bu e-posta zaten kayıtlı." });

        var institution = new Institution { Name = req.InstitutionName.Trim() };
        var admin = new AppUser
        {
            InstitutionId = institution.Id,
            Email = email,
            FullName = req.AdminFullName.Trim(),
            Role = UserRole.Admin
        };
        admin.PasswordHash = hasher.HashPassword(admin, req.Password);

        db.Institutions.Add(institution);
        db.Users.Add(admin);
        db.CourseTypes.AddRange(DefaultCourseTypes.Select(n => new CourseType { InstitutionId = institution.Id, Name = n }));
        await db.SaveChangesAsync(ct);

        return Ok(ToResponse(admin));
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest req, CancellationToken ct)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var user = await db.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Email == email, ct);
        if (user is null || !user.IsActive ||
            hasher.VerifyHashedPassword(user, user.PasswordHash, req.Password) == PasswordVerificationResult.Failed)
            return Unauthorized(new { error = "invalid_credentials", message = "E-posta veya şifre hatalı." });

        if (user.IsParentOrStudent)
        {
            var enabled = await db.Institutions.Where(i => i.Id == user.InstitutionId)
                .Select(i => i.Settings.ParentAccessEnabled).FirstAsync(ct);
            if (!enabled)
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { error = "parent_access_disabled", message = "Kurumunuz veli/öğrenci erişimini kapattı." });
        }

        return Ok(ToResponse(user));
    }

    private AuthResponse ToResponse(AppUser u)
    {
        var (token, expires) = tokens.Create(u);
        return new AuthResponse(token, expires, u.Id, u.FullName, u.Role.ToString(), u.InstitutionId);
    }
}
