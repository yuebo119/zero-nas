using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using NSubstitute;

namespace Nexus.Tests.Unit.Services;

public class UserSecurityStateTests
{
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly ISecurityService _security = Substitute.For<ISecurityService>();
    private readonly IPermissionService _permissions = Substitute.For<IPermissionService>();
    private readonly IHttpContextAccessor _http;
    private readonly UserService _service;

    public UserSecurityStateTests()
    {
        var http = Substitute.For<IHttpContextAccessor>();
        _http = http;
        http.HttpContext.Returns(new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, "admin-1"),
                new Claim(ClaimTypes.Role, UserRole.Admin.ToString())
            ], "test"))
        });
        _service = new UserService(
            _users,
            Substitute.For<IFileRepository>(),
            http,
            Substitute.For<IAuditService>(),
            Substitute.For<IUserDataCleaner>(),
            Substitute.For<ILogger<UserService>>(),
            _security,
            _permissions);
    }

    [Fact]
    public async Task BatchOperationAsync_批量禁用和降权应撤销会话并刷新权限缓存()
    {
        var user = new User { Id = "user-1", Username = "alice", Role = UserRole.Admin, IsActive = true };
        _users.GetByIdsAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>()).Returns([user]);

        await _service.BatchOperationAsync(new BatchUserOperationRequest(["user-1"], "disable"), "admin-1");
        await _service.BatchOperationAsync(new BatchUserOperationRequest(["user-1"], "change-role", "User"), "admin-1");

        await _security.Received(2).TerminateAllSessionsAsync("user-1", null, Arg.Any<CancellationToken>());
        await _permissions.Received(1).RefreshUserPermissionCacheAsync("user-1");
    }

    [Fact]
    public async Task ChangePasswordAsync_修改密码应撤销全部会话()
    {
        SetCurrentUser("user-1", UserRole.User);
        var user = new User
        {
            Id = "user-1",
            Username = "alice",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("CurrentPass123"),
            IsActive = true
        };
        _users.GetByIdAsync("user-1").Returns(user);

        await _service.ChangePasswordAsync(new ChangePasswordRequest("CurrentPass123", "NextPassword123"));

        await _security.Received(1).TerminateAllSessionsAsync("user-1", null, Arg.Any<CancellationToken>());
    }

    private void SetCurrentUser(string userId, UserRole role)
    {
        _http.HttpContext.Returns(new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, userId),
                new Claim(ClaimTypes.Role, role.ToString())
            ], "test"))
        });
    }
}
