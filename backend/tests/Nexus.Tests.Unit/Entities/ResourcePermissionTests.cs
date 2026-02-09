namespace Nexus.Tests.Unit.Entities;

using Nexus.Core.Entities;

/// <summary>
/// ResourcePermission 枚举单元测试
/// 验证资源权限位标志和预定义权限组合的正确性
/// </summary>
public class ResourcePermissionTests
{
    #region 基本权限位标志测试

    [Fact]
    public void ResourcePermission_None_ShouldBeZero()
    {
        // Arrange & Act
        var value = (int)ResourcePermission.None;

        // Assert
        value.Should().Be(0, "None 权限应该为 0");
    }

    [Theory]
    [InlineData(ResourcePermission.Read, 0)]
    [InlineData(ResourcePermission.Write, 1)]
    [InlineData(ResourcePermission.Delete, 2)]
    [InlineData(ResourcePermission.Share, 3)]
    [InlineData(ResourcePermission.Admin, 4)]
    public void ResourcePermission_IndividualPermission_ShouldHaveCorrectBitPosition(
        ResourcePermission permission, int expectedBitPosition)
    {
        // Arrange
        var expectedValue = 1 << expectedBitPosition;

        // Act
        var actualValue = (int)permission;

        // Assert
        actualValue.Should().Be(expectedValue,
            $"{permission} 应该在位 {expectedBitPosition}，值为 {expectedValue}");
    }

    [Fact]
    public void ResourcePermission_Read_ShouldHaveValue1()
    {
        // Arrange & Act
        var value = (int)ResourcePermission.Read;

        // Assert
        value.Should().Be(1, "Read 权限应该为 1 (1 << 0)");
    }

    [Fact]
    public void ResourcePermission_Write_ShouldHaveValue2()
    {
        // Arrange & Act
        var value = (int)ResourcePermission.Write;

        // Assert
        value.Should().Be(2, "Write 权限应该为 2 (1 << 1)");
    }

    [Fact]
    public void ResourcePermission_Delete_ShouldHaveValue4()
    {
        // Arrange & Act
        var value = (int)ResourcePermission.Delete;

        // Assert
        value.Should().Be(4, "Delete 权限应该为 4 (1 << 2)");
    }

    [Fact]
    public void ResourcePermission_Share_ShouldHaveValue8()
    {
        // Arrange & Act
        var value = (int)ResourcePermission.Share;

        // Assert
        value.Should().Be(8, "Share 权限应该为 8 (1 << 3)");
    }

    [Fact]
    public void ResourcePermission_Admin_ShouldHaveValue16()
    {
        // Arrange & Act
        var value = (int)ResourcePermission.Admin;

        // Assert
        value.Should().Be(16, "Admin 权限应该为 16 (1 << 4)");
    }

    #endregion

    #region 预定义组合测试 - ReadOnly

    [Fact]
    public void ResourcePermission_ReadOnly_ShouldEqualRead()
    {
        // Arrange & Act
        var readOnly = ResourcePermission.ReadOnly;

        // Assert
        readOnly.Should().Be(ResourcePermission.Read, "ReadOnly 应该等于 Read");
    }

    [Fact]
    public void ResourcePermission_ReadOnly_ShouldOnlyHaveReadPermission()
    {
        // Arrange
        var readOnly = ResourcePermission.ReadOnly;

        // Assert
        readOnly.HasFlag(ResourcePermission.Read).Should().BeTrue();
        readOnly.HasFlag(ResourcePermission.Write).Should().BeFalse();
        readOnly.HasFlag(ResourcePermission.Delete).Should().BeFalse();
        readOnly.HasFlag(ResourcePermission.Share).Should().BeFalse();
        readOnly.HasFlag(ResourcePermission.Admin).Should().BeFalse();
    }

    #endregion

    #region 预定义组合测试 - ReadWrite

    [Fact]
    public void ResourcePermission_ReadWrite_ShouldIncludeReadAndWrite()
    {
        // Arrange
        var readWrite = ResourcePermission.ReadWrite;

        // Assert
        readWrite.HasFlag(ResourcePermission.Read).Should().BeTrue("ReadWrite 应该包含 Read");
        readWrite.HasFlag(ResourcePermission.Write).Should().BeTrue("ReadWrite 应该包含 Write");
    }

    [Fact]
    public void ResourcePermission_ReadWrite_ShouldNotIncludeOtherPermissions()
    {
        // Arrange
        var readWrite = ResourcePermission.ReadWrite;

        // Assert
        readWrite.HasFlag(ResourcePermission.Delete).Should().BeFalse("ReadWrite 不应该包含 Delete");
        readWrite.HasFlag(ResourcePermission.Share).Should().BeFalse("ReadWrite 不应该包含 Share");
        readWrite.HasFlag(ResourcePermission.Admin).Should().BeFalse("ReadWrite 不应该包含 Admin");
    }

    [Fact]
    public void ResourcePermission_ReadWrite_ShouldHaveCorrectValue()
    {
        // Arrange
        var expected = ResourcePermission.Read | ResourcePermission.Write;

        // Act
        var readWrite = ResourcePermission.ReadWrite;

        // Assert
        readWrite.Should().Be(expected);
        ((int)readWrite).Should().Be(3, "ReadWrite 应该为 3 (1 + 2)");
    }

    #endregion

    #region 预定义组合测试 - Full

    [Fact]
    public void ResourcePermission_Full_ShouldIncludeAllExceptAdmin()
    {
        // Arrange
        var full = ResourcePermission.Full;

        // Assert
        full.HasFlag(ResourcePermission.Read).Should().BeTrue("Full 应该包含 Read");
        full.HasFlag(ResourcePermission.Write).Should().BeTrue("Full 应该包含 Write");
        full.HasFlag(ResourcePermission.Delete).Should().BeTrue("Full 应该包含 Delete");
        full.HasFlag(ResourcePermission.Share).Should().BeTrue("Full 应该包含 Share");
        full.HasFlag(ResourcePermission.Admin).Should().BeFalse("Full 不应该包含 Admin");
    }

    [Fact]
    public void ResourcePermission_Full_ShouldHaveCorrectValue()
    {
        // Arrange
        var expected = ResourcePermission.Read | ResourcePermission.Write |
                       ResourcePermission.Delete | ResourcePermission.Share;

        // Act
        var full = ResourcePermission.Full;

        // Assert
        full.Should().Be(expected);
        ((int)full).Should().Be(15, "Full 应该为 15 (1 + 2 + 4 + 8)");
    }

    #endregion

    #region 预定义组合测试 - Owner

    [Fact]
    public void ResourcePermission_Owner_ShouldIncludeAllPermissions()
    {
        // Arrange
        var owner = ResourcePermission.Owner;

        // Assert
        owner.HasFlag(ResourcePermission.Read).Should().BeTrue("Owner 应该包含 Read");
        owner.HasFlag(ResourcePermission.Write).Should().BeTrue("Owner 应该包含 Write");
        owner.HasFlag(ResourcePermission.Delete).Should().BeTrue("Owner 应该包含 Delete");
        owner.HasFlag(ResourcePermission.Share).Should().BeTrue("Owner 应该包含 Share");
        owner.HasFlag(ResourcePermission.Admin).Should().BeTrue("Owner 应该包含 Admin");
    }

    [Fact]
    public void ResourcePermission_Owner_ShouldHaveCorrectValue()
    {
        // Arrange
        var expected = ResourcePermission.Read | ResourcePermission.Write |
                       ResourcePermission.Delete | ResourcePermission.Share |
                       ResourcePermission.Admin;

        // Act
        var owner = ResourcePermission.Owner;

        // Assert
        owner.Should().Be(expected);
        ((int)owner).Should().Be(31, "Owner 应该为 31 (1 + 2 + 4 + 8 + 16)");
    }

    #endregion

    #region 权限层级关系测试

    [Fact]
    public void ResourcePermission_ReadOnly_ShouldBeSubsetOfReadWrite()
    {
        // Arrange
        var readOnly = ResourcePermission.ReadOnly;
        var readWrite = ResourcePermission.ReadWrite;

        // Act
        var isSubset = (readOnly & readWrite) == readOnly;

        // Assert
        isSubset.Should().BeTrue("ReadOnly 应该是 ReadWrite 的子集");
    }

    [Fact]
    public void ResourcePermission_ReadWrite_ShouldBeSubsetOfFull()
    {
        // Arrange
        var readWrite = ResourcePermission.ReadWrite;
        var full = ResourcePermission.Full;

        // Act
        var isSubset = (readWrite & full) == readWrite;

        // Assert
        isSubset.Should().BeTrue("ReadWrite 应该是 Full 的子集");
    }

    [Fact]
    public void ResourcePermission_Full_ShouldBeSubsetOfOwner()
    {
        // Arrange
        var full = ResourcePermission.Full;
        var owner = ResourcePermission.Owner;

        // Act
        var isSubset = (full & owner) == full;

        // Assert
        isSubset.Should().BeTrue("Full 应该是 Owner 的子集");
    }

    #endregion

    #region 位运算测试

    [Fact]
    public void ResourcePermission_BitwiseOr_ShouldCombinePermissions()
    {
        // Arrange
        var permission1 = ResourcePermission.Read;
        var permission2 = ResourcePermission.Write;

        // Act
        var combined = permission1 | permission2;

        // Assert
        combined.Should().Be(ResourcePermission.ReadWrite);
    }

    [Fact]
    public void ResourcePermission_BitwiseAnd_ShouldCheckPermission()
    {
        // Arrange
        var permissions = ResourcePermission.Full;

        // Act & Assert
        (permissions & ResourcePermission.Read).Should().Be(ResourcePermission.Read);
        (permissions & ResourcePermission.Admin).Should().Be(ResourcePermission.None);
    }

    [Fact]
    public void ResourcePermission_RemovePermission_ShouldWorkCorrectly()
    {
        // Arrange
        var permissions = ResourcePermission.Owner;

        // Act - 移除 Admin 权限
        var withoutAdmin = permissions & ~ResourcePermission.Admin;

        // Assert
        withoutAdmin.Should().Be(ResourcePermission.Full);
        withoutAdmin.HasFlag(ResourcePermission.Admin).Should().BeFalse();
    }

    [Fact]
    public void ResourcePermission_AddPermission_ShouldWorkCorrectly()
    {
        // Arrange
        var permissions = ResourcePermission.Full;

        // Act - 添加 Admin 权限
        var withAdmin = permissions | ResourcePermission.Admin;

        // Assert
        withAdmin.Should().Be(ResourcePermission.Owner);
    }

    #endregion

    #region Flags 特性测试

    [Fact]
    public void ResourcePermission_ShouldHaveFlagsAttribute()
    {
        // Arrange & Act
        var hasFlagsAttribute = typeof(ResourcePermission)
            .GetCustomAttributes(typeof(FlagsAttribute), false)
            .Any();

        // Assert
        hasFlagsAttribute.Should().BeTrue("ResourcePermission 应该有 [Flags] 特性");
    }

    [Fact]
    public void ResourcePermission_CombinedPermissions_ShouldDisplayCorrectly()
    {
        // Arrange
        var permissions = ResourcePermission.Read | ResourcePermission.Write;

        // Act
        var displayString = permissions.ToString();

        // Assert
        displayString.Should().Contain("Read");
        displayString.Should().Contain("Write");
    }

    #endregion

    #region 权限检查辅助方法测试

    [Theory]
    [InlineData(ResourcePermission.Owner, ResourcePermission.Read, true)]
    [InlineData(ResourcePermission.Owner, ResourcePermission.Write, true)]
    [InlineData(ResourcePermission.Owner, ResourcePermission.Delete, true)]
    [InlineData(ResourcePermission.Owner, ResourcePermission.Share, true)]
    [InlineData(ResourcePermission.Owner, ResourcePermission.Admin, true)]
    [InlineData(ResourcePermission.Full, ResourcePermission.Admin, false)]
    [InlineData(ResourcePermission.ReadWrite, ResourcePermission.Delete, false)]
    [InlineData(ResourcePermission.ReadOnly, ResourcePermission.Write, false)]
    public void ResourcePermission_HasFlag_ShouldReturnCorrectResult(
        ResourcePermission userPermissions, ResourcePermission requiredPermission, bool expected)
    {
        // Act
        var hasPermission = userPermissions.HasFlag(requiredPermission);

        // Assert
        hasPermission.Should().Be(expected,
            $"用户权限 {userPermissions} 检查 {requiredPermission} 应该返回 {expected}");
    }

    #endregion
}
