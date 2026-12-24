using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Kurs360.Api.Contracts;

namespace Kurs360.Tests;

public class PasswordTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Old = "Sifre1234!", New = "YeniSifre1";

    private static async Task<T> Read<T>(HttpResponseMessage res)
    {
        Assert.True(res.IsSuccessStatusCode, $"{(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        return (await res.Content.ReadFromJsonAsync<T>())!;
    }

    private HttpClient Client(string token)
    {
        var c = factory.CreateClient();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c;
    }

    private async Task<HttpClient> RegisterAsync(string tag) =>
        Client((await Read<AuthResponse>(await factory.CreateClient().PostAsJsonAsync("/api/auth/register-institution",
            new RegisterInstitutionRequest("Şifre Kurs", "Ayşe", $"pw-{tag}@test.local", Old)))).Token);

    private Task<HttpResponseMessage> Login(string email, string password) =>
        factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));

    private async Task<HttpClient> LoggedIn(string email, string password) => Client((await Read<AuthResponse>(await Login(email, password))).Token);

    private static async Task<HttpStatusCode> Ping(HttpClient c) => (await c.GetAsync("/api/institution/settings")).StatusCode;

    [Fact]
    public async Task Changing_own_password_keeps_this_device_and_drops_the_others()
    {
        var first = await RegisterAsync("own");
        var second = await LoggedIn("pw-own@test.local", Old);

        var res = await Read<AuthResponse>(await first.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest(Old, New)));
        Assert.Equal(HttpStatusCode.OK, await Ping(Client(res.Token)));
        Assert.Equal(HttpStatusCode.Unauthorized, await Ping(first));
        Assert.Equal(HttpStatusCode.Unauthorized, await Ping(second));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login("pw-own@test.local", Old)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login("pw-own@test.local", New)).StatusCode);
    }

    [Fact]
    public async Task Wrong_current_same_or_weak_password_is_rejected_without_ending_the_session()
    {
        var c = await RegisterAsync("rules");
        foreach (var req in new[] { new ChangePasswordRequest("yanlis", New), new ChangePasswordRequest(Old, Old), new ChangePasswordRequest(Old, "kisa") })
            Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/auth/change-password", req)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, await Ping(c));
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest(Old, New))).StatusCode);
    }

    [Fact]
    public async Task Staff_resets_parents_and_students_but_only_the_admin_resets_staff()
    {
        var admin = await RegisterAsync("reset");
        var s = await Read<StaffDto>(await admin.PostAsJsonAsync("/api/staff", new CreateStaffRequest("Mert", "pw-mert@test.local", Old)));
        var staff = await LoggedIn("pw-mert@test.local", Old);
        var g = await Read<GuardianDto>(await admin.PostAsJsonAsync("/api/guardians", new SaveGuardianRequest("Selin", "05551112233", null)));
        var st = await Read<StudentDto>(await admin.PostAsJsonAsync("/api/students", new SaveStudentRequest("Ece", null, null, g.Id)));
        Assert.Equal(HttpStatusCode.NotFound, (await staff.PostAsJsonAsync($"/api/guardians/{g.Id}/account/reset-password", new ResetPasswordRequest(New))).StatusCode); // hesabı yok
        await Read<AccountDto>(await staff.PostAsJsonAsync($"/api/guardians/{g.Id}/account", new CreateAccountRequest("pw-selin@test.local", Old)));
        await Read<AccountDto>(await staff.PostAsJsonAsync($"/api/students/{st.Id}/account", new CreateAccountRequest("pw-ece@test.local", Old)));

        foreach (var (path, email) in new[] { ($"guardians/{g.Id}", "pw-selin@test.local"), ($"students/{st.Id}", "pw-ece@test.local") })
        {
            var open = await LoggedIn(email, Old);
            Assert.Equal(HttpStatusCode.Forbidden, (await open.PostAsJsonAsync($"/api/{path}/account/reset-password", new ResetPasswordRequest(New))).StatusCode);
            Assert.Equal(email, (await Read<AccountDto>(await staff.PostAsJsonAsync($"/api/{path}/account/reset-password", new ResetPasswordRequest(New)))).Email);
            Assert.Equal(HttpStatusCode.Unauthorized, await Ping(open));
            Assert.Equal(HttpStatusCode.OK, (await Login(email, New)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await staff.PostAsJsonAsync($"/api/staff/{s.Id}/reset-password", new ResetPasswordRequest(New))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/staff/{s.Id}/reset-password", new ResetPasswordRequest("kisa"))).StatusCode);
        await Read<AccountDto>(await admin.PostAsJsonAsync($"/api/staff/{s.Id}/reset-password", new ResetPasswordRequest(New)));
        Assert.Equal(HttpStatusCode.Unauthorized, await Ping(staff));
    }

    [Fact]
    public async Task Another_institution_cannot_reset_passwords()
    {
        var a = await RegisterAsync("iso-a");
        var b = await RegisterAsync("iso-b");
        var s = await Read<StaffDto>(await a.PostAsJsonAsync("/api/staff", new CreateStaffRequest("Ali", "pw-ali@test.local", Old)));
        var g = await Read<GuardianDto>(await a.PostAsJsonAsync("/api/guardians", new SaveGuardianRequest("Veli", "05551112233", null)));
        await Read<AccountDto>(await a.PostAsJsonAsync($"/api/guardians/{g.Id}/account", new CreateAccountRequest("pw-veli@test.local", Old)));
        foreach (var path in new[] { $"staff/{s.Id}/reset-password", $"guardians/{g.Id}/account/reset-password" })
            Assert.Equal(HttpStatusCode.NotFound, (await b.PostAsJsonAsync($"/api/{path}", new ResetPasswordRequest(New))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login("pw-veli@test.local", Old)).StatusCode);
    }
}
