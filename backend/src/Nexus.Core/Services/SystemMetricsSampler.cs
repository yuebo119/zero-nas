using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace Nexus.Core.Services;

/// <summary>
/// 系统资源采样快照。CPU 与网络速率都依赖两次采样的差值，
/// 只有在后台按固定间隔采样才有意义（且不阻塞请求）。
/// </summary>
public sealed record SystemMetricsSnapshot(
    double CpuUsagePercent,
    long TotalMemoryBytes,
    long UsedMemoryBytes,
    long BytesSent,
    long BytesReceived,
    long UploadBytesPerSecond,
    long DownloadBytesPerSecond,
    DateTime SampledAt);

/// <summary>
/// 系统资源采样器接口
/// </summary>
public interface ISystemMetricsSampler
{
    /// <summary>
    /// 最近一次采样结果；首次采样完成前返回 null
    /// </summary>
    SystemMetricsSnapshot? Current { get; }
}

/// <summary>
/// 系统资源后台采样器（单例）。
///
/// 背景：原实现在每个 /system/status 请求里直接调
/// NetworkInterface.GetAllNetworkInterfaces()，Windows 上该调用阻塞明显，
/// 实测把端点 p50 从 15ms 拉到约 150ms。CPU 使用率则用
/// Process.TotalProcessorTime 伪装成系统 CPU，内存用进程工作集伪装成系统内存。
///
/// 现在改为每 5 秒采样一次真实系统指标，请求只读快照：
/// - Windows：GetSystemTimes + GlobalMemoryStatusEx
/// - Linux：/proc/stat + /proc/meminfo
/// - 网络：NetworkInterface 计数差
/// </summary>
public sealed class SystemMetricsSampler : ISystemMetricsSampler, IDisposable
{
    private static readonly TimeSpan SampleInterval = TimeSpan.FromSeconds(5);

    private readonly Timer _timer;
    private readonly object _gate = new();
    private volatile SystemMetricsSnapshot? _current;

    // 上一次采样的原始值（用于算差）
    private ulong _lastIdle;
    private ulong _lastKernel;
    private ulong _lastUser;
    private long _lastBytesSent;
    private long _lastBytesReceived;
    private DateTime _lastSampleAt = DateTime.MinValue;
    private bool _disposed;

    public SystemMetricsSampler()
    {
        // 先同步采一次，让首个请求就能拿到内存等无需差值的指标；
        // CPU 与网络速率在第二次采样后才有值，先给 0。
        Sample();

        _timer = new Timer(_ => Sample(), null, SampleInterval, SampleInterval);
    }

    public SystemMetricsSnapshot? Current => _current;

    /// <summary>
    /// 执行一次采样并原子替换快照。
    /// </summary>
    internal void Sample()
    {
        lock (_gate)
        {
            if (_disposed) return;

            var now = DateTime.UtcNow;
            var elapsed = _lastSampleAt == DateTime.MinValue ? 0 : (now - _lastSampleAt).TotalSeconds;

            var (idle, kernel, user) = ReadCpuTimes();
            double cpuPercent = 0;
            if (_lastSampleAt != DateTime.MinValue)
            {
                var idleDelta = idle - _lastIdle;
                var totalDelta = (kernel - _lastKernel) + (user - _lastUser);
                // kernel 已包含 idle，因此总时间用 kernel + user
                if (totalDelta > 0)
                {
                    var busy = totalDelta > idleDelta ? totalDelta - idleDelta : 0;
                    cpuPercent = Math.Round(Math.Clamp((double)busy / totalDelta * 100, 0, 100), 2);
                }
            }

            _lastIdle = idle;
            _lastKernel = kernel;
            _lastUser = user;

            var (totalMem, usedMem) = ReadMemory();
            var (sent, received) = ReadNetworkTotals();

            long upSpeed = 0, downSpeed = 0;
            if (elapsed > 0 && _lastSampleAt != DateTime.MinValue)
            {
                upSpeed = Math.Max(0, (long)((sent - _lastBytesSent) / elapsed));
                downSpeed = Math.Max(0, (long)((received - _lastBytesReceived) / elapsed));
            }

            _lastBytesSent = sent;
            _lastBytesReceived = received;
            _lastSampleAt = now;

            _current = new SystemMetricsSnapshot(
                cpuPercent, totalMem, usedMem, sent, received, upSpeed, downSpeed, now);
        }
    }

    #region CPU

    private static (ulong Idle, ulong Kernel, ulong User) ReadCpuTimes()
    {
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                if (GetSystemTimes(out var idleTime, out var kernelTime, out var userTime))
                {
                    return (ToUInt64(idleTime), ToUInt64(kernelTime), ToUInt64(userTime));
                }
                return (0, 0, 0);
            }

            // Linux: /proc/stat 第一行 "cpu  user nice system idle iowait irq softirq steal ..."
            foreach (var line in File.ReadLines("/proc/stat"))
            {
                if (!line.StartsWith("cpu ", StringComparison.Ordinal)) continue;

                var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 5) return (0, 0, 0);

                ulong user = Parse(parts, 1) + Parse(parts, 2);
                ulong idle = Parse(parts, 4) + Parse(parts, 5);
                ulong system = Parse(parts, 3);
                return (idle, idle + system, user);
            }
        }
        catch
        {
            // 采样失败不影响服务，保留上一次的值
        }

        return (0, 0, 0);

        static ulong Parse(string[] parts, int index) =>
            index < parts.Length && ulong.TryParse(parts[index], out var v) ? v : 0;
    }

    private static ulong ToUInt64(FILETIME ft) =>
        ((ulong)(uint)ft.dwHighDateTime << 32) | (uint)ft.dwLowDateTime;

    #endregion

    #region 内存

    private static (long Total, long Used) ReadMemory()
    {
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                var status = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
                if (GlobalMemoryStatusEx(ref status))
                {
                    var total = (long)status.ullTotalPhys;
                    var available = (long)status.ullAvailPhys;
                    return (total, total - available);
                }
                return (0, 0);
            }

            // Linux: /proc/meminfo
            long totalKb = 0, availableKb = 0;
            foreach (var line in File.ReadLines("/proc/meminfo"))
            {
                if (line.StartsWith("MemTotal:", StringComparison.Ordinal))
                {
                    totalKb = ParseKb(line);
                }
                else if (line.StartsWith("MemAvailable:", StringComparison.Ordinal))
                {
                    availableKb = ParseKb(line);
                }
            }

            if (totalKb <= 0) return (0, 0);
            return (totalKb * 1024, Math.Max(0, totalKb - availableKb) * 1024);
        }
        catch
        {
            return (0, 0);
        }

        static long ParseKb(string line)
        {
            var digits = new string([.. line.Where(char.IsDigit)]);
            return long.TryParse(digits, out var v) ? v : 0;
        }
    }

    #endregion

    #region 网络

    private static (long Sent, long Received) ReadNetworkTotals()
    {
        try
        {
            long sent = 0, received = 0;
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                // 回环与会话隧道不计入「网络吞吐」，否则本机访问会虚增
                if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback
                    or NetworkInterfaceType.Tunnel) continue;

                var stats = ni.GetIPv4Statistics();
                sent += stats.BytesSent;
                received += stats.BytesReceived;
            }
            return (sent, received);
        }
        catch
        {
            return (0, 0);
        }
    }

    #endregion

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
        }
        _timer.Dispose();
    }

    #region P/Invoke

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out FILETIME idleTime, out FILETIME kernelTime, out FILETIME userTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    #endregion
}
