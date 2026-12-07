using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kurs360.Api.Contracts;
using Kurs360.Domain.Entities;
using Kurs360.Domain.Services;
using Kurs360.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Kurs360.Tests;

public class RecurrencePlannerTests
{
    [Fact]
    public void Expands_selected_weekdays_until_end_date_inclusive()
    {
        var first = new DateTime(2026, 12, 7, 9, 30, 0); // Pazartesi
        var starts = RecurrencePlanner.Expand(first, [DayOfWeek.Monday, DayOfWeek.Wednesday], new DateOnly(2026, 12, 16));
        Assert.Equal([first, first.AddDays(2), first.AddDays(7), first.AddDays(9)], starts);
    }

    [Fact]
    public void No_days_means_same_weekday_as_first_lesson()
    {
        var first = new DateTime(2026, 12, 7, 9, 30, 0);
        Assert.Equal(3, RecurrencePlanner.Expand(first, null, new DateOnly(2026, 12, 21)).Count);
    }

    [Fact]
    public void Too_many_occurrences_are_rejected()
    {
        var all = Enum.GetValues<DayOfWeek>();
        Assert.Throws<ArgumentException>(() => RecurrencePlanner.Expand(new DateTime(2026, 1, 1), all, new DateOnly(2027, 6, 1)));
    }
}

public class CalendarApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private static readonly DateTime Monday = new(2026, 12, 7, 16, 0, 0);

    private sealed record Setup(HttpClient Client, AuthResponse Admin, CourseDto German, CourseDto Art, ClassroomDto Room2, ClassroomDto Room3, InstructorDto Elif, InstructorDto Murat);

    private static async Task<T> Read<T>(HttpResponseMessage res)
    {
        Assert.True(res.IsSuccessStatusCode, $"{(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        return (await res.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private async Task<Setup> SetupAsync(string email)
    {
        var client = factory.CreateClient();
        var admin = await Read<AuthResponse>(await client.PostAsJsonAsync("/api/auth/register-institution",
            new RegisterInstitutionRequest("Takvim Kurs", "Ayşe", email, "Sifre1234!")));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", admin.Token);

        var type = (await client.GetFromJsonAsync<List<CourseTypeDto>>("/api/course-types"))![0];
        async Task<CourseDto> Course(string name) => await Read<CourseDto>(await client.PostAsJsonAsync("/api/courses",
            new SaveCourseRequest(name, type.Id, LessonKind.Group, 12000m, 12, new DateOnly(2026, 12, 1), null), Json));
        async Task<ClassroomDto> Room(string name) => await Read<ClassroomDto>(await client.PostAsJsonAsync("/api/classrooms", new SaveClassroomRequest(name, 12)));
        async Task<InstructorDto> Teacher(string name) => await Read<InstructorDto>(await client.PostAsJsonAsync("/api/instructors", new SaveInstructorRequest(name, null, null)));

        return new Setup(client, admin, await Course("Almanca A1"), await Course("Resim atölyesi"),
            await Room("Sınıf 2"), await Room("Sınıf 3"), await Teacher("Elif Kaya"), await Teacher("Murat Demir"));
    }

    private static Task<HttpResponseMessage> Plan(Setup s, CourseDto course, ClassroomDto room, InstructorDto teacher, DateTime start, RepeatRule? repeat = null) =>
        s.Client.PostAsJsonAsync("/api/sessions", new CreateSessionsRequest(course.Id, teacher.Id, room.Id, start, 90, repeat), Json);

    [Fact]
    public async Task Recurring_sessions_are_created_and_listed_in_range()
    {
        var s = await SetupAsync("cal1@test.local");
        var created = await Read<List<SessionDto>>(await Plan(s, s.German, s.Room2, s.Elif, Monday,
            new RepeatRule([DayOfWeek.Monday, DayOfWeek.Thursday], new DateOnly(2026, 12, 20))));
        Assert.Equal(4, created.Count);
        Assert.All(created, x => Assert.Equal("Almanca A1", x.CourseName));

        var week = await s.Client.GetFromJsonAsync<List<SessionDto>>("/api/sessions?from=2026-12-07&to=2026-12-14", Json);
        Assert.Equal(2, week!.Count);
        Assert.Equal("Sınıf 2", week[0].ClassroomName);
    }

    [Fact]
    public async Task Room_conflict_is_rejected_with_free_room_suggestion_and_nothing_is_saved()
    {
        var s = await SetupAsync("cal2@test.local");
        await Read<List<SessionDto>>(await Plan(s, s.German, s.Room2, s.Elif, Monday.AddDays(7)));

        // İkinci hafta çakışan tekrarlayan plan: tümü reddedilmeli.
        var res = await Plan(s, s.Art, s.Room2, s.Murat, Monday.AddMinutes(30), new RepeatRule(null, new DateOnly(2026, 12, 14)));
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        var body = (await res.Content.ReadFromJsonAsync<ConflictResponse>(Json))!;
        var conflict = Assert.Single(body.Conflicts);
        Assert.Equal("Classroom", conflict.Reason);
        Assert.Equal("Almanca A1", conflict.ConflictingCourseName);
        Assert.Equal(["Sınıf 3"], body.FreeClassrooms.Select(r => r.Name));

        var all = await s.Client.GetFromJsonAsync<List<SessionDto>>("/api/sessions?from=2026-12-01&to=2026-12-31", Json);
        Assert.Single(all!);
    }

    [Fact]
    public async Task Instructor_cannot_be_in_two_rooms_at_once()
    {
        var s = await SetupAsync("cal3@test.local");
        await Read<List<SessionDto>>(await Plan(s, s.German, s.Room2, s.Elif, Monday));
        var res = await Plan(s, s.Art, s.Room3, s.Elif, Monday.AddMinutes(60));
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("Instructor", (await res.Content.ReadFromJsonAsync<ConflictResponse>(Json))!.Conflicts[0].Reason);
    }

    [Fact]
    public async Task Moving_to_free_room_resolves_conflict_and_cancel_frees_the_slot()
    {
        var s = await SetupAsync("cal4@test.local");
        var german = (await Read<List<SessionDto>>(await Plan(s, s.German, s.Room2, s.Elif, Monday)))[0];
        var art = (await Read<List<SessionDto>>(await Plan(s, s.Art, s.Room3, s.Murat, Monday)))[0];

        var blocked = await s.Client.PutAsJsonAsync($"/api/sessions/{art.Id}", new MoveSessionRequest(Monday, 90, s.Room2.Id, s.Murat.Id));
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);

        var cancelled = await Read<SessionDto>(await s.Client.PostAsync($"/api/sessions/{german.Id}/cancel", null));
        Assert.Equal(SessionStatus.Cancelled, cancelled.Status);

        var moved = await Read<SessionDto>(await s.Client.PutAsJsonAsync($"/api/sessions/{art.Id}", new MoveSessionRequest(Monday, 90, s.Room2.Id, s.Murat.Id)));
        Assert.Equal("Sınıf 2", moved.ClassroomName);
    }

    [Fact]
    public async Task Make_up_is_only_for_cancelled_sessions_and_only_once()
    {
        var s = await SetupAsync("cal5@test.local");
        var session = (await Read<List<SessionDto>>(await Plan(s, s.German, s.Room2, s.Elif, Monday)))[0];
        var request = new MakeUpRequest(Monday.AddDays(1).AddHours(3), s.Room3.Id, null);

        Assert.Equal(HttpStatusCode.BadRequest, (await s.Client.PostAsJsonAsync($"/api/sessions/{session.Id}/make-up", request)).StatusCode);

        await s.Client.PostAsync($"/api/sessions/{session.Id}/cancel", null);
        var makeUp = await Read<SessionDto>(await s.Client.PostAsJsonAsync($"/api/sessions/{session.Id}/make-up", request));
        Assert.Equal(session.Id, makeUp.MakeUpForSessionId);
        Assert.Equal(TimeSpan.FromMinutes(90), makeUp.EndsAt - makeUp.StartsAt);
        Assert.Equal("Sınıf 3", makeUp.ClassroomName);
        Assert.Equal("Elif Kaya", makeUp.InstructorName);

        Assert.Equal(HttpStatusCode.Conflict, (await s.Client.PostAsJsonAsync($"/api/sessions/{session.Id}/make-up", request)).StatusCode);
    }

    [Fact]
    public async Task Other_institutions_rooms_cannot_be_used_or_seen()
    {
        var a = await SetupAsync("cal6a@test.local");
        var b = await SetupAsync("cal6b@test.local");
        await Read<List<SessionDto>>(await Plan(a, a.German, a.Room2, a.Elif, Monday));

        var res = await Plan(b, b.German, a.Room2, b.Elif, Monday.AddDays(1));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Empty((await b.Client.GetFromJsonAsync<List<SessionDto>>("/api/sessions?from=2026-12-01&to=2026-12-31", Json))!);
    }

    [Fact]
    public async Task Guardian_sees_only_enrolled_courses_and_cannot_plan()
    {
        var s = await SetupAsync("cal7@test.local");
        await Read<List<SessionDto>>(await Plan(s, s.German, s.Room2, s.Elif, Monday));
        await Read<List<SessionDto>>(await Plan(s, s.Art, s.Room3, s.Murat, Monday));

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Kurs360DbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>();
            var inst = s.Admin.InstitutionId;
            var guardian = new Guardian { InstitutionId = inst, FullName = "Selin Yılmaz", Phone = "5550000000" };
            var student = new Student { InstitutionId = inst, FullName = "Deniz Yılmaz", GuardianId = guardian.Id };
            var u = new AppUser { InstitutionId = inst, Email = "veli-cal7@test.local", FullName = guardian.FullName, Role = UserRole.Guardian, GuardianId = guardian.Id };
            u.PasswordHash = hasher.HashPassword(u, "Veli1234!");
            db.AddRange(guardian, student, u,
                new Enrollment { InstitutionId = inst, StudentId = student.Id, CourseId = s.German.Id, ListPrice = 12000m });
            await db.SaveChangesAsync();
        }

        var client = factory.CreateClient();
        var login = await Read<AuthResponse>(await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("veli-cal7@test.local", "Veli1234!")));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);

        var mine = await client.GetFromJsonAsync<List<SessionDto>>("/api/sessions?from=2026-12-07&to=2026-12-08", Json);
        Assert.Equal(["Almanca A1"], mine!.Select(x => x.CourseName));

        var plan = await client.PostAsJsonAsync("/api/sessions", new CreateSessionsRequest(s.German.Id, s.Elif.Id, s.Room2.Id, Monday.AddDays(2), 90, null), Json);
        Assert.Equal(HttpStatusCode.Forbidden, plan.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/classrooms")).StatusCode);
    }
}
