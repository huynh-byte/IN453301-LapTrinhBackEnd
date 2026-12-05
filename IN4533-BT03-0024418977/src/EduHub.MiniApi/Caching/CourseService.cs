using System.Text.Json;
using EduHub.MiniApi.Data;
using Microsoft.Extensions.Caching.Distributed;

namespace EduHub.MiniApi.Caching;

/// <summary>Result of a cached read: the data plus whether it came from the cache (HIT) or the database (MISS).</summary>
public record CourseListResult(IReadOnlyList<CourseDto> Courses, bool FromCache);

/// <summary>
/// Cache-aside for the course list (slide "Cache danh sách khoá học EduHub").
/// Program.cs registers this class; it receives the repository, the cache and a logger.
/// </summary>
public sealed class CourseService(IEduHubRepository repo, IDistributedCache cache, ILogger<CourseService> logger)
{
    // Với InstanceName "eduhub:" key thật trong Redis là eduhub:courses:list.
    public const string ListKey = "courses:list";

    // Danh sách có số chỗ đã đăng ký nên thay đổi thường xuyên: TTL ngắn (60 s).
    // Mỗi lần ghi (POST/PATCH) còn xoá key chủ động, TTL chỉ là lưới an toàn khi quên xoá.
    public static readonly TimeSpan Ttl = TimeSpan.FromSeconds(60);

    public async Task<CourseListResult> GetCoursesAsync(CancellationToken ct = default)
    {
        // 1. Đọc cache trước
        try
        {
            var json = await cache.GetStringAsync(ListKey, ct);
            if (json is not null)
            {
                var cached = JsonSerializer.Deserialize<List<CourseDto>>(json);
                if (cached is not null)
                    return new CourseListResult(cached, FromCache: true);          // HIT
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // 1.3: Redis sập không được làm hỏng API -> ghi cảnh báo rồi đọc thẳng CSDL
            logger.LogWarning(ex, "Cache read failed for {Key}; falling back to the database", ListKey);
        }

        // 2. MISS: đọc CSDL
        var courses = await repo.GetCoursesAsync(ct);

        // 3. Ghi lại vào cache với TTL (lỗi Redis chỉ cảnh báo)
        try
        {
            await cache.SetStringAsync(ListKey, JsonSerializer.Serialize(courses),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = Ttl }, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Cache write failed for {Key}", ListKey);
        }

        // 4. Trả dữ liệu từ CSDL
        return new CourseListResult(courses, FromCache: false);
    }

    public async Task InvalidateAsync(CancellationToken ct = default)
    {
        // Xoá key để lần GET sau là MISS. Lỗi Redis không được làm hỏng thao tác ghi đã thành công.
        try
        {
            await cache.RemoveAsync(ListKey, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Cache invalidation failed for {Key}; it will expire after {Ttl}", ListKey, Ttl);
        }
    }
}
