using Kurs360.Api.Auth;
using Kurs360.Api.Contracts;
using Kurs360.Domain.Entities;
using Kurs360.Domain.Services;
using Kurs360.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Kurs360.Api.Controllers;

[ApiController]
[Route("api/sessions")]
[Authorize]
public class SessionsController(Kurs360DbContext db, CurrentUser user) : ControllerBase
{
    private const string StaffRoles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Staff)}";
    private const int MaxRangeDays = 92;

    /// <summary>
    /// Tarih aralığındaki dersler. Yönetici ve personel tüm takvimi, veli ve öğrenci
    /// yalnızca aktif kayıtlı oldukları kursların derslerini görür.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<List<SessionDto>>> List(
        [FromQuery] DateTime from, [FromQuery] DateTime to,
        [FromQuery] Guid? classroomId, [FromQuery] Guid? instructorId, [FromQuery] Guid? courseId, CancellationToken ct)
    {
        if (to <= from || (to - from).TotalDays > MaxRangeDays)
            return BadRequest(new { error = "invalid_range", message = $"Tarih aralığı geçersiz (en fazla {MaxRangeDays} gün)." });

        var q = db.LessonSessions.AsNoTracking().Where(s => s.StartsAt < to && s.EndsAt > from);
        if (classroomId is { } c) q = q.Where(s => s.ClassroomId == c);
        if (instructorId is { } i) q = q.Where(s => s.InstructorId == i);
        if (courseId is { } k) q = q.Where(s => s.CourseId == k);

        if (user.Role is UserRole.Guardian or UserRole.Student)
        {
            var me = await db.Users.AsNoTracking().FirstAsync(u => u.Id == user.UserId, ct);
            var students = me.Role == UserRole.Guardian
                ? db.Students.Where(s => s.GuardianId != null && s.GuardianId == me.GuardianId).Select(s => s.Id)
                : db.Students.Where(s => s.Id == me.StudentId).Select(s => s.Id);
            var myCourses = db.Enrollments
                .Where(e => e.Status == EnrollmentStatus.Active && students.Contains(e.StudentId))
                .Select(e => e.CourseId);
            q = q.Where(s => myCourses.Contains(s.CourseId));
        }

        return await Project(q.OrderBy(s => s.StartsAt)).ToListAsync(ct);
    }

    /// <summary>Tek ders ya da haftalık tekrarlayan dersler planlar. Herhangi biri çakışırsa hiçbiri kaydedilmez.</summary>
    [HttpPost]
    [Authorize(Roles = StaffRoles)]
    public async Task<ActionResult<List<SessionDto>>> Create(CreateSessionsRequest req, CancellationToken ct)
    {
        if (await ValidateReferences(req.CourseId, req.InstructorId, req.ClassroomId, ct) is { } invalid) return invalid;

        List<DateTime> starts;
        try
        {
            starts = req.Repeat is null ? [req.StartsAt] : RecurrencePlanner.Expand(req.StartsAt, req.Repeat.DaysOfWeek, req.Repeat.Until);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = "invalid_repeat", message = ex.Message });
        }
        if (starts.Count == 0)
            return BadRequest(new { error = "invalid_repeat", message = "Seçilen günlere denk gelen ders yok." });

        var candidates = starts.Select(s => new LessonSession
        {
            InstitutionId = user.InstitutionId!.Value, CourseId = req.CourseId, InstructorId = req.InstructorId,
            ClassroomId = req.ClassroomId, StartsAt = s, EndsAt = s.AddMinutes(req.DurationMinutes)
        }).ToList();

        if (await FindConflicts(candidates, ct) is { } conflict) return Conflict(conflict);

        db.LessonSessions.AddRange(candidates);
        await db.SaveChangesAsync(ct);
        var ids = candidates.Select(x => x.Id).ToList();
        return await Project(db.LessonSessions.AsNoTracking().Where(s => ids.Contains(s.Id)).OrderBy(s => s.StartsAt)).ToListAsync(ct);
    }

    /// <summary>Dersi başka saate, sınıfa ya da eğitmene taşır.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = StaffRoles)]
    public async Task<ActionResult<SessionDto>> Move(Guid id, MoveSessionRequest req, CancellationToken ct)
    {
        var session = await db.LessonSessions.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (session is null) return NotFound();
        if (session.Status != SessionStatus.Planned)
            return BadRequest(new { error = "not_planned", message = "Yalnızca planlanmış dersler taşınabilir." });
        if (await ValidateReferences(session.CourseId, req.InstructorId, req.ClassroomId, ct) is { } invalid) return invalid;

        session.StartsAt = req.StartsAt;
        session.EndsAt = req.StartsAt.AddMinutes(req.DurationMinutes);
        session.ClassroomId = req.ClassroomId;
        session.InstructorId = req.InstructorId;

        if (await FindConflicts([session], ct) is { } conflict) return Conflict(conflict);
        await db.SaveChangesAsync(ct);
        return await Project(db.LessonSessions.AsNoTracking().Where(s => s.Id == id)).FirstAsync(ct);
    }

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Roles = StaffRoles)]
    public async Task<ActionResult<SessionDto>> Cancel(Guid id, CancellationToken ct)
    {
        var session = await db.LessonSessions.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (session is null) return NotFound();
        if (session.Status == SessionStatus.Completed)
            return BadRequest(new { error = "already_completed", message = "Tamamlanmış ders iptal edilemez." });

        session.Status = SessionStatus.Cancelled;
        await db.SaveChangesAsync(ct);
        return await Project(db.LessonSessions.AsNoTracking().Where(s => s.Id == id)).FirstAsync(ct);
    }

    /// <summary>İptal edilen ders için telafi dersi planlar. Süre aynı kalır; sınıf ve eğitmen verilmezse aynıları kullanılır.</summary>
    [HttpPost("{id:guid}/make-up")]
    [Authorize(Roles = StaffRoles)]
    public async Task<ActionResult<SessionDto>> MakeUp(Guid id, MakeUpRequest req, CancellationToken ct)
    {
        var cancelled = await db.LessonSessions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct);
        if (cancelled is null) return NotFound();
        if (cancelled.Status != SessionStatus.Cancelled)
            return BadRequest(new { error = "not_cancelled", message = "Telafi yalnızca iptal edilen ders için planlanır." });
        // İptal edilen bir telafi yeniden planlanıyorsa yeni telafi asıl derse bağlanır; bir ders için iki telafi oluşmaz.
        var originalId = cancelled.MakeUpForSessionId ?? cancelled.Id;
        if (await db.LessonSessions.AnyAsync(s => s.MakeUpForSessionId == originalId && s.Status != SessionStatus.Cancelled, ct))
            return Conflict(new { error = "make_up_exists", message = "Bu ders için zaten telafi planlanmış." });

        var makeUp = new LessonSession
        {
            InstitutionId = cancelled.InstitutionId, CourseId = cancelled.CourseId,
            InstructorId = req.InstructorId ?? cancelled.InstructorId,
            ClassroomId = req.ClassroomId ?? cancelled.ClassroomId,
            StartsAt = req.StartsAt, EndsAt = req.StartsAt + (cancelled.EndsAt - cancelled.StartsAt),
            MakeUpForSessionId = originalId
        };
        if (await ValidateReferences(makeUp.CourseId, makeUp.InstructorId, makeUp.ClassroomId, ct) is { } invalid) return invalid;
        if (await FindConflicts([makeUp], ct) is { } conflict) return Conflict(conflict);

        db.LessonSessions.Add(makeUp);
        await db.SaveChangesAsync(ct);
        return await Project(db.LessonSessions.AsNoTracking().Where(s => s.Id == makeUp.Id)).FirstAsync(ct);
    }

    private IQueryable<SessionDto> Project(IQueryable<LessonSession> q) =>
        q.Select(s => new SessionDto(s.Id, s.CourseId, s.Course!.Name, s.InstructorId, s.Instructor!.FullName,
            s.ClassroomId, s.Classroom!.Name, s.StartsAt, s.EndsAt, s.Status, s.MakeUpForSessionId,
            s.Status == SessionStatus.Cancelled && db.LessonSessions.Any(m => m.Status != SessionStatus.Cancelled && m.MakeUpForSessionId == (s.MakeUpForSessionId ?? s.Id))));

    private async Task<ActionResult?> ValidateReferences(Guid courseId, Guid instructorId, Guid classroomId, CancellationToken ct)
    {
        // Query filter sayesinde başka kurumun kayıtları burada bulunamaz.
        if (!await db.Courses.AnyAsync(x => x.Id == courseId, ct))
            return BadRequest(new { error = "unknown_course", message = "Kurs bulunamadı." });
        if (!await db.Instructors.AnyAsync(x => x.Id == instructorId, ct))
            return BadRequest(new { error = "unknown_instructor", message = "Eğitmen bulunamadı." });
        if (!await db.Classrooms.AnyAsync(x => x.Id == classroomId, ct))
            return BadRequest(new { error = "unknown_classroom", message = "Sınıf bulunamadı." });
        return null;
    }

    /// <summary>Adaylar aynı sınıf ve eğitmeni paylaşır. Çakışma yoksa null döner.</summary>
    private async Task<ConflictResponse?> FindConflicts(List<LessonSession> candidates, CancellationToken ct)
    {
        var min = candidates.Min(c => c.StartsAt);
        var max = candidates.Max(c => c.EndsAt);
        var classroomId = candidates[0].ClassroomId;
        var instructorId = candidates[0].InstructorId;
        var candidateIds = candidates.Select(c => c.Id).ToList();

        var window = await db.LessonSessions.AsNoTracking()
            .Include(s => s.Course)
            .Where(s => s.Status != SessionStatus.Cancelled && s.StartsAt < max && s.EndsAt > min && !candidateIds.Contains(s.Id))
            .ToListAsync(ct);

        var related = window.Where(s => s.ClassroomId == classroomId || s.InstructorId == instructorId).ToList();
        var conflicts = new List<ConflictDto>();
        foreach (var candidate in candidates)
            foreach (var hit in ScheduleConflictChecker.Find(candidate, related))
            {
                var other = related.First(s => s.Id == hit.SessionId);
                conflicts.Add(new ConflictDto(candidate.StartsAt, candidate.EndsAt, hit.Reason.ToString(), other.Id, other.Course!.Name));
            }
        if (conflicts.Count == 0) return null;

        var busyRooms = window.Where(s => candidates.Any(c => s.Overlaps(c.StartsAt, c.EndsAt))).Select(s => s.ClassroomId).ToHashSet();
        var free = await db.Classrooms.AsNoTracking().Where(r => !busyRooms.Contains(r.Id)).OrderBy(r => r.Name)
            .Select(r => new ClassroomDto(r.Id, r.Name, r.Capacity)).ToListAsync(ct);

        return new ConflictResponse("schedule_conflict", "Seçilen saatlerde sınıf ya da eğitmen dolu.", conflicts, free);
    }
}
