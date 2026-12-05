using System.Threading.RateLimiting;
using EduHub.MiniApi;
using EduHub.MiniApi.Caching;
using EduHub.MiniApi.Data;
using EduHub.MiniApi.Rules;

var builder = WebApplication.CreateBuilder(args);

// ---- Database (given) ---------------------------------------------------------------------------
// Mật khẩu KHÔNG nằm trong appsettings.json: đặt bằng user-secrets (Development)
// hoặc biến môi trường ConnectionStrings__Default (xem docs/security.md).
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Missing ConnectionStrings:Default");
builder.Services.AddNpgsqlDataSource(connectionString);
builder.Services.AddScoped<IEduHubRepository, NpgsqlEduHubRepository>();

// ---- Cache: Redis (1.2) ----------------------------------------------------------------------------
builder.Services.AddStackExchangeRedisCache(o =>
{
    o.Configuration = builder.Configuration.GetConnectionString("Redis");
    o.InstanceName = "eduhub:";                     // mọi key của API có tiền tố eduhub:
});
builder.Services.AddScoped<CourseService>();

// ---- CORS (2.1): chỉ cho front-end dev ở http://localhost:5173 ------------------------------------
const string FrontendCors = "frontend";
builder.Services.AddCors(o => o.AddPolicy(FrontendCors, p => p
    .WithOrigins("http://localhost:5173")
    .WithMethods("GET", "POST", "PATCH")
    .WithHeaders("Content-Type")
    .WithExposedHeaders("X-Cache")));

// ---- Rate limiting (2.2): 5 lần ghi / 60 giây cho mỗi địa chỉ IP ---------------------------------
const string WritesPolicy = "writes";
var writePermitLimit = builder.Configuration.GetValue("RateLimiting:Writes:PermitLimit", 5);
var writeWindow = TimeSpan.FromSeconds(builder.Configuration.GetValue("RateLimiting:Writes:WindowSeconds", 60));

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(WritesPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        factory: _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = writePermitLimit,
            Window = writeWindow,
            QueueLimit = 0,                         // vượt giới hạn là từ chối ngay, không xếp hàng
        }));
    o.OnRejected = async (context, ct) =>
    {
        var http = context.HttpContext;
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            http.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();

        http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await http.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails =
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Too Many Requests",
                Type = "https://tools.ietf.org/html/rfc6585#section-4",
                Detail = $"At most {writePermitLimit} write requests per {writeWindow.TotalSeconds:0} seconds. Try again later.",
            },
        });
    };
});

builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

// 2.3: HTTPS chỉ bật ngoài Development (và ngoài môi trường Testing của test tích hợp).
if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors(FrontendCors);      // trước rate limiter: preflight OPTIONS không bị tính vào hạn mức
app.UseRateLimiter();

var api = app.MapGroup("/api/v1");

// GET /api/v1/courses  ->  200 + header X-Cache: HIT | MISS
api.MapGet("/courses", async (HttpContext http, CourseService courses, CancellationToken ct) =>
{
    var result = await courses.GetCoursesAsync(ct);
    http.Response.Headers["X-Cache"] = result.FromCache ? "HIT" : "MISS";
    return Results.Ok(result.Courses);
});

// POST /api/v1/courses/{courseId}/registrations  ->  201 | 400 | 404 | 409 | 429
api.MapPost("/courses/{courseId:int}/registrations", async (int courseId, CreateRegistrationRequest body,
    IEduHubRepository repo, CourseService courses, CancellationToken ct) =>
{
    if (body.MemberId <= 0)
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["memberId"] = ["memberId must be a positive integer."],
        });

    var seats = await repo.GetSeatsAsync(courseId, ct);
    if (seats is null)
        return NotFound($"Course {courseId} does not exist.");
    if (!await repo.MemberExistsAsync(body.MemberId, ct))
        return NotFound($"Member {body.MemberId} does not exist.");
    if (!RegistrationRules.HasSeat(seats.Capacity, seats.Active))
        return Conflict("Course is full", $"Course {courseId} has no seats left.");

    var created = await repo.CreateRegistrationAsync(body.MemberId, courseId, ct);
    if (created is null)
        return Conflict("Duplicate registration",
            $"Member {body.MemberId} has already registered for course {courseId}.");

    await courses.InvalidateAsync(ct);              // 1.3: số chỗ đã đổi -> xoá cache danh sách
    return Results.Created($"/api/v1/registrations/{created.Id}", created);
})
.RequireRateLimiting(WritesPolicy);

// PATCH /api/v1/registrations/{id}  body {"status":"confirmed"|"cancelled"}  ->  200 | 400 | 404 | 409 | 429
api.MapPatch("/registrations/{id:int}", async (int id, UpdateStatusRequest body,
    IEduHubRepository repo, CourseService courses, CancellationToken ct) =>
{
    if (!RegistrationRules.IsValidTargetStatus(body.Status))
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["status"] = ["status must be 'confirmed' or 'cancelled'."],
        });

    var current = await repo.GetRegistrationAsync(id, ct);
    if (current is null)
        return NotFound($"Registration {id} does not exist.");
    if (!RegistrationRules.CanChangeStatus(current.Status, body.Status!))
        return Conflict("Invalid status change", $"Registration {id} cannot change from '{current.Status}' to '{body.Status}'.");

    await repo.UpdateStatusAsync(id, body.Status!, ct);
    await courses.InvalidateAsync(ct);              // 1.3: huỷ phiếu làm số chỗ đổi -> xoá cache
    return Results.Ok(current with { Status = body.Status! });
})
.RequireRateLimiting(WritesPolicy);

app.Run();

static IResult NotFound(string detail) =>
    Results.Problem(title: "Not Found", detail: detail, statusCode: StatusCodes.Status404NotFound,
        type: "https://tools.ietf.org/html/rfc9110#section-15.5.5");

static IResult Conflict(string title, string detail) =>
    Results.Problem(title: title, detail: detail, statusCode: StatusCodes.Status409Conflict,
        type: "https://tools.ietf.org/html/rfc9110#section-15.5.10");

// Lets the test project use WebApplicationFactory<Program>.
public partial class Program { }
