namespace Kurs360.Domain.Entities;

public abstract class Entity
{
    public Guid Id { get; set; } = Guid.NewGuid();
}

/// <summary>Bir kuruma (tenant) ait olan tüm kayıtlar.</summary>
public abstract class TenantEntity : Entity
{
    public Guid InstitutionId { get; set; }
}
