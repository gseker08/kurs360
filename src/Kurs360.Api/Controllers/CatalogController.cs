using Kurs360.Api.Auth;
using Kurs360.Api.Contracts;
using Kurs360.Domain.Entities;
using Kurs360.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Kurs360.Api.Controllers;

/// <summary>Takvimin dayandığı tanımlar: sınıflar, eğitmenler ve kurslar.</summary>
[ApiController]
[Route("api")]
[Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Staff)}")]
public class CatalogController(Kurs360DbContext db, CurrentUser user) : ControllerBase
{
    private Guid InstitutionId => user.InstitutionId!.Value;

    [HttpGet("classrooms")]
    public async Task<List<ClassroomDto>> Classrooms(CancellationToken ct) =>
        await db.Classrooms.AsNoTracking().OrderBy(x => x.Name).Select(x => new ClassroomDto(x.Id, x.Name, x.Capacity)).ToListAsync(ct);

    [HttpPost("classrooms")]
    public async Task<ClassroomDto> CreateClassroom(SaveClassroomRequest req, CancellationToken ct)
    {
        var e = new Classroom { InstitutionId = InstitutionId, Name = req.Name.Trim(), Capacity = req.Capacity };
        db.Classrooms.Add(e);
        await db.SaveChangesAsync(ct);
        return new ClassroomDto(e.Id, e.Name, e.Capacity);
    }

    [HttpPut("classrooms/{id:guid}")]
    public async Task<ActionResult<ClassroomDto>> UpdateClassroom(Guid id, SaveClassroomRequest req, CancellationToken ct)
    {
        var e = await db.Classrooms.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return NotFound();
        e.Name = req.Name.Trim();
        e.Capacity = req.Capacity;
        await db.SaveChangesAsync(ct);
        return new ClassroomDto(e.Id, e.Name, e.Capacity);
    }

    [HttpDelete("classrooms/{id:guid}")]
    public async Task<IActionResult> DeleteClassroom(Guid id, CancellationToken ct)
    {
        var e = await db.Classrooms.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return NotFound();
        if (await db.LessonSessions.AnyAsync(x => x.ClassroomId == id, ct))
            return Conflict(new { error = "in_use", message = "Bu sınıfta planlanmış dersler var, silinemez." });
        db.Classrooms.Remove(e);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("instructors")]
    public async Task<List<InstructorDto>> Instructors(CancellationToken ct) =>
        await db.Instructors.AsNoTracking().OrderBy(x => x.FullName)
            .Select(x => new InstructorDto(x.Id, x.FullName, x.Phone, x.Email)).ToListAsync(ct);

    [HttpPost("instructors")]
    public async Task<InstructorDto> CreateInstructor(SaveInstructorRequest req, CancellationToken ct)
    {
        var e = new Instructor { InstitutionId = InstitutionId, FullName = req.FullName.Trim(), Phone = req.Phone, Email = req.Email };
        db.Instructors.Add(e);
        await db.SaveChangesAsync(ct);
        return new InstructorDto(e.Id, e.FullName, e.Phone, e.Email);
    }

    [HttpPut("instructors/{id:guid}")]
    public async Task<ActionResult<InstructorDto>> UpdateInstructor(Guid id, SaveInstructorRequest req, CancellationToken ct)
    {
        var e = await db.Instructors.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return NotFound();
        e.FullName = req.FullName.Trim();
        e.Phone = req.Phone;
        e.Email = req.Email;
        await db.SaveChangesAsync(ct);
        return new InstructorDto(e.Id, e.FullName, e.Phone, e.Email);
    }

    [HttpDelete("instructors/{id:guid}")]
    public async Task<IActionResult> DeleteInstructor(Guid id, CancellationToken ct)
    {
        var e = await db.Instructors.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return NotFound();
        if (await db.LessonSessions.AnyAsync(x => x.InstructorId == id, ct))
            return Conflict(new { error = "in_use", message = "Bu eğitmenin planlanmış dersleri var, silinemez." });
        db.Instructors.Remove(e);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("courses")]
    public async Task<List<CourseDto>> Courses(CancellationToken ct) =>
        await db.Courses.AsNoTracking().OrderBy(x => x.Name)
            .Select(x => new CourseDto(x.Id, x.Name, x.CourseTypeId, x.CourseType!.Name, x.Kind, x.Price, x.Capacity, x.StartDate, x.EndDate))
            .ToListAsync(ct);

    [HttpPost("courses")]
    public async Task<ActionResult<CourseDto>> CreateCourse(SaveCourseRequest req, CancellationToken ct)
    {
        var type = await db.CourseTypes.AsNoTracking().FirstOrDefaultAsync(x => x.Id == req.CourseTypeId, ct);
        if (type is null)
            return BadRequest(new { error = "unknown_course_type", message = "Kurs türü bulunamadı." });
        if (req.EndDate < req.StartDate)
            return BadRequest(new { error = "invalid_dates", message = "Bitiş tarihi başlangıçtan önce olamaz." });

        var e = new Course
        {
            InstitutionId = InstitutionId, Name = req.Name.Trim(), CourseTypeId = type.Id, Kind = req.Kind,
            Price = req.Price, Capacity = req.Capacity, StartDate = req.StartDate, EndDate = req.EndDate
        };
        db.Courses.Add(e);
        await db.SaveChangesAsync(ct);
        return new CourseDto(e.Id, e.Name, type.Id, type.Name, e.Kind, e.Price, e.Capacity, e.StartDate, e.EndDate);
    }

    [HttpPut("courses/{id:guid}")]
    public async Task<ActionResult<CourseDto>> UpdateCourse(Guid id, SaveCourseRequest req, CancellationToken ct)
    {
        var e = await db.Courses.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return NotFound();
        var type = await db.CourseTypes.AsNoTracking().FirstOrDefaultAsync(x => x.Id == req.CourseTypeId, ct);
        if (type is null)
            return BadRequest(new { error = "unknown_course_type", message = "Kurs türü bulunamadı." });
        if (req.EndDate < req.StartDate)
            return BadRequest(new { error = "invalid_dates", message = "Bitiş tarihi başlangıçtan önce olamaz." });
        var active = await db.Enrollments.CountAsync(x => x.CourseId == id && x.Status == EnrollmentStatus.Active, ct);
        if (req.Capacity < active)
            return Conflict(new { error = "capacity_below_enrollments", message = $"Kontenjan, kayıtlı öğrenci sayısından ({active}) az olamaz." });

        // Fiyat yalnızca yeni kayıtları etkiler; mevcut kayıtların fiyatı kayıt anında sabitlenmiştir.
        e.Name = req.Name.Trim(); e.CourseTypeId = type.Id; e.Kind = req.Kind; e.Price = req.Price;
        e.Capacity = req.Capacity; e.StartDate = req.StartDate; e.EndDate = req.EndDate;
        await db.SaveChangesAsync(ct);
        return new CourseDto(e.Id, e.Name, type.Id, type.Name, e.Kind, e.Price, e.Capacity, e.StartDate, e.EndDate);
    }

    [HttpDelete("courses/{id:guid}")]
    public async Task<IActionResult> DeleteCourse(Guid id, CancellationToken ct)
    {
        var e = await db.Courses.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return NotFound();
        if (await db.Enrollments.AnyAsync(x => x.CourseId == id, ct) || await db.LessonSessions.AnyAsync(x => x.CourseId == id, ct))
            return Conflict(new { error = "in_use", message = "Bu kursun kayıtları ya da planlı dersleri var, silinemez." });
        db.Courses.Remove(e);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
