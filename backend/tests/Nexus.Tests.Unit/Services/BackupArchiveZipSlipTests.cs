using System.IO.Compression;
using System.Text;
using System.Security.Cryptography;
using System.Text.Json;
using FluentAssertions;
using Nexus.Core.Services;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 备份归档解压的 Zip Slip 防护测试。
/// 归档条目名不可信：`../` 或绝对路径会把文件写到目标目录之外。
/// </summary>
public class BackupArchiveZipSlipTests : IDisposable
{
    private readonly string _workDir =
        Path.Combine(Path.GetTempPath(), $"nexus_zipslip_{Guid.NewGuid():N}");

    public BackupArchiveZipSlipTests()
    {
        Directory.CreateDirectory(_workDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_workDir, recursive: true); } catch { /* 清理失败不影响结论 */ }
    }

    private string CreateArchive(string entryName)
    {
        var archivePath = Path.Combine(_workDir, $"archive_{Guid.NewGuid():N}.zip");
        using var fs = File.Create(archivePath);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Create);
        var payload = new UTF8Encoding(false).GetBytes("payload");
        var manifest = new
        {
            type = "Full",
            createdUtc = DateTime.UtcNow,
            allFiles = new[] { new { path = entryName, size = payload.LongLength, lastWriteUtc = DateTime.UtcNow, sha256 = Convert.ToHexString(SHA256.HashData(payload)) } },
            entries = new[] { new { path = entryName, size = payload.LongLength, lastWriteUtc = DateTime.UtcNow, sha256 = Convert.ToHexString(SHA256.HashData(payload)) } },
            deletedPaths = Array.Empty<string>()
        };
        var manifestEntry = zip.CreateEntry(BackupArchive.ManifestEntryName);
        using (var manifestWriter = new StreamWriter(manifestEntry.Open(), new UTF8Encoding(false)))
        {
            manifestWriter.Write(JsonSerializer.Serialize(manifest, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
        }
        var entry = zip.CreateEntry(entryName);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write("payload");
        return archivePath;
    }

    [Fact]
    public async Task 正常条目_应解压到目标目录()
    {
        var archive = CreateArchive("sub/file.txt");
        var target = Path.Combine(_workDir, "out");
        Directory.CreateDirectory(target);

        var count = await BackupArchive.ExtractArchiveAsync(archive, target, password: null);

        count.Should().Be(1);
        File.Exists(Path.Combine(target, "sub", "file.txt")).Should().BeTrue();
    }

    [Fact]
    public async Task 含上跳目录的条目_应拒绝解压()
    {
        // 用唯一文件名，避免命中历史运行/并行测试留下的同名临时文件
        var escapedName = $"escaped_{Guid.NewGuid():N}.txt";
        var archive = CreateArchive($"../../{escapedName}");
        var target = Path.Combine(_workDir, "out");
        Directory.CreateDirectory(target);

        var act = async () => await BackupArchive.ExtractArchiveAsync(archive, target, password: null);

        await act.Should().ThrowAsync<InvalidDataException>()
            .WithMessage("*路径穿越*");

        // 关键断言：逃逸文件确实没有被写出去
        File.Exists(Path.Combine(Path.GetDirectoryName(_workDir)!, escapedName)).Should().BeFalse();
    }

    [Fact]
    public async Task 同前缀兄弟目录条目_应拒绝解压()
    {
        // 目标目录 out 的兄弟 outEvil：只比字符串前缀会被绕过
        var archive = CreateArchive("../outEvil/escaped.txt");
        var target = Path.Combine(_workDir, "out");
        Directory.CreateDirectory(target);

        var act = async () => await BackupArchive.ExtractArchiveAsync(archive, target, password: null);

        await act.Should().ThrowAsync<InvalidDataException>();
        Directory.Exists(Path.Combine(_workDir, "outEvil")).Should().BeFalse();
    }
}
