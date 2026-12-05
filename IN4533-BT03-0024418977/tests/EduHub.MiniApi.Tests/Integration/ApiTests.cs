using System.Net;
using System.Net.Http.Json;
using EduHub.MiniApi.Tests.Support;

namespace EduHub.MiniApi.Tests.Integration;

/// <summary>3.2: integration tests through HTTP with ApiFactory (no real PostgreSQL or Redis).</summary>
public class ApiTests
{
    private const string Frontend = "http://localhost:5173";

    private static string? Header(HttpResponseMessage res, string name) =>
        res.Headers.TryGetValues(name, out var v) ? v.Single() : null;

    // ---- Cache -----------------------------------------------------------------------------------

    [Fact]
    public async Task GetCourses_HaiLan_MissRoiHit_ChiDocCsdlMotLan()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();

        var first = await client.GetAsync("/api/v1/courses");
        var second = await client.GetAsync("/api/v1/courses");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal("MISS", Header(first, "X-Cache"));
        Assert.Equal("HIT", Header(second, "X-Cache"));
        Assert.Equal(1, factory.Repository.CoursesQueryCount);

        var courses = await second.Content.ReadFromJsonAsync<List<CourseDto>>();
        Assert.Equal(4, courses!.Count);
    }

    [Fact]
    public async Task GetCourses_SauPostThanhCong_MissLaiVaSoChoCapNhat()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();
        await client.GetAsync("/api/v1/courses");                                   // MISS -> lưu cache

        var post = await client.PostAsJsonAsync("/api/v1/courses/4/registrations", new { memberId = 5 });
        var after = await client.GetAsync("/api/v1/courses");

        Assert.Equal(HttpStatusCode.Created, post.StatusCode);
        Assert.Equal("MISS", Header(after, "X-Cache"));
        Assert.Equal(2, factory.Repository.CoursesQueryCount);
        var course4 = (await after.Content.ReadFromJsonAsync<List<CourseDto>>())!.Single(c => c.Id == 4);
        Assert.Equal(1, course4.Registered);                                         // không còn số cũ
    }

    [Fact]
    public async Task GetCourses_SauPatchThanhCong_MissLai()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();
        await client.GetAsync("/api/v1/courses");

        var patch = await client.PatchAsJsonAsync("/api/v1/registrations/2", new { status = "cancelled" });
        var after = await client.GetAsync("/api/v1/courses");

        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);
        Assert.Equal("MISS", Header(after, "X-Cache"));
    }

    [Fact]
    public async Task GetCourses_SauPostLoi_VanHit()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();
        await client.GetAsync("/api/v1/courses");

        // Thành viên 1 đã đăng ký khoá 1 -> 409, CSDL không đổi nên cache vẫn còn
        var post = await client.PostAsJsonAsync("/api/v1/courses/1/registrations", new { memberId = 1 });
        var after = await client.GetAsync("/api/v1/courses");

        Assert.Equal(HttpStatusCode.Conflict, post.StatusCode);
        Assert.Equal("HIT", Header(after, "X-Cache"));
    }

    // ---- CORS ------------------------------------------------------------------------------------

    private static HttpRequestMessage Preflight(string origin)
    {
        var req = new HttpRequestMessage(HttpMethod.Options, "/api/v1/courses/1/registrations");
        req.Headers.Add("Origin", origin);
        req.Headers.Add("Access-Control-Request-Method", "POST");
        req.Headers.Add("Access-Control-Request-Headers", "content-type");
        return req;
    }

    [Fact]
    public async Task Preflight_TuFrontend_CoAccessControlAllowOrigin()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();

        var res = await client.SendAsync(Preflight(Frontend));

        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        Assert.Equal(Frontend, Header(res, "Access-Control-Allow-Origin"));
        Assert.Contains("POST", Header(res, "Access-Control-Allow-Methods"));
    }

    [Fact]
    public async Task Preflight_TuOriginLa_KhongCoAccessControlAllowOrigin()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();

        var res = await client.SendAsync(Preflight("http://evil.example"));

        Assert.Null(Header(res, "Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task GetCourses_TuFrontend_ExposeHeaderXCache()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();
        var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/courses");
        req.Headers.Add("Origin", Frontend);

        var res = await client.SendAsync(req);

        Assert.Equal(Frontend, Header(res, "Access-Control-Allow-Origin"));
        Assert.Equal("X-Cache", Header(res, "Access-Control-Expose-Headers"));
    }

    // ---- Rate limiting ---------------------------------------------------------------------------

    [Fact]
    public async Task Post_QuaNhieuLan_Tra429ProblemDetails()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();

        // 5 lần đầu được xử lý (kết quả 201/409 không quan trọng), lần thứ 6 bị chặn
        for (var i = 0; i < 5; i++)
        {
            var ok = await client.PostAsJsonAsync("/api/v1/courses/1/registrations", new { memberId = 5 });
            Assert.NotEqual(HttpStatusCode.TooManyRequests, ok.StatusCode);
        }
        var res = await client.PostAsJsonAsync("/api/v1/courses/1/registrations", new { memberId = 5 });

        Assert.Equal(HttpStatusCode.TooManyRequests, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        var problem = await res.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        Assert.Equal("429", problem!["status"].ToString());
    }

    [Fact]
    public async Task Get_NhieuLan_KhongBiGioiHan()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();

        for (var i = 0; i < 10; i++)
        {
            var res = await client.GetAsync("/api/v1/courses");
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);                     // policy chỉ áp cho POST/PATCH
        }
    }
}
