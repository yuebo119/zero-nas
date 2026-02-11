// Nexus.Infrastructure/Docker/Terminal/RingBuffer.cs
// 固定大小的环形缓冲区，用于存储终端历史输出

namespace Nexus.Infrastructure.Docker.Terminal;

/// <summary>
/// 固定大小的环形缓冲区，用于存储终端历史输出。
/// 当写入数据超过容量时，自动覆盖最旧的数据，保留最近写入的尾部数据。
/// 线程安全：所有公共方法通过 lock 保证并发安全。
/// </summary>
public class RingBuffer
{
    private readonly byte[] _buffer;
    private int _writePosition;
    private int _count;
    private readonly object _lock = new();

    /// <summary>
    /// 创建指定容量的环形缓冲区
    /// </summary>
    /// <param name="capacity">缓冲区容量（字节数），必须大于 0</param>
    /// <exception cref="ArgumentOutOfRangeException">容量小于等于 0 时抛出</exception>
    public RingBuffer(int capacity)
    {
        if (capacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "容量必须大于 0");

        _buffer = new byte[capacity];
        _writePosition = 0;
        _count = 0;
    }

    /// <summary>
    /// 缓冲区中当前有效数据的字节数
    /// </summary>
    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _count;
            }
        }
    }

    /// <summary>
    /// 缓冲区的总容量（字节数）
    /// </summary>
    public int Capacity => _buffer.Length;

    /// <summary>
    /// 向缓冲区写入数据。
    /// 当写入数据长度超过剩余空间时，覆盖最旧的数据。
    /// 当写入数据长度超过缓冲区容量时，仅保留数据的最后 Capacity 字节。
    /// </summary>
    /// <param name="data">要写入的数据</param>
    public void Write(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
            return;

        lock (_lock)
        {
            // 如果写入数据超过缓冲区容量，只保留最后 Capacity 字节
            if (data.Length >= _buffer.Length)
            {
                // 取数据的尾部，长度等于缓冲区容量
                var tail = data[^_buffer.Length..];
                tail.CopyTo(_buffer);
                _writePosition = 0;
                _count = _buffer.Length;
                return;
            }

            // 计算从当前写入位置到缓冲区末尾的可用空间
            var spaceToEnd = _buffer.Length - _writePosition;

            if (data.Length <= spaceToEnd)
            {
                // 数据可以一次性写入，不需要回绕
                data.CopyTo(_buffer.AsSpan(_writePosition));
            }
            else
            {
                // 数据需要回绕：先写到缓冲区末尾，再从头部继续写
                data[..spaceToEnd].CopyTo(_buffer.AsSpan(_writePosition));
                data[spaceToEnd..].CopyTo(_buffer.AsSpan(0));
            }

            _writePosition = (_writePosition + data.Length) % _buffer.Length;
            _count = Math.Min(_count + data.Length, _buffer.Length);
        }
    }

    /// <summary>
    /// 将缓冲区中的有效数据按写入顺序导出为字节数组。
    /// 返回的数据从最旧到最新排列。
    /// </summary>
    /// <returns>包含缓冲区有效数据的字节数组；缓冲区为空时返回空数组</returns>
    public byte[] ToArray()
    {
        lock (_lock)
        {
            if (_count == 0)
                return [];

            var result = new byte[_count];

            if (_count < _buffer.Length)
            {
                // 缓冲区未满：数据从 0 到 _writePosition 连续存储
                // （因为未满时 _writePosition == _count）
                _buffer.AsSpan(0, _count).CopyTo(result);
            }
            else
            {
                // 缓冲区已满：_writePosition 指向最旧数据的位置
                // 先复制 _writePosition 到末尾的部分（较旧的数据）
                var oldDataLength = _buffer.Length - _writePosition;
                _buffer.AsSpan(_writePosition, oldDataLength).CopyTo(result);
                // 再复制 0 到 _writePosition 的部分（较新的数据）
                _buffer.AsSpan(0, _writePosition).CopyTo(result.AsSpan(oldDataLength));
            }

            return result;
        }
    }

    /// <summary>
    /// 清空缓冲区，重置写入位置和数据计数
    /// </summary>
    public void Clear()
    {
        lock (_lock)
        {
            _writePosition = 0;
            _count = 0;
            // 清零缓冲区内容，避免残留敏感数据
            Array.Clear(_buffer);
        }
    }
}
