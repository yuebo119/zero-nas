// RingBuffer 属性测试
// **Feature: container-terminal, Property 8: 环形缓冲区不变量**
// **Validates: Requirements 7.1, 7.4**

using FsCheck;
using FsCheck.Fluent;
using Nexus.Infrastructure.Docker.Terminal;

namespace Nexus.Tests.Unit.Infrastructure.Docker.Terminal;

/// <summary>
/// 环形缓冲区属性测试
/// 使用 FsCheck 生成随机字节序列，验证环形缓冲区的核心不变量：
/// 1. Count 永远不超过 Capacity
/// 2. ToArray 返回的数据是最近写入数据的尾部
/// **Feature: container-terminal, Property 8: 环形缓冲区不变量**
/// **Validates: Requirements 7.1, 7.4**
/// </summary>
public class RingBufferPropertyTests
{
    /// <summary>
    /// 默认缓冲区容量：50KB（与 TerminalSession 中的历史缓冲区一致）
    /// </summary>
    private const int DefaultCapacity = 50 * 1024;

    /// <summary>
    /// FsCheck 配置：至少运行 100 次迭代，失败时抛出异常
    /// </summary>
    private static readonly Config PbtConfig = Config.QuickThrowOnFailure.WithMaxTest(100);

    /// <summary>
    /// 生成合理范围内的缓冲区容量（1 ~ 4096 字节）
    /// 避免过大容量导致测试缓慢
    /// </summary>
    private static Gen<int> CapacityGen() =>
        Gen.Choose(1, 4096);

    /// <summary>
    /// 生成单个随机字节
    /// </summary>
    private static Gen<byte> ByteGen() =>
        Gen.Choose(0, 255).Select(i => (byte)i);

    /// <summary>
    /// 生成随机字节数组列表，模拟多次写入操作
    /// 每次写入 0 ~ 512 字节，总共 0 ~ 10 次写入
    /// </summary>
    private static Gen<byte[][]> WritesGen() =>
        Gen.Choose(0, 512)
            .SelectMany(len => Gen.ArrayOf(ByteGen(), len))
            .ArrayOf()
            .Select(arr => arr.Length > 10 ? arr[..10] : arr);

    /// <summary>
    /// 生成容量和写入序列的组合
    /// </summary>
    private static Arbitrary<(int Capacity, byte[][] Writes)> CapacityAndWritesArb() =>
        Arb.From(
            CapacityGen().SelectMany(cap =>
                WritesGen().Select(writes => (Capacity: cap, Writes: writes))
            )
        );

    #region Property 8: 环形缓冲区不变量 - Count <= Capacity

    /// <summary>
    /// Property 8a: 对于任意写入操作序列，每次写入后 Count 永远不超过 Capacity。
    /// 使用 FsCheck 生成随机容量和字节数组列表，依次写入后验证 Count 不变量。
    /// **Feature: container-terminal, Property 8: 环形缓冲区不变量**
    /// **Validates: Requirements 7.1, 7.4**
    /// </summary>
    [Fact]
    public void Count_ShouldNeverExceedCapacity_AfterAnyWriteSequence()
    {
        var arb = CapacityAndWritesArb();

        var property = Prop.ForAll(arb, data =>
        {
            var (capacity, writes) = data;
            var buffer = new RingBuffer(capacity);

            foreach (var chunk in writes)
            {
                buffer.Write(chunk);

                // 核心不变量：每次写入后 Count <= Capacity
                if (buffer.Count > buffer.Capacity)
                    return Prop.Label(false,
                        $"Count({buffer.Count}) 超过 Capacity({buffer.Capacity})，" +
                        $"写入 {chunk.Length} 字节后违反不变量");
            }

            return Prop.Label(
                buffer.Count <= buffer.Capacity,
                $"最终 Count({buffer.Count}) <= Capacity({buffer.Capacity})");
        });

        Check.One(nameof(Count_ShouldNeverExceedCapacity_AfterAnyWriteSequence), PbtConfig, property);
    }

    #endregion

    #region Property 8: 环形缓冲区不变量 - ToArray 长度等于 Count

    /// <summary>
    /// Property 8b: 对于任意写入操作序列，ToArray 返回的数据长度始终等于 Count。
    /// **Feature: container-terminal, Property 8: 环形缓冲区不变量**
    /// **Validates: Requirements 7.1, 7.4**
    /// </summary>
    [Fact]
    public void ToArray_LengthShouldAlwaysEqualCount()
    {
        var arb = CapacityAndWritesArb();

        var property = Prop.ForAll(arb, data =>
        {
            var (capacity, writes) = data;
            var buffer = new RingBuffer(capacity);

            foreach (var chunk in writes)
            {
                buffer.Write(chunk);
            }

            var result = buffer.ToArray();

            return Prop.Label(
                result.Length == buffer.Count,
                $"ToArray().Length({result.Length}) != Count({buffer.Count})，" +
                $"Capacity={capacity}");
        });

        Check.One(nameof(ToArray_LengthShouldAlwaysEqualCount), PbtConfig, property);
    }

    #endregion

    #region Property 8: 环形缓冲区不变量 - ToArray 返回最近写入数据的尾部

    /// <summary>
    /// Property 8c: 对于任意写入操作序列，ToArray 返回的数据应是所有写入数据
    /// 拼接后的尾部（最后 min(totalWritten, capacity) 字节）。
    /// 这是环形缓冲区最核心的正确性属性。
    /// **Feature: container-terminal, Property 8: 环形缓冲区不变量**
    /// **Validates: Requirements 7.1, 7.4**
    /// </summary>
    [Fact]
    public void ToArray_ShouldReturnTailOfAllWrittenData()
    {
        var arb = CapacityAndWritesArb();

        var property = Prop.ForAll(arb, data =>
        {
            var (capacity, writes) = data;
            var buffer = new RingBuffer(capacity);

            // 收集所有写入的原始数据
            var allWrittenData = new List<byte>();

            foreach (var chunk in writes)
            {
                buffer.Write(chunk);
                allWrittenData.AddRange(chunk);
            }

            var result = buffer.ToArray();

            // 计算期望的尾部数据
            var totalWritten = allWrittenData.Count;
            var expectedLength = Math.Min(totalWritten, capacity);
            var expectedTail = allWrittenData
                .Skip(totalWritten - expectedLength)
                .ToArray();

            var isCorrect = result.SequenceEqual(expectedTail);

            return Prop.Label(
                isCorrect,
                $"ToArray 返回数据与期望尾部不一致。" +
                $"Capacity={capacity}, 总写入={totalWritten}, " +
                $"期望长度={expectedLength}, 实际长度={result.Length}");
        });

        Check.One(nameof(ToArray_ShouldReturnTailOfAllWrittenData), PbtConfig, property);
    }

    #endregion

    #region Property 8 补充：使用 50KB 默认容量的属性测试

    /// <summary>
    /// Property 8d: 使用默认 50KB 容量，验证大量随机写入后的所有不变量。
    /// 模拟真实终端输出场景：多次小块写入。
    /// **Feature: container-terminal, Property 8: 环形缓冲区不变量**
    /// **Validates: Requirements 7.1, 7.4**
    /// </summary>
    [Fact]
    public void DefaultCapacity_AllInvariantsShouldHold()
    {
        var arb = Arb.From(WritesGen());

        var property = Prop.ForAll(arb, writes =>
        {
            var buffer = new RingBuffer(DefaultCapacity);
            var allWrittenData = new List<byte>();

            foreach (var chunk in writes)
            {
                buffer.Write(chunk);
                allWrittenData.AddRange(chunk);
            }

            // 不变量 1：Count <= Capacity
            if (buffer.Count > buffer.Capacity)
                return Prop.Label(false,
                    $"Count({buffer.Count}) 超过 Capacity({buffer.Capacity})");

            // 不变量 2：ToArray 长度 == Count
            var result = buffer.ToArray();
            if (result.Length != buffer.Count)
                return Prop.Label(false,
                    $"ToArray().Length({result.Length}) != Count({buffer.Count})");

            // 不变量 3：ToArray 返回正确的尾部数据
            var totalWritten = allWrittenData.Count;
            var expectedLength = Math.Min(totalWritten, DefaultCapacity);
            var expectedTail = allWrittenData
                .Skip(totalWritten - expectedLength)
                .ToArray();

            return Prop.Label(
                result.SequenceEqual(expectedTail),
                $"ToArray 返回数据与期望尾部不一致。" +
                $"总写入={totalWritten}, 期望长度={expectedLength}");
        });

        Check.One(nameof(DefaultCapacity_AllInvariantsShouldHold), PbtConfig, property);
    }

    #endregion

    #region Property 8 补充：单次超大写入

    /// <summary>
    /// Property 8e: 单次写入超过容量的数据后，缓冲区应只保留最后 Capacity 字节。
    /// **Feature: container-terminal, Property 8: 环形缓冲区不变量**
    /// **Validates: Requirements 7.1, 7.4**
    /// </summary>
    [Fact]
    public void OversizedWrite_ShouldKeepOnlyLastCapacityBytes()
    {
        // 生成容量和一个超过容量的数据块
        var arb = Arb.From(
            CapacityGen().SelectMany(cap =>
                Gen.Choose(cap + 1, cap * 3 + 1)
                    .SelectMany(dataLen =>
                        Gen.ArrayOf(ByteGen(), dataLen)
                            .Select(data => (Capacity: cap, Data: data))
                    )
            )
        );

        var property = Prop.ForAll(arb, input =>
        {
            var (capacity, data) = input;
            var buffer = new RingBuffer(capacity);

            buffer.Write(data);

            var result = buffer.ToArray();

            // 验证：Count 应等于 Capacity（因为写入超过容量）
            if (buffer.Count != capacity)
                return Prop.Label(false,
                    $"Count({buffer.Count}) != Capacity({capacity})，" +
                    $"写入 {data.Length} 字节后应填满缓冲区");

            // 验证：结果应是 data 的最后 capacity 字节
            var expectedTail = data.AsSpan(data.Length - capacity).ToArray();

            return Prop.Label(
                result.SequenceEqual(expectedTail),
                $"超大写入后 ToArray 返回数据与期望尾部不一致。" +
                $"Capacity={capacity}, 写入={data.Length}");
        });

        Check.One(nameof(OversizedWrite_ShouldKeepOnlyLastCapacityBytes), PbtConfig, property);
    }

    #endregion

    #region Property 8 补充：Clear 后不变量

    /// <summary>
    /// Property 8f: 写入数据后调用 Clear，Count 应为 0，ToArray 应返回空数组。
    /// **Feature: container-terminal, Property 8: 环形缓冲区不变量**
    /// **Validates: Requirements 7.1, 7.4**
    /// </summary>
    [Fact]
    public void Clear_ShouldResetToEmptyState()
    {
        var arb = CapacityAndWritesArb();

        var property = Prop.ForAll(arb, data =>
        {
            var (capacity, writes) = data;
            var buffer = new RingBuffer(capacity);

            foreach (var chunk in writes)
            {
                buffer.Write(chunk);
            }

            buffer.Clear();

            var countIsZero = buffer.Count == 0;
            var arrayIsEmpty = buffer.ToArray().Length == 0;

            return Prop.Label(
                countIsZero && arrayIsEmpty,
                $"Clear 后状态不正确：Count={buffer.Count}, " +
                $"ToArray().Length={buffer.ToArray().Length}");
        });

        Check.One(nameof(Clear_ShouldResetToEmptyState), PbtConfig, property);
    }

    #endregion
}
