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
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kurs360.Tests;

public class CampaignDomainTests
{
    private static readonly DateOnly Today = new(2026, 12, 22);

    private static Campaign Make(DateOnly start, DateOnly? end = null, int? max = null, bool enabled = true) => new()
    {
        Name = "Test", DiscountType = DiscountType.Percentage, Value = 10, StartDate = start, EndDate = end, MaxUses = max, IsEnabled = enabled
    };

    [Fact]
    public void Status_follows_dates_switch_and_usage()
    {
        Assert.Equal(CampaignStatus.Active, Make(Today.AddDays(-1), Today.AddDays(5)).GetStatus(Today, 0));
        Assert.Equal(CampaignStatus.Planned, Make(Today.AddDays(1)).GetStatus(Today, 0));
        Assert.Equal(CampaignStatus.Ended, Make(Today.AddDays(-9), Today.AddDays(-1)).GetStatus(Today, 0));
        Assert.Equal(CampaignStatus.Disabled, Make(Today.AddDays(-1), enabled: false).GetStatus(Today, 0));
        Assert.Equal(CampaignStatus.Exhausted, Make(Today.AddDays(-1), max: 3).GetStatus(Today, 3));
        Assert.Equal(CampaignStatus.Active, Make(Today.AddDays(-1), max: 3).GetStatus(Today, 2));
    }

    [Theory]
    [InlineData(10, 1, 15)]   // %10 doluluk: çok boş, derin indirim
    [InlineData(10, 5, 10)]   // %50 doluluk
    public void Suggests_when_many_seats_are_free(int capacity, int enrolled, int expectedPercent)
    {
        var course = new Course { Name = "Almanca A1", Capacity = capacity, StartDate = Today };
        var s = EmptySeatAdvisor.Suggest(course, enrolled, Today, false);
        Assert.NotNull(s);
        Assert.Equal(expectedPercent, s!.SuggestedPercent);
        Assert.Equal(capacity - enrolled, s.FreeSeats);
    }

    [Fact]
    public void No_suggestion_when_full_enough_few_seats_ended_or_already_discounted()
    {
        var course = new Course { Name = "Piyano", Capacity = 10, StartDate = Today };
        Assert.Null(EmptySeatAdvisor.Suggest(course, 7, Today, false));   // %70 dolu
        Assert.Null(EmptySeatAdvisor.Suggest(new Course { Name = "K", Capacity = 4, StartDate = Today }, 2, Today, false)); // 2 boş yer
        Assert.Null(EmptySeatAdvisor.Suggest(course, 2, Today, true));    // zaten kampanya var
        course.EndDate = Today.AddDays(-1);
        Assert.Null(EmptySeatAdvisor.Suggest(course, 2, Today, false));   // bitmiş kurs
        Assert.Null(EmptySeatAdvisor.Suggest(new Course { Name = "Sınırsız", Capacity = 0, StartDate = Today }, 0, Today, false));
    }
}

public class CampaignsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private static DateOnly Today => Kurs360.Api.LocalClock.LocalToday(TimeProvider.System);

    private sealed record Ctx(HttpClient Client, AuthResponse Admin, CourseTypeDto Type);

    private static async Task<T> Read<T>(HttpResponseMessage res)
    {
        Assert.True(res.IsSuccessStatusCode, $"{(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        return (await res.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private async Task<Ctx> RegisterAsync(string email)
    {
        var client = factory.CreateClient();
        var admin = await Read<AuthResponse>(await client.PostAsJsonAsync("/api/auth/register-institution",
            new RegisterInstitutionRequest("Kampanya Kurs", "Ayşe", email, "Sifre1234!")));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", admin.Token);
        return new Ctx(client, admin, (await client.GetFromJsonAsync<List<CourseTypeDto>>("/api/course-types"))![0]);
    }

    private static async Task<CourseDto> CourseAsync(Ctx c, string name, decimal price = 10000m, int capacity = 10) =>
        await Read<CourseDto>(await c.Client.PostAsJsonAsync("/api/courses",
            new SaveCourseRequest(name, c.Type.Id, LessonKind.Group, price, capacity, new DateOnly(2026, 1, 1), null), Json));

    private static async Task<StudentDto> StudentAsync(Ctx c, string name, Guid? guardianId = null) =>
        await Read<StudentDto>(await c.Client.PostAsJsonAsync("/api/students", new SaveStudentRequest(name, null, null, guardianId)));

    private static SaveCampaignRequest Request(string name, decimal value = 15, DateOnly? start = null, DateOnly? end = null,
        List<Guid>? courses = null, int? max = null, bool enabled = true, DiscountType type = DiscountType.Percentage, CampaignKind kind = CampaignKind.Sibling) =>
        new(name, kind, type, value, start ?? Today.AddDays(-1), end ?? Today.AddDays(30), courses, max, enabled);

    private static async Task<CampaignDto> CreateAsync(Ctx c, SaveCampaignRequest r) =>
        await Read<CampaignDto>(await c.Client.PostAsJsonAsync("/api/campaigns", r, Json));

    private static Task<HttpResponseMessage> EnrollAsync(Ctx c, StudentDto s, CourseDto course, Guid? campaignId, int count = 2) =>
        c.Client.PostAsJsonAsync("/api/enrollments", new EnrollRequest(s.Id, course.Id, campaignId, count, Today.AddDays(5)), Json);

    private async Task<HttpClient> LoginAsAsync(Ctx c, UserRole role, string email, Guid? guardianId = null)
    {
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Kurs360DbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>();
            var u = new AppUser { InstitutionId = c.Admin.InstitutionId, Email = email, FullName = role.ToString(), Role = role, GuardianId = guardianId };
            u.PasswordHash = hasher.HashPassword(u, "Sifre1234!");
            db.Users.Add(u);
            await db.SaveChangesAsync();
        }
        var client = factory.CreateClient();
        var login = await Read<AuthResponse>(await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "Sifre1234!")));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        return client;
    }

    [Fact]
    public async Task Create_validates_and_reports_status()
    {
        var c = await RegisterAsync("camp1@test.local");
        var course = await CourseAsync(c, "İngilizce");

        Assert.Equal(HttpStatusCode.BadRequest, (await c.Client.PostAsJsonAsync("/api/campaigns", Request("Yüzde 120", 120), Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.Client.PostAsJsonAsync("/api/campaigns", Request("Eksi tutar", -5, type: DiscountType.FixedAmount), Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.Client.PostAsJsonAsync("/api/campaigns", Request("Ters tarih", start: Today, end: Today.AddDays(-2)), Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.Client.PostAsJsonAsync("/api/campaigns", Request("Hayalet kurs", courses: [Guid.NewGuid()]), Json)).StatusCode);

        var active = await CreateAsync(c, Request("Kardeş indirimi", courses: [course.Id]));
        var planned = await CreateAsync(c, Request("Yaz okulu", 20, Today.AddDays(30), Today.AddDays(60), kind: CampaignKind.EarlyBird));
        Assert.Equal(CampaignStatus.Active, active.Status);
        Assert.Equal(CampaignStatus.Planned, planned.Status);

        var onlyActive = await c.Client.GetFromJsonAsync<List<CampaignDto>>("/api/campaigns?status=Active", Json);
        Assert.Equal(["Kardeş indirimi"], onlyActive!.Select(x => x.Name));

        var disabled = await Read<CampaignDto>(await c.Client.PutAsJsonAsync($"/api/campaigns/{active.Id}", Request("Kardeş indirimi", courses: [course.Id], enabled: false), Json));
        Assert.Equal(CampaignStatus.Disabled, disabled.Status);
    }

    [Fact]
    public async Task Applicable_lists_only_active_campaigns_for_the_course_and_staff_cannot_write()
    {
        var c = await RegisterAsync("camp2@test.local");
        var english = await CourseAsync(c, "İngilizce");
        var piano = await CourseAsync(c, "Piyano");
        await CreateAsync(c, Request("Genel", 5));
        await CreateAsync(c, Request("Sadece piyano", 10, courses: [piano.Id]));
        await CreateAsync(c, Request("Kapalı", 30, enabled: false));

        var forEnglish = await c.Client.GetFromJsonAsync<List<CampaignDto>>($"/api/campaigns/applicable?courseId={english.Id}", Json);
        Assert.Equal(["Genel"], forEnglish!.Select(x => x.Name));
        var forPiano = await c.Client.GetFromJsonAsync<List<CampaignDto>>($"/api/campaigns/applicable?courseId={piano.Id}", Json);
        Assert.Equal(["Genel", "Sadece piyano"], forPiano!.Select(x => x.Name).Order());

        var staff = await LoginAsAsync(c, UserRole.Staff, "staff-camp2@test.local");
        Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync("/api/campaigns")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.PostAsJsonAsync("/api/campaigns", Request("Yetkisiz"), Json)).StatusCode);
    }

    [Fact]
    public async Task Report_sums_revenue_discount_and_collection_and_ignores_cancelled_enrollments()
    {
        var c = await RegisterAsync("camp3@test.local");
        var course = await CourseAsync(c, "LGS", 10000m, capacity: 20);
        var camp = await CreateAsync(c, Request("Kardeş indirimi", 15));

        var e1 = await Read<EnrollmentDto>(await EnrollAsync(c, await StudentAsync(c, "Ada"), course, camp.Id));
        var e2 = await Read<EnrollmentDto>(await EnrollAsync(c, await StudentAsync(c, "Can"), course, camp.Id));
        await Read<PaymentDto>(await c.Client.PostAsJsonAsync($"/api/installments/{e1.Installments[0].Id}/payments", new PayRequest(2000m, PaymentMethod.Cash), Json));

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Kurs360DbContext>();
            (await db.Enrollments.IgnoreQueryFilters().FirstAsync(e => e.Id == e2.Id)).Status = EnrollmentStatus.Cancelled;
            await db.SaveChangesAsync();
        }

        var report = (await c.Client.GetFromJsonAsync<List<CampaignReportDto>>("/api/campaigns/report", Json))!.Single();
        Assert.Equal(2, report.UsedCount);          // kullanım hakkı iptal edileni de sayar
        Assert.Equal(1, report.EnrollmentCount);
        Assert.Equal(10000m, report.ListRevenue);
        Assert.Equal(1500m, report.DiscountGiven);
        Assert.Equal(8500m, report.NetRevenue);
        Assert.Equal(2000m, report.Collected);
        Assert.Equal(15m, report.AverageDiscountPercent);
    }

    [Fact]
    public async Task Max_uses_exhausts_campaign_and_blocks_next_enrollment()
    {
        var c = await RegisterAsync("camp4@test.local");
        var course = await CourseAsync(c, "Resim", capacity: 20);
        var camp = await CreateAsync(c, Request("İlk iki kayıt", 10, max: 2));

        await Read<EnrollmentDto>(await EnrollAsync(c, await StudentAsync(c, "Bir"), course, camp.Id));
        await Read<EnrollmentDto>(await EnrollAsync(c, await StudentAsync(c, "İki"), course, camp.Id));
        Assert.Equal(HttpStatusCode.Conflict, (await EnrollAsync(c, await StudentAsync(c, "Üç"), course, camp.Id)).StatusCode);

        var after = (await c.Client.GetFromJsonAsync<List<CampaignDto>>("/api/campaigns", Json))!.Single();
        Assert.Equal(CampaignStatus.Exhausted, after.Status);
        Assert.Equal(2, after.UsedCount);
        Assert.Empty((await c.Client.GetFromJsonAsync<List<CampaignDto>>($"/api/campaigns/applicable?courseId={course.Id}", Json))!);
    }

    [Fact]
    public async Task Suggestions_target_empty_courses_without_campaign_and_respect_setting()
    {
        var c = await RegisterAsync("camp5@test.local");
        var empty = await CourseAsync(c, "Almanca A1", capacity: 10);
        var full = await CourseAsync(c, "Dolu kurs", capacity: 4);
        var covered = await CourseAsync(c, "Kampanyalı", capacity: 10);
        for (var i = 0; i < 4; i++) await Read<EnrollmentDto>(await EnrollAsync(c, await StudentAsync(c, $"Öğrenci{i}"), full, null, 1));
        await CreateAsync(c, Request("Kampanyalı kurs indirimi", courses: [covered.Id]));

        var list = (await c.Client.GetFromJsonAsync<List<CampaignSuggestionDto>>("/api/campaigns/suggestions", Json))!;
        var s = Assert.Single(list);
        Assert.Equal(empty.Id, s.CourseId);
        Assert.Equal(10, s.FreeSeats);
        Assert.Equal(15m, s.SuggestedPercent);

        (await c.Client.PutAsJsonAsync("/api/institution/settings", new InstitutionSettingsDto(true, false, false, false))).EnsureSuccessStatusCode();
        Assert.Empty((await c.Client.GetFromJsonAsync<List<CampaignSuggestionDto>>("/api/campaigns/suggestions", Json))!);
    }

    [Fact]
    public async Task Dashboard_summarizes_today_overdue_occupancy_and_campaigns()
    {
        var c = await RegisterAsync("camp6@test.local");
        var course = await CourseAsync(c, "İngilizce B1", 6000m, capacity: 4);
        var room = await Read<ClassroomDto>(await c.Client.PostAsJsonAsync("/api/classrooms", new SaveClassroomRequest("Sınıf 2", 12)));
        var teacher = await Read<InstructorDto>(await c.Client.PostAsJsonAsync("/api/instructors", new SaveInstructorRequest("Elif Kaya", null, null)));
        var camp = await CreateAsync(c, Request("Kardeş indirimi", 15));

        var start = Today.ToDateTime(new TimeOnly(9, 30));
        var morning = await Read<List<SessionDto>>(await c.Client.PostAsJsonAsync("/api/sessions",
            new CreateSessionsRequest(course.Id, teacher.Id, room.Id, start, 90, null), Json));
        var cancelledSlot = await Read<List<SessionDto>>(await c.Client.PostAsJsonAsync("/api/sessions",
            new CreateSessionsRequest(course.Id, teacher.Id, room.Id, start.AddHours(5), 60, null), Json));
        (await c.Client.PostAsync($"/api/sessions/{cancelledSlot[0].Id}/cancel", null)).EnsureSuccessStatusCode();

        await Read<EnrollmentDto>(await c.Client.PostAsJsonAsync("/api/enrollments", new EnrollRequest((await StudentAsync(c, "Deniz")).Id, course.Id, camp.Id, 1, Today.AddDays(-12)), Json));
        await Read<EnrollmentDto>(await EnrollAsync(c, await StudentAsync(c, "Ece"), course, null, 2));

        var d = (await c.Client.GetFromJsonAsync<DashboardDto>($"/api/dashboard?date={Today:yyyy-MM-dd}", Json))!;
        Assert.Equal(1, d.TodaySessionCount);
        Assert.Equal(2, d.TodaySessions.Count);   // iptal edilen de listede, durumuyla
        Assert.Equal("İngilizce B1", d.TodaySessions[0].CourseName);
        Assert.Equal(2, d.TodaySessions[0].Enrolled);
        Assert.Equal(4, d.TodaySessions[0].Capacity);
        Assert.Equal(1, d.OverdueCount);
        Assert.Equal(5100m, d.OverdueAmount);     // 6000 - %15
        Assert.Equal("Deniz", d.TopOverdue[0].StudentName);
        Assert.Equal(50, d.OccupancyPercent);
        Assert.Equal(["Kardeş indirimi"], d.ActiveCampaigns.Select(x => x.Name));
        Assert.Equal(1, d.ActiveCampaigns[0].UsedCount);
        Assert.Equal(morning[0].Id, d.TodaySessions[0].Id);
    }

    [Fact]
    public async Task Guardian_sees_active_campaigns_but_not_staff_dashboard_and_institutions_are_isolated()
    {
        var a = await RegisterAsync("camp7a@test.local");
        var b = await RegisterAsync("camp7b@test.local");
        await CreateAsync(a, Request("Kardeş indirimi", 15));
        await CreateAsync(a, Request("Kapalı kampanya", 50, enabled: false));
        await CreateAsync(b, Request("Başka kurumun kampanyası", 40));

        var guardian = await LoginAsAsync(a, UserRole.Guardian, "veli-camp7@test.local", Guid.NewGuid());
        var mine = (await guardian.GetFromJsonAsync<List<CampaignBriefDto>>("/api/me/campaigns", Json))!;
        Assert.Equal(["Kardeş indirimi"], mine.Select(x => x.Name));

        Assert.Equal(HttpStatusCode.Forbidden, (await guardian.GetAsync("/api/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await guardian.GetAsync("/api/campaigns")).StatusCode);

        var bList = (await b.Client.GetFromJsonAsync<List<CampaignDto>>("/api/campaigns", Json))!;
        Assert.Equal(["Başka kurumun kampanyası"], bList.Select(x => x.Name));
    }
}
