using System.ComponentModel.DataAnnotations;
using Kurs360.Domain.Entities;

namespace Kurs360.Api.Contracts;

public record ClassroomDto(Guid Id, string Name, int Capacity);
public record SaveClassroomRequest([Required, StringLength(100)] string Name, [Range(0, 10000)] int Capacity);

public record InstructorDto(Guid Id, string FullName, string? Phone, string? Email);
public record SaveInstructorRequest([Required, StringLength(200)] string FullName, [StringLength(30)] string? Phone, [EmailAddress] string? Email);

public record CourseDto(Guid Id, string Name, Guid CourseTypeId, string CourseTypeName, LessonKind Kind, decimal Price, int Capacity, DateOnly StartDate, DateOnly? EndDate);
public record SaveCourseRequest(
    [Required, StringLength(200)] string Name,
    Guid CourseTypeId,
    LessonKind Kind,
    [Range(0, 100000000)] decimal Price,
    [Range(0, 10000)] int Capacity,
    DateOnly StartDate,
    DateOnly? EndDate);

/// <summary>HasMakeUp: iptal edilen ders (ya da iptal edilen telafinin asıl dersi) için, hangi haftada olursa olsun, geçerli bir telafi var.</summary>
public record SessionDto(
    Guid Id, Guid CourseId, string CourseName, Guid InstructorId, string InstructorName,
    Guid ClassroomId, string ClassroomName, DateTime StartsAt, DateTime EndsAt,
    SessionStatus Status, Guid? MakeUpForSessionId, bool HasMakeUp);

/// <summary>Haftalık tekrar. Gün seçilmezse ilk dersin günü kullanılır.</summary>
public record RepeatRule(List<DayOfWeek>? DaysOfWeek, DateOnly Until);

public record CreateSessionsRequest(
    Guid CourseId, Guid InstructorId, Guid ClassroomId,
    DateTime StartsAt, [Range(5, 1440)] int DurationMinutes, RepeatRule? Repeat);

public record MoveSessionRequest(DateTime StartsAt, [Range(5, 1440)] int DurationMinutes, Guid ClassroomId, Guid InstructorId);

public record MakeUpRequest(DateTime StartsAt, Guid? ClassroomId, Guid? InstructorId);

public record ConflictDto(DateTime StartsAt, DateTime EndsAt, string Reason, Guid ConflictingSessionId, string ConflictingCourseName);

/// <summary>409 yanıtı: çakışmalar ve aynı saatlerde tamamen boş olan sınıflar.</summary>
public record ConflictResponse(string Error, string Message, List<ConflictDto> Conflicts, List<ClassroomDto> FreeClassrooms);
