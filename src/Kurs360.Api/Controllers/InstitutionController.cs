using Kurs360.Api.Auth;
using Kurs360.Api.Contracts;
using Kurs360.Domain.Entities;
using Kurs360.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Kurs360.Api.Controllers;

[ApiController]
[Route("api/institution")]
[Authorize]
public class InstitutionController(Kurs360DbContext db, CurrentUser user) : ControllerBase
{
    /// <summary>Kurumun açık/kapalı modülleri. Mobil uygulama menüyü buna göre çizer.</summary>
    [HttpGet("settings")]
    public async Task<ActionResult<InstitutionSettingsDto>> GetSettings(CancellationToken ct)
    {
        var inst = await db.Institutions.AsNoTracking().FirstOrDefaultAsync(i => i.Id == user.InstitutionId, ct);
        return inst is null ? NotFound() : Ok(ToDto(inst.Settings));
    }

    [HttpPut("settings")]
    [Authorize(Roles = nameof(UserRole.Admin))]
    public async Task<ActionResult<InstitutionSettingsDto>> UpdateSettings(InstitutionSettingsDto dto, CancellationToken ct)
    {
        var inst = await db.Institutions.FirstOrDefaultAsync(i => i.Id == user.InstitutionId, ct);
        if (inst is null) return NotFound();

        inst.Settings.ParentAccessEnabled = dto.ParentAccessEnabled;
        inst.Settings.OnlinePaymentEnabled = dto.OnlinePaymentEnabled;
        inst.Settings.WhatsAppNotificationsEnabled = dto.WhatsAppNotificationsEnabled;
        inst.Settings.CampaignSuggestionsEnabled = dto.CampaignSuggestionsEnabled;
        await db.SaveChangesAsync(ct);
        return Ok(ToDto(inst.Settings));
    }

    private static InstitutionSettingsDto ToDto(InstitutionSettings s) =>
        new(s.ParentAccessEnabled, s.OnlinePaymentEnabled, s.WhatsAppNotificationsEnabled, s.CampaignSuggestionsEnabled);
}
