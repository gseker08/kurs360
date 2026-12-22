namespace Kurs360.Domain.Entities;

public enum DiscountType
{
    Percentage = 1,
    FixedAmount = 2
}

public enum CampaignKind
{
    General = 1,
    EarlyBird = 2,
    Sibling = 3,
    Referral = 4,
    EmptySeat = 5
}

public enum CampaignStatus
{
    Disabled = 1,
    Planned = 2,
    Active = 3,
    Ended = 4,
    /// <summary>Kullanım hakkı (MaxUses) tükendi.</summary>
    Exhausted = 5
}

public class Campaign : TenantEntity
{
    public required string Name { get; set; }
    public CampaignKind Kind { get; set; } = CampaignKind.General;
    public DiscountType DiscountType { get; set; }
    public decimal Value { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    /// <summary>Boşsa tüm kurslarda geçerli.</summary>
    public List<Guid> CourseIds { get; set; } = [];
    public int? MaxUses { get; set; }
    public bool IsEnabled { get; set; } = true;

    public bool IsActiveOn(DateOnly day) =>
        IsEnabled && day >= StartDate && (EndDate is null || day <= EndDate);

    public CampaignStatus GetStatus(DateOnly today, int usedCount)
    {
        if (!IsEnabled) return CampaignStatus.Disabled;
        if (today < StartDate) return CampaignStatus.Planned;
        if (EndDate is not null && today > EndDate) return CampaignStatus.Ended;
        if (MaxUses is not null && usedCount >= MaxUses) return CampaignStatus.Exhausted;
        return CampaignStatus.Active;
    }

    /// <summary>Kampanya bugün, bu kurs için ve kullanım hakkı bitmeden geçerli mi?</summary>
    public bool CanApply(Guid courseId, DateOnly today, int usedCount) =>
        IsActiveOn(today) && AppliesTo(courseId) && (MaxUses is null || usedCount < MaxUses);

    public bool AppliesTo(Guid courseId) => CourseIds.Count == 0 || CourseIds.Contains(courseId);

    /// <summary>Liste fiyatına uygulanacak indirim tutarı. Fiyatı asla geçmez.</summary>
    public decimal CalculateDiscount(decimal listPrice)
    {
        if (listPrice <= 0) return 0;
        var discount = DiscountType switch
        {
            DiscountType.Percentage => Math.Round(listPrice * Value / 100m, 2, MidpointRounding.AwayFromZero),
            DiscountType.FixedAmount => Value,
            _ => 0
        };
        return Math.Clamp(discount, 0, listPrice);
    }
}
