using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Nexus.API.Middleware;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using NSubstitute;

namespace Nexus.Tests.Unit.API.Middleware;

public class PermissionMiddlewareTests
{
    [Fact]
    public async Task InvokeAsync_备份恢复仅要求创建权限时应拒绝()
    {
        var permissionService = Substitute.For<IPermissionService>();
        permissionService.HasFeaturePermissionAsync("user-1", FeaturePermission.BackupCreate).Returns(true);
        permissionService.HasFeaturePermissionAsync("user-1", FeaturePermission.BackupRestore).Returns(false);
        var auditService = Substitute.For<IAuditService>();
        var context = CreateContext("/api/v1/backup/restore", "POST");
        var nextCalled = false;
        var middleware = new PermissionMiddleware(
            _ => { nextCalled = true; return Task.CompletedTask; },
            Substitute.For<ILogger<PermissionMiddleware>>());

        await middleware.InvokeAsync(context, permissionService, auditService);

        context.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        nextCalled.Should().BeFalse();
        await permissionService.Received(1).HasFeaturePermissionAsync("user-1", FeaturePermission.BackupRestore);
        await auditService.Received(1).LogAsync(Arg.Is<CreateAuditLogRequest>(r => r.Result == "denied"));
    }

    [Fact]
    public async Task InvokeAsync_创建备份计划仍要求创建权限()
    {
        var permissionService = Substitute.For<IPermissionService>();
        permissionService.HasFeaturePermissionAsync("user-1", FeaturePermission.BackupCreate).Returns(true);
        var context = CreateContext("/api/v1/backup/plans", "POST");
        var nextCalled = false;
        var middleware = new PermissionMiddleware(
            _ => { nextCalled = true; return Task.CompletedTask; },
            Substitute.For<ILogger<PermissionMiddleware>>());

        await middleware.InvokeAsync(context, permissionService, Substitute.For<IAuditService>());

        context.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        nextCalled.Should().BeTrue();
        await permissionService.Received(1).HasFeaturePermissionAsync("user-1", FeaturePermission.BackupCreate);
        await permissionService.DidNotReceive().HasFeaturePermissionAsync("user-1", FeaturePermission.BackupRestore);
    }

    private static DefaultHttpContext CreateContext(string path, string method)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        context.Request.Method = method;
        context.Response.Body = new MemoryStream();
        context.User = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "user-1"),
            new Claim(ClaimTypes.Role, UserRole.User.ToString())
        ], "test"));
        return context;
    }
}
