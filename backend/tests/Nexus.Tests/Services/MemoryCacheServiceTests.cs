using Microsoft.Extensions.Logging;
using Moq;
using Nexus.Core.Services;

namespace Nexus.Tests.Services;

public class MemoryCacheServiceTests : IDisposable
{
    private readonly MemoryCacheService _cache;

    public MemoryCacheServiceTests()
    {
        var logger = new Mock<ILogger<MemoryCacheService>>();
        _cache = new MemoryCacheService(logger.Object);
    }

    public void Dispose() => _cache.Dispose();

    [Fact]
    public async Task GetAsync_不存在的Key_返回默认值()
    {
        var result = await _cache.GetAsync<string>("nonexistent");
        Assert.Null(result);
    }

    [Fact]
    public async Task SetAsync_然后GetAsync_返回缓存值()
    {
        await _cache.SetAsync("key1", "value1");
        var result = await _cache.GetAsync<string>("key1");
        Assert.Equal("value1", result);
    }

    [Fact]
    public async Task SetAsync_带过期时间_过期后返回默认值()
    {
        await _cache.SetAsync("expiring", "data", TimeSpan.FromMilliseconds(50));
        var before = await _cache.GetAsync<string>("expiring");
        Assert.Equal("data", before);

        await Task.Delay(100);
        var after = await _cache.GetAsync<string>("expiring");
        Assert.Null(after);
    }

    [Fact]
    public async Task RemoveAsync_删除已有Key()
    {
        await _cache.SetAsync("toRemove", 42);
        await _cache.RemoveAsync("toRemove");
        var result = await _cache.GetAsync<int?>("toRemove");
        Assert.Null(result);
    }

    [Fact]
    public async Task RemoveByPatternAsync_按模式删除()
    {
        await _cache.SetAsync("user:1:name", "Alice");
        await _cache.SetAsync("user:1:email", "alice@test.com");
        await _cache.SetAsync("user:2:name", "Bob");

        await _cache.RemoveByPatternAsync("user:1");

        Assert.Null(await _cache.GetAsync<string>("user:1:name"));
        Assert.Null(await _cache.GetAsync<string>("user:1:email"));
        Assert.Equal("Bob", await _cache.GetAsync<string>("user:2:name"));
    }

    [Fact]
    public async Task ExistsAsync_存在返回True_不存在返回False()
    {
        await _cache.SetAsync("exists", true);
        Assert.True(await _cache.ExistsAsync("exists"));
        Assert.False(await _cache.ExistsAsync("notexists"));
    }

    [Fact]
    public async Task GetOrSetAsync_缓存命中_不调用Factory()
    {
        await _cache.SetAsync("cached", "original");
        var callCount = 0;

        var result = await _cache.GetOrSetAsync("cached", async () =>
        {
            callCount++;
            return await Task.FromResult("new");
        });

        Assert.Equal("original", result);
        Assert.Equal(0, callCount);
    }

    [Fact]
    public async Task GetOrSetAsync_缓存未命中_调用Factory并缓存()
    {
        var result = await _cache.GetOrSetAsync("new_key", async () =>
        {
            return await Task.FromResult("computed");
        }, TimeSpan.FromMinutes(5));

        Assert.Equal("computed", result);

        var cached = await _cache.GetAsync<string>("new_key");
        Assert.Equal("computed", cached);
    }

    [Fact]
    public async Task GetOrSetAsync_雷群保护_并发只调用一次Factory()
    {
        var callCount = 0;
        var tasks = Enumerable.Range(0, 10).Select(_ =>
            _cache.GetOrSetAsync("thundering", async () =>
            {
                Interlocked.Increment(ref callCount);
                await Task.Delay(50);
                return "result";
            }, TimeSpan.FromMinutes(5))
        ).ToArray();

        var results = await Task.WhenAll(tasks);

        // 雷群保护：即使 10 个并发请求，factory 应只被调用 1 次
        Assert.Equal(1, callCount);
        foreach (var result in results)
        {
            Assert.Equal("result", result);
        }
    }

    [Fact]
    public async Task ExistsAsync_过期后返回False()
    {
        await _cache.SetAsync("temp", "data", TimeSpan.FromMilliseconds(50));
        Assert.True(await _cache.ExistsAsync("temp"));

        await Task.Delay(100);
        Assert.False(await _cache.ExistsAsync("temp"));
    }

    [Fact]
    public async Task SetAsync_覆盖已有值()
    {
        await _cache.SetAsync("key", "v1");
        await _cache.SetAsync("key", "v2");
        var result = await _cache.GetAsync<string>("key");
        Assert.Equal("v2", result);
    }
}
