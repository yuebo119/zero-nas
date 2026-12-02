using FluentAssertions;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 上传配额判定锁定测试。
/// 回归背景（2026-10-21 实测）：StorageQuota = -1 表示无限存储（管理员与自定义无限配额用户），
/// 但 FileService.CheckStorageQuotaAsync 直接比较 currentUsed + size > StorageQuota，
/// 对 -1 恒为真——管理员任何上传都被判「存储空间不足」，属于完全阻断上传的缺陷。
/// 同时 QuotaService 早已正确处理负配额，两处语义必须一致。
/// </summary>
public class FileServiceQuotaTests : IDisposable
{
    private readonly string _testRoot;
    private readonly IFileRepository _fileRepository = Substitute.For<IFileRepository>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IStorageProvider _storageProvider = Substitute.For<IStorageProvider>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
    private readonly ISettingsService _settings = Substitute.For<ISettingsService>();
    private readonly ILogger<FileService> _logger = Substitute.For<ILogger<FileService>>();

    public FileServiceQuotaTests()
    {
        _testRoot = Path.Combine(Path.GetTempPath(), "NexusQuotaTests", Guid.NewGuid().ToString());
        Directory.CreateDirectory(_testRoot);

        _settings.GetRootDirectoryAsync()
            .Returns(Task.FromResult(new RootDirectoryResponse(Path: _testRoot, IsConfigured: true)));
        _settings.GetSettingAsync<string[]?>(SystemSettingKeys.AllowedFileTypes, null)
            .Returns((string[]?)null);

        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.IsAdmin.Returns(false);

        // 真实落盘，避免 NSubstitute 对 Stream 参数的空操作掩盖上传流程
        _storageProvider.SaveAsync(Arg.Any<string>(), Arg.Any<Stream>())
            .Returns(async ci =>
            {
                var path = ci.ArgAt<string>(0);
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                await using var fs = File.Create(path);
                await ci.ArgAt<Stream>(1).CopyToAsync(fs);
            });
        _fileRepository.ExistsByNameInParentAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string>())
            .Returns(false);
    }

    public void Dispose()
    {
        if (Directory.Exists(_testRoot))
        {
            try { Directory.Delete(_testRoot, true); } catch { /* 测试清理失败不影响结论 */ }
        }
    }

    private FileService CreateService(User user)
    {
        _currentUser.UserId.Returns(user.Id);
        _currentUser.Username.Returns(user.Username);
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _fileRepository.CalculateStorageUsedAsync(user.Id).Returns(user.StorageUsed);

        return new FileService(
            _fileRepository, _userRepository, _storageProvider, _currentUser, _settings, _logger);
    }

    private static User MakeUser(long quota, long used = 0) => new()
    {
        Id = Guid.NewGuid().ToString(),
        Username = "quota-user",
        Email = "quota@test.local",
        StorageQuota = quota,
        StorageUsed = used,
        IsActive = true,
    };

    [Fact]
    public async Task Upload_WithUnlimitedQuota_Succeeds()
    {
        var user = MakeUser(quota: -1, used: 13_699_189);
        var service = CreateService(user);
        using var content = new MemoryStream(new byte[1024]);

        var result = await service.UploadAsync(content, "unlimited.txt", null);

        result.Name.Should().Be("unlimited.txt");
        result.Size.Should().Be(1024);
    }

    [Fact]
    public async Task Upload_应使用配额服务而非用户表旧字段()
    {
        var user = MakeUser(quota: -1);
        _currentUser.UserId.Returns(user.Id);
        _currentUser.Username.Returns(user.Username);
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        var quotaService = Substitute.For<IQuotaService>();
        quotaService.CheckSingleFileLimitAsync(user.Id, 16).Returns(QuotaCheckResult.Allowed());
        quotaService.TryReserveStorageAsync(user.Id, 16).Returns(false);
        quotaService.CheckStorageQuotaAsync(user.Id, 16).Returns(new QuotaCheckResult(false, "QUOTA", "配额服务拒绝", 16, 0, 0));
        var service = new FileService(
            _fileRepository, _userRepository, _storageProvider, _currentUser, _settings, _logger,
            quotaService: quotaService);
        using var content = new MemoryStream(new byte[16]);

        var act = () => service.UploadAsync(content, "limited.txt", null);

        await act.Should().ThrowAsync<QuotaExceededException>().WithMessage("*存储空间不足*");
        await _storageProvider.DidNotReceive().SaveAsync(Arg.Any<string>(), Arg.Any<Stream>());
    }

    [Fact]
    public async Task Upload_成功后应同步重算配额缓存()
    {
        var user = MakeUser(quota: 1024);
        _currentUser.UserId.Returns(user.Id);
        _currentUser.Username.Returns(user.Username);
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        var quotaService = Substitute.For<IQuotaService>();
        quotaService.CheckSingleFileLimitAsync(user.Id, 16).Returns(QuotaCheckResult.Allowed());
        quotaService.TryReserveStorageAsync(user.Id, 16).Returns(true);
        quotaService.CheckStorageQuotaAsync(user.Id, 16).Returns(QuotaCheckResult.Allowed());
        quotaService.RecalculateStorageUsedAsync(user.Id).Returns(16);
        var service = new FileService(
            _fileRepository, _userRepository, _storageProvider, _currentUser, _settings, _logger,
            quotaService: quotaService);
        using var content = new MemoryStream(new byte[16]);

        await service.UploadAsync(content, "quota-sync.txt", null);

        await quotaService.Received(1).RecalculateStorageUsedAsync(user.Id);
    }

    [Fact]
    public async Task Upload_WithZeroQuota_IsRejected()
    {
        // 0 不是无限：真实语义是「一点空间都没有」，与 -1 必须区分开
        var user = MakeUser(quota: 0);
        var service = CreateService(user);
        using var content = new MemoryStream(new byte[16]);

        var act = () => service.UploadAsync(content, "no-space.txt", null);

        await act.Should().ThrowAsync<QuotaExceededException>();
    }

    [Fact]
    public async Task Upload_WhenOverRemainingSpace_IsRejected()
    {
        var user = MakeUser(quota: 1024, used: 1000);
        var service = CreateService(user);
        using var content = new MemoryStream(new byte[100]);

        var act = () => service.UploadAsync(content, "too-big.bin", null);

        await act.Should().ThrowAsync<QuotaExceededException>();
    }

    [Fact]
    public async Task Upload_WhenExactlyFillsQuota_Succeeds()
    {
        // 边界：currentUsed + size == quota 不算超限（原实现用 >，此处锁定该语义）
        var user = MakeUser(quota: 1024, used: 1000);
        var service = CreateService(user);
        using var content = new MemoryStream(new byte[24]);

        var result = await service.UploadAsync(content, "exact.bin", null);

        result.Size.Should().Be(24);
    }
}
