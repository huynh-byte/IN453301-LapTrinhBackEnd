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
    public async Task CreateMember_InvalidEmail_Returns400()
    {
        // TODO(ch3c-T4): email "not-an-email" -> 400.
        var response = await _client.PostJsonAsync("/api/members", new { fullName = "Test Member", email = "not-an-email" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateMember_DuplicateEmail_Returns409()
    {
        // TODO(ch3c-T4): create a member, then create another one with the same email -> 409.
        var email = NewEmail();

        var first = await _client.PostJsonAsync("/api/members", new { fullName = "First", email });
        var second = await _client.PostJsonAsync("/api/members", new { fullName = "Second", email });

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task GetMember_Missing_Returns404()
    {
        // TODO(ch3c-T4): GET /api/members/999999 -> 404.
        var response = await _client.GetAsync("/api/members/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
