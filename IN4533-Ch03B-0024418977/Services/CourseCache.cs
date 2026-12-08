using System.Text.Json;
using EduHub.Api.Dtos;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;

namespace EduHub.Api.Services;

/// <summary>
/// Cache for course reads (see ICourseCache). CourseService and RegistrationService already call these methods in
/// the right places; right now every method just goes to the database. Your work is in this file: T1 and T2.
/// </summary>
public sealed class CourseCache : ICourseCache
{
    // Lists are cached under "courses:list:v<version>:<search>:<page>:<size>"; changing the version in Redis abandons
    // all old lists at once (they expire by TTL). This is how many keys are invalidated without scanning for them.
    private const string VersionKey = "courses:list:version";

    private readonly IMemoryCache _memory;
    private readonly IDistributedCache _distributed;
    private readonly ILogger<CourseCache> _logger;

    public CourseCache(IMemoryCache memory, IDistributedCache distributed, ILogger<CourseCache> logger)
    {
        _memory = memory;
        _distributed = distributed;
        _logger = logger;
    }

    private static string DetailKey(int id) => $"course:{id}";

    // ---- ch3b-T1: IMemoryCache, cache-aside ----

    // TODO(ch3b-T1): cache-aside with IMemoryCache.
    //   1. key = DetailKey(id); if _memory.TryGetValue(key, out CourseDetailDto? cached) return cached (a hit runs no SQL).
    //   2. otherwise call load(); store a NON-null result with MemoryCacheEntryOptions:
    //      AbsoluteExpirationRelativeToNow = 5 minutes and SlidingExpiration = 1 minute.
    //   3. never cache "not found" (null): the course may be created a second later.
    public async Task<CourseDetailDto?> GetOrLoadDetailAsync(int id, Func<Task<CourseDetailDto?>> load)
    {
        var key = DetailKey(id);
        if (_memory.TryGetValue(key, out CourseDetailDto? cached))
            return cached;                                   // hit: không chạy câu SQL nào

        var dto = await load();
        if (dto is not null)                                 // không cache "không tìm thấy"
        {
            _memory.Set(key, dto, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5),
                SlidingExpiration = TimeSpan.FromMinutes(1),
            });
        }
        return dto;
    }

    // TODO(ch3b-T1): invalidation. Remove DetailKey(id) from _memory. CourseService calls this after PUT and DELETE,
    //   RegistrationService after every change of a registration (it changes RegisteredCount).
    public void RemoveDetail(int id) => _memory.Remove(DetailKey(id));

    // ---- ch3b-T2: IDistributedCache (Redis), cache-aside with a version key ----

    // TODO(ch3b-T2): cache the list in IDistributedCache (Redis).
    //   1. term = Uri.EscapeDataString((search ?? "").Trim().ToLowerInvariant()); if it is longer than 100 characters, skip the cache.
    //   2. version = await _distributed.GetStringAsync(VersionKey) ?? "0"; key = $"courses:list:v{version}:{term}:{page}:{size}".
    //   3. GetStringAsync(key): on a hit, JsonSerializer.Deserialize<List<CourseDetailDto>> and return it (no SQL).
    //   4. on a miss call load() and SetStringAsync(key, JsonSerializer.Serialize(list), TTL 2 minutes absolute).
    //   5. a Redis outage must not take the API down: wrap the cache calls in try/catch, log a warning, fall back to load().
    public async Task<IReadOnlyList<CourseDetailDto>> GetOrLoadListAsync(
        string? search, int page, int size, Func<Task<IReadOnlyList<CourseDetailDto>>> load)
    {
        var term = Uri.EscapeDataString((search ?? "").Trim().ToLowerInvariant());
        if (term.Length > 100)
            return await load();                             // từ khoá quá dài: không đưa vào cache

        string key;
        try
        {
            var version = await _distributed.GetStringAsync(VersionKey) ?? "0";
            key = $"courses:list:v{version}:{term}:{page}:{size}";
            var json = await _distributed.GetStringAsync(key);
            if (json is not null)
                return JsonSerializer.Deserialize<List<CourseDetailDto>>(json)!;   // hit: không chạy SQL
        }
        catch (Exception ex)
        {
            // Redis hỏng thì API vẫn chạy, chỉ chậm hơn vì đọc thẳng CSDL
            _logger.LogWarning(ex, "Redis unavailable, reading the course list from the database");
            return await load();
        }

        var list = await load();
        try
        {
            await _distributed.SetStringAsync(key, JsonSerializer.Serialize(list), new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2),
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not store the course list in Redis");
        }
        return list;
    }

    // TODO(ch3b-T2): invalidation. Write a new random version (Guid.NewGuid().ToString("N")) to VersionKey with an
    //   absolute expiry of 1 day. Every list key built from the old version is never read again. Catch and log
    //   exceptions here too: a failed invalidation must not turn a successful write into a 500.
    public async Task InvalidateListsAsync()
    {
        try
        {
            await _distributed.SetStringAsync(VersionKey, Guid.NewGuid().ToString("N"), new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(1),
            });
        }
        catch (Exception ex)
        {
            // Ghi CSDL đã thành công: lỗi Redis không được biến nó thành 500
            _logger.LogWarning(ex, "Could not invalidate the cached course lists");
        }
    }
}
