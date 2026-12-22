using Kurs360.Api.Auth;
using Kurs360.Domain.Entities;
using Kurs360.Domain.Services;
using Kurs360.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Kurs360.Api.Controllers;

/// <summary>
/// Yalnızca geliştirmede (<c>Demo:Enabled=true</c>) açılır. Deneme için, giriş yapan yöneticinin kurumuna örnek
/// kurs, öğrenci, ders, taksit ve kampanya verisi ile bir veli hesabı ekler. Üretimde kapalıdır.
/// </summary>
[ApiController]
[Route("api/dev")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class DemoController(Kurs360DbContext db, CurrentUser user, IPasswordHasher<AppUser> hasher, IConfiguration config, TimeProvider clock) : ControllerBase
{
    public const string ParentEmail = "veli@demo.test";
    public const string ParentPassword = "Demo12345";

    [HttpPost("demo-data")]
    public async Task<IActionResult> Seed(CancellationToken ct)
    {
        if (!config.GetValue<bool>("Demo:Enabled")) return NotFound();
        if (await db.Courses.AnyAsync(ct))
            return Conflict(new { error = "not_empty", message = "Kurumda zaten kurs var; demo veri yalnızca boş kuruma eklenir." });
        if (await db.Users.IgnoreQueryFilters().AnyAsync(u => u.Email == ParentEmail, ct))
            return Conflict(new { error = "email_taken", message = "Demo veli hesabı başka bir kurumda zaten var." });

        var inst = user.InstitutionId!.Value;
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var types = await db.CourseTypes.ToDictionaryAsync(t => t.Name, ct);

        var rooms = new[] { new Classroom { InstitutionId = inst, Name = "Sınıf 1", Capacity = 12 }, new Classroom { InstitutionId = inst, Name = "Sınıf 2", Capacity = 10 }, new Classroom { InstitutionId = inst, Name = "Atölye", Capacity = 8 } };
        var elif = new Instructor { InstitutionId = inst, FullName = "Elif Kaya", Phone = "0555 000 00 01" };
        var murat = new Instructor { InstitutionId = inst, FullName = "Murat Demir", Phone = "0555 000 00 02" };
        var english = Course(inst, "İngilizce B1", types["Dil kursu"], LessonKind.Group, 4800m, 12, today);
        var piano = Course(inst, "Piyano", types["Müzik"], LessonKind.Individual, 3000m, 6, today);
        var math = Course(inst, "LGS Matematik", types["Sınav hazırlık"], LessonKind.Group, 6000m, 10, today);
        var art = Course(inst, "Resim atölyesi", types["Sanat atölyesi"], LessonKind.Workshop, 1800m, 8, today);

        var selin = new Guardian { InstitutionId = inst, FullName = "Selin Yılmaz", Phone = "0555 000 00 11" };
        var ahmet = new Guardian { InstitutionId = inst, FullName = "Ahmet Kara", Phone = "0555 000 00 12" };
        var zeynep = new Guardian { InstitutionId = inst, FullName = "Zeynep Acar", Phone = "0555 000 00 13" };
        var deniz = new Student { InstitutionId = inst, FullName = "Deniz Yılmaz", GuardianId = selin.Id };
        var ece = new Student { InstitutionId = inst, FullName = "Ece Yılmaz", GuardianId = selin.Id };
        var kerem = new Student { InstitutionId = inst, FullName = "Kerem Kara", GuardianId = ahmet.Id };
        var ada = new Student { InstitutionId = inst, FullName = "Ada Acar", GuardianId = zeynep.Id };
        var can = new Student { InstitutionId = inst, FullName = "Can Öztürk", Phone = "0555 000 00 21" };

        var parent = new AppUser { InstitutionId = inst, Email = ParentEmail, FullName = selin.FullName, Role = UserRole.Guardian, GuardianId = selin.Id };
        parent.PasswordHash = hasher.HashPassword(parent, ParentPassword);

        var early = new Campaign
        {
            InstitutionId = inst, Name = "Erken kayıt %10", Kind = CampaignKind.EarlyBird, DiscountType = DiscountType.Percentage,
            Value = 10, StartDate = today.AddDays(-7), EndDate = today.AddDays(21)
        };

        var enrollments = new[]
        {
            Enroll(inst, deniz, english, 3, today.AddDays(-12), early), // 1. taksit 12 gün gecikmiş
            Enroll(inst, ece, piano, 2, today.AddDays(-6), null),       // 6 gün gecikmiş
            Enroll(inst, kerem, english, 3, today.AddDays(-2), null),   // 2 gün gecikmiş
            Enroll(inst, ada, english, 3, today.AddDays(10), null),
            Enroll(inst, can, math, 1, today.AddDays(5), null),
        };
        // Deniz'in gecikmeyen ilk ödemesi örnek tahsilat olsun.
        var first = enrollments[3].Installments[0];
        enrollments[3].Installments[0].Pay(first.Amount, PaymentMethod.Cash, user.UserId, clock.GetUtcNow().UtcDateTime);

        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        LessonSession Lesson(Course c, Instructor i, Classroom r, int dayOffset, int hour) => new()
        {
            InstitutionId = inst, CourseId = c.Id, InstructorId = i.Id, ClassroomId = r.Id,
            StartsAt = monday.AddDays(dayOffset).ToDateTime(new TimeOnly(hour, 0)), EndsAt = monday.AddDays(dayOffset).ToDateTime(new TimeOnly(hour, 0)).AddMinutes(90)
        };
        var sessions = new List<LessonSession>();
        foreach (var d in new[] { 0, 2, 4 }) sessions.Add(Lesson(english, elif, rooms[0], d, 18));
        foreach (var d in new[] { 1, 3 }) sessions.Add(Lesson(math, murat, rooms[1], d, 17));
        sessions.Add(Lesson(piano, elif, rooms[1], 2, 15));
        sessions.Add(Lesson(art, murat, rooms[2], 5, 11));
        sessions.Add(Lesson(english, elif, rooms[0], (int)today.DayOfWeek == 0 ? 6 : (int)today.DayOfWeek - 1, 10)); // bugün de bir ders görünsün

        db.AddRange(rooms);
        db.AddRange(elif, murat);
        db.AddRange(english, piano, math, art);
        db.AddRange(selin, ahmet, zeynep, deniz, ece, kerem, ada, can);
        db.AddRange(parent, early);
        db.AddRange(enrollments);
        db.AddRange(sessions);
        await db.SaveChangesAsync(ct);

        return Ok(new
        {
            message = "Demo veri eklendi.",
            parentLogin = new { email = ParentEmail, password = ParentPassword },
            note = "Veli girişi için Ayarlar'dan veli erişimi açık olmalı (varsayılan açık)."
        });
    }

    private static Course Course(Guid inst, string name, CourseType type, LessonKind kind, decimal price, int capacity, DateOnly today) => new()
    {
        InstitutionId = inst, Name = name, CourseTypeId = type.Id, Kind = kind, Price = price, Capacity = capacity, StartDate = today.AddDays(-30)
    };

    private static Enrollment Enroll(Guid inst, Student student, Course course, int count, DateOnly firstDue, Campaign? campaign)
    {
        var e = new Enrollment
        {
            InstitutionId = inst, StudentId = student.Id, CourseId = course.Id, CampaignId = campaign?.Id,
            ListPrice = course.Price, DiscountAmount = campaign?.CalculateDiscount(course.Price) ?? 0m
        };
        e.Installments = InstallmentPlanner.Create(e, count, firstDue);
        return e;
    }
}
