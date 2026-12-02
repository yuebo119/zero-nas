using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 分享服务属性测试
/// 验证分享功能的正确性属性
/// </summary>
public class ShareServicePropertyTests
{
    private readonly IShareRepository _shareRepository;
    private readonly IFileRepository _fileRepository;
    private readonly IStorageProvider _storageProvider;
    private readonly IAuthService _authService;
    private readonly ILogger<ShareService> _logger;
    private readonly ShareService _shareService;
    private readonly User _testUser;

    public ShareServicePropertyTests()
    {
        _shareRepository = Substitute.For<IShareRepository>();
        _fileRepository = Substitute.For<IFileRepository>();
        _storageProvider = Substitute.For<IStorageProvider>();
        _authService = Substitute.For<IAuthService>();
        _logger = Substitute.For<ILogger<ShareService>>();

        _testUser = new User
        {
            Id = "test-user-id",
            Username = "testuser",
            Email = "test@example.com"
        };

        _authService.GetCurrentUserAsync().Returns(_testUser);

        _shareService = new ShareService(
            _shareRepository,
            _fileRepository,
            _storageProvider,
            _authService,
            _logger);
    }

    #region Property 7: 分享链接唯一性

    /// <summary>
    /// Property 7: 分享链接唯一性
    /// 对于任意两次分享链接创建操作，生成的 Token 应互不相同
    /// **Validates: Requirements 5.1**
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task ShareTokens_ShouldBeUnique()
    {
        // Arrange
        var tokens = new HashSet<string>();
        var fileId = Guid.NewGuid().ToString();
        var file = new FileItem
        {
            Id = fileId,
            Name = "test.txt",
            OwnerId = _testUser.Id,
            IsDeleted = false
        };

        _fileRepository.GetByIdAsync(fileId).Returns(file);
        _shareRepository.CreateAsync(Arg.Any<ShareLink>())
            .Returns(callInfo => callInfo.Arg<ShareLink>());

        // Act - 创建 100 个分享链接
        for (int i = 0; i < 100; i++)
        {
            var request = new CreateShareRequest(fileId);
            var result = await _shareService.CreateShareLinkAsync(request);
            tokens.Add(result.Token);
        }

        // Assert - 所有 Token 应该唯一
        tokens.Count.Should().Be(100, "100 个分享链接应该有 100 个唯一的 Token");
    }

    /// <summary>
    /// 分享 Token 应该有足够的长度和熵
    /// **Validates: Requirements 5.1**
    /// </summary>
    [Fact]
    public async Task ShareToken_ShouldHaveSufficientEntropy()
    {
        // Arrange
        var fileId = Guid.NewGuid().ToString();
        var file = new FileItem
        {
            Id = fileId,
            Name = "test.txt",
            OwnerId = _testUser.Id,
            IsDeleted = false
        };

        _fileRepository.GetByIdAsync(fileId).Returns(file);
        _shareRepository.CreateAsync(Arg.Any<ShareLink>())
            .Returns(callInfo => callInfo.Arg<ShareLink>());

        // Act - 创建 100 个分享链接并检查长度
        for (int i = 0; i < 100; i++)
        {
            var request = new CreateShareRequest(fileId);
            var result = await _shareService.CreateShareLinkAsync(request);

            // Assert - Token 应该至少 32 字符长
            result.Token.Length.Should().BeGreaterThanOrEqualTo(32,
                $"迭代 {i + 1}: Token 长度应至少 32 字符");
        }
    }

    #endregion

    #region Property 8: 分享密码验证

    /// <summary>
    /// Property 8: 分享密码验证 - 错误密码应被拒绝
    /// **Validates: Requirements 5.3**
    /// </summary>
    [Theory]
    [InlineData("correctPassword", "wrongPassword")]
    [InlineData("MySecret123", "MySecret124")]
    [InlineData("password", "PASSWORD")]
    [InlineData("abc123", "abc1234")]
    [InlineData("test", "Test")]
    public async Task ShareWithPassword_ShouldRejectWrongPassword(string correctPassword, string wrongPassword)
    {
        // Arrange
        var token = "test-token";
        var hashedPassword = BCrypt.Net.BCrypt.HashPassword(correctPassword);
        var shareLink = new ShareLink
        {
            Id = Guid.NewGuid().ToString(),
            Token = token,
            Password = hashedPassword,
            FileId = "test-file-id"
        };

        _shareRepository.GetByTokenAsync(token).Returns(shareLink);

        // Act
        var result = await _shareService.ValidateSharePasswordAsync(token, wrongPassword);

        // Assert - 错误密码应该返回 false
        result.Should().BeFalse($"密码 '{wrongPassword}' 不应通过验证");
    }

    /// <summary>
    /// Property 8: 分享密码验证 - 正确密码应通过验证
    /// **Validates: Requirements 5.3**
    /// </summary>
    [Theory]
    [InlineData("correctPassword")]
    [InlineData("MySecret123")]
    [InlineData("password")]
    [InlineData("abc123")]
    [InlineData("test")]
    [InlineData("ComplexP@ssw0rd!")]
    public async Task ShareWithPassword_ShouldAcceptCorrectPassword(string correctPassword)
    {
        // Arrange
        var token = "test-token";
        var hashedPassword = BCrypt.Net.BCrypt.HashPassword(correctPassword);
        var shareLink = new ShareLink
        {
            Id = Guid.NewGuid().ToString(),
            Token = token,
            Password = hashedPassword,
            FileId = "test-file-id"
        };

        _shareRepository.GetByTokenAsync(token).Returns(shareLink);

        // Act
        var result = await _shareService.ValidateSharePasswordAsync(token, correctPassword);

        // Assert - 正确密码应该返回 true
        result.Should().BeTrue($"密码 '{correctPassword}' 应通过验证");
    }

    /// <summary>
    /// Property 8: 分享密码验证 - 无密码保护的分享应始终通过
    /// **Validates: Requirements 5.3**
    /// </summary>
    [Theory]
    [InlineData("anyPassword")]
    [InlineData("")]
    [InlineData("random123")]
    public async Task ShareWithoutPassword_ShouldAlwaysPass(string anyPassword)
    {
        // Arrange
        var token = "test-token";
        var shareLink = new ShareLink
        {
            Id = Guid.NewGuid().ToString(),
            Token = token,
            Password = null, // 无密码
            FileId = "test-file-id"
        };

        _shareRepository.GetByTokenAsync(token).Returns(shareLink);

        // Act
        var result = await _shareService.ValidateSharePasswordAsync(token, anyPassword);

        // Assert - 无密码保护应该始终返回 true
        result.Should().BeTrue("无密码保护的分享应始终通过验证");
    }

    /// <summary>
    /// Property 8: 分享密码验证 - 随机密码测试
    /// **Validates: Requirements 5.3**
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task RandomPasswords_ShouldBeValidatedCorrectly()
    {
        var random = new Random(42);
        var chars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789!@#$%";

        for (int i = 0; i < 100; i++)
        {
            // 生成随机密码
            var length = random.Next(4, 20);
            var password = new string([.. Enumerable.Range(0, length).Select(_ => chars[random.Next(chars.Length)])]);

            // Arrange
            var token = $"test-token-{i}";
            var hashedPassword = BCrypt.Net.BCrypt.HashPassword(password);
            var shareLink = new ShareLink
            {
                Id = Guid.NewGuid().ToString(),
                Token = token,
                Password = hashedPassword,
                FileId = "test-file-id"
            };

            _shareRepository.GetByTokenAsync(token).Returns(shareLink);

            // Act & Assert - 正确密码应通过
            var correctResult = await _shareService.ValidateSharePasswordAsync(token, password);
            correctResult.Should().BeTrue($"迭代 {i + 1}: 正确密码应通过验证");

            // Act & Assert - 错误密码应失败
            var wrongPassword = password + "X";
            var wrongResult = await _shareService.ValidateSharePasswordAsync(token, wrongPassword);
            wrongResult.Should().BeFalse($"迭代 {i + 1}: 错误密码应失败");
        }
    }

    #endregion

    #region Property 9: 分享访问计数

    /// <summary>
    /// Property 9: 分享访问计数 - 每次下载应增加计数
    /// **Validates: Requirements 5.5**
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task ShareAccessCount_ShouldIncrementOnDownload()
    {
        // Arrange
        var token = "test-token";
        var fileId = Guid.NewGuid().ToString();
        var currentAccessCount = 0;

        var file = new FileItem
        {
            Id = fileId,
            Name = "test.txt",
            PhysicalPath = "/test/path",
            MimeType = "text/plain",
            Size = 100,
            OwnerId = _testUser.Id,
            IsDeleted = false,
            IsDirectory = false
        };

        var shareLink = new ShareLink
        {
            Id = Guid.NewGuid().ToString(),
            Token = token,
            Password = null,
            FileId = fileId,
            ExpiresAt = null,
            MaxDownloads = null,
            AccessCount = 0,
            File = file
        };

        _shareRepository.GetByTokenAsync(token).Returns(shareLink);
        _fileRepository.GetByIdAsync(fileId).Returns(file);
        _shareRepository.TryConsumeDownloadAsync(Arg.Any<string>())
            .Returns(_ => { currentAccessCount++; return true; });
        _storageProvider.ReadAsync(Arg.Any<string>())
            .Returns(new MemoryStream(new byte[100]));

        // Act - 下载 100 次
        for (int i = 0; i < 100; i++)
        {
            await _shareService.DownloadByShareAsync(token);
        }

        // Assert - 访问计数应该等于下载次数
        currentAccessCount.Should().Be(100, "100 次下载应该增加 100 次计数");
    }

    /// <summary>
    /// Property 9: 分享访问计数 - 达到最大下载次数后应拒绝
    /// **Validates: Requirements 5.5**
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    [InlineData(100)]
    public async Task ShareMaxDownloads_ShouldRejectAfterLimit(int maxDownloads)
    {
        // Arrange
        var token = "test-token";
        var fileId = Guid.NewGuid().ToString();

        var file = new FileItem
        {
            Id = fileId,
            Name = "test.txt",
            PhysicalPath = "/test/path",
            MimeType = "text/plain",
            Size = 100,
            OwnerId = _testUser.Id,
            IsDeleted = false,
            IsDirectory = false
        };

        var shareLink = new ShareLink
        {
            Id = Guid.NewGuid().ToString(),
            Token = token,
            Password = null,
            FileId = fileId,
            ExpiresAt = null,
            MaxDownloads = maxDownloads,
            AccessCount = maxDownloads, // 已达到最大次数
            File = file
        };

        // 使用 GetByTokenAsync 而不是 GetByTokenWithFileAsync
        _shareRepository.GetByTokenAsync(token).Returns(shareLink);

        // Act & Assert
        var act = async () => await _shareService.DownloadByShareAsync(token);
        await act.Should().ThrowAsync<ShareMaxDownloadsException>();
    }

    /// <summary>
    /// Property 9: 分享访问计数 - 未达到最大下载次数应允许下载
    /// **Validates: Requirements 5.5**
    /// </summary>
    [Theory]
    [InlineData(10, 0)]
    [InlineData(10, 5)]
    [InlineData(10, 9)]
    [InlineData(100, 50)]
    public async Task ShareMaxDownloads_ShouldAllowBeforeLimit(int maxDownloads, int currentCount)
    {
        // Arrange
        var token = "test-token";
        var fileId = Guid.NewGuid().ToString();

        var file = new FileItem
        {
            Id = fileId,
            Name = "test.txt",
            PhysicalPath = "/test/path",
            MimeType = "text/plain",
            Size = 100,
            OwnerId = _testUser.Id,
            IsDeleted = false,
            IsDirectory = false
        };

        var shareLink = new ShareLink
        {
            Id = Guid.NewGuid().ToString(),
            Token = token,
            Password = null,
            FileId = fileId,
            ExpiresAt = null,
            MaxDownloads = maxDownloads,
            AccessCount = currentCount,
            File = file
        };

        // 使用 GetByTokenAsync 而不是 GetByTokenWithFileAsync
        _shareRepository.GetByTokenAsync(token).Returns(shareLink);
        _fileRepository.GetByIdAsync(fileId).Returns(file);
        _shareRepository.TryConsumeDownloadAsync(Arg.Any<string>()).Returns(true);
        _storageProvider.ReadAsync(Arg.Any<string>()).Returns(new MemoryStream(new byte[100]));

        // Act
        var result = await _shareService.DownloadByShareAsync(token);

        // Assert
        result.Should().NotBeNull();
        result.FileName.Should().Be("test.txt");
    }

    #endregion

    [Fact]
    public async Task ShareDownload_文件读取失败时不得消耗次数()
    {
        var token = "read-failure-token";
        var file = new FileItem
        {
            Id = "file-1",
            Name = "missing.txt",
            PhysicalPath = "/missing.txt",
            OwnerId = _testUser.Id,
            Size = 10
        };
        _shareRepository.GetByTokenAsync(token).Returns(new ShareLink
        {
            Id = "share-1",
            Token = token,
            FileId = file.Id,
            AccessCount = 0
        });
        _fileRepository.GetByIdAsync(file.Id).Returns(file);
        _storageProvider.ReadAsync(file.PhysicalPath).Returns(Task.FromException<Stream>(new FileNotFoundException()));

        var act = async () => await _shareService.DownloadByShareAsync(token);

        await act.Should().ThrowAsync<FileNotFoundException>();
        await _shareRepository.DidNotReceive().TryConsumeDownloadAsync(Arg.Any<string>());
    }

    #region 过期时间测试

    /// <summary>
    /// 过期的分享链接应该拒绝下载
    /// **Validates: Requirements 5.2**
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(30)]
    [InlineData(365)]
    public async Task ExpiredShare_ShouldRejectDownload(int daysExpired)
    {
        // Arrange
        var token = "test-token";
        var fileId = Guid.NewGuid().ToString();

        var file = new FileItem
        {
            Id = fileId,
            Name = "test.txt",
            PhysicalPath = "/test/path",
            MimeType = "text/plain",
            Size = 100,
            OwnerId = _testUser.Id,
            IsDeleted = false,
            IsDirectory = false
        };

        var shareLink = new ShareLink
        {
            Id = Guid.NewGuid().ToString(),
            Token = token,
            Password = null,
            FileId = fileId,
            ExpiresAt = DateTime.UtcNow.AddDays(-daysExpired), // 已过期
            MaxDownloads = null,
            AccessCount = 0,
            File = file
        };

        // 使用 GetByTokenAsync 而不是 GetByTokenWithFileAsync
        _shareRepository.GetByTokenAsync(token).Returns(shareLink);

        // Act & Assert
        var act = async () => await _shareService.DownloadByShareAsync(token);
        await act.Should().ThrowAsync<ShareLinkExpiredException>();
    }

    /// <summary>
    /// 未过期的分享链接应该允许下载
    /// **Validates: Requirements 5.2**
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(30)]
    [InlineData(365)]
    public async Task ValidShare_ShouldAllowDownload(int daysValid)
    {
        // Arrange
        var token = "test-token";
        var fileId = Guid.NewGuid().ToString();

        var file = new FileItem
        {
            Id = fileId,
            Name = "test.txt",
            PhysicalPath = "/test/path",
            MimeType = "text/plain",
            Size = 100,
            OwnerId = _testUser.Id,
            IsDeleted = false,
            IsDirectory = false
        };

        var shareLink = new ShareLink
        {
            Id = Guid.NewGuid().ToString(),
            Token = token,
            Password = null,
            FileId = fileId,
            ExpiresAt = DateTime.UtcNow.AddDays(daysValid), // 未过期
            MaxDownloads = null,
            AccessCount = 0,
            File = file
        };

        // 使用 GetByTokenAsync 而不是 GetByTokenWithFileAsync
        _shareRepository.GetByTokenAsync(token).Returns(shareLink);
        _fileRepository.GetByIdAsync(fileId).Returns(file);
        _shareRepository.TryConsumeDownloadAsync(Arg.Any<string>()).Returns(true);
        _storageProvider.ReadAsync(Arg.Any<string>()).Returns(new MemoryStream(new byte[100]));

        // Act
        var result = await _shareService.DownloadByShareAsync(token);

        // Assert
        result.Should().NotBeNull();
        result.FileName.Should().Be("test.txt");
    }

    /// <summary>
    /// 无过期时间的分享链接应该永久有效
    /// **Validates: Requirements 5.2**
    /// </summary>
    [Fact]
    public async Task ShareWithoutExpiration_ShouldAlwaysBeValid()
    {
        // Arrange
        var token = "test-token";
        var fileId = Guid.NewGuid().ToString();

        var file = new FileItem
        {
            Id = fileId,
            Name = "test.txt",
            PhysicalPath = "/test/path",
            MimeType = "text/plain",
            Size = 100,
            OwnerId = _testUser.Id,
            IsDeleted = false,
            IsDirectory = false
        };

        var shareLink = new ShareLink
        {
            Id = Guid.NewGuid().ToString(),
            Token = token,
            Password = null,
            FileId = fileId,
            ExpiresAt = null, // 无过期时间
            MaxDownloads = null,
            AccessCount = 0,
            File = file
        };

        // 使用 GetByTokenAsync 而不是 GetByTokenWithFileAsync
        _shareRepository.GetByTokenAsync(token).Returns(shareLink);
        _fileRepository.GetByIdAsync(fileId).Returns(file);
        _shareRepository.TryConsumeDownloadAsync(Arg.Any<string>()).Returns(true);
        _storageProvider.ReadAsync(Arg.Any<string>()).Returns(new MemoryStream(new byte[100]));

        // Act
        var result = await _shareService.DownloadByShareAsync(token);

        // Assert
        result.Should().NotBeNull();
        result.FileName.Should().Be("test.txt");
    }

    #endregion

    #region 分享下载文件名（源文件是什么名就下载什么名）

    /// <summary>
    /// 批量分享里只有一个文件时，必须直接返回原文件，不能打包成 ZIP。
    /// 回归背景（2026-10-21 实测）：走 /share/batch 创建的单文件分享，
    /// 分享页显示「年度总结报告.xlsx」，下载却得到 share-XXXXXXXX.zip，
    /// 扩展名从 .xlsx 变成 .zip，与用户看到的名字不一致。
    /// </summary>
    [Fact]
    public async Task BatchShareWithSingleFile_ShouldReturnOriginalFileNameAndMimeType()
    {
        // Arrange
        var token = "batch-single-token";
        var fileId = Guid.NewGuid().ToString();

        var file = new FileItem
        {
            Id = fileId,
            Name = "年度总结报告.xlsx",
            PhysicalPath = "/test/report.xlsx",
            MimeType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            Size = 4096,
            OwnerId = _testUser.Id,
            IsDeleted = false,
            IsDirectory = false
        };

        var shareLink = new ShareLink
        {
            Id = Guid.NewGuid().ToString(),
            Token = token,
            FileId = fileId,
            ExpiresAt = null,
            MaxDownloads = null,
            AccessCount = 0,
            IsBatch = true, // 走批量端点创建
        };

        _shareRepository.GetByTokenAsync(token).Returns(shareLink);
        _fileRepository.GetByIdsAsync(Arg.Any<IEnumerable<string>>()).Returns(new List<FileItem> { file });
        _shareRepository.TryConsumeDownloadAsync(Arg.Any<string>()).Returns(true);
        _storageProvider.ReadAsync(Arg.Any<string>()).Returns(new MemoryStream(new byte[4096]));

        // Act
        var result = await _shareService.DownloadByShareAsync(token);

        // Assert
        result.FileName.Should().Be("年度总结报告.xlsx");
        result.ContentType.Should().Be("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
    }

    /// <summary>
    /// 多个项目的批量分享仍打包为 ZIP，但外壳名应可辨识
    /// （首个项目名 + 等 N 项），不能是无意义的 share-&lt;token 前 8 位&gt;.zip。
    /// </summary>
    [Fact]
    public async Task BatchShareWithMultipleFiles_ShouldUseReadableZipName()
    {
        // Arrange
        var token = "batch-multi-token";
        var f1 = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = "年度总结报告.xlsx",
            PhysicalPath = "/test/a.xlsx",
            MimeType = "application/vnd.ms-excel",
            Size = 100,
            OwnerId = _testUser.Id,
            IsDeleted = false,
            IsDirectory = false,
        };
        var f2 = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = "会议纪要.docx",
            PhysicalPath = "/test/b.docx",
            MimeType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            Size = 200,
            OwnerId = _testUser.Id,
            IsDeleted = false,
            IsDirectory = false,
        };

        var shareLink = new ShareLink
        {
            Id = Guid.NewGuid().ToString(),
            Token = token,
            FileId = $"{f1.Id},{f2.Id}",
            ExpiresAt = null,
            MaxDownloads = null,
            AccessCount = 0,
            IsBatch = true,
        };

        _shareRepository.GetByTokenAsync(token).Returns(shareLink);
        _fileRepository.GetByIdsAsync(Arg.Any<IEnumerable<string>>()).Returns(new List<FileItem> { f1, f2 });
        _shareRepository.TryConsumeDownloadAsync(Arg.Any<string>()).Returns(true);
        _storageProvider.ReadAsync(Arg.Any<string>()).Returns(new MemoryStream(new byte[100]));

        // Act
        var result = await _shareService.DownloadByShareAsync(token);

        // Assert
        result.ContentType.Should().Be("application/zip");
        result.FileName.Should().StartWith("年度总结报告.xlsx");
        result.FileName.Should().Contain("2项");
        result.FileName.Should().EndWith(".zip");
    }

    #endregion
}
