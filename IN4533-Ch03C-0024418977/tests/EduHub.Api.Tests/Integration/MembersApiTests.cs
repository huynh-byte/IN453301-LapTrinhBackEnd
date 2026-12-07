using System.Net;
using EduHub.Api.Dtos;
using EduHub.Api.Tests.Support;

namespace EduHub.Api.Tests.Integration;

// ch3c-T4: integration tests for /api/members.
public class MembersApiTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;
    public MembersApiTests(ApiFactory factory) => _client = factory.CreateClient();

    private static string NewEmail() => $"member.{Guid.NewGuid():N}@dthu.edu.vn";

    [Fact]
    public async Task CreateMember_Valid_Returns201_ThenGetReturns200()
    {
        var email = NewEmail();

        var create = await _client.PostJsonAsync("/api/members", new { fullName = "Test Member", email });
        var created = await create.ReadAsync<MemberDto>();
        var get = await _client.GetAsync($"/api/members/{created.Id}");

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal(email, (await get.ReadAsync<MemberDto>()).Email);
    }

    [Fact]
    public Task CreateMember_InvalidEmail_Returns400()
    {
        // TODO(ch3c-T4): email "not-an-email" -> 400.
        Assert.Fail("TODO(ch3c-T4)");
        return Task.CompletedTask;
    }

    [Fact]
    public Task CreateMember_DuplicateEmail_Returns409()
    {
        // TODO(ch3c-T4): create a member, then create another one with the same email -> 409.
        Assert.Fail("TODO(ch3c-T4)");
        return Task.CompletedTask;
    }

    [Fact]
    public Task GetMember_Missing_Returns404()
    {
        // TODO(ch3c-T4): GET /api/members/999999 -> 404.
        Assert.Fail("TODO(ch3c-T4)");
        return Task.CompletedTask;
    }
}
