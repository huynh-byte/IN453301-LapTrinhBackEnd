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
        await _next(ctx);
    }
}
