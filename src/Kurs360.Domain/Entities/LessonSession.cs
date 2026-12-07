namespace Kurs360.Domain.Entities;

public enum SessionStatus
{
    Planned = 1,
    Completed = 2,
    Cancelled = 3
}

/// <summary>Takvimdeki tek bir ders oturumu.</summary>
public class LessonSession : TenantEntity
{
    public Guid CourseId { get; set; }
    public Course? Course { get; set; }
    public Guid InstructorId { get; set; }
    public Instructor? Instructor { get; set; }
    public Guid ClassroomId { get; set; }
    public Classroom? Classroom { get; set; }
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public SessionStatus Status { get; set; } = SessionStatus.Planned;
    /// <summary>Telafi dersi ise iptal edilen oturum.</summary>
    public Guid? MakeUpForSessionId { get; set; }

    public bool Overlaps(DateTime start, DateTime end) => StartsAt < end && start < EndsAt;
}
