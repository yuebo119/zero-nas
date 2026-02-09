namespace Nexus.Tests.Unit.Entities;

using Nexus.Core.Entities;

/// <summary>
/// UserQuota 实体单元测试
/// 验证配额实体的属性和计算属性的正确性
/// </summary>
public class UserQuotaTests
{
    #region 基本属性测试

    [Fact]
    public void UserQuota_NewInstance_ShouldHaveDefaultValues()
    {
        // Arrange & Act
        var quota = new UserQuota();

        // Assert
        quota.Id.Should().NotBeNullOrEmpty("Id 应该自动生成");
        quota.UserId.Should().BeEmpty("UserId 默认应该为空字符串");
        quota.StorageLimit.Should().Be(0, "StorageLimit 默认应该为 0");
        quota.StorageUsed.Should().Be(0, "StorageUsed 默认应该为 0");
        quota.SingleFileLimit.Should().Be(0, "SingleFileLimit 默认应该为 0");
        quota.FileCountLimit.Should().BeNull("FileCountLimit 默认应该为 null");
        quota.UnlimitedStorage.Should().BeFalse("UnlimitedStorage 默认应该为 false");
        quota.LastCalculatedAt.Should().BeNull("LastCalculatedAt 默认应该为 null");
        quota.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
        quota.UpdatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void UserQuota_Id_ShouldBeValidGuid()
    {
        // Arrange & Act
        var quota = new UserQuota();

        // Assert
        Guid.TryParse(quota.Id, out _).Should().BeTrue("Id 应该是有效的 GUID 格式");
    }

    #endregion

    #region StorageAvailable 计算属性测试

    [Fact]
    public void StorageAvailable_WithNormalQuota_ShouldReturnCorrectValue()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L, // 100GB
            StorageUsed = 30 * 1024 * 1024 * 1024L    // 30GB
        };

        // Act
        var available = quota.StorageAvailable;

        // Assert
        available.Should().Be(70 * 1024 * 1024 * 1024L, "可用空间应该是 70GB");
    }

    [Fact]
    public void StorageAvailable_WithUnlimitedStorage_ShouldReturnMaxValue()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L,
            StorageUsed = 30 * 1024 * 1024 * 1024L,
            UnlimitedStorage = true
        };

        // Act
        var available = quota.StorageAvailable;

        // Assert
        available.Should().Be(long.MaxValue, "无限存储时可用空间应该是 long.MaxValue");
    }

    [Fact]
    public void StorageAvailable_WithNegativeStorageLimit_ShouldReturnMaxValue()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = -1, // 无限存储标志
            StorageUsed = 30 * 1024 * 1024 * 1024L
        };

        // Act
        var available = quota.StorageAvailable;

        // Assert
        available.Should().Be(long.MaxValue, "StorageLimit 为 -1 时可用空间应该是 long.MaxValue");
    }

    [Fact]
    public void StorageAvailable_WhenUsedExceedsLimit_ShouldReturnZero()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L, // 100GB
            StorageUsed = 120 * 1024 * 1024 * 1024L   // 120GB（超出限制）
        };

        // Act
        var available = quota.StorageAvailable;

        // Assert
        available.Should().Be(0, "当已用空间超过限制时，可用空间应该为 0");
    }

    [Fact]
    public void StorageAvailable_WhenUsedEqualsLimit_ShouldReturnZero()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L,
            StorageUsed = 100 * 1024 * 1024 * 1024L
        };

        // Act
        var available = quota.StorageAvailable;

        // Assert
        available.Should().Be(0, "当已用空间等于限制时，可用空间应该为 0");
    }

    #endregion

    #region UsagePercent 计算属性测试

    [Fact]
    public void UsagePercent_WithNormalUsage_ShouldReturnCorrectPercentage()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L, // 100GB
            StorageUsed = 30 * 1024 * 1024 * 1024L    // 30GB
        };

        // Act
        var percent = quota.UsagePercent;

        // Assert
        percent.Should().BeApproximately(30.0, 0.001, "使用百分比应该是 30%");
    }

    [Fact]
    public void UsagePercent_WithUnlimitedStorage_ShouldReturnZero()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L,
            StorageUsed = 30 * 1024 * 1024 * 1024L,
            UnlimitedStorage = true
        };

        // Act
        var percent = quota.UsagePercent;

        // Assert
        percent.Should().Be(0, "无限存储时使用百分比应该是 0");
    }

    [Fact]
    public void UsagePercent_WithZeroStorageLimit_ShouldReturnZero()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 0,
            StorageUsed = 30 * 1024 * 1024 * 1024L
        };

        // Act
        var percent = quota.UsagePercent;

        // Assert
        percent.Should().Be(0, "StorageLimit 为 0 时使用百分比应该是 0");
    }

    [Fact]
    public void UsagePercent_WithNegativeStorageLimit_ShouldReturnZero()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = -1,
            StorageUsed = 30 * 1024 * 1024 * 1024L
        };

        // Act
        var percent = quota.UsagePercent;

        // Assert
        percent.Should().Be(0, "StorageLimit 为负数时使用百分比应该是 0");
    }

    [Fact]
    public void UsagePercent_WhenFullyUsed_ShouldReturn100()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L,
            StorageUsed = 100 * 1024 * 1024 * 1024L
        };

        // Act
        var percent = quota.UsagePercent;

        // Assert
        percent.Should().BeApproximately(100.0, 0.001, "完全使用时百分比应该是 100%");
    }

    [Fact]
    public void UsagePercent_WhenOverUsed_ShouldReturnOver100()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L,
            StorageUsed = 120 * 1024 * 1024 * 1024L
        };

        // Act
        var percent = quota.UsagePercent;

        // Assert
        percent.Should().BeApproximately(120.0, 0.001, "超出使用时百分比应该超过 100%");
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(25, 25)]
    [InlineData(50, 50)]
    [InlineData(75, 75)]
    [InlineData(100, 100)]
    public void UsagePercent_WithVariousUsageLevels_ShouldReturnCorrectPercentage(
        int usedGB, double expectedPercent)
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L, // 100GB
            StorageUsed = usedGB * 1024 * 1024 * 1024L
        };

        // Act
        var percent = quota.UsagePercent;

        // Assert
        percent.Should().BeApproximately(expectedPercent, 0.001);
    }

    #endregion

    #region IsNearLimit 计算属性测试

    [Fact]
    public void IsNearLimit_WhenUsageBelow80Percent_ShouldReturnFalse()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L,
            StorageUsed = 79 * 1024 * 1024 * 1024L // 79%
        };

        // Act & Assert
        quota.IsNearLimit.Should().BeFalse("使用量低于 80% 时不应该接近限制");
    }

    [Fact]
    public void IsNearLimit_WhenUsageAt80Percent_ShouldReturnTrue()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L,
            StorageUsed = 80 * 1024 * 1024 * 1024L // 80%
        };

        // Act & Assert
        quota.IsNearLimit.Should().BeTrue("使用量达到 80% 时应该接近限制");
    }

    [Fact]
    public void IsNearLimit_WhenUsageAbove80Percent_ShouldReturnTrue()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L,
            StorageUsed = 90 * 1024 * 1024 * 1024L // 90%
        };

        // Act & Assert
        quota.IsNearLimit.Should().BeTrue("使用量超过 80% 时应该接近限制");
    }

    [Fact]
    public void IsNearLimit_WithUnlimitedStorage_ShouldReturnFalse()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L,
            StorageUsed = 90 * 1024 * 1024 * 1024L,
            UnlimitedStorage = true
        };

        // Act & Assert
        quota.IsNearLimit.Should().BeFalse("无限存储时不应该接近限制");
    }

    [Fact]
    public void IsNearLimit_WithZeroStorageLimit_ShouldReturnFalse()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 0,
            StorageUsed = 100
        };

        // Act & Assert
        quota.IsNearLimit.Should().BeFalse("StorageLimit 为 0 时不应该接近限制");
    }

    [Fact]
    public void IsNearLimit_WithNegativeStorageLimit_ShouldReturnFalse()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = -1,
            StorageUsed = 100 * 1024 * 1024 * 1024L
        };

        // Act & Assert
        quota.IsNearLimit.Should().BeFalse("StorageLimit 为负数时不应该接近限制");
    }

    #endregion

    #region IsAtLimit 计算属性测试

    [Fact]
    public void IsAtLimit_WhenUsageBelow95Percent_ShouldReturnFalse()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L,
            StorageUsed = 94 * 1024 * 1024 * 1024L // 94%
        };

        // Act & Assert
        quota.IsAtLimit.Should().BeFalse("使用量低于 95% 时不应该达到限制");
    }

    [Fact]
    public void IsAtLimit_WhenUsageAt95Percent_ShouldReturnTrue()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L,
            StorageUsed = 95 * 1024 * 1024 * 1024L // 95%
        };

        // Act & Assert
        quota.IsAtLimit.Should().BeTrue("使用量达到 95% 时应该达到限制");
    }

    [Fact]
    public void IsAtLimit_WhenUsageAbove95Percent_ShouldReturnTrue()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L,
            StorageUsed = 99 * 1024 * 1024 * 1024L // 99%
        };

        // Act & Assert
        quota.IsAtLimit.Should().BeTrue("使用量超过 95% 时应该达到限制");
    }

    [Fact]
    public void IsAtLimit_WhenUsageAt100Percent_ShouldReturnTrue()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L,
            StorageUsed = 100 * 1024 * 1024 * 1024L // 100%
        };

        // Act & Assert
        quota.IsAtLimit.Should().BeTrue("使用量达到 100% 时应该达到限制");
    }

    [Fact]
    public void IsAtLimit_WithUnlimitedStorage_ShouldReturnFalse()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L,
            StorageUsed = 100 * 1024 * 1024 * 1024L,
            UnlimitedStorage = true
        };

        // Act & Assert
        quota.IsAtLimit.Should().BeFalse("无限存储时不应该达到限制");
    }

    [Fact]
    public void IsAtLimit_WithZeroStorageLimit_ShouldReturnFalse()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 0,
            StorageUsed = 100
        };

        // Act & Assert
        quota.IsAtLimit.Should().BeFalse("StorageLimit 为 0 时不应该达到限制");
    }

    [Fact]
    public void IsAtLimit_WithNegativeStorageLimit_ShouldReturnFalse()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = -1,
            StorageUsed = 100 * 1024 * 1024 * 1024L
        };

        // Act & Assert
        quota.IsAtLimit.Should().BeFalse("StorageLimit 为负数时不应该达到限制");
    }

    #endregion

    #region IsNearLimit 和 IsAtLimit 关系测试

    [Fact]
    public void IsAtLimit_WhenTrue_IsNearLimit_ShouldAlsoBeTrue()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L,
            StorageUsed = 96 * 1024 * 1024 * 1024L // 96%
        };

        // Assert
        quota.IsAtLimit.Should().BeTrue();
        quota.IsNearLimit.Should().BeTrue("达到限制时也应该接近限制");
    }

    [Fact]
    public void IsNearLimit_WhenTrue_IsAtLimit_MayBeFalse()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L,
            StorageUsed = 85 * 1024 * 1024 * 1024L // 85%
        };

        // Assert
        quota.IsNearLimit.Should().BeTrue();
        quota.IsAtLimit.Should().BeFalse("接近限制时不一定达到限制");
    }

    #endregion

    #region 无限存储标志影响测试

    [Fact]
    public void UnlimitedStorage_ShouldOverrideStorageLimit()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 1 * 1024 * 1024 * 1024L, // 1GB
            StorageUsed = 100 * 1024 * 1024 * 1024L, // 100GB（远超限制）
            UnlimitedStorage = true
        };

        // Assert
        quota.StorageAvailable.Should().Be(long.MaxValue, "无限存储时可用空间应该是最大值");
        quota.UsagePercent.Should().Be(0, "无限存储时使用百分比应该是 0");
        quota.IsNearLimit.Should().BeFalse("无限存储时不应该接近限制");
        quota.IsAtLimit.Should().BeFalse("无限存储时不应该达到限制");
    }

    [Fact]
    public void UnlimitedStorage_False_ShouldRespectStorageLimit()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L,
            StorageUsed = 96 * 1024 * 1024 * 1024L,
            UnlimitedStorage = false
        };

        // Assert
        quota.StorageAvailable.Should().Be(4 * 1024 * 1024 * 1024L);
        quota.UsagePercent.Should().BeApproximately(96.0, 0.001);
        quota.IsNearLimit.Should().BeTrue();
        quota.IsAtLimit.Should().BeTrue();
    }

    #endregion

    #region 边界值测试

    [Fact]
    public void UserQuota_WithMaxStorageLimit_ShouldWorkCorrectly()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = long.MaxValue,
            StorageUsed = long.MaxValue / 2
        };

        // Act & Assert
        quota.StorageAvailable.Should().Be(long.MaxValue / 2 + 1);
        quota.UsagePercent.Should().BeApproximately(50.0, 0.001);
    }

    [Fact]
    public void UserQuota_WithZeroUsage_ShouldWorkCorrectly()
    {
        // Arrange
        var quota = new UserQuota
        {
            StorageLimit = 100 * 1024 * 1024 * 1024L,
            StorageUsed = 0
        };

        // Assert
        quota.StorageAvailable.Should().Be(100 * 1024 * 1024 * 1024L);
        quota.UsagePercent.Should().Be(0);
        quota.IsNearLimit.Should().BeFalse();
        quota.IsAtLimit.Should().BeFalse();
    }

    #endregion
}
