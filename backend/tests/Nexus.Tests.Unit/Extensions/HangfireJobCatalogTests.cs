using Nexus.API.Extensions;
using Xunit;

namespace Nexus.Tests.Unit.Extensions;

/// <summary>
/// 定时作业目录测试
/// 锁定启动注册、暂停/恢复、cron 覆盖共用的单一事实源行为
/// </summary>
public class HangfireJobCatalogTests
{
    [Fact]
    public void Find_KnownJob_ShouldReturnDefinition()
    {
        var definition = HangfireJobCatalog.Find("database-backup");

        Assert.NotNull(definition);
        Assert.Equal("database-backup", definition.Id);
        Assert.False(string.IsNullOrWhiteSpace(definition.DefaultCron));
        Assert.NotNull(definition.Register);
    }

    [Fact]
    public void Find_UnknownJob_ShouldReturnNull()
    {
        Assert.Null(HangfireJobCatalog.Find("not-a-real-job"));
    }

    [Fact]
    public void ResolveCron_WithOverride_ShouldPreferOverride()
    {
        var definition = HangfireJobCatalog.Find("database-backup")!;
        var overrides = new Dictionary<string, string> { ["database-backup"] = "0 5 * * *" };

        Assert.Equal("0 5 * * *", HangfireJobCatalog.ResolveCron(definition, overrides));
    }

    [Fact]
    public void ResolveCron_WithoutOverride_ShouldUseDefault()
    {
        var definition = HangfireJobCatalog.Find("database-backup")!;

        Assert.Equal(definition.DefaultCron, HangfireJobCatalog.ResolveCron(definition, new Dictionary<string, string>()));
    }

    [Fact]
    public void ResolveCron_EmptyOverride_ShouldFallBackToDefault()
    {
        var definition = HangfireJobCatalog.Find("database-backup")!;
        var overrides = new Dictionary<string, string> { ["database-backup"] = "  " };

        Assert.Equal(definition.DefaultCron, HangfireJobCatalog.ResolveCron(definition, overrides));
    }

    [Fact]
    public void Jobs_ShouldContainAllRegisteredJobIds()
    {
        // 与调度页 JobMeta 对齐的 10 个内置作业
        var ids = HangfireJobCatalog.Jobs.Select(j => j.Id).ToHashSet();

        Assert.Contains("audit-cleanup", ids);
        Assert.Contains("ai-photo-processing", ids);
        Assert.Contains("quota-recalculation", ids);
        Assert.Contains("quota-warning", ids);
        Assert.Contains("storage-usage-history", ids);
        Assert.Contains("chunk-cleanup", ids);
        Assert.Contains("database-backup", ids);
        Assert.Contains("refresh-token-cleanup", ids);
        Assert.Contains("snapshot-retention-cleanup", ids);
        Assert.Contains("fulltext-index-rebuild", ids);
    }
}
