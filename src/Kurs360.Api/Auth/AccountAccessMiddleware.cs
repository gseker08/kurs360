using Kurs360.Domain.Entities;
using Kurs360.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kurs360.Api.Auth;

/// <summary>
/// Açık oturumları token süresini beklemeden denetler: silinen ya da kapatılan hesap ile
/// şifresi değişmiş hesabın eski token'ı 401, kurumun
/// veli/öğrenci erişimini kapatması 403 döner.
/// </summary>
public class AccountAccessMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext ctx, CurrentUser user, Kurs360DbContext db)
    {
        if (user.UserId is { } userId)
        {
            var tokenVersion = user.TokenVersion;
            var valid = await db.Users.AsNoTracking()
                .AnyAsync(u => u.Id == userId && u.IsActive && u.TokenVersion == tokenVersion, ctx.RequestAborted);
            if (!valid)
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await ctx.Response.WriteAsJsonAsync(new { error = "session_ended", message = "Oturumunuz sona erdi. Yeniden giriş yapın." });
                return;
            }
        }

        if (user.Role is UserRole.Guardian or UserRole.Student && user.InstitutionId is { } instId)
        {
            var enabled = await db.Institutions.AsNoTracking()
                .Where(i => i.Id == instId)
                .Select(i => (bool?)i.Settings.ParentAccessEnabled)
                .FirstOrDefaultAsync(ctx.RequestAborted);
            if (enabled != true)
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                await ctx.Response.WriteAsJsonAsync(new { error = "parent_access_disabled", message = "Kurumunuz veli/öğrenci erişimini kapattı." });
                return;
            }
        }
        await next(ctx);
    }
}
