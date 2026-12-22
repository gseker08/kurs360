using Kurs360.Api.Auth;
using Kurs360.Api.Contracts;
using Kurs360.Domain.Entities;
using Kurs360.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Kurs360.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Staff)}")]
public class PeopleController(Kurs360DbContext db, CurrentUser user) : ControllerBase
{
    [HttpGet("guardians")]
    public async Task<List<GuardianDto>> Guardians(CancellationToken ct) =>
        await db.Guardians.AsNoTracking().OrderBy(x => x.FullName).Select(x => new GuardianDto(x.Id, x.FullName, x.Phone, x.Email)).ToListAsync(ct);

    [HttpPost("guardians")]
    public async Task<GuardianDto> CreateGuardian(SaveGuardianRequest req, CancellationToken ct)
    {
        var e = new Guardian { InstitutionId = user.InstitutionId!.Value, FullName = req.FullName.Trim(), Phone = req.Phone.Trim(), Email = req.Email };
        db.Guardians.Add(e);
        await db.SaveChangesAsync(ct);
        return new GuardianDto(e.Id, e.FullName, e.Phone, e.Email);
    }

    [HttpGet("students")]
    public async Task<List<StudentDto>> Students(CancellationToken ct) =>
        await db.Students.AsNoTracking().OrderBy(x => x.FullName)
            .Select(x => new StudentDto(x.Id, x.FullName, x.BirthDate, x.Phone, x.GuardianId, x.Guardian!.FullName)).ToListAsync(ct);

    [HttpPost("students")]
    public async Task<ActionResult<StudentDto>> CreateStudent(SaveStudentRequest req, CancellationToken ct)
    {
        string? guardianName = null;
        if (req.GuardianId is { } gid)
        {
            guardianName = await db.Guardians.Where(g => g.Id == gid).Select(g => g.FullName).FirstOrDefaultAsync(ct);
            if (guardianName is null)
                return BadRequest(new { error = "unknown_guardian", message = "Veli bulunamadı." });
        }
        var e = new Student
        {
            InstitutionId = user.InstitutionId!.Value, FullName = req.FullName.Trim(),
            BirthDate = req.BirthDate, Phone = req.Phone, GuardianId = req.GuardianId
        };
        db.Students.Add(e);
        await db.SaveChangesAsync(ct);
        return new StudentDto(e.Id, e.FullName, e.BirthDate, e.Phone, e.GuardianId, guardianName);
    }
}
