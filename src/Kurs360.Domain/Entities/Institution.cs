namespace Kurs360.Domain.Entities;

/// <summary>Kurs merkezi. Modüller kurum bazında açılıp kapatılır.</summary>
public class Institution : Entity
{
    public required string Name { get; set; }
    public InstitutionSettings Settings { get; set; } = new();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class InstitutionSettings
{
    /// <summary>Açıkken veli ve öğrenciler uygulamaya giriş yapabilir.</summary>
    public bool ParentAccessEnabled { get; set; } = true;
    public bool OnlinePaymentEnabled { get; set; }
    public bool WhatsAppNotificationsEnabled { get; set; }
    public bool CampaignSuggestionsEnabled { get; set; } = true;
}
