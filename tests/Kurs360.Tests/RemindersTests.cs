using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kurs360.Api.Contracts;
using Kurs360.Api.Messaging;
using Kurs360.Domain.Entities;
using Kurs360.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kurs360.Tests;

public class PhoneNumberTests
{
    [Theory]
    [InlineData("0555 111 22 33", "905551112233")]
    [InlineData("+90 (555) 111-22-33", "905551112233")]
    [InlineData("5551112233", "905551112233")]
    [InlineData("905551112233", "905551112233")]
    [InlineData("0212 555 11 22", null)]   // sabit hat
    [InlineData("12345", null)]
    [InlineData(null, null)]
    public void Turkish_mobile_numbers_are_normalized_for_whatsapp(string? input, string? expected) =>
        Assert.Equal(expected, PhoneNumbers.ToWhatsAppNumber(input));
}

public class RemindersTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private static DateOnly Today => Kurs360.Api.LocalClock.LocalToday(TimeProvider.System);

    private static async Task<T> Read<T>(HttpResponseMessage res)
    {
        Assert.True(res.IsSuccessStatusCode, $"{(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        return (await res.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private sealed record Ctx(HttpClient Admin, Guid InstitutionId, Guid InstallmentId, Guid SessionId, Guid SecondStudentInstallmentId);

    /// <summary>İki öğrencili bir kurs: Deniz (veli telefonu geçerli), Ece (telefon yok). Biri için gelecek bir ders planlı.</summary>
    private async Task<Ctx> SetupAsync(string tag, bool whatsAppEnabled = true)
    {
        var admin = factory.CreateClient();
        var auth = await Read<AuthResponse>(await admin.PostAsJsonAsync("/api/auth/register-institution",
            new RegisterInstitutionRequest("WA Kurs", "Ayşe", $"wa-{tag}@test.local", "Sifre1234!")));
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        if (whatsAppEnabled)
        {
            var s = await admin.GetFromJsonAsync<InstitutionSettingsDto>("/api/institution/settings", Json);
            await Read<InstitutionSettingsDto>(await admin.PutAsJsonAsync("/api/institution/settings", s! with { WhatsAppNotificationsEnabled = true }, Json));
        }
        var type = (await admin.GetFromJsonAsync<List<CourseTypeDto>>("/api/course-types"))![0];
        var course = await Read<CourseDto>(await admin.PostAsJsonAsync("/api/courses",
            new SaveCourseRequest("İngilizce", type.Id, LessonKind.Group, 4800m, 10, new DateOnly(2026, 1, 1), null), Json));
        var room = await Read<ClassroomDto>(await admin.PostAsJsonAsync("/api/classrooms", new SaveClassroomRequest("Sınıf 1", 12)));
        var teacher = await Read<InstructorDto>(await admin.PostAsJsonAsync("/api/instructors", new SaveInstructorRequest("Elif", null, null)));

        var g1 = await Read<GuardianDto>(await admin.PostAsJsonAsync("/api/guardians", new SaveGuardianRequest("Selin Hanım", "0555 111 22 33", null)));
        var g2 = await Read<GuardianDto>(await admin.PostAsJsonAsync("/api/guardians", new SaveGuardianRequest("Telefonsuz Veli", "0212 000 00 00", null)));
        var deniz = await Read<StudentDto>(await admin.PostAsJsonAsync("/api/students", new SaveStudentRequest("Deniz", null, null, g1.Id)));
        var ece = await Read<StudentDto>(await admin.PostAsJsonAsync("/api/students", new SaveStudentRequest("Ece", null, null, g2.Id)));
        var e1 = await Read<EnrollmentDto>(await admin.PostAsJsonAsync("/api/enrollments", new EnrollRequest(deniz.Id, course.Id, null, 2, Today.AddDays(-3)), Json));
        var e2 = await Read<EnrollmentDto>(await admin.PostAsJsonAsync("/api/enrollments", new EnrollRequest(ece.Id, course.Id, null, 1, Today.AddDays(-3)), Json));

        var start = DateTime.UtcNow.Date.AddDays(2).AddHours(10);
        var sessions = await Read<List<SessionDto>>(await admin.PostAsJsonAsync("/api/sessions", new CreateSessionsRequest(course.Id, teacher.Id, room.Id, start, 90, null), Json));
        factory.WhatsApp.Sent.Clear();
        factory.WhatsApp.IsConfigured = true;
        factory.WhatsApp.Succeeds = true;
        return new Ctx(admin, auth.InstitutionId, e1.Installments[0].Id, sessions[0].Id, e2.Installments[0].Id);
    }

    private static Task<HttpResponseMessage> Remind(Ctx c, string path) => c.Admin.PostAsync(path, null);

    [Fact]
    public async Task Payment_reminder_sends_template_to_guardian_and_logs_it()
    {
        var c = await SetupAsync("pay");
        var res = await Read<ReminderResultDto>(await Remind(c, $"/api/installments/{c.InstallmentId}/whatsapp-reminder"));
        Assert.Equal(new ReminderResultDto(1, 0, 0, null), res);

        var sent = Assert.Single(factory.WhatsApp.Sent);
        Assert.Equal("905551112233", sent.To);
        Assert.Equal("odeme_hatirlatma", sent.Template);
        Assert.Equal(["Selin Hanım", "Deniz", "İngilizce", "2.400,00 ₺", Today.AddDays(-3).ToString("dd.MM.yyyy")], sent.Parameters.Select(p => p.Replace(' ', ' ')).ToArray());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Kurs360DbContext>();
        var log = await db.WhatsAppMessages.IgnoreQueryFilters().SingleAsync(m => m.InstallmentId == c.InstallmentId);
        Assert.Equal(MessageStatus.Sent, log.Status);
        Assert.Equal("wamid.TEST", log.ProviderMessageId);
        Assert.Equal(c.InstitutionId, log.InstitutionId);
    }

    [Fact]
    public async Task Payment_reminder_is_not_repeated_within_a_day_and_failures_do_not_block_retry()
    {
        var c = await SetupAsync("cool");
        factory.WhatsApp.Succeeds = false;
        var failed = await Remind(c, $"/api/installments/{c.InstallmentId}/whatsapp-reminder");
        Assert.Equal(HttpStatusCode.BadGateway, failed.StatusCode);
        Assert.Contains("Şablon onaylı değil.", await failed.Content.ReadAsStringAsync());

        factory.WhatsApp.Succeeds = true;
        await Read<ReminderResultDto>(await Remind(c, $"/api/installments/{c.InstallmentId}/whatsapp-reminder"));
        var again = await Remind(c, $"/api/installments/{c.InstallmentId}/whatsapp-reminder");
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(2, factory.WhatsApp.Sent.Count); // başarısız deneme + başarılı gönderim
    }

    [Fact]
    public async Task Reminders_are_blocked_without_setting_configuration_phone_or_when_already_paid()
    {
        var off = await SetupAsync("off", whatsAppEnabled: false);
        Assert.Equal(HttpStatusCode.Forbidden, (await Remind(off, $"/api/installments/{off.InstallmentId}/whatsapp-reminder")).StatusCode);

        var c = await SetupAsync("guard");
        factory.WhatsApp.IsConfigured = false;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Remind(c, $"/api/installments/{c.InstallmentId}/whatsapp-reminder")).StatusCode);
        factory.WhatsApp.IsConfigured = true;

        Assert.Equal(HttpStatusCode.BadRequest, (await Remind(c, $"/api/installments/{c.SecondStudentInstallmentId}/whatsapp-reminder")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Remind(c, $"/api/installments/{Guid.NewGuid()}/whatsapp-reminder")).StatusCode);

        await Read<PaymentDto>(await c.Admin.PostAsJsonAsync($"/api/installments/{c.InstallmentId}/payments", new PayRequest(2400m, PaymentMethod.Cash), Json));
        Assert.Equal(HttpStatusCode.Conflict, (await Remind(c, $"/api/installments/{c.InstallmentId}/whatsapp-reminder")).StatusCode);
        Assert.Empty(factory.WhatsApp.Sent);
    }

    [Fact]
    public async Task Lesson_reminder_messages_each_guardian_once_and_skips_numbers_without_mobile()
    {
        var c = await SetupAsync("lesson");
        var first = await Read<ReminderResultDto>(await Remind(c, $"/api/sessions/{c.SessionId}/whatsapp-reminder"));
        Assert.Equal(new ReminderResultDto(1, 0, 1, null), first); // Deniz gitti, Ece'nin sabit hattı atlandı
        var msg = Assert.Single(factory.WhatsApp.Sent);
        Assert.Equal("ders_hatirlatma", msg.Template);
        Assert.Equal("Sınıf 1", msg.Parameters[4]);

        var second = await Read<ReminderResultDto>(await Remind(c, $"/api/sessions/{c.SessionId}/whatsapp-reminder"));
        Assert.Equal(new ReminderResultDto(0, 0, 2, null), second);
        Assert.Single(factory.WhatsApp.Sent);
    }

    [Fact]
    public async Task Cancelled_sessions_get_no_reminder_and_parents_cannot_trigger_any()
    {
        var c = await SetupAsync("cancel");
        await Read<SessionDto>(await c.Admin.PostAsync($"/api/sessions/{c.SessionId}/cancel", null));
        Assert.Equal(HttpStatusCode.Conflict, (await Remind(c, $"/api/sessions/{c.SessionId}/whatsapp-reminder")).StatusCode);

        var anon = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsync($"/api/installments/{c.InstallmentId}/whatsapp-reminder", null)).StatusCode);
        Assert.Empty(factory.WhatsApp.Sent);
    }
}
