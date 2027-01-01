using CodeBrix.GameEngine.Rendering.Backbuffers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// Validates how <see cref="GpuTextureCache"/> spreads images over pages and what it drops.
/// </summary>
public class GpuTextureCacheTests
{
    //Ids no real image has: tests that run at the same time mark the ids of theirs as short-lived, for the whole process
    private const uint FirstId = 3_000_000_000;

    [Fact]
    public void an_image_keeps_its_page()
    {
        //Arrange
        using var cache = new GpuTextureCache();

        //Act
        var first = cache.PageCacheFor(FirstId + 7, 16, 16, mipmapped: false);
        cache.BeginFrame();
        var second = cache.PageCacheFor(FirstId + 7, 16, 16, mipmapped: false);

        //Assert
        second.Should().BeSameAs(first);
        cache.Bytes.Should().Be(16 * 16 * 4);
    }

    [Fact]
    public void more_images_than_a_page_takes_get_another_page()
    {
        //Arrange
        using var cache = new GpuTextureCache();

        //Act
        for (uint id = 0; id < GpuTextureCache.PageCapacity + 1; id++)
            cache.PageCacheFor(FirstId + id, 8, 8, mipmapped: false);

        //Assert
        cache.PageCount.Should().Be(2);
        cache.PageCacheFor(FirstId + 0, 8, 8, mipmapped: false).Should().NotBeSameAs(
            cache.PageCacheFor(FirstId + GpuTextureCache.PageCapacity, 8, 8, mipmapped: false));
    }

    [Fact]
    public void over_the_budget_the_pages_the_last_frame_did_not_use_are_dropped()
    {
        //Arrange
        using var cache = new GpuTextureCache(budgetBytes: 200 * 4);

        for (uint id = 0; id < GpuTextureCache.PageCapacity + 1; id++)
            cache.PageCacheFor(FirstId + id, 1, 1, mipmapped: false);

        cache.BeginFrame();
        cache.PageCacheFor(FirstId + GpuTextureCache.PageCapacity, 1, 1, mipmapped: false);
        cache.PageCacheFor(FirstId + 1000, 10, 10, mipmapped: false);

        //Act
        cache.BeginFrame();

        //Assert
        cache.PageCount.Should().Be(1);
        cache.Bytes.Should().Be((1 + 100) * 4);
    }

    [Fact]
    public void one_frame_that_needs_more_than_the_budget_does_not_keep_it()
    {
        //Arrange
        using var cache = new GpuTextureCache(budgetBytes: 100);
        cache.PageCacheFor(FirstId + 1, 100, 100, mipmapped: true);

        //Act
        cache.BeginFrame();

        //Assert
        cache.PageCount.Should().Be(0);
        cache.Bytes.Should().Be(0);
    }

    [Fact]
    public void the_image_of_a_render_target_goes_as_soon_as_a_frame_does_not_draw_it()
    {
        //Arrange
        using var cache = new GpuTextureCache();
        GpuTextureCache.NoteShortLived(4_000_000_001);
        GpuTextureCache.NoteShortLived(4_000_000_002);
        cache.PageCacheFor(FirstId + 7, 1, 1, mipmapped: false);
        cache.PageCacheFor(4_000_000_001, 10, 10, mipmapped: false);
        cache.PageCacheFor(4_000_000_002, 10, 10, mipmapped: false);

        //Act
        cache.BeginFrame();
        cache.PageCacheFor(4_000_000_002, 10, 10, mipmapped: false);
        var inTheNextFrame = cache.PageCount;
        cache.BeginFrame();

        //Assert - the ordinary image and the one that is still drawn stay
        inTheNextFrame.Should().Be(3);
        cache.PageCount.Should().Be(2);
        cache.Bytes.Should().Be((1 + 100) * 4);
    }
}
