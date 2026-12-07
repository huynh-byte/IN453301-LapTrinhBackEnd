using Serilog.Context;

namespace EduHub.Api.Middleware;

/// <summary>
/// Gives every request a correlation id: reuse the one sent by the client (X-Correlation-Id) or create a new one,
/// echo it in the response, and attach it to every log event written while the request is handled.
/// </summary>
public class CorrelationIdMiddleware
{
    public const string HeaderName = "X-Correlation-Id";

    private readonly RequestDelegate _next;
    public CorrelationIdMiddleware(RequestDelegate next) => _next = next;

    // TODO(ch3c-T2):
    //   1. Read the X-Correlation-Id request header. Accept it only when it is safe: not empty, at most 64 characters,
    //      and only ASCII letters, digits, '-' and '_' (the value ends up in log files: no log injection).
    //      Otherwise create one with Guid.NewGuid().ToString("N").
    //   2. Write the id to the response header X-Correlation-Id.
    //   3. using (LogContext.PushProperty("CorrelationId", id)) { await _next(ctx); }
    //      (LogContext comes from Serilog.Context; Enrich.FromLogContext() in Program.cs copies the property into every event.)
    public async Task InvokeAsync(HttpContext ctx)
    {
        var sent = ctx.Request.Headers[HeaderName].ToString();
        var id = IsSafe(sent) ? sent : Guid.NewGuid().ToString("N");

        // Đặt header trước khi gọi tiếp: sau khi response bắt đầu gửi thì không thêm header được nữa
        ctx.Response.Headers[HeaderName] = id;

        // Mọi log event ghi trong lúc xử lý request này đều có thuộc tính CorrelationId
        using (LogContext.PushProperty("CorrelationId", id))
        {
            await _next(ctx);
        }
    }

    /// <summary>Chỉ nhận id an toàn: không rỗng, tối đa 64 ký tự, chỉ chữ/số ASCII, '-' và '_' (chống log injection).</summary>
    private static bool IsSafe(string value)
        => value.Length is > 0 and <= 64
           && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}
