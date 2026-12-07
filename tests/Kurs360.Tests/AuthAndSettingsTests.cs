using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Kurs360.Api.Contracts;
using Kurs360.Domain.Entities;
using Kurs360.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Kurs360.Tests;

public class AuthAndSettingsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private async Task<(HttpClient Client, AuthResponse Admin)> RegisterAsync(string email)
    {
        var client = factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/register-institution",
            new RegisterInstitutionRequest("Kurs360 Merkez", "Ayşe Yönetici", email, "Sifre1234!"));
        res.EnsureSuccessStatusCode();
        var admin = (await res.Content.ReadFromJsonAsync<AuthResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", admin.Token);
        return (client, admin);
    }

    private async Task AddGuardianUserAsync(Guid institutionId, string email)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Kurs360DbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>();
        var user = new AppUser { InstitutionId = institutionId, Email = email, FullName = "Selin Veli", Role = UserRole.Guardian };
        user.PasswordHash = hasher.HashPassword(user, "Veli1234!");
        db.Users.Add(user);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Register_creates_admin_with_default_course_types()
    {
        var (client, admin) = await RegisterAsync("admin1@test.local");
        Assert.Equal("Admin", admin.Role);

        var types = await client.GetFromJsonAsync<List<CourseTypeDto>>("/api/course-types");
        Assert.Equal(5, types!.Count);
        Assert.Contains(types, t => t.Name == "Sınav hazırlık");
    }

    [Fact]
    public async Task Duplicate_email_is_rejected()
    {
        await RegisterAsync("dupe@test.local");
        var res = await factory.CreateClient().PostAsJsonAsync("/api/auth/register-institution",
            new RegisterInstitutionRequest("Başka Kurs", "X", "dupe@test.local", "Sifre1234!"));
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_returns_401()
    {
        await RegisterAsync("admin2@test.local");
        var res = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest("admin2@test.local", "yanlis-sifre"));
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Course_types_are_isolated_per_institution()
    {
        var (a, _) = await RegisterAsync("iso-a@test.local");
        var (b, _) = await RegisterAsync("iso-b@test.local");
        (await a.PostAsJsonAsync("/api/course-types", new CreateCourseTypeRequest("Satranç"))).EnsureSuccessStatusCode();

        var bTypes = await b.GetFromJsonAsync<List<CourseTypeDto>>("/api/course-types");
        Assert.DoesNotContain(bTypes!, t => t.Name == "Satranç");
    }

    [Fact]
    public async Task Disabling_parent_access_blocks_guardian_login_and_open_sessions()
    {
        var (admin, adminAuth) = await RegisterAsync("admin3@test.local");
        await AddGuardianUserAsync(adminAuth.InstitutionId, "veli@test.local");

        var guardianClient = factory.CreateClient();
        var login = await guardianClient.PostAsJsonAsync("/api/auth/login", new LoginRequest("veli@test.local", "Veli1234!"));
        login.EnsureSuccessStatusCode();
        var guardian = (await login.Content.ReadFromJsonAsync<AuthResponse>())!;
        guardianClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", guardian.Token);
        Assert.Equal(HttpStatusCode.OK, (await guardianClient.GetAsync("/api/institution/settings")).StatusCode);

        var off = new InstitutionSettingsDto(false, true, false, true);
        (await admin.PutAsJsonAsync("/api/institution/settings", off)).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Forbidden, (await guardianClient.GetAsync("/api/institution/settings")).StatusCode);
        var relogin = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest("veli@test.local", "Veli1234!"));
        Assert.Equal(HttpStatusCode.Forbidden, relogin.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/institution/settings")).StatusCode);
    }

    [Fact]
    public async Task Only_admin_can_change_settings()
    {
        var (_, adminAuth) = await RegisterAsync("admin4@test.local");
        await AddGuardianUserAsync(adminAuth.InstitutionId, "veli2@test.local");
        var c = factory.CreateClient();
        var login = await (await c.PostAsJsonAsync("/api/auth/login", new LoginRequest("veli2@test.local", "Veli1234!")))
            .Content.ReadFromJsonAsync<AuthResponse>();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.Token);

        var res = await c.PutAsJsonAsync("/api/institution/settings", new InstitutionSettingsDto(true, true, true, true));
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }
}
