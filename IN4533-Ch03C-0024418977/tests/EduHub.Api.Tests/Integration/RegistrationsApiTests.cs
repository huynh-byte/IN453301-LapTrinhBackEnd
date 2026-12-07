using System.Net;
using System.Net.Http.Json;
using EduHub.Api.Dtos;
using EduHub.Api.Tests.Support;

namespace EduHub.Api.Tests.Integration;

// ch3c-T4: integration tests for registrations. Each test creates its own course and members,
// so the tests do not depend on each other or on the order they run in.
public class RegistrationsApiTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;
    public RegistrationsApiTests(ApiFactory factory) => _client = factory.CreateClient();

    private async Task<int> NewCourseAsync(int capacity)
    {
        var response = await _client.PostJsonAsync("/api/courses",
            new { title = $"Course {Guid.NewGuid():N}", capacity, fee = 0 });
        return (await response.ReadAsync<CourseDto>()).Id;
    }

    private async Task<int> NewMemberAsync()
    {
        var response = await _client.PostJsonAsync("/api/members",
            new { fullName = "Member", email = $"m.{Guid.NewGuid():N}@dthu.edu.vn" });
        return (await response.ReadAsync<MemberDto>()).Id;
    }

    [Fact]
    public async Task Register_Returns201_WithPendingStatus()
    {
        var course = await NewCourseAsync(5);
        var member = await NewMemberAsync();

        var response = await _client.PostJsonAsync($"/api/courses/{course}/registrations", new { memberId = member });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var dto = await response.ReadAsync<RegistrationDto>();
        Assert.Equal(EduHub.Api.Domain.RegistrationStatus.Pending, dto.Status);
    }

    [Fact]
    public Task Register_Twice_Returns409()
    {
        // TODO(ch3c-T4): register the same member twice in the same course -> the second call is 409.
        Assert.Fail("TODO(ch3c-T4)");
        return Task.CompletedTask;
    }

    [Fact]
    public Task Register_WhenCourseIsFull_Returns409()
    {
        // TODO(ch3c-T4): a course with capacity 1; the second member gets 409.
        Assert.Fail("TODO(ch3c-T4)");
        return Task.CompletedTask;
    }

    [Fact]
    public Task Register_MissingCourseOrMember_Returns404()
    {
        // TODO(ch3c-T4): course 999999 -> 404; member 999999 -> 404.
        Assert.Fail("TODO(ch3c-T4)");
        return Task.CompletedTask;
    }

    [Fact]
    public Task Register_MemberIdZero_Returns400()
    {
        // TODO(ch3c-T4): body { memberId: 0 } -> 400.
        Assert.Fail("TODO(ch3c-T4)");
        return Task.CompletedTask;
    }

    [Fact]
    public Task Patch_ConfirmThenCancel_Returns200_ThenConfirmAgainReturns409()
    {
        // TODO(ch3c-T4): PATCH /api/registrations/{id} with { status: "confirmed" } -> 200, "cancelled" -> 200, "confirmed" again -> 409.
        //   (_client.PatchAsJsonAsync comes from System.Net.Http.Json.)
        Assert.Fail("TODO(ch3c-T4)");
        return Task.CompletedTask;
    }

    [Fact]
    public Task ListByCourse_FiltersByStatus()
    {
        // TODO(ch3c-T4): GET /api/courses/{id}/registrations?status=confirmed returns only confirmed ones.
        Assert.Fail("TODO(ch3c-T4)");
        return Task.CompletedTask;
    }
}
