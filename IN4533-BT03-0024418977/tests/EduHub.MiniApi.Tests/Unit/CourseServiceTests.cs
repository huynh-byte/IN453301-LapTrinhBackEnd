using System.Text;
using EduHub.MiniApi.Caching;
using EduHub.MiniApi.Data;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace EduHub.MiniApi.Tests.Unit;

/// <summary>Unit tests for cache-aside in CourseService, with Moq for the repository and a broken cache.</summary>
public class CourseServiceTests
{
    private static readonly IReadOnlyList<CourseDto> SampleCourses =
    [
        new(1, "Lập trình Web", 40, 3),
        new(2, "Cơ sở dữ liệu", 35, 2),
    ];

    private static IDistributedCache MemoryCache() =>
        new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));

    private static Mock<IEduHubRepository> RepoReturning(IReadOnlyList<CourseDto> courses)
    {
        var repo = new Mock<IEduHubRepository>();
        repo.Setup(r => r.GetCoursesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(courses);
        return repo;
    }

    [Fact]
    public async Task GetCoursesAsync_LanDau_MissVaDocCsdl()
    {
        // Arrange
        var repo = RepoReturning(SampleCourses);
        var service = new CourseService(repo.Object, MemoryCache(), NullLogger<CourseService>.Instance);

        // Act
        var result = await service.GetCoursesAsync();

        // Assert
        Assert.False(result.FromCache);
        Assert.Equal(SampleCourses, result.Courses);
        repo.Verify(r => r.GetCoursesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetCoursesAsync_LanThuHai_HitVaKhongDocLaiCsdl()
    {
        // Arrange
        var repo = RepoReturning(SampleCourses);
        var service = new CourseService(repo.Object, MemoryCache(), NullLogger<CourseService>.Instance);
        await service.GetCoursesAsync();

        // Act
        var second = await service.GetCoursesAsync();

        // Assert
        Assert.True(second.FromCache);
        Assert.Equal(SampleCourses, second.Courses);
        repo.Verify(r => r.GetCoursesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetCoursesAsync_SauInvalidate_MissLai()
    {
        // Arrange
        var repo = RepoReturning(SampleCourses);
        var service = new CourseService(repo.Object, MemoryCache(), NullLogger<CourseService>.Instance);
        await service.GetCoursesAsync();

        // Act
        await service.InvalidateAsync();
        var result = await service.GetCoursesAsync();

        // Assert
        Assert.False(result.FromCache);
        repo.Verify(r => r.GetCoursesAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task GetCoursesAsync_LuuCacheVoiTtl60Giay()
    {
        // Arrange
        var cache = new Mock<IDistributedCache>();
        var service = new CourseService(RepoReturning(SampleCourses).Object, cache.Object, NullLogger<CourseService>.Instance);

        // Act
        await service.GetCoursesAsync();

        // Assert: đúng key và TTL tuyệt đối 60 giây
        cache.Verify(c => c.SetAsync(CourseService.ListKey, It.IsAny<byte[]>(),
            It.Is<DistributedCacheEntryOptions>(o => o.AbsoluteExpirationRelativeToNow == TimeSpan.FromSeconds(60)),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetCoursesAsync_RedisSap_VanTraDuLieuTuCsdl()
    {
        // Arrange: mọi lệnh cache đều ném lỗi như khi Redis không chạy
        var cache = new Mock<IDistributedCache>();
        cache.Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
             .ThrowsAsync(new InvalidOperationException("Redis is down"));
        cache.Setup(c => c.SetAsync(It.IsAny<string>(), It.IsAny<byte[]>(),
                 It.IsAny<DistributedCacheEntryOptions>(), It.IsAny<CancellationToken>()))
             .ThrowsAsync(new InvalidOperationException("Redis is down"));
        var service = new CourseService(RepoReturning(SampleCourses).Object, cache.Object, NullLogger<CourseService>.Instance);

        // Act
        var result = await service.GetCoursesAsync();

        // Assert
        Assert.False(result.FromCache);
        Assert.Equal(SampleCourses, result.Courses);
    }

    [Fact]
    public async Task InvalidateAsync_RedisSap_KhongNemLoi()
    {
        // Arrange
        var cache = new Mock<IDistributedCache>();
        cache.Setup(c => c.RemoveAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
             .ThrowsAsync(new InvalidOperationException("Redis is down"));
        var service = new CourseService(Mock.Of<IEduHubRepository>(), cache.Object, NullLogger<CourseService>.Instance);

        // Act
        var ex = await Record.ExceptionAsync(() => service.InvalidateAsync());

        // Assert
        Assert.Null(ex);
    }

    [Fact]
    public async Task GetCoursesAsync_CoSanTrongCache_DocCacheKhongDocCsdl()
    {
        // Arrange: cache đã chứa JSON của danh sách
        var cache = MemoryCache();
        await cache.SetAsync(CourseService.ListKey,
            Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(SampleCourses)));
        var repo = new Mock<IEduHubRepository>(MockBehavior.Strict);   // gọi repo là lỗi
        var service = new CourseService(repo.Object, cache, NullLogger<CourseService>.Instance);

        // Act
        var result = await service.GetCoursesAsync();

        // Assert
        Assert.True(result.FromCache);
        Assert.Equal(SampleCourses, result.Courses);
    }
}
