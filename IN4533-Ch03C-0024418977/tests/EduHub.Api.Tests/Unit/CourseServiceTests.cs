using EduHub.Api.Data;
using EduHub.Api.Domain;
using EduHub.Api.Dtos;
using EduHub.Api.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace EduHub.Api.Tests.Unit;

// ch3c-T3: unit tests of CourseService. The repository is a Moq mock, so no database is involved.
// The first test is finished as a model. Replace every Assert.Fail("TODO ...") with a real test:
// same Arrange - Act - Assert layout, one behaviour per test, names like Method_Situation_Expected.
public class CourseServiceTests
{
    private readonly Mock<ICourseRepository> _repo = new();
    private readonly CourseService _service;

    public CourseServiceTests() => _service = new CourseService(_repo.Object, NullLogger<CourseService>.Instance);

    private static CreateCourseRequest NewCourse(string title) => new() { Title = title, Capacity = 10, Fee = 500_000 };

    [Fact]
    public async Task Create_NewTitle_AddsAndSavesOnce()
    {
        // Arrange
        _repo.Setup(r => r.TitleExistsAsync("Docker 101", It.IsAny<int?>())).ReturnsAsync(false);
        _repo.Setup(r => r.SaveChangesAsync()).ReturnsAsync(1);

        // Act
        var result = await _service.CreateAsync(NewCourse("Docker 101"));

        // Assert: the outcome, then the interactions with the repository
        Assert.Equal(ErrorKind.None, result.Error);
        Assert.Equal("Docker 101", result.Value!.Title);
        _repo.Verify(r => r.Add(It.Is<Course>(c => c.Title == "Docker 101" && c.Capacity == 10)), Times.Once);
        _repo.Verify(r => r.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task Create_DuplicateTitle_ReturnsConflict_AndSavesNothing()
    {
        // TODO(ch3c-T3): TitleExistsAsync returns true -> Conflict; Verify Add and SaveChangesAsync were Times.Never.
        _repo.Setup(r => r.TitleExistsAsync("Docker 101", It.IsAny<int?>())).ReturnsAsync(true);

        var result = await _service.CreateAsync(NewCourse("Docker 101"));

        Assert.Equal(ErrorKind.Conflict, result.Error);
        _repo.Verify(r => r.Add(It.IsAny<Course>()), Times.Never);
        _repo.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // TODO(ch3c-T3): turn this into a [Theory] with [InlineData("  Web  ", "Web")], [InlineData("\tAPI\n", "API")], ...
    //   Check the stored title is trimmed AND that TitleExistsAsync was called with the trimmed title.
    [Theory]
    [InlineData("  Web  ", "Web")]
    [InlineData("\tAPI\n", "API")]
    [InlineData(" Docker 101", "Docker 101")]
    public async Task Create_TrimsTheTitle(string input, string expected)
    {
        _repo.Setup(r => r.TitleExistsAsync(It.IsAny<string>(), It.IsAny<int?>())).ReturnsAsync(false);
        _repo.Setup(r => r.SaveChangesAsync()).ReturnsAsync(1);

        var result = await _service.CreateAsync(NewCourse(input));

        Assert.Equal(ErrorKind.None, result.Error);
        Assert.Equal(expected, result.Value!.Title);
        _repo.Verify(r => r.TitleExistsAsync(expected, It.IsAny<int?>()), Times.Once);
        _repo.Verify(r => r.Add(It.Is<Course>(c => c.Title == expected)), Times.Once);
    }

    [Fact]
    public async Task Update_MissingCourse_ReturnsNotFound_WithoutCheckingTheTitle()
    {
        // TODO(ch3c-T3): GetByIdAsync(99) returns null -> NotFound; Verify TitleExistsAsync and SaveChangesAsync Never.
        _repo.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Course?)null);

        var result = await _service.UpdateAsync(99, new UpdateCourseRequest { Title = "Web", Capacity = 10, Fee = 0 });

        Assert.Equal(ErrorKind.NotFound, result.Error);
        _repo.Verify(r => r.TitleExistsAsync(It.IsAny<string>(), It.IsAny<int?>()), Times.Never);
        _repo.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task Update_TitleOfAnotherCourse_ReturnsConflict()
    {
        // TODO(ch3c-T3): GetByIdAsync(5) returns a course; Setup TitleExistsAsync("Taken", 5) -> true; expect Conflict and no save.
        var course = new Course { Id = 5, Title = "Mine", Capacity = 10 };
        _repo.Setup(r => r.GetByIdAsync(5)).ReturnsAsync(course);
        _repo.Setup(r => r.TitleExistsAsync("Taken", 5)).ReturnsAsync(true);

        var result = await _service.UpdateAsync(5, new UpdateCourseRequest { Title = "Taken", Capacity = 10, Fee = 0 });

        Assert.Equal(ErrorKind.Conflict, result.Error);
        Assert.Equal("Mine", course.Title);                       // the entity was not touched
        _repo.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task Delete_CourseWithRegistrations_ReturnsConflict_AndRemovesNothing()
    {
        // TODO(ch3c-T3): HasRegistrationsAsync returns true -> Conflict; Verify Remove was Times.Never.
        _repo.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new Course { Id = 1, Title = "Web", Capacity = 10 });
        _repo.Setup(r => r.HasRegistrationsAsync(1)).ReturnsAsync(true);

        var result = await _service.DeleteAsync(1);

        Assert.Equal(ErrorKind.Conflict, result.Error);
        _repo.Verify(r => r.Remove(It.IsAny<Course>()), Times.Never);
        _repo.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task Delete_CourseWithoutRegistrations_RemovesAndSaves()
    {
        // TODO(ch3c-T3): HasRegistrationsAsync returns false -> Ok; Verify Remove(course) and SaveChangesAsync were Times.Once.
        var course = new Course { Id = 2, Title = "Empty", Capacity = 10 };
        _repo.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(course);
        _repo.Setup(r => r.HasRegistrationsAsync(2)).ReturnsAsync(false);
        _repo.Setup(r => r.SaveChangesAsync()).ReturnsAsync(1);

        var result = await _service.DeleteAsync(2);

        Assert.Equal(ErrorKind.None, result.Error);
        _repo.Verify(r => r.Remove(course), Times.Once);
        _repo.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}
