using RSipe.App.Products;
using RSipe.App.Tests.Support;
using RSipe.Lib.Products;

namespace RSipe.App.Tests;

public sealed class ProductCacheTests
{
    private static readonly ProductLookup Found = new(ProductLookupStatus.Found, new ProductInfo("Rice", null, [], null, null));

    [Fact]
    public void Put_KeepsFoundAndNotFound_ForADay_ButNotAFailedCall()
    {
        var clock = new TestClock();
        var cache = new ProductCache(clock);

        cache.Put("1", Found);
        cache.Put("2", ProductLookup.NotFound);
        cache.Put("3", ProductLookup.Unavailable);

        Assert.True(cache.TryGet("1", out var kept));
        Assert.Equal("Rice", kept.Product!.Name);
        Assert.True(cache.TryGet("2", out var unknown));
        Assert.Equal(ProductLookupStatus.NotFound, unknown.Status);
        Assert.False(cache.TryGet("3", out _));

        clock.Advance(ProductCache.Lifetime - TimeSpan.FromSeconds(1));
        Assert.True(cache.TryGet("1", out _));
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.False(cache.TryGet("1", out _));
    }

    [Fact]
    public void Put_PastTheCapacity_DropsTheExpiredFirst_ThenTheOldestHalf()
    {
        var clock = new TestClock();
        var cache = new ProductCache(clock);
        for (var index = 0; index < ProductCache.Capacity; index++)
        {
            cache.Put($"old-{index}", Found);
        }

        clock.Advance(ProductCache.Lifetime + TimeSpan.FromHours(1));
        cache.Put("new-1", Found);
        Assert.False(cache.TryGet("old-0", out _));
        Assert.True(cache.TryGet("new-1", out _));

        // All fresh now: one more past the capacity drops the oldest half, not the newest.
        for (var index = 0; index < ProductCache.Capacity; index++)
        {
            clock.Advance(TimeSpan.FromSeconds(1));
            cache.Put($"fresh-{index}", Found);
        }

        clock.Advance(TimeSpan.FromSeconds(1));
        cache.Put("last", Found);

        Assert.True(cache.TryGet("last", out _));
        Assert.True(cache.TryGet($"fresh-{ProductCache.Capacity - 1}", out _));
        Assert.False(cache.TryGet("fresh-0", out _));
    }
}
