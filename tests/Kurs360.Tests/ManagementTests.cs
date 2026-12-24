using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kurs360.Api;
using Kurs360.Api.Contracts;
using Kurs360.Domain.Entities;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Kurs360.Tests;

/// <summary>Personel, veli ve öğrenci yönetimi, telafi durumu ve yerel gün.</summary>
public class ManagementTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private static DateOnly Today => TimeProvider.System.LocalToday();

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static async Task<T> Read<T>(HttpResponseMessage res)
    {
        Assert.True(res.IsSuccessStatusCode, $"{(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        return (await res.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static async Task<HttpClient> RegisterAsync(WebApplicationFactory<Program> f, string tag)
    {
        var c = f.CreateClient();
        var auth = await Read<AuthResponse>(await c.PostAsJsonAsync("/api/auth/register-institution",
            new RegisterInstitutionRequest("Yönetim Kurs", "Ayşe", $"mng-{tag}@test.local", "Sifre1234!")));
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return c;
    }

    private async Task<HttpClient> LoginAsync(string email, string password)
    {
        var c = factory.CreateClient();
        var auth = await Read<AuthResponse>(await c.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password)));
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return c;
    }

    private static async Task<CourseDto> CourseAsync(HttpClient c)
    {
        var type = (await c.GetFromJsonAsync<List<CourseTypeDto>>("/api/course-types"))![0];
        return await Read<CourseDto>(await c.PostAsJsonAsync("/api/courses", new SaveCourseRequest("Piyano", type.Id, LessonKind.Group, 1000m, 5, Today, null), Json));
    }

    [Fact]
    public async Task Admin_manages_staff_and_closing_an_account_drops_the_open_session()
    {
        var admin = await RegisterAsync(factory, "staff");
        var s = await Read<StaffDto>(await admin.PostAsJsonAsync("/api/staff", new CreateStaffRequest(" Mert Personel ", "Mert@Test.Local", "Personel1")));
        Assert.Equal(("Mert Personel", "mert@test.local", true), (s.FullName, s.Email, s.IsActive));
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync("/api/staff", new CreateStaffRequest("X", "mert@test.local", "Personel1"))).StatusCode);
        Assert.Single((await admin.GetFromJsonAsync<List<StaffDto>>("/api/staff"))!); // yönetici listede yok

        var staff = await LoginAsync("mert@test.local", "Personel1");
        Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync("/api/courses")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync("/api/staff")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.PostAsJsonAsync("/api/staff", new CreateStaffRequest("Y", "y@test.local", "Personel1"))).StatusCode);

        await Read<StaffDto>(await admin.PutAsJsonAsync($"/api/staff/{s.Id}", new UpdateStaffRequest("Mert P.", false)));
        Assert.Equal(HttpStatusCode.Unauthorized, (await staff.GetAsync("/api/courses")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest("mert@test.local", "Personel1"))).StatusCode);

        await Read<StaffDto>(await admin.PutAsJsonAsync($"/api/staff/{s.Id}", new UpdateStaffRequest("Mert P.", true)));
        Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync("/api/courses")).StatusCode);
    }

    [Fact]
    public async Task Staff_endpoint_cannot_touch_admins_or_other_institutions()
    {
        var a = await RegisterAsync(factory, "staff-a");
        var b = await RegisterAsync(factory, "staff-b");
        var s = await Read<StaffDto>(await a.PostAsJsonAsync("/api/staff", new CreateStaffRequest("Ali", "ali-a@test.local", "Personel1")));
        Assert.Equal(HttpStatusCode.NotFound, (await b.PutAsJsonAsync($"/api/staff/{s.Id}", new UpdateStaffRequest("Ele geçirildi", false))).StatusCode);
        Assert.Empty((await b.GetFromJsonAsync<List<StaffDto>>("/api/staff"))!);

        var admin = await Read<AuthResponse>(await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest("mng-staff-a@test.local", "Sifre1234!")));
        Assert.Equal(HttpStatusCode.NotFound, (await a.PutAsJsonAsync($"/api/staff/{admin.UserId}", new UpdateStaffRequest("X", false))).StatusCode);
    }

    [Fact]
    public async Task Guardians_and_students_are_edited_and_deleted_with_their_accounts()
    {
        var c = await RegisterAsync(factory, "people");
        var g = await Read<GuardianDto>(await c.PostAsJsonAsync("/api/guardians", new SaveGuardianRequest("Selin", "05551112233", null)));
        var g2 = await Read<GuardianDto>(await c.PostAsJsonAsync("/api/guardians", new SaveGuardianRequest("Ahmet", "05551112244", null)));
        var s = await Read<StudentDto>(await c.PostAsJsonAsync("/api/students", new SaveStudentRequest("Deniz", new DateOnly(2015, 5, 1), null, g.Id)));
        await Read<AccountDto>(await c.PostAsJsonAsync($"/api/guardians/{g.Id}/account", new CreateAccountRequest("mng-selin@test.local", "Veli12345")));
        var parent = await LoginAsync("mng-selin@test.local", "Veli12345");

        var edited = await Read<GuardianDto>(await c.PutAsJsonAsync($"/api/guardians/{g.Id}", new SaveGuardianRequest("Selin Yılmaz", "05559998877", "s@y.co")));
        Assert.Equal(("Selin Yılmaz", "05559998877", "s@y.co", true), (edited.FullName, edited.Phone, edited.Email, edited.HasAccount));
        Assert.Equal("Selin Yılmaz", (await Read<AuthResponse>(await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest("mng-selin@test.local", "Veli12345")))).FullName);

        Assert.Equal(HttpStatusCode.Conflict, (await c.DeleteAsync($"/api/guardians/{g.Id}")).StatusCode); // öğrencisi var
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PutAsJsonAsync($"/api/students/{s.Id}", new SaveStudentRequest("Deniz", null, null, Guid.NewGuid()))).StatusCode);
        var moved = await Read<StudentDto>(await c.PutAsJsonAsync($"/api/students/{s.Id}", new SaveStudentRequest("Deniz Y.", s.BirthDate, "05550001122", g2.Id)));
        Assert.Equal(("Deniz Y.", "Ahmet", new DateOnly(2015, 5, 1)), (moved.FullName, moved.GuardianName, moved.BirthDate));

        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/guardians/{g.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await parent.GetAsync("/api/me/installments")).StatusCode); // hesap da gitti

        var course = await CourseAsync(c);
        var s2 = await Read<StudentDto>(await c.PostAsJsonAsync("/api/students", new SaveStudentRequest("Kayıtlı", null, null, null)));
        await Read<EnrollmentDto>(await c.PostAsJsonAsync("/api/enrollments", new EnrollRequest(s2.Id, course.Id, null, 1, Today), Json));
        Assert.Equal(HttpStatusCode.Conflict, (await c.DeleteAsync($"/api/students/{s2.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/students/{s.Id}")).StatusCode);

        var other = await RegisterAsync(factory, "people-other");
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"/api/guardians/{g2.Id}", new SaveGuardianRequest("X", "05551112233", null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/students/{s2.Id}")).StatusCode);
    }

    [Fact]
    public async Task Make_up_in_another_week_is_reported_and_a_cancelled_make_up_is_replanned_for_the_original()
    {
        var c = await RegisterAsync(factory, "makeup");
        var course = await CourseAsync(c);
        var room = await Read<ClassroomDto>(await c.PostAsJsonAsync("/api/classrooms", new SaveClassroomRequest("S1", 10)));
        var teacher = await Read<InstructorDto>(await c.PostAsJsonAsync("/api/instructors", new SaveInstructorRequest("Elif", null, null)));
        var start = new DateTime(2027, 1, 4, 10, 0, 0);
        var lesson = (await Read<List<SessionDto>>(await c.PostAsJsonAsync("/api/sessions", new CreateSessionsRequest(course.Id, teacher.Id, room.Id, start, 60, null), Json)))[0];
        async Task<SessionDto> Get(Guid id, DateTime day) => (await c.GetFromJsonAsync<List<SessionDto>>($"/api/sessions?from={day:yyyy-MM-dd}&to={day.AddDays(1):yyyy-MM-dd}", Json))!.Single(x => x.Id == id);
        Assert.False(lesson.HasMakeUp);

        await c.PostAsync($"/api/sessions/{lesson.Id}/cancel", null);
        Assert.False((await Get(lesson.Id, start)).HasMakeUp);
        var makeUp = await Read<SessionDto>(await c.PostAsJsonAsync($"/api/sessions/{lesson.Id}/make-up", new MakeUpRequest(start.AddDays(14), null, null), Json));
        Assert.True((await Get(lesson.Id, start)).HasMakeUp);

        await c.PostAsync($"/api/sessions/{makeUp.Id}/cancel", null);
        Assert.False((await Get(lesson.Id, start)).HasMakeUp);
        var again = await Read<SessionDto>(await c.PostAsJsonAsync($"/api/sessions/{makeUp.Id}/make-up", new MakeUpRequest(start.AddDays(21), null, null), Json));
        Assert.Equal(lesson.Id, again.MakeUpForSessionId);
        Assert.True((await Get(lesson.Id, start)).HasMakeUp);
        Assert.True((await Get(makeUp.Id, start.AddDays(14))).HasMakeUp);
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsJsonAsync($"/api/sessions/{lesson.Id}/make-up", new MakeUpRequest(start.AddDays(28), null, null), Json)).StatusCode);
    }

    [Fact]
    public async Task After_midnight_in_Turkey_the_new_day_is_used_even_though_UTC_is_still_yesterday()
    {
        var utc = new DateTimeOffset(DateTime.UtcNow.Date.AddHours(22).AddMinutes(30), TimeSpan.Zero); // Türkiye'de ertesi gün 01:30
        var turkeyToday = DateOnly.FromDateTime(utc.UtcDateTime).AddDays(1);
        using var night = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(new FixedClock(utc))));
        var c = await RegisterAsync(night, "night");
        var course = await CourseAsync(c);
        var st = await Read<StudentDto>(await c.PostAsJsonAsync("/api/students", new SaveStudentRequest("Gece", null, null, null)));
        await Read<EnrollmentDto>(await c.PostAsJsonAsync("/api/enrollments", new EnrollRequest(st.Id, course.Id, null, 1, turkeyToday.AddDays(-1)), Json));

        var overdue = Assert.Single((await c.GetFromJsonAsync<List<OverdueItemDto>>("/api/payments/overdue", Json))!);
        Assert.Equal(1, overdue.DaysOverdue);
        var campaign = await Read<CampaignDto>(await c.PostAsJsonAsync("/api/campaigns",
            new SaveCampaignRequest("Bugün", CampaignKind.General, DiscountType.Percentage, 10, turkeyToday, turkeyToday, null, null, true), Json));
        Assert.Equal(CampaignStatus.Active, campaign.Status);
    }
}
