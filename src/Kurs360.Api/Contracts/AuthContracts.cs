using System.ComponentModel.DataAnnotations;

namespace Kurs360.Api.Contracts;

public record RegisterInstitutionRequest(
    [Required, StringLength(200)] string InstitutionName,
    [Required, StringLength(200)] string AdminFullName,
    [Required, EmailAddress] string AdminEmail,
    [Required, MinLength(8)] string Password);

public record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);

public record AuthResponse(string Token, DateTime ExpiresAt, Guid UserId, string FullName, string Role, Guid InstitutionId);

public record InstitutionSettingsDto(
    bool ParentAccessEnabled,
    bool OnlinePaymentEnabled,
    bool WhatsAppNotificationsEnabled,
    bool CampaignSuggestionsEnabled);

public record CourseTypeDto(Guid Id, string Name);
public record CreateCourseTypeRequest([Required, StringLength(100)] string Name);
