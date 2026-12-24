using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kurs360.Api.Contracts;
using Kurs360.Domain.Entities;

namespace Kurs360.Tests;

public class AccountsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private static DateOnly Today => Kurs360.Api.LocalClock.LocalToday(TimeProvider.System);

    private static async Task<T> Read<T>(HttpResponseMessage res)
    {
        Assert.True(res.IsSuccessStatusCode, $"{(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        return (await res.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private async Task<HttpClient> RegisterAsync(string tag)
    {
        var c = factory.CreateClient();
        var auth = await Read<AuthResponse>(await c.PostAsJsonAsync("/api/auth/register-institution",
            new RegisterInstitutionRequest("Hesap Kurs", "Ayşe", $"acc-{tag}@test.local", "Sifre1234!")));
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return c;
    }

    [Fact]
    public async Task Staff_creates_a_guardian_login_that_sees_only_their_child_and_hasAccount_flips()
    {
        var admin = await RegisterAsync("guardian");
        var type = (await admin.GetFromJsonAsync<List<CourseTypeDto>>("/api/course-types"))![0];
        var course = await Read<CourseDto>(await admin.PostAsJsonAsync("/api/courses", new SaveCourseRequest("Piyano", type.Id, LessonKind.Individual, 3000m, 5, Today, null), Json));
        var g = await Read<GuardianDto>(await admin.PostAsJsonAsync("/api/guardians", new SaveGuardianRequest("Selin Hanım", "0555 111 22 33", null)));
        var mine = await Read<StudentDto>(await admin.PostAsJsonAsync("/api/students", new SaveStudentRequest("Deniz", null, null, g.Id)));
        var other = await Read<StudentDto>(await admin.PostAsJsonAsync("/api/students", new SaveStudentRequest("Başkası", null, null, null)));
        await Read<EnrollmentDto>(await admin.PostAsJsonAsync("/api/enrollments", new EnrollRequest(mine.Id, course.Id, null, 2, Today), Json));
        await Read<EnrollmentDto>(await admin.PostAsJsonAsync("/api/enrollments", new EnrollRequest(other.Id, course.Id, null, 2, Today), Json));
        Assert.False((await admin.GetFromJsonAsync<List<GuardianDto>>("/api/guardians", Json))![0].HasAccount);

        var account = await Read<AccountDto>(await admin.PostAsJsonAsync($"/api/guardians/{g.Id}/account", new CreateAccountRequest(" Veli@Test.Local ", "Veli12345"), Json));
        Assert.Equal(("veli@test.local", "Guardian"), (account.Email, account.Role));
        Assert.True((await admin.GetFromJsonAsync<List<GuardianDto>>("/api/guardians", Json))![0].HasAccount);

        var parent = factory.CreateClient();
        var login = await Read<AuthResponse>(await parent.PostAsJsonAsync("/api/auth/login", new LoginRequest("veli@test.local", "Veli12345")));
        parent.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        var items = (await parent.GetFromJsonAsync<List<MyInstallmentDto>>("/api/me/installments", Json))!;
        Assert.All(items, i => Assert.Equal("Deniz", i.StudentName));
        Assert.Equal(2, items.Count);
    }

    [Fact]
    public async Task Duplicate_account_email_and_weak_password_are_rejected_and_students_get_their_own_login()
    {
        var admin = await RegisterAsync("rules");
        var g = await Read<GuardianDto>(await admin.PostAsJsonAsync("/api/guardians", new SaveGuardianRequest("Veli", "05551112233", null)));
        var s = await Read<StudentDto>(await admin.PostAsJsonAsync("/api/students", new SaveStudentRequest("Ece", null, null, g.Id)));

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/guardians/{g.Id}/account", new CreateAccountRequest("a@b.co", "kisa"), Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/guardians/{g.Id}/account", new CreateAccountRequest("gecersiz", "Veli12345"), Json)).StatusCode);
        await Read<AccountDto>(await admin.PostAsJsonAsync($"/api/guardians/{g.Id}/account", new CreateAccountRequest("rules-veli@test.local", "Veli12345"), Json));
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync($"/api/guardians/{g.Id}/account", new CreateAccountRequest("baska@test.local", "Veli12345"), Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync($"/api/students/{s.Id}/account", new CreateAccountRequest("rules-veli@test.local", "Veli12345"), Json)).StatusCode);

        var acc = await Read<AccountDto>(await admin.PostAsJsonAsync($"/api/students/{s.Id}/account", new CreateAccountRequest("rules-ece@test.local", "Ece123456"), Json));
        Assert.Equal("Student", acc.Role);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsJsonAsync($"/api/students/{Guid.NewGuid()}/account", new CreateAccountRequest("x@y.zz", "Ece123456"), Json)).StatusCode);
    }

    [Fact]
    public async Task Parents_cannot_create_accounts()
    {
        var admin = await RegisterAsync("noparent");
        var g = await Read<GuardianDto>(await admin.PostAsJsonAsync("/api/guardians", new SaveGuardianRequest("Veli", "05551112233", null)));
        await Read<AccountDto>(await admin.PostAsJsonAsync($"/api/guardians/{g.Id}/account", new CreateAccountRequest("np@test.local", "Veli12345"), Json));
        var parent = factory.CreateClient();
        var login = await Read<AuthResponse>(await parent.PostAsJsonAsync("/api/auth/login", new LoginRequest("np@test.local", "Veli12345")));
        parent.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        Assert.Equal(HttpStatusCode.Forbidden, (await parent.PostAsJsonAsync($"/api/guardians/{g.Id}/account", new CreateAccountRequest("x@y.zz", "Veli12345"), Json)).StatusCode);
    }
}
