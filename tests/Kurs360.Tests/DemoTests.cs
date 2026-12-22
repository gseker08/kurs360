using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kurs360.Api.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Kurs360.Tests;

public class DemoTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private static async Task<HttpClient> AdminAsync(WebApplicationFactory<Program> f, string tag)
    {
        var c = f.CreateClient();
        var res = await c.PostAsJsonAsync("/api/auth/register-institution", new RegisterInstitutionRequest("Demo Kurs", "Ayşe", $"demo-{tag}@test.local", "Sifre1234!"));
        var auth = (await res.Content.ReadFromJsonAsync<AuthResponse>(Json))!;
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return c;
    }

    [Fact]
    public async Task Demo_endpoint_is_off_by_default()
    {
        var admin = await AdminAsync(factory, "off");
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync("/api/dev/demo-data", null)).StatusCode);
    }

    [Fact]
    public async Task Demo_data_fills_an_empty_institution_and_the_parent_login_works()
    {
        var demo = factory.WithWebHostBuilder(b => b.UseSetting("Demo:Enabled", "true"));
        var admin = await AdminAsync(demo, "on");
        var ok = await admin.PostAsync("/api/dev/demo-data", null);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        Assert.Equal(4, (await admin.GetFromJsonAsync<List<CourseDto>>("/api/courses", Json))!.Count);
        var overdue = (await admin.GetFromJsonAsync<List<OverdueItemDto>>("/api/payments/overdue", Json))!;
        Assert.Equal(["Deniz Yılmaz", "Ece Yılmaz", "Kerem Kara"], overdue.Select(o => o.StudentName));
        var dash = await admin.GetFromJsonAsync<DashboardDto>("/api/dashboard", Json);
        Assert.NotNull(dash);

        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync("/api/dev/demo-data", null)).StatusCode); // ikinci kez eklenmez

        var parent = demo.CreateClient();
        var login = await (await parent.PostAsJsonAsync("/api/auth/login", new LoginRequest("veli@demo.test", "Demo12345"))).Content.ReadFromJsonAsync<AuthResponse>(Json);
        parent.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.Token);
        var mine = (await parent.GetFromJsonAsync<List<MyInstallmentDto>>("/api/me/installments", Json))!;
        Assert.Equal(["Deniz Yılmaz", "Ece Yılmaz"], mine.Select(m => m.StudentName).Distinct().Order());
    }
}
