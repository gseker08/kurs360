using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kurs360.Api.Contracts;
using Kurs360.Domain.Entities;

namespace Kurs360.Tests;

public class CatalogEditTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private static DateOnly Today => Kurs360.Api.LocalClock.LocalToday(TimeProvider.System);

    private static async Task<T> Read<T>(HttpResponseMessage res)
    {
        Assert.True(res.IsSuccessStatusCode, $"{(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        return (await res.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private async Task<(HttpClient Client, CourseTypeDto Type)> RegisterAsync(string tag)
    {
        var c = factory.CreateClient();
        var auth = await Read<AuthResponse>(await c.PostAsJsonAsync("/api/auth/register-institution",
            new RegisterInstitutionRequest("Katalog Kurs", "Ayşe", $"cat-{tag}@test.local", "Sifre1234!")));
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return (c, (await c.GetFromJsonAsync<List<CourseTypeDto>>("/api/course-types"))![0]);
    }

    [Fact]
    public async Task Unused_items_can_be_edited_and_deleted_and_unknown_ids_return_404()
    {
        var (c, type) = await RegisterAsync("crud");
        var room = await Read<ClassroomDto>(await c.PostAsJsonAsync("/api/classrooms", new SaveClassroomRequest("Sınıf 1", 10)));
        var edited = await Read<ClassroomDto>(await c.PutAsJsonAsync($"/api/classrooms/{room.Id}", new SaveClassroomRequest(" Büyük Sınıf ", 20)));
        Assert.Equal(("Büyük Sınıf", 20), (edited.Name, edited.Capacity));
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/classrooms/{room.Id}")).StatusCode);
        Assert.Empty((await c.GetFromJsonAsync<List<ClassroomDto>>("/api/classrooms"))!);

        var teacher = await Read<InstructorDto>(await c.PostAsJsonAsync("/api/instructors", new SaveInstructorRequest("Elif", null, null)));
        var t2 = await Read<InstructorDto>(await c.PutAsJsonAsync($"/api/instructors/{teacher.Id}", new SaveInstructorRequest("Elif Kaya", "05551112233", "e@k.com")));
        Assert.Equal(("Elif Kaya", "05551112233"), (t2.FullName, t2.Phone));
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/instructors/{teacher.Id}")).StatusCode);

        var course = await Read<CourseDto>(await c.PostAsJsonAsync("/api/courses", new SaveCourseRequest("Piyano", type.Id, LessonKind.Individual, 1000m, 5, Today, null), Json));
        var c2 = await Read<CourseDto>(await c.PutAsJsonAsync($"/api/courses/{course.Id}", new SaveCourseRequest("Piyano İleri", type.Id, LessonKind.Workshop, 1500m, 8, Today, Today.AddDays(90)), Json));
        Assert.Equal(("Piyano İleri", 1500m, 8, LessonKind.Workshop), (c2.Name, c2.Price, c2.Capacity, c2.Kind));
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/courses/{course.Id}")).StatusCode);

        foreach (var path in new[] { "classrooms", "instructors", "courses" })
            Assert.Equal(HttpStatusCode.NotFound, (await c.DeleteAsync($"/api/{path}/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.PutAsJsonAsync($"/api/classrooms/{Guid.NewGuid()}", new SaveClassroomRequest("x", 1))).StatusCode);
    }

    [Fact]
    public async Task Items_in_use_cannot_be_deleted_and_course_rules_are_enforced()
    {
        var (c, type) = await RegisterAsync("inuse");
        var room = await Read<ClassroomDto>(await c.PostAsJsonAsync("/api/classrooms", new SaveClassroomRequest("Sınıf 1", 10)));
        var teacher = await Read<InstructorDto>(await c.PostAsJsonAsync("/api/instructors", new SaveInstructorRequest("Elif", null, null)));
        var course = await Read<CourseDto>(await c.PostAsJsonAsync("/api/courses", new SaveCourseRequest("İngilizce", type.Id, LessonKind.Group, 4800m, 3, Today, null), Json));
        await Read<List<SessionDto>>(await c.PostAsJsonAsync("/api/sessions",
            new CreateSessionsRequest(course.Id, teacher.Id, room.Id, DateTime.UtcNow.Date.AddDays(3).AddHours(9), 60, null), Json));
        var s1 = await Read<StudentDto>(await c.PostAsJsonAsync("/api/students", new SaveStudentRequest("Ada", null, null, null)));
        var s2 = await Read<StudentDto>(await c.PostAsJsonAsync("/api/students", new SaveStudentRequest("Can", null, null, null)));
        await Read<EnrollmentDto>(await c.PostAsJsonAsync("/api/enrollments", new EnrollRequest(s1.Id, course.Id, null, 1, Today), Json));
        await Read<EnrollmentDto>(await c.PostAsJsonAsync("/api/enrollments", new EnrollRequest(s2.Id, course.Id, null, 1, Today), Json));

        foreach (var path in new[] { $"classrooms/{room.Id}", $"instructors/{teacher.Id}", $"courses/{course.Id}" })
            Assert.Equal(HttpStatusCode.Conflict, (await c.DeleteAsync($"/api/{path}")).StatusCode);

        var tooSmall = await c.PutAsJsonAsync($"/api/courses/{course.Id}", new SaveCourseRequest("İngilizce", type.Id, LessonKind.Group, 4800m, 1, Today, null), Json);
        Assert.Equal(HttpStatusCode.Conflict, tooSmall.StatusCode);
        var badDates = await c.PutAsJsonAsync($"/api/courses/{course.Id}", new SaveCourseRequest("İngilizce", type.Id, LessonKind.Group, 4800m, 3, Today, Today.AddDays(-1)), Json);
        Assert.Equal(HttpStatusCode.BadRequest, badDates.StatusCode);
        var badType = await c.PutAsJsonAsync($"/api/courses/{course.Id}", new SaveCourseRequest("İngilizce", Guid.NewGuid(), LessonKind.Group, 4800m, 3, Today, null), Json);
        Assert.Equal(HttpStatusCode.BadRequest, badType.StatusCode);
    }

    [Fact]
    public async Task Another_institution_cannot_edit_or_delete()
    {
        var (a, _) = await RegisterAsync("iso-a");
        var (b, _) = await RegisterAsync("iso-b");
        var room = await Read<ClassroomDto>(await a.PostAsJsonAsync("/api/classrooms", new SaveClassroomRequest("A Sınıfı", 10)));
        Assert.Equal(HttpStatusCode.NotFound, (await b.PutAsJsonAsync($"/api/classrooms/{room.Id}", new SaveClassroomRequest("Ele geçirildi", 1))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.DeleteAsync($"/api/classrooms/{room.Id}")).StatusCode);
        Assert.Equal("A Sınıfı", (await a.GetFromJsonAsync<List<ClassroomDto>>("/api/classrooms"))![0].Name);
    }
}
