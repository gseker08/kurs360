namespace Kurs360.Domain.Entities;

public enum OnlinePaymentStatus
{
    Pending = 1,
    Succeeded = 2,
    Failed = 3
}

/// <summary>
/// Ödeme sağlayıcısında başlatılmış bir online ödeme denemesi. Taksit yalnızca sağlayıcı
/// sunucudan doğrulayınca (callback sonrası sorgu) ödenmiş sayılır.
/// </summary>
public class OnlinePaymentAttempt : TenantEntity
{
    public Guid InstallmentId { get; set; }
    public Installment? Installment { get; set; }
    public Guid? RequestedByUserId { get; set; }
    /// <summary>Sağlayıcının verdiği ödeme formu belirteci (callback'te bununla eşleşir).</summary>
    public required string Token { get; set; }
    public decimal Amount { get; set; }
    public OnlinePaymentStatus Status { get; set; } = OnlinePaymentStatus.Pending;
    public string? FailureReason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }

    public bool IsFinal => Status != OnlinePaymentStatus.Pending;
}
