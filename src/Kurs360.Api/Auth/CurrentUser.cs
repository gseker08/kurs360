using System.Security.Claims;
using Kurs360.Domain.Entities;
using Kurs360.Infrastructure.Persistence;

namespace Kurs360.Api.Auth;

public static class Kurs360Claims
{
    public const string InstitutionId = "inst";
}

/// <summary>JWT içindeki kurum bilgisini DbContext'in tenant filtresine taşır.</summary>
public class CurrentUser(IHttpContextAccessor accessor) : ITenantProvider
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public Guid? InstitutionId =>
        Guid.TryParse(Principal?.FindFirstValue(Kurs360Claims.InstitutionId), out var id) ? id : null;

    public Guid? UserId =>
        Guid.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public UserRole? Role =>
        Enum.TryParse<UserRole>(Principal?.FindFirstValue(ClaimTypes.Role), out var r) ? r : null;
}
