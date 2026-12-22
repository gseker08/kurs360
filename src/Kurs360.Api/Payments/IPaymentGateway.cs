namespace Kurs360.Api.Payments;

public record GatewayBuyer(string Id, string FirstName, string LastName, string Email, string Phone, string Ip);

public record CheckoutRequest(
    string ConversationId, decimal Amount, string CallbackUrl, GatewayBuyer Buyer, string ItemId, string ItemName);

public record CheckoutStart(bool Success, string? Token, string? PaymentPageUrl, string? Error);

public record CheckoutResult(bool Success, decimal PaidAmount, string? ConversationId, string? Error);

/// <summary>Ödeme sağlayıcısı (iyzico) soyutlaması; testlerde sahtesi kullanılır.</summary>
public interface IPaymentGateway
{
    bool IsConfigured { get; }
    string CallbackUrl { get; }
    Task<CheckoutStart> StartAsync(CheckoutRequest request, CancellationToken ct);
    /// <summary>Callback'ten gelen belirteci sağlayıcıdan sunucu tarafında doğrular.</summary>
    Task<CheckoutResult> RetrieveAsync(string token, CancellationToken ct);
}
