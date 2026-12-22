namespace Kurs360.Domain.Services;

public enum PaymentRisk
{
    Low = 1,
    Medium = 2,
    High = 3
}

/// <summary>Tahsilat asistanının geciken ödemeleri sıralamak için kullandığı basit risk kuralı.</summary>
public static class PaymentRiskScorer
{
    public const int HighAfterDays = 10;
    public const int MediumAfterDays = 3;

    public static PaymentRisk Score(int daysOverdue) =>
        daysOverdue >= HighAfterDays ? PaymentRisk.High :
        daysOverdue >= MediumAfterDays ? PaymentRisk.Medium :
        PaymentRisk.Low;
}
