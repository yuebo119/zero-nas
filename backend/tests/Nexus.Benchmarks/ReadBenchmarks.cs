using BenchmarkDotNet.Attributes;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;
using PalORM;
using PalORM.Sqlite;
using SqlSugar;
// SqlSugar 与 PalORM 都有 SqliteProvider 类型，迁移过渡期用别名区分
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace Nexus.Benchmarks;

/// <summary>
/// 读路径微基准：全部走真实仓储方法，对模板库只读（GlobalSetup 拷贝一次，迭代间不重置）。
/// 样本 ID 与 SeedData 的确定性 Id  scheme 对应。
/// </summary>
[MemoryDiagnoser]
public class ReadBenchmarks
{
    private const string UserId = "bench-user-0050";
    private const string Username = "benchuser0050";
    private const string MediaUserId = "bench-user-000";
    private const string TopFolderId = "bench-folder-050-02";
    private const string SubFolderId = "bench-folder-050-02-03";
    private const string DeepFileId = "bench-file-050-02-03-04";
    private const string SettingKey = "bench.storage.key001";

    private ISqlSugarClient _db = null!;
    private DataSessionPool<PalSqliteProvider> _pool = null!;
    private UserRepository _userRepo = null!;
    private FileRepository _fileRepo = null!;
    private MediaRepository _mediaRepo = null!;
    private AuditRepository _auditRepo = null!;
    private SearchRepository _searchRepo = null!;
    private SettingsRepository _settingsRepo = null!;

    [GlobalSetup]
    public void Setup()
    {
        var workDb = BenchmarkPaths.WorkDb("read");
        BenchmarkDb.CopyFresh(workDb);
        _db = BenchmarkDb.Create(workDb);
        _pool = BenchmarkDb.CreatePool(workDb);
        _userRepo = new UserRepository(_pool, new MemoryCache(new MemoryCacheOptions()));
        _fileRepo = new FileRepository(_pool);
        _mediaRepo = new MediaRepository(_pool);
        _auditRepo = new AuditRepository(_pool);
        _searchRepo = new SearchRepository(_pool, NullLogger<SearchRepository>.Instance);
        _settingsRepo = new SettingsRepository(_pool, NullLogger<SettingsRepository>.Instance);
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        (_db as IDisposable)?.Dispose();
        (_pool as IAsyncDisposable)?.DisposeAsync();
    }

    [Benchmark]
    public async Task<User?> User_GetByUsername() => await _userRepo.GetByUsernameAsync(Username);

    [Benchmark]
    public async Task<int> User_GetAllPaged()
    {
        var (_, total) = await _userRepo.GetAllAsync(1, 50);
        return total;
    }

    [Benchmark]
    public async Task<User?> User_GetByIdWithQuota() => await _userRepo.GetByIdWithQuotaAsync(UserId);

    [Benchmark]
    public async Task<int> File_GetFilesPaged()
    {
        var (_, total) = await _fileRepo.GetFilesAsync(UserId, null, null, null, "name", "asc", 1, 50);
        return total;
    }

    [Benchmark]
    public async Task<int> File_GetChildren()
        => (await _fileRepo.GetChildrenAsync(SubFolderId, UserId)).Count();

    [Benchmark]
    public async Task<int> File_GetBreadcrumbs()
        => (await _fileRepo.GetBreadcrumbsAsync(DeepFileId)).Count();

    [Benchmark]
    public async Task<int> File_GetAllChildrenRecursive()
        => (await _fileRepo.GetAllChildrenAsync(TopFolderId)).Count();

    [Benchmark]
    public async Task<int> Media_GetPhotos()
    {
        var (items, _) = await _mediaRepo.GetPhotosAsync(MediaUserId, null, null, null, null, 1, 50);
        return items.Count();
    }

    [Benchmark]
    public async Task<int> Audit_CountByAction()
        => (await _auditRepo.GetCountByActionAsync()).Count;

    [Benchmark]
    public async Task<int> Audit_CountByEntityType()
        => (await _auditRepo.GetCountByEntityTypeAsync()).Count;

    [Benchmark]
    public async Task<int> Search_SearchFiles()
    {
        var (items, _) = await _searchRepo.SearchFilesAsync(UserId, "file", null, 1, 50);
        return items.Count();
    }

    [Benchmark]
    public async Task<int> Search_Suggestions()
        => (await _searchRepo.GetFileNameSuggestionsAsync(UserId, "file", 10)).Count();

    [Benchmark]
    public async Task<string?> Settings_GetByKey()
        => (await _settingsRepo.GetSettingByKeyAsync(SettingKey))?.Value;

    [Benchmark]
    public async Task<FileStats> File_GetStats() => await _fileRepo.GetFileStatsAsync();
}
