using System.ComponentModel.DataAnnotations;
using Kurs360.Domain.Entities;
using Kurs360.Domain.Services;

namespace Kurs360.Api.Contracts;

public record GuardianDto(Guid Id, string FullName, string Phone, string? Email, bool HasAccount = false);
public record SaveGuardianRequest([Required, StringLength(200)] string FullName, [Required, StringLength(30)] string Phone, [EmailAddress] string? Email);

public record StudentDto(Guid Id, string FullName, DateOnly? BirthDate, string? Phone, Guid? GuardianId, string? GuardianName, bool HasAccount = false);
public record SaveStudentRequest([Required, StringLength(200)] string FullName, DateOnly? BirthDate, [StringLength(30)] string? Phone, Guid? GuardianId);

public record EnrollRequest(
    Guid StudentId, Guid CourseId, Guid? CampaignId,
    [Range(1, 36)] int InstallmentCount, DateOnly FirstDueDate);

public record InstallmentDto(
    Guid Id, Guid EnrollmentId, int Number, DateOnly DueDate,
    decimal Amount, decimal PaidAmount, decimal Remaining, bool IsOverdue, int DaysOverdue);

public record EnrollmentDto(
    Guid Id, Guid StudentId, string StudentName, Guid CourseId, string CourseName,
    Guid? CampaignId, string? CampaignName, decimal ListPrice, decimal DiscountAmount, decimal NetPrice,
    EnrollmentStatus Status, List<InstallmentDto> Installments);

public record PayRequest([Range(0.01, 100000000)] decimal Amount, PaymentMethod Method);
public record PaymentDto(Guid Id, Guid InstallmentId, decimal Amount, PaymentMethod Method, DateTime PaidAt, InstallmentDto Installment);

/// <summary>Geciken taksit; tahsilat asistanı risk sırasına göre listeler.</summary>
public record OverdueItemDto(
    Guid InstallmentId, Guid StudentId, string StudentName, string? GuardianPhone, string CourseName,
    int Number, int InstallmentCount, DateOnly DueDate, decimal Remaining, int DaysOverdue, PaymentRisk Risk);

/// <summary>Seçilen ayın taksitleri: beklenen, tahsil edilen, bekleyen. Geciken tutar tüm geçmiş borçları kapsar.</summary>
public record PaymentSummaryDto(string Month, decimal Expected, decimal Collected, decimal Pending, decimal Overdue, int OverdueCount);

public record MyInstallmentDto(
    Guid StudentId, string StudentName, string CourseName, int InstallmentCount, InstallmentDto Installment);

/// <summary>Veli ya da öğrenci için mobil uygulama giriş hesabı oluşturur.</summary>
public record CreateAccountRequest([Required, EmailAddress, StringLength(256)] string Email, [Required, MinLength(8), StringLength(100)] string Password);
public record AccountDto(Guid UserId, string Email, string Role);
