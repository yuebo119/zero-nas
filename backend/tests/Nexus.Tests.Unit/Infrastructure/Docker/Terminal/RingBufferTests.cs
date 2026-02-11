// RingBuffer 单元测试
// 测试边界条件：空缓冲区、单字节写入、恰好满容量、超容量覆盖、Clear 后状态等
// _Requirements: 7.1, 7.4_

using Nexus.Infrastructure.Docker.Terminal;

namespace Nexus.Tests.Unit.Infrastructure.Docker.Terminal;

/// <summary>
/// RingBuffer 单元测试
/// 覆盖所有边界条件和关键行为，确保环形缓冲区在各种场景下的正确性。
/// </summary>
public class RingBufferTests
{
    #region 1. 空缓冲区：新建后 Count == 0，ToArray 返回空数组

    [Fact]
    public void NewBuffer_ShouldHaveZeroCount()
    {
        // Arrange & Act
        var buffer = new RingBuffer(1024);

        // Assert
        buffer.Count.Should().Be(0);
    }

    [Fact]
    public void NewBuffer_ToArray_ShouldReturnEmptyArray()
    {
        // Arrange & Act
        var buffer = new RingBuffer(1024);

        // Assert
        buffer.ToArray().Should().BeEmpty();
    }

    [Fact]
    public void NewBuffer_Capacity_ShouldMatchConstructorArgument()
    {
        // Arrange & Act
        var buffer = new RingBuffer(512);

        // Assert
        buffer.Capacity.Should().Be(512);
    }

    #endregion

    #region 2. 单字节写入：写入 1 字节后 Count == 1，ToArray 返回该字节

    [Fact]
    public void WriteSingleByte_CountShouldBeOne()
    {
        // Arrange
        var buffer = new RingBuffer(16);

        // Act
        buffer.Write(new byte[] { 0xAB });

        // Assert
        buffer.Count.Should().Be(1);
    }

    [Fact]
    public void WriteSingleByte_ToArray_ShouldReturnThatByte()
    {
        // Arrange
        var buffer = new RingBuffer(16);

        // Act
        buffer.Write(new byte[] { 0xAB });

        // Assert
        buffer.ToArray().Should().Equal(0xAB);
    }

    #endregion

    #region 3. 恰好满容量：写入恰好等于 Capacity 的数据

    [Fact]
    public void WriteExactCapacity_CountShouldEqualCapacity()
    {
        // Arrange
        var capacity = 8;
        var buffer = new RingBuffer(capacity);
        var data = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };

        // Act
        buffer.Write(data);

        // Assert
        buffer.Count.Should().Be(capacity);
    }

    [Fact]
    public void WriteExactCapacity_ToArray_ShouldReturnAllData()
    {
        // Arrange
        var buffer = new RingBuffer(8);
        var data = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };

        // Act
        buffer.Write(data);

        // Assert
        buffer.ToArray().Should().Equal(data);
    }

    #endregion

    #region 4. 超容量覆盖：写入超过 Capacity 的数据，验证只保留最后 Capacity 字节

    [Fact]
    public void WriteOverCapacity_CountShouldEqualCapacity()
    {
        // Arrange
        var buffer = new RingBuffer(4);
        var data = new byte[] { 1, 2, 3, 4, 5, 6, 7 };

        // Act
        buffer.Write(data);

        // Assert
        buffer.Count.Should().Be(4);
    }

    [Fact]
    public void WriteOverCapacity_ToArray_ShouldReturnLastCapacityBytes()
    {
        // Arrange
        var buffer = new RingBuffer(4);
        var data = new byte[] { 1, 2, 3, 4, 5, 6, 7 };

        // Act
        buffer.Write(data);

        // Assert - 应保留最后 4 字节：4, 5, 6, 7
        buffer.ToArray().Should().Equal(4, 5, 6, 7);
    }

    [Fact]
    public void WriteDoubleCapacity_ToArray_ShouldReturnLastCapacityBytes()
    {
        // Arrange
        var buffer = new RingBuffer(3);
        var data = new byte[] { 1, 2, 3, 4, 5, 6 };

        // Act
        buffer.Write(data);

        // Assert - 应保留最后 3 字节：4, 5, 6
        buffer.ToArray().Should().Equal(4, 5, 6);
    }

    #endregion

    #region 5. 多次小块写入累计超过容量：验证环绕写入的正确性

    [Fact]
    public void MultipleSmallWrites_WithinCapacity_ShouldAccumulateCorrectly()
    {
        // Arrange
        var buffer = new RingBuffer(8);

        // Act - 分两次写入，总共 6 字节，未超过容量
        buffer.Write(new byte[] { 1, 2, 3 });
        buffer.Write(new byte[] { 4, 5, 6 });

        // Assert
        buffer.Count.Should().Be(6);
        buffer.ToArray().Should().Equal(1, 2, 3, 4, 5, 6);
    }

    [Fact]
    public void MultipleSmallWrites_ExceedingCapacity_ShouldWrapCorrectly()
    {
        // Arrange - 容量为 5
        var buffer = new RingBuffer(5);

        // Act - 分三次写入，总共 9 字节，超过容量
        buffer.Write(new byte[] { 1, 2, 3 });  // 缓冲区: [1, 2, 3, _, _]
        buffer.Write(new byte[] { 4, 5, 6 });  // 缓冲区: [6, 2, 3, 4, 5] -> 环绕，count=5
        buffer.Write(new byte[] { 7, 8, 9 });  // 缓冲区: [6, 7, 8, 9, 5] -> 环绕，count=5

        // Assert - 应保留最后 5 字节：5, 6, 7, 8, 9
        buffer.Count.Should().Be(5);
        buffer.ToArray().Should().Equal(5, 6, 7, 8, 9);
    }

    [Fact]
    public void MultipleSmallWrites_ExactlyFillingCapacity_ShouldReturnAllData()
    {
        // Arrange
        var buffer = new RingBuffer(6);

        // Act - 分三次写入，恰好填满
        buffer.Write(new byte[] { 1, 2 });
        buffer.Write(new byte[] { 3, 4 });
        buffer.Write(new byte[] { 5, 6 });

        // Assert
        buffer.Count.Should().Be(6);
        buffer.ToArray().Should().Equal(1, 2, 3, 4, 5, 6);
    }

    [Fact]
    public void ManySmallWrites_ShouldMaintainCorrectOrder()
    {
        // Arrange - 模拟终端输出场景：多次单字节写入
        var buffer = new RingBuffer(4);

        // Act - 写入 8 个字节，每次 1 个
        for (byte i = 1; i <= 8; i++)
        {
            buffer.Write(new byte[] { i });
        }

        // Assert - 应保留最后 4 字节：5, 6, 7, 8
        buffer.Count.Should().Be(4);
        buffer.ToArray().Should().Equal(5, 6, 7, 8);
    }

    #endregion

    #region 6. Clear 后状态：Clear 后 Count == 0，ToArray 返回空数组

    [Fact]
    public void Clear_AfterWrites_CountShouldBeZero()
    {
        // Arrange
        var buffer = new RingBuffer(16);
        buffer.Write(new byte[] { 1, 2, 3, 4, 5 });

        // Act
        buffer.Clear();

        // Assert
        buffer.Count.Should().Be(0);
    }

    [Fact]
    public void Clear_AfterWrites_ToArray_ShouldReturnEmptyArray()
    {
        // Arrange
        var buffer = new RingBuffer(16);
        buffer.Write(new byte[] { 1, 2, 3, 4, 5 });

        // Act
        buffer.Clear();

        // Assert
        buffer.ToArray().Should().BeEmpty();
    }

    [Fact]
    public void Clear_ShouldNotChangeCapacity()
    {
        // Arrange
        var buffer = new RingBuffer(256);
        buffer.Write(new byte[] { 1, 2, 3 });

        // Act
        buffer.Clear();

        // Assert
        buffer.Capacity.Should().Be(256);
    }

    #endregion

    #region 7. Clear 后重新写入：验证 Clear 不影响后续写入

    [Fact]
    public void WriteAfterClear_ShouldWorkCorrectly()
    {
        // Arrange
        var buffer = new RingBuffer(8);
        buffer.Write(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });
        buffer.Clear();

        // Act - Clear 后重新写入
        buffer.Write(new byte[] { 10, 20, 30 });

        // Assert
        buffer.Count.Should().Be(3);
        buffer.ToArray().Should().Equal(10, 20, 30);
    }

    [Fact]
    public void WriteAfterClear_OverCapacity_ShouldWrapCorrectly()
    {
        // Arrange
        var buffer = new RingBuffer(4);
        buffer.Write(new byte[] { 1, 2, 3, 4 });
        buffer.Clear();

        // Act - Clear 后写入超过容量的数据
        buffer.Write(new byte[] { 10, 20, 30, 40, 50, 60 });

        // Assert - 应保留最后 4 字节
        buffer.Count.Should().Be(4);
        buffer.ToArray().Should().Equal(30, 40, 50, 60);
    }

    [Fact]
    public void MultipleClearAndWrite_ShouldWorkCorrectly()
    {
        // Arrange
        var buffer = new RingBuffer(4);

        // Act - 多次 Clear 和写入循环
        buffer.Write(new byte[] { 1, 2, 3 });
        buffer.Clear();
        buffer.Write(new byte[] { 4, 5 });
        buffer.Clear();
        buffer.Write(new byte[] { 6, 7, 8, 9 });

        // Assert
        buffer.Count.Should().Be(4);
        buffer.ToArray().Should().Equal(6, 7, 8, 9);
    }

    #endregion

    #region 8. 构造函数参数验证：capacity <= 0 应抛出 ArgumentOutOfRangeException

    [Fact]
    public void Constructor_ZeroCapacity_ShouldThrowArgumentOutOfRangeException()
    {
        // Act & Assert
        var act = () => new RingBuffer(0);
        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("capacity");
    }

    [Fact]
    public void Constructor_NegativeCapacity_ShouldThrowArgumentOutOfRangeException()
    {
        // Act & Assert
        var act = () => new RingBuffer(-1);
        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("capacity");
    }

    [Theory]
    [InlineData(-100)]
    [InlineData(-1)]
    [InlineData(0)]
    public void Constructor_InvalidCapacity_ShouldThrowArgumentOutOfRangeException(int invalidCapacity)
    {
        // Act & Assert
        var act = () => new RingBuffer(invalidCapacity);
        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("capacity");
    }

    [Fact]
    public void Constructor_CapacityOfOne_ShouldSucceed()
    {
        // Arrange & Act
        var buffer = new RingBuffer(1);

        // Assert - 最小有效容量
        buffer.Capacity.Should().Be(1);
        buffer.Count.Should().Be(0);
    }

    #endregion

    #region 9. 空数据写入：Write(空 span) 不改变状态

    [Fact]
    public void WriteEmptySpan_OnNewBuffer_ShouldNotChangeState()
    {
        // Arrange
        var buffer = new RingBuffer(16);

        // Act
        buffer.Write(ReadOnlySpan<byte>.Empty);

        // Assert
        buffer.Count.Should().Be(0);
        buffer.ToArray().Should().BeEmpty();
    }

    [Fact]
    public void WriteEmptySpan_AfterExistingData_ShouldNotChangeState()
    {
        // Arrange
        var buffer = new RingBuffer(16);
        buffer.Write(new byte[] { 1, 2, 3 });

        // Act
        buffer.Write(ReadOnlySpan<byte>.Empty);

        // Assert - 状态不应改变
        buffer.Count.Should().Be(3);
        buffer.ToArray().Should().Equal(1, 2, 3);
    }

    [Fact]
    public void WriteEmptyArray_ShouldNotChangeState()
    {
        // Arrange
        var buffer = new RingBuffer(16);
        buffer.Write(new byte[] { 5, 10 });

        // Act
        buffer.Write(Array.Empty<byte>());

        // Assert
        buffer.Count.Should().Be(2);
        buffer.ToArray().Should().Equal(5, 10);
    }

    #endregion

    #region 补充：容量为 1 的边界场景

    [Fact]
    public void CapacityOne_WriteSingleByte_ShouldWork()
    {
        // Arrange
        var buffer = new RingBuffer(1);

        // Act
        buffer.Write(new byte[] { 42 });

        // Assert
        buffer.Count.Should().Be(1);
        buffer.ToArray().Should().Equal(42);
    }

    [Fact]
    public void CapacityOne_WriteMultipleBytes_ShouldKeepLastByte()
    {
        // Arrange
        var buffer = new RingBuffer(1);

        // Act
        buffer.Write(new byte[] { 1, 2, 3 });

        // Assert - 容量为 1，只保留最后 1 字节
        buffer.Count.Should().Be(1);
        buffer.ToArray().Should().Equal(3);
    }

    [Fact]
    public void CapacityOne_MultipleWrites_ShouldKeepLastByte()
    {
        // Arrange
        var buffer = new RingBuffer(1);

        // Act
        buffer.Write(new byte[] { 10 });
        buffer.Write(new byte[] { 20 });
        buffer.Write(new byte[] { 30 });

        // Assert
        buffer.Count.Should().Be(1);
        buffer.ToArray().Should().Equal(30);
    }

    #endregion
}
