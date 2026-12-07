using System.Net;
using System.Net.Http.Json;
using EduHub.Api.Dtos;
using EduHub.Api.Tests.Support;

namespace EduHub.Api.Tests.Integration;

// ch3c-T4: integration tests. The whole API (routing, validation, controller, service, EF Core) runs in memory
// through WebApplicationFactory (see Support/ApiFactory.cs: PostgreSQL is replaced by the InMemory provider).
// Note: GET /api/courses?search=... uses EF.Functions.ILike, which exists only for PostgreSQL, so do not test it here;
// the Postman collection covers it against the real database.
// The first test is finished as a model. Replace every Assert.Fail("TODO ...") with a real test.
public class CoursesApiTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;

    public CoursesApiTests(ApiFactory factory)
    {
        factory.SeedAsync().GetAwaiter().GetResult();   // same sample data as Development (courses 1-4, members 1-5)
        _client = factory.CreateClient();
    }

    private static string UniqueTitle(string prefix) => $"{prefix} {Guid.NewGuid():N}";

    [Fact]
    public async Task GetCourse_Existing_Returns200_WithRegisteredCount()
    {
        var response = await _client.GetAsync("/api/courses/1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var course = await response.ReadAsync<CourseDetailDto>();
        Assert.Equal("Lập trình Web", course.Title);
        Assert.Equal(3, course.RegisteredCount);   // seed: 3 active registrations
    }

    [Fact]
    public Task CreateCourse_Valid_Returns201_WithLocationHeader()
    {
        // TODO(ch3c-T4): POST /api/courses with a unique title (UniqueTitle) -> 201 and a Location header ending with /api/courses/{id}.
        Assert.Fail("TODO(ch3c-T4)");
        return Task.CompletedTask;
    }

    // TODO(ch3c-T4): a [Theory] with [InlineData] bodies that must be rejected (title empty or too short, capacity 0, negative fee)
    //   -> 400, Content-Type application/problem+json, and an "errors" object in the body.
    [Fact]
    public Task CreateCourse_InvalidBody_Returns400_ProblemJson()
    {
        Assert.Fail("TODO(ch3c-T4)");
        return Task.CompletedTask;
    }

    [Fact]
    public Task GetCourse_Missing_Returns404_ProblemJson()
    {
        // TODO(ch3c-T4): GET /api/courses/999999 -> 404 with application/problem+json.
        Assert.Fail("TODO(ch3c-T4)");
        return Task.CompletedTask;
    }

    [Fact]
    public Task CreateCourse_DuplicateTitle_Returns409()
    {
        // TODO(ch3c-T4): POST a course whose title already exists ("Lập trình Web") -> 409.
        Assert.Fail("TODO(ch3c-T4)");
        return Task.CompletedTask;
    }

    [Fact]
    public Task DeleteCourse_WithRegistrations_Returns409()
    {
        // TODO(ch3c-T4): DELETE /api/courses/1 (it has registrations) -> 409.
        Assert.Fail("TODO(ch3c-T4)");
        return Task.CompletedTask;
    }

    [Fact]
    public Task DeleteCourse_WithoutRegistrations_Returns204_ThenGetReturns404()
    {
        // TODO(ch3c-T4): create a course, DELETE it -> 204, then GET it -> 404.
        Assert.Fail("TODO(ch3c-T4)");
        return Task.CompletedTask;
    }
}
