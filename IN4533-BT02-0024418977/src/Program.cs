using Npgsql;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddProblemDetails();

var app = builder.Build();
app.UseExceptionHandler();

string GetConnectionString()
{
    var connectionString = app.Configuration.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(connectionString) || connectionString.Contains("YOUR_PASSWORD_HERE", StringComparison.Ordinal))
    {
        throw new InvalidOperationException(
            "ConnectionStrings:DefaultConnection is not configured. Set the ConnectionStrings__DefaultConnection environment variable or dotnet user-secrets.");
    }

    return connectionString;
}

async Task<NpgsqlConnection> OpenConnectionAsync(CancellationToken ct)
{
    var connection = new NpgsqlConnection(GetConnectionString());
    await connection.OpenAsync(ct);
    return connection;
}

IResult ProblemResult(HttpContext httpContext, int statusCode, string type, string title, string detail) =>
    Results.Problem(
        type: type,
        title: title,
        statusCode: statusCode,
        detail: detail,
        instance: httpContext.Request.Path);

async Task<bool> ExistsByIdAsync(NpgsqlConnection conn, string tableName, int id, CancellationToken ct)
{
    var sql = tableName switch
    {
        "courses" => "SELECT EXISTS (SELECT 1 FROM courses WHERE id = @id);",
        "members" => "SELECT EXISTS (SELECT 1 FROM members WHERE id = @id);",
        _ => throw new ArgumentOutOfRangeException(nameof(tableName))
    };

    await using var cmd = new NpgsqlCommand(sql, conn);
    cmd.Parameters.AddWithValue("@id", id);
    return (bool)(await cmd.ExecuteScalarAsync(ct) ?? false);
}

// 1. GET /api/v1/courses/{courseId}/registrations — Xem danh sách đăng ký của một khoá học
app.MapGet("/api/v1/courses/{courseId:int}/registrations", async (int courseId, HttpContext httpContext, CancellationToken ct) =>
{
    if (courseId <= 0)
    {
        return ProblemResult(httpContext, StatusCodes.Status400BadRequest,
            "https://eduhub.local/errors/invalid-course-id",
            "Invalid course ID",
            "courseId must be a positive integer.");
    }

    await using var conn = await OpenConnectionAsync(ct);

    if (!await ExistsByIdAsync(conn, "courses", courseId, ct))
    {
        return ProblemResult(httpContext, StatusCodes.Status404NotFound,
            "https://eduhub.local/errors/course-not-found",
            "Course not found",
            $"Course {courseId} does not exist.");
    }

    const string sql = """
        SELECT r.id, r.member_id, m.full_name, r.course_id, r.status, r.registered_at
        FROM registrations r
        JOIN members m ON m.id = r.member_id
        WHERE r.course_id = @courseId
        ORDER BY r.id ASC;
        """;

    await using var cmd = new NpgsqlCommand(sql, conn);
    cmd.Parameters.AddWithValue("@courseId", courseId);

    var registrations = new List<RegistrationDetailDto>();
    await using var reader = await cmd.ExecuteReaderAsync(ct);
    while (await reader.ReadAsync(ct))
    {
        registrations.Add(new RegistrationDetailDto(
            Id: reader.GetInt32(0),
            MemberId: reader.GetInt32(1),
            MemberName: reader.GetString(2),
            CourseId: reader.GetInt32(3),
            Status: reader.GetString(4),
            RegisteredAt: reader.GetDateTime(5)));
    }

    return Results.Ok(registrations);
});

// 2. POST /api/v1/courses/{courseId}/registrations — Tạo đăng ký mới
app.MapPost("/api/v1/courses/{courseId:int}/registrations", async (
    int courseId,
    CreateRegistrationRequest request,
    HttpContext httpContext,
    CancellationToken ct) =>
{
    if (courseId <= 0 || request.MemberId <= 0)
    {
        return ProblemResult(httpContext, StatusCodes.Status400BadRequest,
            "https://eduhub.local/errors/invalid-input",
            "Invalid registration request",
            "courseId and memberId must be positive integers.");
    }

    await using var conn = await OpenConnectionAsync(ct);

    if (!await ExistsByIdAsync(conn, "courses", courseId, ct))
    {
        return ProblemResult(httpContext, StatusCodes.Status404NotFound,
            "https://eduhub.local/errors/course-not-found",
            "Course not found",
            $"Course {courseId} does not exist.");
    }

    if (!await ExistsByIdAsync(conn, "members", request.MemberId, ct))
    {
        return ProblemResult(httpContext, StatusCodes.Status404NotFound,
            "https://eduhub.local/errors/member-not-found",
            "Member not found",
            $"Member {request.MemberId} does not exist.");
    }

    const string capacitySql = """
        SELECT c.capacity,
               COUNT(r.id) FILTER (WHERE r.status IN ('pending', 'confirmed')) AS active_count
        FROM courses c
        LEFT JOIN registrations r ON r.course_id = c.id
        WHERE c.id = @courseId
        GROUP BY c.id, c.capacity;
        """;

    await using (var capCmd = new NpgsqlCommand(capacitySql, conn))
    {
        capCmd.Parameters.AddWithValue("@courseId", courseId);
        await using var capReader = await capCmd.ExecuteReaderAsync(ct);
        if (await capReader.ReadAsync(ct))
        {
            var capacity = capReader.GetInt32(0);
            var activeCount = capReader.GetInt64(1);
            if (activeCount >= capacity)
            {
                return ProblemResult(httpContext, StatusCodes.Status409Conflict,
                    "https://eduhub.local/errors/course-full",
                    "Course capacity reached",
                    $"Course {courseId} has reached its capacity of {capacity}.");
            }
        }
    }

    const string insertSql = """
        INSERT INTO registrations (member_id, course_id)
        VALUES (@memberId, @courseId)
        RETURNING id, member_id, course_id, status;
        """;

    try
    {
        await using var insertCmd = new NpgsqlCommand(insertSql, conn);
        insertCmd.Parameters.AddWithValue("@memberId", request.MemberId);
        insertCmd.Parameters.AddWithValue("@courseId", courseId);

        await using var reader = await insertCmd.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);

        var created = new RegistrationDto(
            Id: reader.GetInt32(0),
            MemberId: reader.GetInt32(1),
            CourseId: reader.GetInt32(2),
            Status: reader.GetString(3));

        return Results.Created($"/api/v1/registrations/{created.Id}", created);
    }
    catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
    {
        return ProblemResult(httpContext, StatusCodes.Status409Conflict,
            "https://eduhub.local/errors/duplicate-registration",
            "Duplicate registration",
            $"Member {request.MemberId} is already registered for course {courseId}.");
    }
});

// 3. PATCH /api/v1/registrations/{registrationId} — Xác nhận đăng ký
app.MapPatch("/api/v1/registrations/{registrationId:int}", async (
    int registrationId,
    UpdateRegistrationStatusRequest request,
    HttpContext httpContext,
    CancellationToken ct) =>
{
    var targetStatus = request.Status?.Trim().ToLowerInvariant();
    if (registrationId <= 0 || targetStatus is not ("confirmed" or "cancelled"))
    {
        return ProblemResult(httpContext, StatusCodes.Status400BadRequest,
            "https://eduhub.local/errors/invalid-status",
            "Invalid status update",
            "registrationId must be positive and status must be 'confirmed' or 'cancelled'.");
    }

    await using var conn = await OpenConnectionAsync(ct);

    const string selectSql = """
        SELECT id, member_id, course_id, status
        FROM registrations
        WHERE id = @id;
        """;

    RegistrationDto? existing = null;
    await using (var selectCmd = new NpgsqlCommand(selectSql, conn))
    {
        selectCmd.Parameters.AddWithValue("@id", registrationId);
        await using var reader = await selectCmd.ExecuteReaderAsync(ct);
        if (await reader.ReadAsync(ct))
        {
            existing = new RegistrationDto(
                reader.GetInt32(0),
                reader.GetInt32(1),
                reader.GetInt32(2),
                reader.GetString(3));
        }
    }

    if (existing is null)
    {
        return ProblemResult(httpContext, StatusCodes.Status404NotFound,
            "https://eduhub.local/errors/registration-not-found",
            "Registration not found",
            $"Registration {registrationId} does not exist.");
    }

    if (existing.Status == targetStatus || (existing.Status == "cancelled" && targetStatus == "confirmed"))
    {
        return ProblemResult(httpContext, StatusCodes.Status409Conflict,
            "https://eduhub.local/errors/invalid-status-transition",
            "Invalid registration status transition",
            $"Cannot change registration {registrationId} from '{existing.Status}' to '{targetStatus}'.");
    }

    const string updateSql = """
        UPDATE registrations
        SET status = @status
        WHERE id = @id
        RETURNING id, member_id, course_id, status;
        """;

    await using var updateCmd = new NpgsqlCommand(updateSql, conn);
    updateCmd.Parameters.AddWithValue("@status", targetStatus);
    updateCmd.Parameters.AddWithValue("@id", registrationId);

    await using var updateReader = await updateCmd.ExecuteReaderAsync(ct);
    await updateReader.ReadAsync(ct);

    var updated = new RegistrationDto(
        updateReader.GetInt32(0),
        updateReader.GetInt32(1),
        updateReader.GetInt32(2),
        updateReader.GetString(3));

    return Results.Ok(updated);
});

// 4. DELETE /api/v1/registrations/{registrationId} — Huỷ đăng ký
app.MapDelete("/api/v1/registrations/{registrationId:int}", async (
    int registrationId,
    HttpContext httpContext,
    CancellationToken ct) =>
{
    if (registrationId <= 0)
    {
        return ProblemResult(httpContext, StatusCodes.Status400BadRequest,
            "https://eduhub.local/errors/invalid-registration-id",
            "Invalid registration ID",
            "registrationId must be a positive integer.");
    }

    await using var conn = await OpenConnectionAsync(ct);

    const string checkSql = "SELECT status FROM registrations WHERE id = @id;";
    await using var checkCmd = new NpgsqlCommand(checkSql, conn);
    checkCmd.Parameters.AddWithValue("@id", registrationId);
    var currentStatus = await checkCmd.ExecuteScalarAsync(ct) as string;

    if (currentStatus is null)
    {
        return ProblemResult(httpContext, StatusCodes.Status404NotFound,
            "https://eduhub.local/errors/registration-not-found",
            "Registration not found",
            $"Registration {registrationId} does not exist.");
    }

    if (currentStatus == "cancelled")
    {
        return ProblemResult(httpContext, StatusCodes.Status409Conflict,
            "https://eduhub.local/errors/already-cancelled",
            "Registration already cancelled",
            $"Registration {registrationId} is already cancelled.");
    }

    const string cancelSql = "UPDATE registrations SET status = 'cancelled' WHERE id = @id;";
    await using var cancelCmd = new NpgsqlCommand(cancelSql, conn);
    cancelCmd.Parameters.AddWithValue("@id", registrationId);
    await cancelCmd.ExecuteNonQueryAsync(ct);

    return Results.NoContent();
});

app.Run();

record CreateRegistrationRequest(int MemberId);
record UpdateRegistrationStatusRequest(string? Status);
record RegistrationDto(int Id, int MemberId, int CourseId, string Status);
record RegistrationDetailDto(int Id, int MemberId, string MemberName, int CourseId, string Status, DateTime RegisteredAt);
