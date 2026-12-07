using EduHub.Api.Data;
using EduHub.Api.Dtos;
using EduHub.Api.Mapping;

namespace EduHub.Api.Services;

public class CourseService : ICourseService
{
    private readonly ICourseRepository _courses;
    private readonly ILogger<CourseService> _log;

    public CourseService(ICourseRepository courses, ILogger<CourseService> log)
    {
        _courses = courses;
        _log = log;
    }

    public async Task<IReadOnlyList<CourseDetailDto>> GetAllAsync(string? search, int page, int size)
    {
        var rows = await _courses.SearchAsync(search, page, size);
        return rows.Select(r => r.ToDto()).ToList();
    }

    public async Task<CourseDetailDto?> GetAsync(int id)
        => (await _courses.GetSummaryAsync(id))?.ToDto();

    // TODO(ch3c-T2): log with _log and MESSAGE TEMPLATES ({Name} holes, never $"..." interpolation).
    //   Duplicate title -> LogWarning("Create course rejected: title {Title} already exists", title).
    //   After SaveChangesAsync -> LogInformation("Created course {CourseId} {Title} with capacity {Capacity}", ...).
    public async Task<ServiceResult<CourseDto>> CreateAsync(CreateCourseRequest request)
    {
        var title = request.Title.Trim();
        if (await _courses.TitleExistsAsync(title))
        {
            return ServiceResult<CourseDto>.Conflict($"A course titled '{title}' already exists.");
        }

        var entity = request.ToEntity();
        _courses.Add(entity);
        await _courses.SaveChangesAsync();   // the database assigns the Id here
        return ServiceResult<CourseDto>.Ok(entity.ToDto());
    }

    // TODO(ch3c-T2): LogWarning for "not found" and "title already exists" (include {CourseId}); LogInformation("Updated course {CourseId}") on success.
    public async Task<ServiceResult<CourseDto>> UpdateAsync(int id, UpdateCourseRequest request)
    {
        var entity = await _courses.GetByIdAsync(id);
        if (entity is null)
        {
            return ServiceResult<CourseDto>.NotFound($"Course {id} does not exist.");
        }

        var title = request.Title.Trim();
        if (await _courses.TitleExistsAsync(title, exceptId: id))
        {
            return ServiceResult<CourseDto>.Conflict($"A course titled '{title}' already exists.");
        }

        request.ApplyTo(entity);             // the change tracker notices the modified fields
        await _courses.SaveChangesAsync();
        return ServiceResult<CourseDto>.Ok(entity.ToDto());
    }

    // TODO(ch3c-T2): LogWarning when the course still has registrations; LogInformation("Deleted course {CourseId}") on success.
    public async Task<ServiceResult<bool>> DeleteAsync(int id)
    {
        var entity = await _courses.GetByIdAsync(id);
        if (entity is null)
            return ServiceResult<bool>.NotFound($"Course {id} does not exist.");
        if (await _courses.HasRegistrationsAsync(id))
        {
            return ServiceResult<bool>.Conflict($"Course {id} still has registrations and cannot be deleted.");
        }

        _courses.Remove(entity);
        await _courses.SaveChangesAsync();
        return ServiceResult<bool>.Ok(true);
    }
}
