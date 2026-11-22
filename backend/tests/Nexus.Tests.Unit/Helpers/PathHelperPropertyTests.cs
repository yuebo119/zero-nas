using System.Security;
using FluentAssertions;
using Nexus.Core.Helpers;

namespace Nexus.Tests.Unit.Helpers;

/// <summary>
/// PathHelper 属性测试
/// 验证路径转换和安全检查的正确性属性
/// </summary>
public class PathHelperPropertyTests
{
    #region Property 3: 路径转换双向一致性

    /// <summary>
    /// Property 3: 路径转换双向一致性
    /// 对于任意有效的虚拟路径和用户 ID，将虚拟路径转换为物理路径后再转换回虚拟路径，应得到原始虚拟路径。
    /// **Validates: Requirements 3.6**
    /// </summary>
    [Theory]
    [InlineData("documents", "user123")]
    [InlineData("photos/2024", "user123")]
    [InlineData("videos/family", "admin456")]
    [InlineData("music/rock", "testuser")]
    [InlineData("backup/2024/01", "user123")]
    [InlineData("work/projects/nexus", "admin456")]
    [InlineData("downloads", "testuser")]
    [InlineData("temp/cache", "user123")]
    public void PathConversion_ShouldBeReversible(string virtualPath, string userId)
    {
        // 虚拟路径 -> 物理路径 -> 虚拟路径
        var physicalPath = PathHelper.ToPhysicalPath(virtualPath, userId);
        var roundTripPath = PathHelper.ToVirtualPath(physicalPath, userId);

        // 验证往返一致性
        roundTripPath.Should().Be(virtualPath,
            $"路径 '{virtualPath}' 转换后应保持一致");
    }

    /// <summary>
    /// Property 3: 路径转换双向一致性 - 100 次随机迭代测试
    /// **Validates: Requirements 3.6**
    /// </summary>
    [Fact]
    public void PathConversionRoundTrip_100Iterations()
    {
        var random = new Random(42); // 固定种子以保证可重复性
        var folders = new[] { "documents", "photos", "videos", "music", "backup", "work", "downloads", "temp" };
        var subfolders = new[] { "2024", "2023", "personal", "work", "family", "projects", "cache", "data" };
        var userIds = new[] { "user123", "admin456", "testuser", "john_doe", "jane_smith" };

        for (int i = 0; i < 100; i++)
        {
            // 生成随机路径
            var depth = random.Next(1, 4);
            var pathParts = new List<string> { folders[random.Next(folders.Length)] };
            for (int j = 1; j < depth; j++)
            {
                pathParts.Add(subfolders[random.Next(subfolders.Length)]);
            }
            var virtualPath = string.Join("/", pathParts);
            var userId = userIds[random.Next(userIds.Length)];

            // 虚拟路径 -> 物理路径 -> 虚拟路径
            var physicalPath = PathHelper.ToPhysicalPath(virtualPath, userId);
            var roundTripPath = PathHelper.ToVirtualPath(physicalPath, userId);

            // 验证往返一致性
            roundTripPath.Should().Be(virtualPath,
                $"迭代 {i + 1}: 路径 '{virtualPath}' 转换后应保持一致");
        }
    }

    #endregion

    #region Property 4: 路径安全检查

    /// <summary>
    /// Property 4: 路径安全检查 - 目录遍历攻击应被拒绝
    /// **Validates: Requirements 3.7, 17.6**
    /// </summary>
    [Theory]
    [InlineData("../etc/passwd")]
    [InlineData("..\\windows\\system32")]
    [InlineData("/../secret.txt")]
    [InlineData("\\..\\config")]
    [InlineData("documents/../../../etc/passwd")]
    [InlineData("photos/..\\..\\..\\windows\\system32")]
    [InlineData("..")]
    [InlineData("../")]
    [InlineData("..\\")]
    [InlineData("files/../../secret")]
    [InlineData("%2e%2e/etc/passwd")]
    [InlineData("%2e%2e%2f%2e%2e%2fetc/passwd")]
    [InlineData("..%252f..%252fetc/passwd")]
    [InlineData("%252e%252e/secret")]
    public void PathTraversal_ShouldBeRejected(string maliciousPath)
    {
        // Act
        var act = () => PathHelper.ToPhysicalPath(maliciousPath, "testuser");

        // Assert
        act.Should().Throw<SecurityException>(
            $"恶意路径 '{maliciousPath}' 应被拒绝");
    }

    /// <summary>
    /// Property 4: 路径安全检查 - 100 次随机恶意路径迭代测试
    /// **Validates: Requirements 3.7, 17.6**
    /// </summary>
    [Fact]
    public void PathTraversalDetection_100Iterations()
    {
        var random = new Random(42);
        var traversalPatterns = new[] { "../", "..\\", "/../", "\\..\\", "..", "%2e%2e/", "%2e%2e%2f" };
        var targets = new[] { "etc/passwd", "windows/system32", "secret.txt", "config", "data", "root" };
        var prefixes = new[] { "", "documents/", "photos/", "files/", "data/" };

        for (int i = 0; i < 100; i++)
        {
            // 生成恶意路径
            var prefix = prefixes[random.Next(prefixes.Length)];
            var traversal = traversalPatterns[random.Next(traversalPatterns.Length)];
            var repeatCount = random.Next(1, 4);
            var target = targets[random.Next(targets.Length)];

            var maliciousPath = prefix + string.Concat(Enumerable.Repeat(traversal, repeatCount)) + target;

            // Act
            var act = () => PathHelper.ToPhysicalPath(maliciousPath, "testuser");

            // Assert
            act.Should().Throw<SecurityException>(
                $"迭代 {i + 1}: 恶意路径 '{maliciousPath}' 应被拒绝");
        }
    }

    /// <summary>
    /// Property 4: 路径安全检查 - ContainsPathTraversal 应正确检测
    /// **Validates: Requirements 3.7, 17.6**
    /// </summary>
    [Theory]
    [InlineData("../", true)]
    [InlineData("..\\", true)]
    [InlineData("..", true)]
    [InlineData("documents/../secret", true)]
    [InlineData("%2e%2e/", true)]
    [InlineData("documents", false)]
    [InlineData("photos/2024", false)]
    [InlineData("files/data.txt", false)]
    [InlineData("backup/2024/01/file.zip", false)]
    public void ContainsPathTraversal_ShouldDetectCorrectly(string path, bool expectedResult)
    {
        // Act
        var result = PathHelper.ContainsPathTraversal(path);

        // Assert
        result.Should().Be(expectedResult,
            $"路径 '{path}' 的目录遍历检测结果应为 {expectedResult}");
    }

    #endregion

    #region 有效路径验证

    /// <summary>
    /// 验证有效路径不会被误判为目录遍历攻击
    /// </summary>
    [Theory]
    [InlineData("documents")]
    [InlineData("photos/2024")]
    [InlineData("videos/family/vacation")]
    [InlineData("music/rock/album")]
    [InlineData("backup/2024/01/15")]
    [InlineData("work/projects/nexus/src")]
    [InlineData("downloads/software")]
    [InlineData("temp/cache/images")]
    public void ValidPaths_ShouldNotBeRejected(string validPath)
    {
        // Act
        var act = () => PathHelper.ToPhysicalPath(validPath, "testuser");

        // Assert
        act.Should().NotThrow<SecurityException>(
            $"有效路径 '{validPath}' 不应被拒绝");
    }

    /// <summary>
    /// 验证有效路径不会被检测为目录遍历 - 100 次迭代
    /// </summary>
    [Fact]
    public void ValidPaths_ShouldNotContainTraversal_100Iterations()
    {
        var random = new Random(42);
        var folders = new[] { "documents", "photos", "videos", "music", "backup", "work", "downloads", "temp" };
        var subfolders = new[] { "2024", "2023", "personal", "work", "family", "projects", "cache", "data" };

        for (int i = 0; i < 100; i++)
        {
            // 生成有效路径
            var depth = random.Next(1, 5);
            var pathParts = new List<string> { folders[random.Next(folders.Length)] };
            for (int j = 1; j < depth; j++)
            {
                pathParts.Add(subfolders[random.Next(subfolders.Length)]);
            }
            var validPath = string.Join("/", pathParts);

            // Assert
            PathHelper.ContainsPathTraversal(validPath).Should().BeFalse(
                $"迭代 {i + 1}: 有效路径 '{validPath}' 不应被检测为目录遍历");
        }
    }

    #endregion

    #region 文件名清理

    /// <summary>
    /// 验证文件名清理功能 - 非法字符应被移除
    /// </summary>
    [Theory]
    [InlineData("file<name>.txt", "file_name_.txt")]
    [InlineData("document|test.pdf", "document_test.pdf")]
    [InlineData("photo:2024.jpg", "photo_2024.jpg")]
    [InlineData("normal_file.txt", "normal_file.txt")]
    [InlineData("file name.txt", "file name.txt")]
    public void SanitizeFileName_ShouldRemoveInvalidChars(string input, string expected)
    {
        // Act
        var result = PathHelper.SanitizeFileName(input);

        // Assert
        result.Should().Be(expected,
            $"文件名 '{input}' 清理后应为 '{expected}'");
    }

    /// <summary>
    /// Windows 平台语义归一：尾随点/空格与保留设备名。
    /// 归一是必需的，否则两条 DB 记录会指向同一物理文件，后上传静默覆盖前者。
    /// </summary>
    [Theory]
    [InlineData("a.txt.", "a.txt")]
    [InlineData("a.txt ", "a.txt")]
    [InlineData("a.txt . ", "a.txt")]
    [InlineData("CON", "_CON")]
    [InlineData("con.txt", "_con.txt")]
    [InlineData("NUL.log", "_NUL.log")]
    [InlineData("COM7", "_COM7")]
    [InlineData("report.txt", "report.txt")]
    public void SanitizeFileName_OnWindows_ShouldNormalizePlatformSemantics(string input, string expected)
    {
        var result = PathHelper.SanitizeFileName(input);

        if (OperatingSystem.IsWindows())
        {
            result.Should().Be(expected, $"文件名 '{input}' 在 Windows 上应归一化为 '{expected}'");
        }
        else
        {
            // 非 Windows 不做尾随点/空格与设备名归一，只保证不抛异常
            result.Should().NotBeNull();
        }
    }

    /// <summary>
    /// 全是点/空格的名称归一后为空串，调用方据此拒绝，避免 "."、".." 落到文件系统
    /// </summary>
    [Theory]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("   ")]
    public void SanitizeFileName_WithOnlyDotsOrSpaces_ShouldReturnEmpty(string input)
    {
        var result = PathHelper.SanitizeFileName(input);

        result.Should().BeEmpty($"'{input}' 归一化后应为空，由调用方拒绝");
    }

    /// <summary>
    /// 验证清理后的文件名不包含非法字符 - 100 次迭代
    /// </summary>
    [Fact]
    public void SanitizedFileName_ShouldNotContainInvalidChars_100Iterations()
    {
        var random = new Random(42);
        var invalidChars = Path.GetInvalidFileNameChars();
        var validChars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_-.";
        var extensions = new[] { ".txt", ".pdf", ".jpg", ".png", ".doc", ".zip" };

        for (int i = 0; i < 100; i++)
        {
            // 生成包含非法字符的文件名
            var nameLength = random.Next(5, 20);
            var chars = new char[nameLength];
            for (int j = 0; j < nameLength; j++)
            {
                // 50% 概率插入非法字符
                if (random.Next(2) == 0 && invalidChars.Length > 0)
                {
                    chars[j] = invalidChars[random.Next(invalidChars.Length)];
                }
                else
                {
                    chars[j] = validChars[random.Next(validChars.Length)];
                }
            }
            var fileName = new string(chars) + extensions[random.Next(extensions.Length)];

            // Act
            var sanitized = PathHelper.SanitizeFileName(fileName);

            // Assert
            sanitized.Should().NotContainAny([.. invalidChars.Select(c => c.ToString())],
                $"迭代 {i + 1}: 清理后的文件名不应包含非法字符");
        }
    }

    #endregion

    #region 物理路径范围验证

    /// <summary>
    /// 验证物理路径始终在用户目录范围内
    /// </summary>
    [Theory]
    [InlineData("documents/file.txt", "user123")]
    [InlineData("photos/2024/image.jpg", "admin456")]
    [InlineData("videos/movie.mp4", "testuser")]
    [InlineData("music/song.mp3", "john_doe")]
    [InlineData("backup/data.zip", "jane_smith")]
    public void PhysicalPath_ShouldBeWithinUserDirectory(string virtualPath, string userId)
    {
        // Act
        var physicalPath = PathHelper.ToPhysicalPath(virtualPath, userId);
        var userRoot = PathHelper.GetUserStorageRoot(userId);

        // Assert
        physicalPath.Should().StartWith(Path.GetFullPath(userRoot),
            $"物理路径应在用户 '{userId}' 的目录范围内");
    }

    /// <summary>
    /// 验证物理路径范围 - 100 次迭代
    /// </summary>
    [Fact]
    public void PhysicalPath_ShouldBeWithinUserDirectory_100Iterations()
    {
        var random = new Random(42);
        var folders = new[] { "documents", "photos", "videos", "music", "backup", "work" };
        var files = new[] { "file.txt", "image.jpg", "video.mp4", "song.mp3", "data.zip" };
        var userIds = new[] { "user123", "admin456", "testuser", "john_doe", "jane_smith" };

        for (int i = 0; i < 100; i++)
        {
            var folder = folders[random.Next(folders.Length)];
            var file = files[random.Next(files.Length)];
            var virtualPath = $"{folder}/{file}";
            var userId = userIds[random.Next(userIds.Length)];

            // Act
            var physicalPath = PathHelper.ToPhysicalPath(virtualPath, userId);
            var userRoot = PathHelper.GetUserStorageRoot(userId);

            // Assert
            physicalPath.Should().StartWith(Path.GetFullPath(userRoot),
                $"迭代 {i + 1}: 物理路径应在用户 '{userId}' 的目录范围内");
        }
    }

    #endregion
}
