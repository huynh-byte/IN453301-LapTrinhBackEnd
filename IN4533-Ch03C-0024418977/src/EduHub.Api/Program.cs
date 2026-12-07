using System.Text.Json;
using System.Text.Json.Serialization;
using EduHub.Api.Data;
using EduHub.Api.Domain;
using EduHub.Api.Middleware;
using EduHub.Api.Services;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

// TODO(ch3c-T1): replace the default logger with Serilog (builder.Host.UseSerilog(...)).
//   Use the overload with (ctx, services, lc) and pass preserveStaticLogger: true so tests can start several hosts.
//   - MinimumLevel.Information(); MinimumLevel.Override("Microsoft.AspNetCore", Warning) and ("Microsoft.EntityFrameworkCore", Warning)
//   - .ReadFrom.Services(services)       (lets the test project plug in an in-memory sink: do not skip it)
//   - Enrich.FromLogContext(), Enrich.WithMachineName(), Enrich.WithProperty("Application", "EduHub.Api")
//   - WriteTo.Console with an output template that shows {CorrelationId}
//   - Development only: MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", Information) to see the SQL
//   - File sink: CompactJsonFormatter, path = Path.Combine(ctx.HostingEnvironment.ContentRootPath, ctx.Configuration["LogFile:Path"]),
//     RollingInterval.Day, retainedFileCountLimit from "LogFile:RetainedFiles" (default 14).
//     An empty LogFile:Path must turn the file sink OFF (containers log to the console only).
builder.Host.UseSerilog((ctx, services, lc) =>
{
    lc.MinimumLevel.Information()
      .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
      .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
      .ReadFrom.Services(services)                       // test project cắm CapturingSink vào đây
      .Enrich.FromLogContext()                           // lấy CorrelationId do middleware đẩy vào
      .Enrich.WithMachineName()
      .Enrich.WithProperty("Application", "EduHub.Api")
      .WriteTo.Console(outputTemplate:
          "[{Timestamp:HH:mm:ss} {Level:u3}] [{CorrelationId}] {SourceContext}: {Message:lj}{NewLine}{Exception}");

    // Ở Development xem được câu SQL mà EF Core sinh ra
    if (ctx.HostingEnvironment.IsDevelopment())
        lc.MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", LogEventLevel.Information);

    // File JSON (mỗi dòng một sự kiện), xoay vòng theo ngày; LogFile:Path rỗng thì tắt (container chỉ log ra console)
    var logPath = ctx.Configuration["LogFile:Path"];
    if (!string.IsNullOrWhiteSpace(logPath))
    {
        lc.WriteTo.File(new CompactJsonFormatter(),
            Path.Combine(ctx.HostingEnvironment.ContentRootPath, logPath),
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: ctx.Configuration.GetValue("LogFile:RetainedFiles", 14));
    }
}, preserveStaticLogger: true);

// Controllers; enums travel as camelCase strings ("pending") instead of numbers.
builder.Services.AddControllers().AddJsonOptions(o =>
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));

// Problem Details (RFC 9457) for 400 validation errors, 500 and empty 404/405 responses.
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddRouting(o => o.LowercaseUrls = true);   // Location: /api/courses/7, not /api/Courses/7

builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

// TODO(ch3c-T5): readiness probe: builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");

builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddScoped<ICourseRepository, CourseRepository>();
builder.Services.AddScoped<ICourseService, CourseService>();
builder.Services.AddScoped<IMemberService, MemberService>();
builder.Services.AddScoped<IRegistrationService, RegistrationService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                 // /openapi/v1.json
    app.MapScalarApiReference();      // /scalar/v1
}

// Convenience for dev and demo (docker compose): create or update the database, then add sample data.
// Both switches are off by default; real production applies migrations as a separate step.
// Skipped while "dotnet ef" runs this file at design time.
if (!EF.IsDesignTime)
{
    var migrate = app.Configuration.GetValue<bool>("Database:AutoMigrate");
    var seed = app.Configuration.GetValue<bool>("Database:Seed");
    if (migrate || seed)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (migrate) await db.Database.MigrateAsync();
        if (seed) await DbSeeder.SeedAsync(db);
    }
}

app.UseExceptionHandler();
app.UseStatusCodePages();
// TODO(ch3c-T2): app.UseMiddleware<CorrelationIdMiddleware>() here. It must run BEFORE request logging,
//   otherwise the request summary line has no CorrelationId.
app.UseMiddleware<CorrelationIdMiddleware>();
// TODO(ch3c-T1): one summary line per HTTP request:
//   app.UseSerilogRequestLogging(o => o.Logger = app.Services.GetRequiredService<Serilog.ILogger>());
//   (the explicit Logger makes the middleware use this host's logger instead of the static Log.Logger.)
app.UseSerilogRequestLogging(o => o.Logger = app.Services.GetRequiredService<Serilog.ILogger>());
app.MapControllers();
// TODO(ch3c-T5): app.MapHealthChecks("/health");
app.MapHealthChecks("/health");
app.Run();

// Lets WebApplicationFactory<Program> in the test project reach this entry point.
public partial class Program;
