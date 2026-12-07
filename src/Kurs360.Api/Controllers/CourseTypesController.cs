using Kurs360.Api.Auth;
using Kurs360.Api.Contracts;
using Kurs360.Domain.Entities;
using Kurs360.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Kurs360.Api.Controllers;

[ApiController]
[Route("api/course-types")]
[Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Staff)}")]
public class CourseTypesController(Kurs360DbContext db, CurrentUser user) : ControllerBase
{
    [HttpGet]
    public async Task<IEnumerable<CourseTypeDto>> List(CancellationToken ct) =>
        await db.CourseTypes.AsNoTracking().OrderBy(x => x.Name).Select(x => new CourseTypeDto(x.Id, x.Name)).ToListAsync(ct);

    [HttpPost]
    [Authorize(Roles = nameof(UserRole.Admin))]
    public async Task<ActionResult<CourseTypeDto>> Create(CreateCourseTypeRequest req, CancellationToken ct)
    {
        var name = req.Name.Trim();
        if (await db.CourseTypes.AnyAsync(x => x.Name == name, ct))
            return Conflict(new { error = "duplicate", message = "Bu kurs türü zaten var." });

        var entity = new CourseType { InstitutionId = user.InstitutionId!.Value, Name = name };
        db.CourseTypes.Add(entity);
        await db.SaveChangesAsync(ct);
        return Ok(new CourseTypeDto(entity.Id, entity.Name));
    }
}
