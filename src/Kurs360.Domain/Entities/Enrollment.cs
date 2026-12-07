namespace Kurs360.Domain.Entities;

public enum EnrollmentStatus
{
    Active = 1,
    Completed = 2,
    Cancelled = 3
}

/// <summary>Öğrencinin bir kursa kaydı. Fiyat ve indirim kayıt anında sabitlenir.</summary>
public class Enrollment : TenantEntity
{
    public Guid StudentId { get; set; }
    public Student? Student { get; set; }
    public Guid CourseId { get; set; }
    public Course? Course { get; set; }
    public Guid? CampaignId { get; set; }
    public Campaign? Campaign { get; set; }
    public decimal ListPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal NetPrice => ListPrice - DiscountAmount;
    public DateTime EnrolledAt { get; set; } = DateTime.UtcNow;
    public EnrollmentStatus Status { get; set; } = EnrollmentStatus.Active;
    public List<Installment> Installments { get; set; } = [];
}

public class Installment : TenantEntity
{
    public Guid EnrollmentId { get; set; }
    public Enrollment? Enrollment { get; set; }
    public int Number { get; set; }
    public DateOnly DueDate { get; set; }
    public decimal Amount { get; set; }
    public decimal PaidAmount { get; set; }
    public List<Payment> Payments { get; set; } = [];

    public decimal Remaining => Amount - PaidAmount;
    public bool IsPaid => Remaining <= 0;
    public bool IsOverdue(DateOnly today) => !IsPaid && DueDate < today;
    public int DaysOverdue(DateOnly today) => IsOverdue(today) ? today.DayNumber - DueDate.DayNumber : 0;
}

public enum PaymentMethod
{
    Cash = 1,
    CreditCard = 2,
    BankTransfer = 3,
    OnlineLink = 4
}

public class Payment : TenantEntity
{
    public Guid InstallmentId { get; set; }
    public Installment? Installment { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public DateTime PaidAt { get; set; } = DateTime.UtcNow;
    public Guid? ReceivedByUserId { get; set; }
}
