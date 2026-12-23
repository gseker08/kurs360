using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kurs360.Api.Contracts;
using Kurs360.Api.Payments;
using Kurs360.Domain.Entities;
using Kurs360.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kurs360.Tests;

public class OnlinePaymentsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private static DateOnly Today => Kurs360.Api.LocalClock.LocalToday(TimeProvider.System);

    private static async Task<T> Read<T>(HttpResponseMessage res)
    {
        Assert.True(res.IsSuccessStatusCode, $"{(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        return (await res.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private sealed record Setup(HttpClient Parent, HttpClient Admin, Guid InstallmentId, Guid InstitutionId);

    /// <summary>Kurum + veli + öğrenci + 2 taksitli kayıt kurar; veli olarak giriş yapar.</summary>
    private async Task<Setup> SetupAsync(string tag, bool onlineEnabled = true)
    {
        var admin = factory.CreateClient();
        var auth = await Read<AuthResponse>(await admin.PostAsJsonAsync("/api/auth/register-institution",
            new RegisterInstitutionRequest("Online Kurs", "Ayşe", $"op-{tag}@test.local", "Sifre1234!")));
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        if (onlineEnabled)
        {
            var s = await admin.GetFromJsonAsync<InstitutionSettingsDto>("/api/institution/settings", Json);
            await Read<InstitutionSettingsDto>(await admin.PutAsJsonAsync("/api/institution/settings", s! with { OnlinePaymentEnabled = true }, Json));
        }

        var type = (await admin.GetFromJsonAsync<List<CourseTypeDto>>("/api/course-types"))![0];
        var course = await Read<CourseDto>(await admin.PostAsJsonAsync("/api/courses",
            new SaveCourseRequest("İngilizce", type.Id, LessonKind.Group, 4800m, 10, new DateOnly(2026, 1, 1), null), Json));

        Guid guardianId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Kurs360DbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>();
            var g = new Guardian { InstitutionId = auth.InstitutionId, FullName = "Selin Hanım Yılmaz", Phone = "0555 000 11 22" };
            var u = new AppUser { InstitutionId = auth.InstitutionId, Email = $"veli-{tag}@test.local", FullName = g.FullName, Role = UserRole.Guardian, GuardianId = g.Id };
            u.PasswordHash = hasher.HashPassword(u, "Veli1234!");
            db.AddRange(g, u);
            await db.SaveChangesAsync();
            guardianId = g.Id;
        }
        var student = await Read<StudentDto>(await admin.PostAsJsonAsync("/api/students", new SaveStudentRequest("Deniz", null, null, guardianId)));
        var enrollment = await Read<EnrollmentDto>(await admin.PostAsJsonAsync("/api/enrollments",
            new EnrollRequest(student.Id, course.Id, null, 2, Today.AddDays(-3)), Json));

        var parent = factory.CreateClient();
        var login = await Read<AuthResponse>(await parent.PostAsJsonAsync("/api/auth/login", new LoginRequest($"veli-{tag}@test.local", "Veli1234!")));
        parent.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        return new Setup(parent, admin, enrollment.Installments[0].Id, auth.InstitutionId);
    }

    private async Task<StartOnlinePaymentResponse> StartAsync(Setup s) =>
        await Read<StartOnlinePaymentResponse>(await s.Parent.PostAsync($"/api/installments/{s.InstallmentId}/online-payment", null));

    private static string TokenOf(StartOnlinePaymentResponse r) => r.PaymentPageUrl[(r.PaymentPageUrl.LastIndexOf('/') + 1)..];

    private Task<HttpResponseMessage> CallbackAsync(string token) =>
        factory.CreateClient().PostAsync("/api/online-payments/callback", new FormUrlEncodedContent([new("token", token)]));

    private async Task<InstallmentDto> InstallmentAsync(Setup s) =>
        (await s.Parent.GetFromJsonAsync<List<MyInstallmentDto>>("/api/me/installments", Json))!.Single(i => i.Installment.Id == s.InstallmentId).Installment;

    [Fact]
    public async Task Start_returns_payment_page_for_remaining_amount_with_buyer_details()
    {
        var s = await SetupAsync("start");
        var res = await StartAsync(s);
        Assert.Equal(2400m, res.Amount);
        Assert.StartsWith("https://pay.test/", res.PaymentPageUrl);
        var req = factory.Gateway.LastRequest!;
        Assert.Equal(res.AttemptId.ToString(), req.ConversationId);
        Assert.Equal("Selin Hanım", req.Buyer.FirstName);
        Assert.Equal("Yılmaz", req.Buyer.LastName);
        Assert.Equal("+905550001122", req.Buyer.Phone);
        Assert.Equal(0m, (await InstallmentAsync(s)).PaidAmount); // callback gelmeden taksit değişmez
    }

    [Fact]
    public async Task Start_is_blocked_when_disabled_unconfigured_or_not_the_parents_installment_or_by_staff()
    {
        var off = await SetupAsync("off", onlineEnabled: false);
        var r = await off.Parent.PostAsync($"/api/installments/{off.InstallmentId}/online-payment", null);
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);

        var s = await SetupAsync("guards");
        var other = await SetupAsync("guards-other");
        Assert.Equal(HttpStatusCode.NotFound, (await other.Parent.PostAsync($"/api/installments/{s.InstallmentId}/online-payment", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await s.Admin.PostAsync($"/api/installments/{s.InstallmentId}/online-payment", null)).StatusCode);

        factory.Gateway.IsConfigured = false;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await s.Parent.PostAsync($"/api/installments/{s.InstallmentId}/online-payment", null)).StatusCode);
        factory.Gateway.IsConfigured = true;
        factory.Gateway.StartSucceeds = false;
        Assert.Equal(HttpStatusCode.BadGateway, (await s.Parent.PostAsync($"/api/installments/{s.InstallmentId}/online-payment", null)).StatusCode);
        factory.Gateway.StartSucceeds = true;
    }

    [Fact]
    public async Task Verified_callback_pays_the_installment_once()
    {
        var s = await SetupAsync("ok");
        var start = await StartAsync(s);
        var token = TokenOf(start);

        var res = await CallbackAsync(token);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Contains("alındı", await res.Content.ReadAsStringAsync());
        var i = await InstallmentAsync(s);
        Assert.Equal(0m, i.Remaining);

        var calls = factory.Gateway.RetrieveCalls;
        await CallbackAsync(token); // aynı callback tekrar gelirse
        Assert.Equal(calls, factory.Gateway.RetrieveCalls);
        Assert.Equal(2400m, (await InstallmentAsync(s)).PaidAmount);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Kurs360DbContext>();
        var payment = await db.Payments.IgnoreQueryFilters().SingleAsync(p => p.InstallmentId == s.InstallmentId);
        Assert.Equal(PaymentMethod.OnlineLink, payment.Method);
        Assert.Equal(2400m, payment.Amount);
        Assert.Equal(s.InstitutionId, payment.InstitutionId);
    }

    [Fact]
    public async Task Failed_or_mismatching_provider_results_do_not_pay()
    {
        var s = await SetupAsync("bad");
        var failed = await StartAsync(s);
        factory.Gateway.OnRetrieve = r => new CheckoutResult(false, 0m, r.ConversationId, "Kart reddedildi");
        var res = await CallbackAsync(TokenOf(failed));
        Assert.Contains("tamamlanamadı", await res.Content.ReadAsStringAsync());
        Assert.Equal(2400m, (await InstallmentAsync(s)).Remaining);

        var wrongAmount = await StartAsync(s);
        factory.Gateway.OnRetrieve = r => new CheckoutResult(true, 1m, r.ConversationId, null);
        await CallbackAsync(TokenOf(wrongAmount));
        Assert.Equal(2400m, (await InstallmentAsync(s)).Remaining);

        var wrongConversation = await StartAsync(s);
        factory.Gateway.OnRetrieve = r => new CheckoutResult(true, r.Amount, "baska", null);
        await CallbackAsync(TokenOf(wrongConversation));
        Assert.Equal(2400m, (await InstallmentAsync(s)).Remaining);
        factory.Gateway.OnRetrieve = null;

        Assert.Equal(HttpStatusCode.NotFound, (await CallbackAsync("bilinmeyen-token")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await CallbackAsync("")).StatusCode);
    }

    [Fact]
    public async Task Paid_installment_cannot_start_online_payment_and_late_cash_does_not_double_charge_balance()
    {
        var s = await SetupAsync("late");
        var start = await StartAsync(s);
        // Callback gelmeden kasada nakit alınır.
        await Read<PaymentDto>(await s.Admin.PostAsJsonAsync($"/api/installments/{s.InstallmentId}/payments", new PayRequest(2400m, PaymentMethod.Cash), Json));
        await CallbackAsync(TokenOf(start));
        var i = await InstallmentAsync(s);
        Assert.Equal(2400m, i.PaidAmount); // fazla tahsilat yazılmaz

        Assert.Equal(HttpStatusCode.Conflict, (await s.Parent.PostAsync($"/api/installments/{s.InstallmentId}/online-payment", null)).StatusCode);
    }
}
