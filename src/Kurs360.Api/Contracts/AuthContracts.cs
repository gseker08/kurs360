using System.ComponentModel.DataAnnotations;

namespace Kurs360.Api.Contracts;

public record RegisterInstitutionRequest(
    [Required, StringLength(200)] string InstitutionName,
    [Required, StringLength(200)] string AdminFullName,
    [Required, EmailAddress] string AdminEmail,
    [Required, MinLength(8)] string Password);

public record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);

public record ChangePasswordRequest([Required] string CurrentPassword, [Required, MinLength(8), StringLength(100)] string NewPassword);
/// <summary>Yönetici ya da personelin, şifresini unutan biri için belirlediği yeni şifre.</summary>
public record ResetPasswordRequest([Required, MinLength(8), StringLength(100)] string Password);

public record AuthResponse(string Token, DateTime ExpiresAt, Guid UserId, string FullName, string Role, Guid InstitutionId);

public record InstitutionSettingsDto(
    bool ParentAccessEnabled,
    bool OnlinePaymentEnabled,
    bool WhatsAppNotificationsEnabled,
    bool CampaignSuggestionsEnabled);

public record StaffDto(Guid Id, string FullName, string Email, bool IsActive);
public record CreateStaffRequest(
    [Required, StringLength(200)] string FullName,
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, MinLength(8), StringLength(100)] string Password);
public record UpdateStaffRequest([Required, StringLength(200)] string FullName, bool IsActive);

public record CourseTypeDto(Guid Id, string Name);
public record CreateCourseTypeRequest([Required, StringLength(100)] string Name);
