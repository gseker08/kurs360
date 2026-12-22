namespace Kurs360.Api.Messaging;

public record WhatsAppSendResult(bool Success, string? MessageId, string? Error);

/// <summary>WhatsApp Business (Cloud API) soyutlaması; testlerde sahtesi kullanılır.</summary>
public interface IWhatsAppGateway
{
    bool IsConfigured { get; }
    string PaymentTemplate { get; }
    string LessonTemplate { get; }
    /// <summary>Onaylı bir şablonu, sırayla gövde değişkenleriyle gönderir.</summary>
    Task<WhatsAppSendResult> SendTemplateAsync(string toNumber, string template, IReadOnlyList<string> bodyParameters, CancellationToken ct);
}
