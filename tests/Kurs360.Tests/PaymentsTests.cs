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

public class PaymentDomainTests
{
    private static Installment Open(decimal amount) => new() { Amount = amount, DueDate = new DateOnly(2026, 12, 1), InstitutionId = Guid.NewGuid() };

    [Fact]
    public void Partial_then_full_payment_closes_installment()
    {
        var i = Open(2400m);
        i.Pay(1000m, PaymentMethod.Cash, null, DateTime.UtcNow);
        Assert.Equal(1400m, i.Remaining);
        Assert.False(i.IsPaid);
        i.Pay(1400m, PaymentMethod.CreditCard, null, DateTime.UtcNow);
        Assert.True(i.IsPaid);
        Assert.Equal(2, i.Payments.Count);
    }

    [Fact]
    public void Overpaying_or_non_positive_amounts_are_rejected()
    {
        var i = Open(500m);
        Assert.Throws<InvalidOperationException>(() => i.Pay(500.01m, PaymentMethod.Cash, null, DateTime.UtcNow));
        Assert.Throws<ArgumentOutOfRangeException>(() => i.Pay(0m, PaymentMethod.Cash, null, DateTime.UtcNow));
        Assert.Equal(0m, i.PaidAmount);
    }

    [Theory]
    [InlineData(1, PaymentRisk.Low)]
    [InlineData(2, PaymentRisk.Low)]
    [InlineData(3, PaymentRisk.Medium)]
    [InlineData(9, PaymentRisk.Medium)]
    [InlineData(10, PaymentRisk.High)]
    [InlineData(45, PaymentRisk.High)]
    public void Risk_grows_with_days_overdue(int days, PaymentRisk expected) =>
        Assert.Equal(expected, PaymentRiskScorer.Score(days));

    [Fact]
    public void Campaign_stops_applying_after_max_uses()
    {
        var courseId = Guid.NewGuid();
        var c = new Campaign { Name = "İlk 5 kayıt", DiscountType = DiscountType.Percentage, Value = 10, StartDate = new(2026, 1, 1), MaxUses = 5 };
        var day = new DateOnly(2026, 6, 1);
        Assert.True(c.CanApply(courseId, day, 4));
        Assert.False(c.CanApply(courseId, day, 5));
    }
}

public class PaymentsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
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
            new RegisterInstitutionRequest("Ödeme Kurs", "Ayşe", email, "Sifre1234!")));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", admin.Token);
        var type = (await client.GetFromJsonAsync<List<CourseTypeDto>>("/api/course-types"))![0];
        return new Ctx(client, admin, type);
    }

    private static async Task<CourseDto> CourseAsync(Ctx c, string name, decimal price = 12000m, int capacity = 12) =>
        await Read<CourseDto>(await c.Client.PostAsJsonAsync("/api/courses",
            new SaveCourseRequest(name, c.Type.Id, LessonKind.Group, price, capacity, new DateOnly(2026, 1, 1), null), Json));

    private static async Task<StudentDto> StudentAsync(Ctx c, string name, Guid? guardianId = null, string? guardianPhone = null)
    {
        if (guardianId is null && guardianPhone is not null)
            guardianId = (await Read<GuardianDto>(await c.Client.PostAsJsonAsync("/api/guardians", new SaveGuardianRequest(name + " Velisi", guardianPhone, null)))).Id;
        return await Read<StudentDto>(await c.Client.PostAsJsonAsync("/api/students", new SaveStudentRequest(name, null, null, guardianId)));
    }

    private static Task<HttpResponseMessage> EnrollAsync(Ctx c, StudentDto s, CourseDto course, int count, DateOnly firstDue, Guid? campaignId = null) =>
        c.Client.PostAsJsonAsync("/api/enrollments", new EnrollRequest(s.Id, course.Id, campaignId, count, firstDue), Json);

    private async Task<Campaign> CampaignAsync(Guid institutionId, decimal percent, DateOnly start, DateOnly? end, List<Guid>? courses = null, int? maxUses = null)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Kurs360DbContext>();
        var c = new Campaign
        {
            InstitutionId = institutionId, Name = "Kardeş indirimi", DiscountType = DiscountType.Percentage, Value = percent,
            StartDate = start, EndDate = end, CourseIds = courses ?? [], MaxUses = maxUses
        };
        db.Campaigns.Add(c);
        await db.SaveChangesAsync();
        return c;
    }

    [Fact]
    public async Task Enrollment_applies_campaign_and_splits_net_price()
    {
        var c = await RegisterAsync("pay1@test.local");
        var course = await CourseAsync(c, "İngilizce B1", 10000m);
        var student = await StudentAsync(c, "Deniz");
        var campaign = await CampaignAsync(c.Admin.InstitutionId, 15, Today.AddDays(-1), Today.AddDays(30));

        var e = await Read<EnrollmentDto>(await EnrollAsync(c, student, course, 3, Today.AddDays(7), campaign.Id));
        Assert.Equal(10000m, e.ListPrice);
        Assert.Equal(1500m, e.DiscountAmount);
        Assert.Equal(8500m, e.NetPrice);
        Assert.Equal("Kardeş indirimi", e.CampaignName);
        Assert.Equal(3, e.Installments.Count);
        Assert.Equal(8500m, e.Installments.Sum(i => i.Amount));
    }

    [Fact]
    public async Task Enrollment_rules_duplicate_capacity_and_campaign_validity()
    {
        var c = await RegisterAsync("pay2@test.local");
        var course = await CourseAsync(c, "Piyano", capacity: 1);
        var other = await CourseAsync(c, "Resim");
        var a = await StudentAsync(c, "Ada");
        var b = await StudentAsync(c, "Can");
        var expired = await CampaignAsync(c.Admin.InstitutionId, 10, Today.AddDays(-30), Today.AddDays(-1));
        var forOther = await CampaignAsync(c.Admin.InstitutionId, 10, Today.AddDays(-1), null, [other.Id]);

        Assert.Equal(HttpStatusCode.Conflict, (await EnrollAsync(c, a, course, 2, Today, expired.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await EnrollAsync(c, a, course, 2, Today, forOther.Id)).StatusCode);

        await Read<EnrollmentDto>(await EnrollAsync(c, a, course, 2, Today));
        Assert.Equal(HttpStatusCode.Conflict, (await EnrollAsync(c, a, course, 2, Today)).StatusCode); // aynı öğrenci
        Assert.Equal(HttpStatusCode.Conflict, (await EnrollAsync(c, b, course, 2, Today)).StatusCode); // kontenjan dolu
    }

    [Fact]
    public async Task Payments_reduce_balance_and_reject_overpay_and_double_payment()
    {
        var c = await RegisterAsync("pay3@test.local");
        var course = await CourseAsync(c, "LGS Matematik", 6000m);
        var e = await Read<EnrollmentDto>(await EnrollAsync(c, await StudentAsync(c, "Kerem"), course, 2, Today.AddDays(3)));
        var first = e.Installments[0];

        var part = await Read<PaymentDto>(await c.Client.PostAsJsonAsync($"/api/installments/{first.Id}/payments", new PayRequest(1000m, PaymentMethod.Cash), Json));
        Assert.Equal(2000m, part.Installment.Remaining);

        var over = await c.Client.PostAsJsonAsync($"/api/installments/{first.Id}/payments", new PayRequest(2500m, PaymentMethod.Cash), Json);
        Assert.Equal(HttpStatusCode.BadRequest, over.StatusCode);

        var rest = await Read<PaymentDto>(await c.Client.PostAsJsonAsync($"/api/installments/{first.Id}/payments", new PayRequest(2000m, PaymentMethod.CreditCard), Json));
        Assert.Equal(0m, rest.Installment.Remaining);
        var again = await c.Client.PostAsJsonAsync($"/api/installments/{first.Id}/payments", new PayRequest(1m, PaymentMethod.Cash), Json);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Overdue_list_is_sorted_by_risk_and_skips_paid_and_future()
    {
        var c = await RegisterAsync("pay4@test.local");
        var course = await CourseAsync(c, "İngilizce", 2400m);
        var deniz = await StudentAsync(c, "Deniz", guardianPhone: "5551112233");
        var kerem = await StudentAsync(c, "Kerem");
        var ece = await StudentAsync(c, "Ece");
        var future = await StudentAsync(c, "Gelecek");
        var paid = await StudentAsync(c, "Ödemiş");

        await Read<EnrollmentDto>(await EnrollAsync(c, ece, course, 1, Today.AddDays(-2)));
        await Read<EnrollmentDto>(await EnrollAsync(c, deniz, course, 1, Today.AddDays(-12)));
        await Read<EnrollmentDto>(await EnrollAsync(c, kerem, course, 1, Today.AddDays(-6)));
        await Read<EnrollmentDto>(await EnrollAsync(c, future, course, 1, Today.AddDays(5)));
        var paidEnrollment = await Read<EnrollmentDto>(await EnrollAsync(c, paid, course, 1, Today.AddDays(-20)));
        await Read<PaymentDto>(await c.Client.PostAsJsonAsync($"/api/installments/{paidEnrollment.Installments[0].Id}/payments", new PayRequest(2400m, PaymentMethod.BankTransfer), Json));

        var list = (await c.Client.GetFromJsonAsync<List<OverdueItemDto>>("/api/payments/overdue", Json))!;
        Assert.Equal(["Deniz", "Kerem", "Ece"], list.Select(x => x.StudentName));
        Assert.Equal([PaymentRisk.High, PaymentRisk.Medium, PaymentRisk.Low], list.Select(x => x.Risk));
        Assert.Equal(12, list[0].DaysOverdue);
        Assert.Equal("5551112233", list[0].GuardianPhone);
        Assert.Equal(1, list[0].InstallmentCount);
    }

    [Fact]
    public async Task Summary_reports_month_totals_and_all_time_overdue()
    {
        var c = await RegisterAsync("pay5@test.local");
        var course = await CourseAsync(c, "Almanca", 4000m);
        var due = Today.AddDays(5);
        var e = await Read<EnrollmentDto>(await EnrollAsync(c, await StudentAsync(c, "Selin"), course, 1, due));
        await Read<PaymentDto>(await c.Client.PostAsJsonAsync($"/api/installments/{e.Installments[0].Id}/payments", new PayRequest(1500m, PaymentMethod.Cash), Json));
        await Read<EnrollmentDto>(await EnrollAsync(c, await StudentAsync(c, "Geç"), course, 1, Today.AddDays(-3)));

        var s = (await c.Client.GetFromJsonAsync<PaymentSummaryDto>($"/api/payments/summary?month={due:yyyy-MM}", Json))!;
        var lateInSameMonth = $"{Today.AddDays(-3):yyyy-MM}" == $"{due:yyyy-MM}";
        Assert.Equal(lateInSameMonth ? 8000m : 4000m, s.Expected);
        Assert.Equal(1500m, s.Collected);
        Assert.Equal(2500m, s.Pending);
        Assert.Equal(4000m, s.Overdue);
        Assert.Equal(1, s.OverdueCount);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.Client.GetAsync("/api/payments/summary?month=aralik")).StatusCode);
    }

    [Fact]
    public async Task Guardian_sees_only_own_children_and_no_staff_endpoints_and_other_institutions_are_isolated()
    {
        var c = await RegisterAsync("pay6@test.local");
        var other = await RegisterAsync("pay6b@test.local");
        var course = await CourseAsync(c, "Müzik", 3000m);

        Guid guardianId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Kurs360DbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>();
            var g = new Guardian { InstitutionId = c.Admin.InstitutionId, FullName = "Selin Hanım", Phone = "5550001122" };
            var u = new AppUser { InstitutionId = c.Admin.InstitutionId, Email = "veli-pay6@test.local", FullName = g.FullName, Role = UserRole.Guardian, GuardianId = g.Id };
            u.PasswordHash = hasher.HashPassword(u, "Veli1234!");
            db.AddRange(g, u);
            await db.SaveChangesAsync();
            guardianId = g.Id;
        }
        var mine = await StudentAsync(c, "Deniz", guardianId);
        var stranger = await StudentAsync(c, "Başkası");
        await Read<EnrollmentDto>(await EnrollAsync(c, mine, course, 2, Today.AddDays(-4)));
        await Read<EnrollmentDto>(await EnrollAsync(c, stranger, course, 2, Today.AddDays(-4)));

        var client = factory.CreateClient();
        var login = await Read<AuthResponse>(await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("veli-pay6@test.local", "Veli1234!")));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);

        var items = (await client.GetFromJsonAsync<List<MyInstallmentDto>>("/api/me/installments", Json))!;
        Assert.Equal(2, items.Count);
        Assert.All(items, i => Assert.Equal("Deniz", i.StudentName));
        Assert.True(items[0].Installment.IsOverdue);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/payments/overdue")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"/api/installments/{items[0].Installment.Id}/payments", new PayRequest(10m, PaymentMethod.Cash), Json)).StatusCode);

        Assert.Empty((await other.Client.GetFromJsonAsync<List<OverdueItemDto>>("/api/payments/overdue", Json))!);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.PostAsJsonAsync($"/api/installments/{items[0].Installment.Id}/payments", new PayRequest(10m, PaymentMethod.Cash), Json)).StatusCode);
    }
}
