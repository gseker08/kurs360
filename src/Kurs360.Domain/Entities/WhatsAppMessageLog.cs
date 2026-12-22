namespace Kurs360.Domain.Entities;

public enum ReminderKind
{
    PaymentReminder = 1,
    LessonReminder = 2
}

public enum MessageStatus
{
    Sent = 1,
    Failed = 2
}

/// <summary>Gönderilen (ya da gönderilemeyen) WhatsApp hatırlatması. Aynı mesajı tekrar tekrar göndermemek için de kullanılır.</summary>
public class WhatsAppMessageLog : TenantEntity
{
    public ReminderKind Kind { get; set; }
    public required string Phone { get; set; }
    public Guid? InstallmentId { get; set; }
    public Guid? LessonSessionId { get; set; }
    public MessageStatus Status { get; set; }
    public string? ProviderMessageId { get; set; }
    public string? Error { get; set; }
    public Guid? SentByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
