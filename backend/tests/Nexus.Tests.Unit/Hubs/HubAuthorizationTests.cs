using System.Reflection;
using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Nexus.API.Hubs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using NSubstitute;

namespace Nexus.Tests.Unit.Hubs;

public class HubAuthorizationTests
{
    [Fact]
    public void ComposeHub_应要求管理员策略()
    {
        var policy = typeof(ComposeHub)
            .GetCustomAttributes<AuthorizeAttribute>(inherit: true)
            .Select(attribute => attribute.Policy)
            .SingleOrDefault();

        policy.Should().Be("AdminOnly");
    }

    [Fact]
    public async Task BackupHub_无备份查看权限时不得加入任务组()
    {
        var permissions = Substitute.For<IPermissionService>();
        permissions.HasFeaturePermissionAsync("user-1", FeaturePermission.BackupView).Returns(false);
        var groups = Substitute.For<IGroupManager>();
        var hub = new BackupHub(NullLogger<BackupHub>.Instance, Substitute.For<IBackupProgressService>(), permissions);
        SetHubContext(hub, groups);

        await hub.SubscribeToTask("task-1");

        await groups.DidNotReceive().AddToGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task NotificationHub_无文件夹读取权限时不得加入文件夹组()
    {
        var permissions = Substitute.For<IPermissionService>();
        permissions.GetEffectiveFolderPermissionAsync("user-1", "folder-1").Returns(ResourcePermission.None);
        var groups = Substitute.For<IGroupManager>();
        var hub = new NotificationHub(NullLogger<NotificationHub>.Instance, permissions);
        SetHubContext(hub, groups);

        await hub.SubscribeToFolder("folder-1");

        await groups.DidNotReceive().AddToGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    private static void SetHubContext(Hub hub, IGroupManager groups)
    {
        var caller = Substitute.For<HubCallerContext>();
        caller.ConnectionId.Returns("connection-1");
        caller.User.Returns(new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "user-1")], "test")));
        typeof(Hub).GetProperty("Context")!.SetValue(hub, caller);
        typeof(Hub).GetProperty("Groups")!.SetValue(hub, groups);
        if (hub is BackupHub backupHub)
        {
            var clients = Substitute.For<IHubCallerClients<IBackupHubClient>>();
            var callerClient = Substitute.For<IBackupHubClient>();
            clients.Caller.Returns(callerClient);
            typeof(Hub<IBackupHubClient>).GetProperty("Clients", BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)!
                .SetValue(backupHub, clients);
        }
        else
        {
            var clients = Substitute.For<IHubCallerClients>();
            var callerClient = Substitute.For<ISingleClientProxy>();
            clients.Caller.Returns(callerClient);
            typeof(Hub).GetProperty("Clients")!.SetValue(hub, clients);
        }
    }
}
