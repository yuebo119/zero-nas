namespace Nexus.Tests.Unit.Entities;

using Nexus.Core.Entities;

/// <summary>
/// UserRole 枚举单元测试
/// 验证角色枚举值和层级顺序的正确性
/// </summary>
public class UserRoleTests
{
    #region 枚举值正确性测试

    [Fact]
    public void UserRole_Admin_ShouldHaveValue0()
    {
        // Arrange & Act
        var value = (int)UserRole.Admin;

        // Assert
        value.Should().Be(0, "Admin 角色应该是最高权限，值为 0");
    }

    [Fact]
    public void UserRole_Power_ShouldHaveValue1()
    {
        // Arrange & Act
        var value = (int)UserRole.Power;

        // Assert
        value.Should().Be(1, "Power 角色应该是第二级权限，值为 1");
    }

    [Fact]
    public void UserRole_User_ShouldHaveValue2()
    {
        // Arrange & Act
        var value = (int)UserRole.User;

        // Assert
        value.Should().Be(2, "User 角色应该是第三级权限，值为 2");
    }

    [Fact]
    public void UserRole_Guest_ShouldHaveValue3()
    {
        // Arrange & Act
        var value = (int)UserRole.Guest;

        // Assert
        value.Should().Be(3, "Guest 角色应该是最低权限，值为 3");
    }

    #endregion

    #region 角色层级顺序测试

    [Fact]
    public void UserRole_ShouldHaveCorrectHierarchyOrder()
    {
        // Arrange
        var admin = (int)UserRole.Admin;
        var power = (int)UserRole.Power;
        var user = (int)UserRole.User;
        var guest = (int)UserRole.Guest;

        // Assert - 数值递增表示权限递减
        admin.Should().BeLessThan(power, "Admin 权限应该高于 Power");
        power.Should().BeLessThan(user, "Power 权限应该高于 User");
        user.Should().BeLessThan(guest, "User 权限应该高于 Guest");
    }

    [Theory]
    [InlineData(UserRole.Admin, UserRole.Power)]
    [InlineData(UserRole.Admin, UserRole.User)]
    [InlineData(UserRole.Admin, UserRole.Guest)]
    [InlineData(UserRole.Power, UserRole.User)]
    [InlineData(UserRole.Power, UserRole.Guest)]
    [InlineData(UserRole.User, UserRole.Guest)]
    public void UserRole_HigherRole_ShouldHaveLowerValue(UserRole higherRole, UserRole lowerRole)
    {
        // Arrange & Act
        var higherValue = (int)higherRole;
        var lowerValue = (int)lowerRole;

        // Assert
        higherValue.Should().BeLessThan(lowerValue,
            $"{higherRole} 应该比 {lowerRole} 有更高的权限（更小的数值）");
    }

    #endregion

    #region 枚举完整性测试

    [Fact]
    public void UserRole_ShouldHaveExactlyFourRoles()
    {
        // Arrange & Act
        var roleCount = Enum.GetValues<UserRole>().Length;

        // Assert
        roleCount.Should().Be(4, "系统应该支持且仅支持四种角色");
    }

    [Fact]
    public void UserRole_ShouldContainAllExpectedRoles()
    {
        // Arrange
        var expectedRoles = new[] { "Admin", "Power", "User", "Guest" };

        // Act
        var actualRoles = Enum.GetNames<UserRole>();

        // Assert
        actualRoles.Should().BeEquivalentTo(expectedRoles,
            "系统应该包含 Admin、Power、User、Guest 四种角色");
    }

    [Theory]
    [InlineData(0, "Admin")]
    [InlineData(1, "Power")]
    [InlineData(2, "User")]
    [InlineData(3, "Guest")]
    public void UserRole_ShouldParseCorrectly(int value, string expectedName)
    {
        // Arrange & Act
        var role = (UserRole)value;

        // Assert
        role.ToString().Should().Be(expectedName,
            $"值 {value} 应该对应角色 {expectedName}");
    }

    #endregion

    #region 枚举转换测试

    [Theory]
    [InlineData("Admin", UserRole.Admin)]
    [InlineData("Power", UserRole.Power)]
    [InlineData("User", UserRole.User)]
    [InlineData("Guest", UserRole.Guest)]
    public void UserRole_ShouldParseFromString(string name, UserRole expectedRole)
    {
        // Arrange & Act
        var parsed = Enum.Parse<UserRole>(name);

        // Assert
        parsed.Should().Be(expectedRole,
            $"字符串 '{name}' 应该解析为 {expectedRole}");
    }

    [Theory]
    [InlineData("admin", true)]  // 大小写不敏感
    [InlineData("ADMIN", true)]
    [InlineData("Invalid", false)]
    [InlineData("", false)]
    public void UserRole_TryParse_ShouldHandleVariousInputs(string input, bool shouldSucceed)
    {
        // Arrange & Act
        var success = Enum.TryParse<UserRole>(input, ignoreCase: true, out var result);

        // Assert
        success.Should().Be(shouldSucceed,
            $"解析 '{input}' 应该{(shouldSucceed ? "成功" : "失败")}");
    }

    #endregion
}
