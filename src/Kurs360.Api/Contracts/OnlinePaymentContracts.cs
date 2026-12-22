namespace Kurs360.Api.Contracts;

public record StartOnlinePaymentResponse(Guid AttemptId, string PaymentPageUrl, decimal Amount);
