using Kurs360.Domain.Entities;
using Kurs360.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kurs360.Api.Auth;

/// <summary>
/// Kurum veli/öğrenci erişimini kapattığında, açık oturumu olan veli ve öğrencilerin
/// isteklerini de hemen engeller (token süresini beklemeden).
/// </summary>
public class ParentAccessMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext ctx, CurrentUser user, Kurs360DbContext db)
    {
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
