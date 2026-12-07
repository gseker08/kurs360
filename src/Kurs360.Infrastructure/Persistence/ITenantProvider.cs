namespace Kurs360.Infrastructure.Persistence;

/// <summary>İsteği yapan kullanıcının kurumu. Giriş yapılmamışsa null.</summary>
public interface ITenantProvider
{
    Guid? InstitutionId { get; }
}
