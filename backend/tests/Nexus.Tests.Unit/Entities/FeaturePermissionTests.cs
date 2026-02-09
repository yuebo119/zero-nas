namespace Nexus.Tests.Unit.Entities;

using Nexus.Core.Entities;

/// <summary>
/// FeaturePermission 枚举单元测试
/// 验证功能权限位标志和预定义权限组合的正确性
/// </summary>
public class FeaturePermissionTests
{
    #region 基本权限位标志测试

    [Fact]
    public void FeaturePermission_None_ShouldBeZero()
    {
        // Arrange & Act
        var value = (long)FeaturePermission.None;

        // Assert
        value.Should().Be(0, "None 权限应该为 0");
    }

    [Theory]
    [InlineData(FeaturePermission.FileRead, 0)]
    [InlineData(FeaturePermission.FileWrite, 1)]
    [InlineData(FeaturePermission.FileDelete, 2)]
    [InlineData(FeaturePermission.FileShare, 3)]
    [InlineData(FeaturePermission.ShareCreate, 4)]
    [InlineData(FeaturePermission.ShareManage, 5)]
    [InlineData(FeaturePermission.DownloadView, 6)]
    [InlineData(FeaturePermission.DownloadCreate, 7)]
    [InlineData(FeaturePermission.DownloadManage, 8)]
    [InlineData(FeaturePermission.AIAlbumView, 9)]
    [InlineData(FeaturePermission.AIAlbumManage, 10)]
    [InlineData(FeaturePermission.DockerView, 11)]
    [InlineData(FeaturePermission.DockerManage, 12)]
    [InlineData(FeaturePermission.UserView, 13)]
    [InlineData(FeaturePermission.UserCreate, 14)]
    [InlineData(FeaturePermission.UserEdit, 15)]
    [InlineData(FeaturePermission.UserDelete, 16)]
    [InlineData(FeaturePermission.SettingsView, 17)]
    [InlineData(FeaturePermission.SettingsEdit, 18)]
    [InlineData(FeaturePermission.BackupView, 19)]
    [InlineData(FeaturePermission.BackupCreate, 20)]
    [InlineData(FeaturePermission.BackupRestore, 21)]
    [InlineData(FeaturePermission.AuditView, 22)]
    [InlineData(FeaturePermission.AuditExport, 23)]
    public void FeaturePermission_IndividualPermission_ShouldHaveCorrectBitPosition(
        FeaturePermission permission, int expectedBitPosition)
    {
        // Arrange
        var expectedValue = 1L << expectedBitPosition;

        // Act
        var actualValue = (long)permission;

        // Assert
        actualValue.Should().Be(expectedValue,
            $"{permission} 应该在位 {expectedBitPosition}，值为 {expectedValue}");
    }

    #endregion

    #region 位运算测试

    [Fact]
    public void FeaturePermission_BitwiseOr_ShouldCombinePermissions()
    {
        // Arrange
        var permission1 = FeaturePermission.FileRead;
        var permission2 = FeaturePermission.FileWrite;

        // Act
        var combined = permission1 | permission2;

        // Assert
        combined.Should().HaveFlag(FeaturePermission.FileRead);
        combined.Should().HaveFlag(FeaturePermission.FileWrite);
        combined.Should().NotHaveFlag(FeaturePermission.FileDelete);
    }

    [Fact]
    public void FeaturePermission_BitwiseAnd_ShouldCheckPermission()
    {
        // Arrange
        var permissions = FeaturePermission.FileRead | FeaturePermission.FileWrite;

        // Act & Assert
        (permissions & FeaturePermission.FileRead).Should().Be(FeaturePermission.FileRead);
        (permissions & FeaturePermission.FileDelete).Should().Be(FeaturePermission.None);
    }

    [Fact]
    public void FeaturePermission_HasFlag_ShouldWorkCorrectly()
    {
        // Arrange
        var permissions = FeaturePermission.FileRead | FeaturePermission.FileWrite | FeaturePermission.FileDelete;

        // Assert
        permissions.HasFlag(FeaturePermission.FileRead).Should().BeTrue();
        permissions.HasFlag(FeaturePermission.FileWrite).Should().BeTrue();
        permissions.HasFlag(FeaturePermission.FileDelete).Should().BeTrue();
        permissions.HasFlag(FeaturePermission.FileShare).Should().BeFalse();
    }

    [Fact]
    public void FeaturePermission_BitwiseNot_ShouldInvertPermissions()
    {
        // Arrange
        var permission = FeaturePermission.FileRead;

        // Act
        var inverted = ~permission;

        // Assert
        inverted.HasFlag(FeaturePermission.FileRead).Should().BeFalse();
        inverted.HasFlag(FeaturePermission.FileWrite).Should().BeTrue();
    }

    [Fact]
    public void FeaturePermission_BitwiseXor_ShouldTogglePermissions()
    {
        // Arrange
        var permissions = FeaturePermission.FileRead | FeaturePermission.FileWrite;

        // Act - 切换 FileWrite 权限
        var toggled = permissions ^ FeaturePermission.FileWrite;

        // Assert
        toggled.HasFlag(FeaturePermission.FileRead).Should().BeTrue();
        toggled.HasFlag(FeaturePermission.FileWrite).Should().BeFalse();
    }

    #endregion

    #region AdminAll 权限组合测试

    [Fact]
    public void FeaturePermission_AdminAll_ShouldIncludeAllPermissions()
    {
        // Arrange
        var adminAll = FeaturePermission.AdminAll;

        // Assert - 验证包含所有基本权限
        adminAll.HasFlag(FeaturePermission.FileRead).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.FileWrite).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.FileDelete).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.FileShare).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.ShareCreate).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.ShareManage).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.DownloadView).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.DownloadCreate).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.DownloadManage).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.AIAlbumView).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.AIAlbumManage).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.DockerView).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.DockerManage).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.UserView).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.UserCreate).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.UserEdit).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.UserDelete).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.SettingsView).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.SettingsEdit).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.BackupView).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.BackupCreate).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.BackupRestore).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.AuditView).Should().BeTrue();
        adminAll.HasFlag(FeaturePermission.AuditExport).Should().BeTrue();
    }

    [Fact]
    public void FeaturePermission_AdminAll_ShouldBeNegationOfNone()
    {
        // Arrange & Act
        var adminAll = FeaturePermission.AdminAll;
        var expected = ~FeaturePermission.None;

        // Assert
        adminAll.Should().Be(expected, "AdminAll 应该是 None 的按位取反");
    }

    #endregion

    #region PowerUser 权限组合测试

    [Fact]
    public void FeaturePermission_PowerUser_ShouldIncludeCorrectPermissions()
    {
        // Arrange
        var powerUser = FeaturePermission.PowerUser;

        // Assert - 应该包含的权限
        powerUser.HasFlag(FeaturePermission.FileRead).Should().BeTrue("Power 用户应该有文件读取权限");
        powerUser.HasFlag(FeaturePermission.FileWrite).Should().BeTrue("Power 用户应该有文件写入权限");
        powerUser.HasFlag(FeaturePermission.FileDelete).Should().BeTrue("Power 用户应该有文件删除权限");
        powerUser.HasFlag(FeaturePermission.FileShare).Should().BeTrue("Power 用户应该有文件分享权限");
        powerUser.HasFlag(FeaturePermission.ShareCreate).Should().BeTrue("Power 用户应该有创建分享权限");
        powerUser.HasFlag(FeaturePermission.ShareManage).Should().BeTrue("Power 用户应该有管理分享权限");
        powerUser.HasFlag(FeaturePermission.DownloadView).Should().BeTrue("Power 用户应该有查看下载权限");
        powerUser.HasFlag(FeaturePermission.DownloadCreate).Should().BeTrue("Power 用户应该有创建下载权限");
        powerUser.HasFlag(FeaturePermission.DownloadManage).Should().BeTrue("Power 用户应该有管理下载权限");
        powerUser.HasFlag(FeaturePermission.AIAlbumView).Should().BeTrue("Power 用户应该有查看 AI 相册权限");
        powerUser.HasFlag(FeaturePermission.AIAlbumManage).Should().BeTrue("Power 用户应该有管理 AI 相册权限");
    }

    [Fact]
    public void FeaturePermission_PowerUser_ShouldNotIncludeAdminPermissions()
    {
        // Arrange
        var powerUser = FeaturePermission.PowerUser;

        // Assert - 不应该包含的权限
        powerUser.HasFlag(FeaturePermission.DockerView).Should().BeFalse("Power 用户不应该有 Docker 查看权限");
        powerUser.HasFlag(FeaturePermission.DockerManage).Should().BeFalse("Power 用户不应该有 Docker 管理权限");
        powerUser.HasFlag(FeaturePermission.UserView).Should().BeFalse("Power 用户不应该有用户查看权限");
        powerUser.HasFlag(FeaturePermission.UserCreate).Should().BeFalse("Power 用户不应该有用户创建权限");
        powerUser.HasFlag(FeaturePermission.UserEdit).Should().BeFalse("Power 用户不应该有用户编辑权限");
        powerUser.HasFlag(FeaturePermission.UserDelete).Should().BeFalse("Power 用户不应该有用户删除权限");
        powerUser.HasFlag(FeaturePermission.SettingsView).Should().BeFalse("Power 用户不应该有设置查看权限");
        powerUser.HasFlag(FeaturePermission.SettingsEdit).Should().BeFalse("Power 用户不应该有设置编辑权限");
        powerUser.HasFlag(FeaturePermission.BackupView).Should().BeFalse("Power 用户不应该有备份查看权限");
        powerUser.HasFlag(FeaturePermission.BackupCreate).Should().BeFalse("Power 用户不应该有备份创建权限");
        powerUser.HasFlag(FeaturePermission.BackupRestore).Should().BeFalse("Power 用户不应该有备份恢复权限");
        powerUser.HasFlag(FeaturePermission.AuditView).Should().BeFalse("Power 用户不应该有审计查看权限");
        powerUser.HasFlag(FeaturePermission.AuditExport).Should().BeFalse("Power 用户不应该有审计导出权限");
    }

    #endregion

    #region StandardUser 权限组合测试

    [Fact]
    public void FeaturePermission_StandardUser_ShouldIncludeCorrectPermissions()
    {
        // Arrange
        var standardUser = FeaturePermission.StandardUser;

        // Assert - 应该包含的权限
        standardUser.HasFlag(FeaturePermission.FileRead).Should().BeTrue("普通用户应该有文件读取权限");
        standardUser.HasFlag(FeaturePermission.FileWrite).Should().BeTrue("普通用户应该有文件写入权限");
        standardUser.HasFlag(FeaturePermission.FileDelete).Should().BeTrue("普通用户应该有文件删除权限");
        standardUser.HasFlag(FeaturePermission.FileShare).Should().BeTrue("普通用户应该有文件分享权限");
        standardUser.HasFlag(FeaturePermission.ShareCreate).Should().BeTrue("普通用户应该有创建分享权限");
        standardUser.HasFlag(FeaturePermission.AIAlbumView).Should().BeTrue("普通用户应该有查看 AI 相册权限");
    }

    [Fact]
    public void FeaturePermission_StandardUser_ShouldNotIncludePowerPermissions()
    {
        // Arrange
        var standardUser = FeaturePermission.StandardUser;

        // Assert - 不应该包含的权限
        standardUser.HasFlag(FeaturePermission.ShareManage).Should().BeFalse("普通用户不应该有管理分享权限");
        standardUser.HasFlag(FeaturePermission.DownloadView).Should().BeFalse("普通用户不应该有下载查看权限");
        standardUser.HasFlag(FeaturePermission.DownloadCreate).Should().BeFalse("普通用户不应该有下载创建权限");
        standardUser.HasFlag(FeaturePermission.DownloadManage).Should().BeFalse("普通用户不应该有下载管理权限");
        standardUser.HasFlag(FeaturePermission.AIAlbumManage).Should().BeFalse("普通用户不应该有 AI 相册管理权限");
        standardUser.HasFlag(FeaturePermission.DockerView).Should().BeFalse("普通用户不应该有 Docker 查看权限");
        standardUser.HasFlag(FeaturePermission.DockerManage).Should().BeFalse("普通用户不应该有 Docker 管理权限");
    }

    #endregion

    #region GuestUser 权限组合测试

    [Fact]
    public void FeaturePermission_GuestUser_ShouldIncludeCorrectPermissions()
    {
        // Arrange
        var guestUser = FeaturePermission.GuestUser;

        // Assert - 应该包含的权限
        guestUser.HasFlag(FeaturePermission.FileRead).Should().BeTrue("访客应该有文件读取权限");
        guestUser.HasFlag(FeaturePermission.ShareCreate).Should().BeTrue("访客应该有创建分享权限");
    }

    [Fact]
    public void FeaturePermission_GuestUser_ShouldHaveMinimalPermissions()
    {
        // Arrange
        var guestUser = FeaturePermission.GuestUser;

        // Assert - 不应该包含的权限
        guestUser.HasFlag(FeaturePermission.FileWrite).Should().BeFalse("访客不应该有文件写入权限");
        guestUser.HasFlag(FeaturePermission.FileDelete).Should().BeFalse("访客不应该有文件删除权限");
        guestUser.HasFlag(FeaturePermission.FileShare).Should().BeFalse("访客不应该有文件分享权限");
        guestUser.HasFlag(FeaturePermission.ShareManage).Should().BeFalse("访客不应该有管理分享权限");
        guestUser.HasFlag(FeaturePermission.DownloadView).Should().BeFalse("访客不应该有下载查看权限");
        guestUser.HasFlag(FeaturePermission.AIAlbumView).Should().BeFalse("访客不应该有 AI 相册查看权限");
    }

    [Fact]
    public void FeaturePermission_GuestUser_ShouldBeSubsetOfStandardUser()
    {
        // Arrange
        var guestUser = FeaturePermission.GuestUser;
        var standardUser = FeaturePermission.StandardUser;

        // Act
        var isSubset = (guestUser & standardUser) == guestUser;

        // Assert
        isSubset.Should().BeTrue("访客权限应该是普通用户权限的子集");
    }

    #endregion

    #region 权限层级关系测试

    [Fact]
    public void FeaturePermission_StandardUser_ShouldBeSubsetOfPowerUser()
    {
        // Arrange
        var standardUser = FeaturePermission.StandardUser;
        var powerUser = FeaturePermission.PowerUser;

        // Act
        var isSubset = (standardUser & powerUser) == standardUser;

        // Assert
        isSubset.Should().BeTrue("普通用户权限应该是高级用户权限的子集");
    }

    [Fact]
    public void FeaturePermission_PowerUser_ShouldBeSubsetOfAdminAll()
    {
        // Arrange
        var powerUser = FeaturePermission.PowerUser;
        var adminAll = FeaturePermission.AdminAll;

        // Act
        var isSubset = (powerUser & adminAll) == powerUser;

        // Assert
        isSubset.Should().BeTrue("高级用户权限应该是管理员权限的子集");
    }

    #endregion

    #region Flags 特性测试

    [Fact]
    public void FeaturePermission_ShouldHaveFlagsAttribute()
    {
        // Arrange & Act
        var hasFlagsAttribute = typeof(FeaturePermission)
            .GetCustomAttributes(typeof(FlagsAttribute), false)
            .Any();

        // Assert
        hasFlagsAttribute.Should().BeTrue("FeaturePermission 应该有 [Flags] 特性");
    }

    [Fact]
    public void FeaturePermission_CombinedPermissions_ShouldDisplayCorrectly()
    {
        // Arrange
        var permissions = FeaturePermission.FileRead | FeaturePermission.FileWrite;

        // Act
        var displayString = permissions.ToString();

        // Assert
        displayString.Should().Contain("FileRead");
        displayString.Should().Contain("FileWrite");
    }

    #endregion
}
