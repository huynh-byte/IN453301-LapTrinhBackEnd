using EduHub.Api.Data;
using EduHub.Api.Domain;
using EduHub.Api.Services;
using EduHub.Api.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace EduHub.Api.Tests.Unit;

// ch3c-T3: unit tests of RegistrationService. It uses the DbContext directly, so the test gives it an InMemory
// database (TestDb.Create) and a FakeClock instead of PostgreSQL and the system clock.
public class RegistrationServiceTests : IDisposable
{
    private readonly AppDbContext _db = TestDb.Create();
    private readonly FakeClock _clock = new();
    private readonly RegistrationService _service;

    public RegistrationServiceTests()
        => _service = new RegistrationService(_db, _clock, NullLogger<RegistrationService>.Instance);

    public void Dispose() => _db.Dispose();

    private async Task<(Course course, Member member)> ArrangeAsync(int capacity = 5)
    {
        var course = new Course { Title = "Course " + Guid.NewGuid(), Capacity = capacity };
        var member = new Member { FullName = "Member", Email = Guid.NewGuid() + "@dthu.edu.vn" };
        _db.AddRange(course, member);
        await _db.SaveChangesAsync();
        return (course, member);
    }

    [Fact]
    public async Task Register_UsesTheClockForRegisteredAt()
    {
        var (course, member) = await ArrangeAsync();

        var result = await _service.RegisterAsync(course.Id, member.Id);

        Assert.Equal(ErrorKind.None, result.Error);
        Assert.Equal(RegistrationStatus.Pending, result.Value!.Status);
        Assert.Equal(_clock.UtcNow, result.Value.RegisteredAt);   // frozen time: an exact comparison is possible
    }

    [Fact]
    public Task Register_SameMemberTwice_ReturnsConflict()
    {
        // TODO(ch3c-T3): register the same member twice; the second call returns ErrorKind.Conflict.
        Assert.Fail("TODO(ch3c-T3)");
        return Task.CompletedTask;
    }

    // TODO(ch3c-T3): a [Theory] with [InlineData(RegistrationStatus.Pending, ErrorKind.Conflict)], (Confirmed, Conflict)
    //   and (Cancelled, None): a course with capacity 1 already holds one registration of that status;
    //   a second member tries to register. Only a non-cancelled registration occupies a seat.
    [Fact]
    public Task Register_FullnessIgnoresCancelledRegistrations()
    {
        Assert.Fail("TODO(ch3c-T3)");
        return Task.CompletedTask;
    }

    [Fact]
    public Task Register_UnknownCourseOrMember_ReturnsNotFound()
    {
        // TODO(ch3c-T3): RegisterAsync(999, member.Id) and RegisterAsync(course.Id, 999) both return ErrorKind.NotFound.
        Assert.Fail("TODO(ch3c-T3)");
        return Task.CompletedTask;
    }

    // TODO(ch3c-T3): a [Theory] over all status transitions, e.g.
    //   [InlineData(Pending, Confirmed, true)], [InlineData(Pending, Cancelled, true)], [InlineData(Confirmed, Cancelled, true)],
    //   [InlineData(Confirmed, Pending, false)], [InlineData(Cancelled, Confirmed, false)], ...
    //   Allowed -> ErrorKind.None and the new status is stored; not allowed -> Conflict and the status is unchanged.
    [Fact]
    public Task ChangeStatus_OnlyAllowedTransitionsSucceed()
    {
        Assert.Fail("TODO(ch3c-T3)");
        return Task.CompletedTask;
    }
}
