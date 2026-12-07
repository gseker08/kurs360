using Kurs360.Domain.Entities;

namespace Kurs360.Domain.Services;

public enum ConflictReason
{
    Classroom = 1,
    Instructor = 2
}

public sealed record ScheduleConflict(Guid SessionId, ConflictReason Reason);

public static class ScheduleConflictChecker
{
    /// <summary>Aynı sınıf ya da aynı eğitmen için zaman çakışmalarını bulur. İptal edilen dersler sayılmaz.</summary>
    public static IReadOnlyList<ScheduleConflict> Find(LessonSession candidate, IEnumerable<LessonSession> existing)
    {
        if (candidate.EndsAt <= candidate.StartsAt)
            throw new ArgumentException("Ders bitişi başlangıçtan sonra olmalı.");

        var conflicts = new List<ScheduleConflict>();
        foreach (var s in existing)
        {
            if (s.Id == candidate.Id || s.Status == SessionStatus.Cancelled) continue;
            if (!s.Overlaps(candidate.StartsAt, candidate.EndsAt)) continue;
            if (s.ClassroomId == candidate.ClassroomId) conflicts.Add(new(s.Id, ConflictReason.Classroom));
            if (s.InstructorId == candidate.InstructorId) conflicts.Add(new(s.Id, ConflictReason.Instructor));
        }
        return conflicts;
    }
}
