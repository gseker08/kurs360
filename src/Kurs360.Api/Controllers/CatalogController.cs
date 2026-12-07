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
}
