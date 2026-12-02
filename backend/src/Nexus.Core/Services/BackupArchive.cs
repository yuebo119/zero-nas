using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Nexus.Core.Entities;
using Nexus.Core.Helpers;

namespace Nexus.Core.Services;

/// <summary>
/// 备份归档格式与工具
///
/// 归档结构：单个 zip 文件（可选 AES-256 加密外层），zip 内包含 __manifest__.json
/// 与本次入包的文件。manifest 记录完整文件清单（AllFiles，含哈希）与增量时的
/// 变更文件（Entries）与删除列表（DeletedPaths）。
///
/// 加密方案：Encrypt-then-MAC。PBKDF2-SHA256（60 万轮）从口令派生 64 字节，
/// 前 32 字节为 AES-256-CBC 密钥，后 32 字节为 HMAC-SHA256 密钥；
/// 文件头为 magic(4) + version(1) + salt(16) + iv(16) + tag(32)，tag 覆盖头部与全部密文。
/// </summary>
public static class BackupArchive
{
    /// <summary>manifest 在 zip 内的条目名</summary>
    public const string ManifestEntryName = "__manifest__.json";

    /// <summary>加密归档扩展名</summary>
    public const string EncryptedExtension = ".enc";

    private static readonly byte[] Magic = "NXBE"u8.ToArray();
    private const int MagicSize = 4;
    private const byte FormatVersion = 1;
    private const int SaltSize = 16;
    private const int IvSize = 16;
    private const int TagSize = 32;
    private const int HeaderSize = MagicSize + 1 + SaltSize + IvSize + TagSize;
    private const int Pbkdf2Iterations = 600_000;
    private const int DerivedKeyBytes = 64; // 32 AES 密钥 + 32 HMAC 密钥

    private static readonly JsonSerializerOptions ManifestJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    /// <summary>
    /// 生成归档文件名（加密时带 .enc 后缀）。
    /// 带短随机后缀：同一分钟内连续备份（手动连点、测试）不会互相覆盖
    /// </summary>
    public static string BuildArchiveFileName(DateTime timestamp, bool encrypted) =>
        $"backup_{timestamp:yyyyMMdd_HHmmss}_{Guid.NewGuid().ToString("N")[..8]}.zip{(encrypted ? EncryptedExtension : "")}";

    /// <summary>
    /// 判断归档文件是否加密（按扩展名）
    /// </summary>
    public static bool IsEncryptedFile(string path) =>
        path.EndsWith(EncryptedExtension, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 计算文件 SHA-256（大写十六进制）
    /// </summary>
    public static string ComputeFileHash(string path)
    {
        using var stream = File.OpenRead(path);
        using var sha = SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(stream));
    }

    /// <summary>
    /// 构建备份 manifest 并计算变更集
    /// </summary>
    /// <param name="sourcePath">源目录</param>
    /// <param name="previous">上一版本 manifest（增量基线；null 时等价于完整备份）</param>
    /// <param name="isFull">是否完整备份（完整备份忽略 previous 全量入包）</param>
    public static BackupManifest BuildManifest(
        string sourcePath,
        BackupManifest? previous,
        bool isFull,
        CancellationToken cancellationToken = default)
    {
        var manifest = new BackupManifest
        {
            Type = isFull ? BackupTypes.Full : BackupTypes.Incremental,
            CreatedUtc = DateTime.UtcNow
        };

        var previousByPath = previous?.AllFiles
            .ToDictionary(f => f.Path, StringComparer.OrdinalIgnoreCase)
            ?? new Dictionary<string, ManifestFile>(StringComparer.OrdinalIgnoreCase);

        var currentPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in Directory.EnumerateFiles(sourcePath, "*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var relativePath = Path.GetRelativePath(sourcePath, file);
            currentPaths.Add(relativePath);

            var info = new FileInfo(file);
            var hash = ComputeFileHash(file);
            var entry = new ManifestFile(relativePath, info.Length, info.LastWriteTimeUtc, hash);

            manifest.AllFiles.Add(entry);

            // 完整备份全量入包；增量时与基线逐项比对（大小/时间/哈希）
            var unchanged = !isFull
                && previousByPath.TryGetValue(relativePath, out var prev)
                && prev.Size == entry.Size
                && prev.LastWriteUtc == entry.LastWriteUtc
                && string.Equals(prev.Sha256, entry.Sha256, StringComparison.OrdinalIgnoreCase);

            if (isFull || !unchanged)
            {
                manifest.Entries.Add(entry);
            }
        }

        // 相对上一版本被删除的文件（完整备份不记录删除，恢复时以完整包为准）
        if (!isFull && previous != null)
        {
            manifest.DeletedPaths = previous.AllFiles
                .Select(f => f.Path)
                .Where(p => !currentPaths.Contains(p))
                .ToList();
        }

        return manifest;
    }

    /// <summary>
    /// 写归档：manifest + 变更文件入 zip，可选加密
    /// </summary>
    public static async Task WriteArchiveAsync(
        string sourcePath,
        BackupManifest manifest,
        string archivePath,
        bool compress,
        string? password,
        CancellationToken cancellationToken = default)
    {
        var directory = Path.GetDirectoryName(archivePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var encrypted = !string.IsNullOrEmpty(password);
        var tempZip = archivePath + ".tmp";

        try
        {
            await using (var zipStream = File.Create(tempZip))
            {
                using var archive = new ZipArchive(zipStream, ZipArchiveMode.Create);

                var manifestEntry = archive.CreateEntry(ManifestEntryName, CompressionLevel.Optimal);
                await using (var entryStream = manifestEntry.Open())
                {
                    await JsonSerializer.SerializeAsync(entryStream, manifest, ManifestJsonOptions, cancellationToken);
                }

                foreach (var entry in manifest.Entries)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var sourceFile = Path.Combine(sourcePath, entry.Path);
                    if (!File.Exists(sourceFile))
                    {
                        throw new FileNotFoundException("扫描后源文件消失，备份已中止", sourceFile);
                    }

                    // zip 条目名统一用 / 分隔（规范要求，保证第三方工具可解压）
                    var zipEntry = archive.CreateEntry(
                        entry.Path.Replace('\\', '/'),
                        compress ? CompressionLevel.Optimal : CompressionLevel.NoCompression);

                    await using var entryStream = zipEntry.Open();
                    await using var fileStream = File.OpenRead(sourceFile);
                    if (fileStream.Length != entry.Size)
                    {
                        throw new InvalidDataException($"扫描后源文件大小变化，备份已中止: {entry.Path}");
                    }

                    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    var buffer = new byte[81920];
                    int read;
                    while ((read = await fileStream.ReadAsync(buffer, cancellationToken)) > 0)
                    {
                        hash.AppendData(buffer, 0, read);
                        await entryStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    }

                    var actualHash = Convert.ToHexString(hash.GetHashAndReset());
                    if (!string.Equals(actualHash, entry.Sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidDataException($"扫描后源文件内容变化，备份已中止: {entry.Path}");
                    }
                }
            }

            if (encrypted)
            {
                await EncryptFileAsync(tempZip, archivePath, password!, cancellationToken);
            }
            else
            {
                File.Move(tempZip, archivePath);
            }
        }
        finally
        {
            if (File.Exists(tempZip))
            {
                try { File.Delete(tempZip); }
                catch (IOException) { /* 临时文件清理失败不影响备份结果 */ }
            }
        }
    }

    /// <summary>
    /// 读取归档内的 manifest；文件不存在返回 null，解密失败抛异常
    /// </summary>
    public static async Task<BackupManifest?> ReadManifestAsync(
        string archivePath,
        string? password,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(archivePath)) return null;

        var encrypted = IsEncryptedFile(archivePath);
        var openPath = archivePath;
        string? tempDecrypted = null;

        try
        {
            if (encrypted)
            {
                tempDecrypted = archivePath + ".manifest.tmp";
                await DecryptFileAsync(archivePath, tempDecrypted, password ?? string.Empty, cancellationToken);
                openPath = tempDecrypted;
            }

            await using var stream = File.OpenRead(openPath);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

            var manifestEntry = archive.GetEntry(ManifestEntryName)
                ?? throw new InvalidDataException($"归档缺少 manifest: {archivePath}");

            await using var entryStream = manifestEntry.Open();
            return await JsonSerializer.DeserializeAsync<BackupManifest>(
                entryStream, ManifestJsonOptions, cancellationToken);
        }
        finally
        {
            if (tempDecrypted != null && File.Exists(tempDecrypted))
            {
                try { File.Delete(tempDecrypted); }
                catch (IOException) { /* 忽略临时文件清理失败 */ }
            }
        }
    }

    /// <summary>
    /// 解压归档到目标目录（不含 manifest 条目），每解出一个文件回调一次
    /// </summary>
    /// <param name="shouldExtract">提取前过滤（入参为归一化相对路径；返回 false 跳过）</param>
    /// <param name="onFileExtracted">每解出一个文件后回调</param>
    public static async Task<int> ExtractArchiveAsync(
        string archivePath,
        string targetDirectory,
        string? password,
        Func<string, bool>? shouldExtract = null,
        Action<ManifestFile>? onFileExtracted = null,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(archivePath))
        {
            throw new FileNotFoundException("备份归档不存在", archivePath);
        }

        var encrypted = IsEncryptedFile(archivePath);
        var openPath = archivePath;
        string? tempDecrypted = null;
        var extracted = 0;

        try
        {
            if (encrypted)
            {
                tempDecrypted = archivePath + ".extract.tmp";
                await DecryptFileAsync(archivePath, tempDecrypted, password ?? string.Empty, cancellationToken);
                openPath = tempDecrypted;
            }

            await using var stream = File.OpenRead(openPath);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

            var manifestEntry = archive.GetEntry(ManifestEntryName)
                ?? throw new InvalidDataException($"归档缺少 manifest: {archivePath}");
            BackupManifest manifest;
            await using (var manifestStream = manifestEntry.Open())
            {
                manifest = await JsonSerializer.DeserializeAsync<BackupManifest>(manifestStream, ManifestJsonOptions, cancellationToken)
                    ?? throw new InvalidDataException("归档 manifest 为空");
            }

            var expectedByPath = manifest.Entries.ToDictionary(f => f.Path.Replace('\\', '/'), StringComparer.OrdinalIgnoreCase);
            var extractedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var entry in archive.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // 跳过目录条目与 manifest
                if (entry.FullName.EndsWith('/') || entry.FullName == ManifestEntryName) continue;

                var relativePath = entry.FullName.Replace('\\', '/');
                if (!expectedByPath.TryGetValue(relativePath, out var expected))
                {
                    throw new InvalidDataException($"归档包含 manifest 未声明的文件: {relativePath}");
                }

                if (shouldExtract != null && !shouldExtract(relativePath)) continue;

                // Zip Slip 防护：归档条目名不可信。`../../x` 或绝对路径会把文件
                // 写到目标目录之外；备份归档是磁盘上的历史文件，可能被替换或篡改。
                if (Path.IsPathRooted(relativePath)
                    || relativePath.Split('/').Any(s => s is ".." or "."))
                {
                    throw new InvalidDataException(
                        $"归档条目含非法路径，疑似路径穿越: {entry.FullName}");
                }

                var destPath = Path.Combine(targetDirectory, relativePath);
                if (!PathHelper.IsWithinRoot(destPath, targetDirectory))
                {
                    throw new InvalidDataException(
                        $"归档条目超出目标目录，疑似路径穿越: {entry.FullName}");
                }

                var destDirectory = Path.GetDirectoryName(destPath);
                if (!string.IsNullOrEmpty(destDirectory))
                {
                    Directory.CreateDirectory(destDirectory);
                }

                if (entry.Length != expected.Size)
                {
                    throw new InvalidDataException($"归档文件大小与 manifest 不一致: {relativePath}");
                }

                var tempPath = destPath + $".extract-{Guid.NewGuid():N}.tmp";
                try
                {
                    string actualHash;
                    await using (var entryStream = entry.Open())
                    await using (var fileStream = File.Create(tempPath))
                    {
                        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                        var buffer = new byte[81920];
                        int read;
                        while ((read = await entryStream.ReadAsync(buffer, cancellationToken)) > 0)
                        {
                            hash.AppendData(buffer, 0, read);
                            await fileStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                        }

                        actualHash = Convert.ToHexString(hash.GetHashAndReset());
                    }

                    if (!string.Equals(actualHash, expected.Sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidDataException($"归档文件哈希与 manifest 不一致: {relativePath}");
                    }

                    File.Move(tempPath, destPath, overwrite: true);
                }
                finally
                {
                    if (File.Exists(tempPath))
                    {
                        File.Delete(tempPath);
                    }
                }

                extractedPaths.Add(relativePath);
                extracted++;
                onFileExtracted?.Invoke(new ManifestFile(
                    relativePath,
                    expected.Size,
                    expected.LastWriteUtc,
                    expected.Sha256));
            }

            var missing = expectedByPath.Keys
                .Where(path => !extractedPaths.Contains(path) && (shouldExtract == null || shouldExtract(path)))
                .ToList();
            if (missing.Count > 0)
            {
                throw new InvalidDataException($"归档缺少 manifest 声明的文件: {string.Join(", ", missing)}");
            }

            return extracted;
        }
        finally
        {
            if (tempDecrypted != null && File.Exists(tempDecrypted))
            {
                try { File.Delete(tempDecrypted); }
                catch (IOException) { /* 忽略临时文件清理失败 */ }
            }
        }
    }

    /// <summary>
    /// 规划恢复链：从目标版本向前找最近的完整备份，返回按版本顺序排列的归档链
    /// </summary>
    /// <exception cref="InvalidOperationException">目标版本前找不到完整备份时抛出</exception>
    public static List<BackupHistory> PlanRestoreChain(List<BackupHistory> histories, string targetVersionId)
    {
        var completed = histories
            .Where(h => h.Status == BackupStatuses.Completed)
            .OrderBy(h => h.VersionNumber)
            .ToList();

        var targetIndex = completed.FindIndex(h => h.Id == targetVersionId);
        if (targetIndex < 0) return [];

        var fullIndex = targetIndex;
        while (fullIndex >= 0 && completed[fullIndex].Type != BackupTypes.Full)
        {
            fullIndex--;
        }

        if (fullIndex < 0)
        {
            throw new InvalidOperationException("恢复链中找不到完整备份，该版本不可恢复");
        }

        return completed.Skip(fullIndex).Take(targetIndex - fullIndex + 1).ToList();
    }

    #region 加密

    /// <summary>
    /// 加密文件（Encrypt-then-MAC，格式见类型注释）
    /// </summary>
    public static async Task EncryptFileAsync(
        string sourceFile,
        string destFile,
        string password,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var iv = RandomNumberGenerator.GetBytes(IvSize);
        var (encryptionKey, macKey) = DeriveKeys(password, salt);

        var tempCipher = destFile + ".ct";
        try
        {
            using (var aes = Aes.Create())
            {
                aes.Key = encryptionKey;
                aes.IV = iv;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;

                await using var cipherStream = File.Create(tempCipher);
                await using var cryptoStream = new CryptoStream(cipherStream, aes.CreateEncryptor(), CryptoStreamMode.Write);
                await using var sourceStream = File.OpenRead(sourceFile);
                await sourceStream.CopyToAsync(cryptoStream, cancellationToken);
            }

            byte[] tag;
            using (var hmac = new HMACSHA256(macKey))
            {
                hmac.TransformBlock(Magic, 0, Magic.Length, null, 0);
                hmac.TransformBlock(new[] { FormatVersion }, 0, 1, null, 0);
                hmac.TransformBlock(salt, 0, salt.Length, null, 0);
                hmac.TransformBlock(iv, 0, iv.Length, null, 0);
                await HashFileIntoHmacAsync(hmac, tempCipher, cancellationToken);
                hmac.TransformFinalBlock([], 0, 0);
                tag = hmac.Hash ?? throw new InvalidOperationException("HMAC 计算失败");
            }

            await using var destStream = File.Create(destFile);
            await destStream.WriteAsync(Magic, cancellationToken);
            await destStream.WriteAsync(new[] { FormatVersion }, cancellationToken);
            await destStream.WriteAsync(salt, cancellationToken);
            await destStream.WriteAsync(iv, cancellationToken);
            await destStream.WriteAsync(tag, cancellationToken);

            await using var cipherInput = File.OpenRead(tempCipher);
            await cipherInput.CopyToAsync(destStream, cancellationToken);
        }
        finally
        {
            if (File.Exists(tempCipher))
            {
                try { File.Delete(tempCipher); }
                catch (IOException) { /* 忽略临时文件清理失败 */ }
            }
        }
    }

    /// <summary>
    /// 解密文件；密码错误或文件被篡改时抛 CryptographicException
    /// </summary>
    public static async Task DecryptFileAsync(
        string sourceFile,
        string destFile,
        string password,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);

        await using var sourceStream = File.OpenRead(sourceFile);
        var header = new byte[HeaderSize];
        var read = await sourceStream.ReadAtLeastAsync(header, HeaderSize, throwOnEndOfStream: true, cancellationToken);
        if (read < HeaderSize)
        {
            throw new InvalidDataException("加密文件头不完整");
        }

        if (!header.AsSpan(0, Magic.Length).SequenceEqual(Magic))
        {
            throw new InvalidDataException("不是有效的加密备份文件");
        }

        if (header[Magic.Length] != FormatVersion)
        {
            throw new InvalidDataException($"不支持的加密格式版本: {header[Magic.Length]}");
        }

        var salt = header.AsSpan(Magic.Length + 1, SaltSize).ToArray();
        var iv = header.AsSpan(Magic.Length + 1 + SaltSize, IvSize).ToArray();
        var expectedTag = header.AsSpan(Magic.Length + 1 + SaltSize + IvSize, TagSize).ToArray();

        var (encryptionKey, macKey) = DeriveKeys(password, salt);

        // 验 MAC：头部前 37 字节 + 全部密文
        using (var hmac = new HMACSHA256(macKey))
        {
            hmac.TransformBlock(header, 0, Magic.Length + 1 + SaltSize + IvSize, null, 0);
            await HashStreamIntoHmacAsync(hmac, sourceStream, cancellationToken);
            hmac.TransformFinalBlock([], 0, 0);

            var actualTag = hmac.Hash ?? throw new InvalidOperationException("HMAC 计算失败");
            if (!CryptographicOperations.FixedTimeEquals(actualTag, expectedTag))
            {
                throw new CryptographicException("备份密码错误或文件已被篡改");
            }
        }

        sourceStream.Position = HeaderSize;
        using var aes = Aes.Create();
        aes.Key = encryptionKey;
        aes.IV = iv;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        await using var cryptoStream = new CryptoStream(sourceStream, aes.CreateDecryptor(), CryptoStreamMode.Read);
        await using var destStream = File.Create(destFile);
        await cryptoStream.CopyToAsync(destStream, cancellationToken);
    }

    private static (byte[] EncryptionKey, byte[] MacKey) DeriveKeys(string password, byte[] salt)
    {
        var derived = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Pbkdf2Iterations,
            HashAlgorithmName.SHA256,
            DerivedKeyBytes);

        return (derived[..32], derived[32..]);
    }

    private static async Task HashFileIntoHmacAsync(
        HMAC hmac,
        string filePath,
        CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(filePath);
        await HashStreamIntoHmacAsync(hmac, stream, cancellationToken);
    }

    private static async Task HashStreamIntoHmacAsync(
        HMAC hmac,
        Stream stream,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[81920];
        int bytesRead;
        while ((bytesRead = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken)) > 0)
        {
            hmac.TransformBlock(buffer, 0, bytesRead, null, 0);
        }
    }

    #endregion
}

/// <summary>
/// 备份 manifest：完整文件清单 + 增量变更集 + 删除列表
/// </summary>
public class BackupManifest
{
    /// <summary>本备份类型（Full/Incremental）</summary>
    public string Type { get; set; } = BackupTypes.Full;

    /// <summary>manifest 生成时间（UTC）</summary>
    public DateTime CreatedUtc { get; set; }

    /// <summary>本次入包的文件（增量时仅含变更文件）</summary>
    public List<ManifestFile> Entries { get; set; } = [];

    /// <summary>该时间点的完整文件清单（含未入包的未变更文件）</summary>
    public List<ManifestFile> AllFiles { get; set; } = [];

    /// <summary>相对上一版本被删除的文件（相对路径）</summary>
    public List<string> DeletedPaths { get; set; } = [];
}

/// <summary>
/// manifest 文件条目
/// </summary>
public record ManifestFile(string Path, long Size, DateTime LastWriteUtc, string Sha256);
