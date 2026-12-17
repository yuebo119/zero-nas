using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Nexus.Benchmarks;

/// <summary>
/// HTTP 负载测试器（自研，无外部依赖）。
/// 采集 RPS、延迟分位、错误分布与服务端进程 CPU/工作集，结果写 JSON。
/// </summary>
public static class LoadTest
{
    public static async Task<int> RunAsync(
        string baseUrl,
        int durationSec,
        int concurrency,
        string scenario,
        string outPath,
        string serverProcessName,
        string username,
        string password)
    {
        using var http = new HttpClient
        {
            BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(30)
        };

        var accessToken = await LoginAsync(http, username, password);
        if (accessToken is null)
        {
            Console.Error.WriteLine($"登录失败（{username}），请确认压测宿主已用基准库启动且账号存在");
            return 2;
        }
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        var loginJson = JsonSerializer.Serialize(new { username, password, rememberMe = false });

        var workerLatencies = new List<double>[concurrency];
        var workerErrors = new long[concurrency];
        var workerRequests = new long[concurrency];
        var statusCounts = new SortedDictionary<int, long>();
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(durationSec));
        var sampler = ServerSampler.Start(serverProcessName);

        var workers = Enumerable.Range(0, concurrency).Select(worker => Task.Run(async () =>
        {
            var latencies = workerLatencies[worker] = [];
            var rng = new Random(9000 + worker);
            while (!cts.IsCancellationRequested)
            {
                var op = PickOperation(scenario, rng);
                var sw = Stopwatch.StartNew();
                try
                {
                    using var request = new HttpRequestMessage(op.Method, op.Path);
                    if (op.Method == HttpMethod.Post)
                    {
                        request.Content = new StringContent(loginJson, Encoding.UTF8, "application/json");
                    }
                    using var response = await http.SendAsync(request, cts.Token);
                    sw.Stop();
                    latencies.Add(sw.Elapsed.TotalMilliseconds);
                    Interlocked.Increment(ref workerRequests[worker]);
                    RecordStatus(statusCounts, (int)response.StatusCode);
                    if (!response.IsSuccessStatusCode)
                    {
                        Interlocked.Increment(ref workerErrors[worker]);
                    }
                }
                catch (OperationCanceledException) when (cts.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception)
                {
                    sw.Stop();
                    latencies.Add(sw.Elapsed.TotalMilliseconds);
                    Interlocked.Increment(ref workerErrors[worker]);
                    RecordStatus(statusCounts, 0);
                }
            }
        })).ToArray();

        await Task.WhenAll(workers);
        var (CpuPercent, WorkingSetMb) = sampler.Stop();

        var allLatencies = workerLatencies.SelectMany(x => x).OrderBy(x => x).ToList();
        var totalRequests = workerRequests.Sum();
        var totalErrors = workerErrors.Sum();
        var rps = Math.Round(totalRequests / (double)durationSec, 1);
        var p50 = Round(Percentile(allLatencies, 50));
        var p90 = Round(Percentile(allLatencies, 90));
        var p95 = Round(Percentile(allLatencies, 95));
        var p99 = Round(Percentile(allLatencies, 99));
        var max = Round(allLatencies.Count > 0 ? allLatencies[^1] : 0);

        var result = new Dictionary<string, object>
        {
            ["timestamp"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            ["scenario"] = scenario,
            ["baseUrl"] = baseUrl,
            ["durationSec"] = durationSec,
            ["concurrency"] = concurrency,
            ["totalRequests"] = totalRequests,
            ["totalErrors"] = totalErrors,
            ["rps"] = rps,
            ["latencyMs"] = new Dictionary<string, double>
            {
                ["mean"] = Round(Mean(allLatencies)),
                ["p50"] = p50,
                ["p90"] = p90,
                ["p95"] = p95,
                ["p99"] = p99,
                ["max"] = max
            },
            ["statusCounts"] = statusCounts.ToDictionary(kv => kv.Key.ToString(), kv => kv.Value),
            ["serverCpuPercent"] = CpuPercent is null ? "n/a" : Math.Round(CpuPercent.Value, 1),
            ["serverWorkingSetMb"] = WorkingSetMb is null ? "n/a" : Math.Round(WorkingSetMb.Value, 1)
        };

        var dir = Path.GetDirectoryName(outPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(outPath, JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));

        Console.WriteLine($"负载测试完成: {scenario} | {durationSec}s x {concurrency} 并发");
        Console.WriteLine($"  总请求 {totalRequests}，错误 {totalErrors}，RPS {rps}");
        Console.WriteLine($"  延迟 mean/P50/P90/P95/P99/max: {result["latencyMs"] switch
        {
            Dictionary<string, double> d => $"{d["mean"]:F1}/{d["p50"]:F1}/{d["p90"]:F1}/{d["p95"]:F1}/{d["p99"]:F1}/{d["max"]:F1} ms",
            _ => "-"
        }}");
        if (CpuPercent is not null)
        {
            Console.WriteLine($"  服务端 CPU 均值 {CpuPercent:F1}%，工作集峰值 {WorkingSetMb:F0} MB");
        }
        Console.WriteLine($"  结果已写入: {outPath}");
        return totalErrors > 0 ? 3 : 0;
    }

    private static async Task<string?> LoginAsync(HttpClient http, string username, string password)
    {
        using var response = await http.PostAsync("api/v1/auth/login", new StringContent(
            JsonSerializer.Serialize(new { username, password, rememberMe = false }),
            Encoding.UTF8,
            "application/json"));
        if (!response.IsSuccessStatusCode) return null;

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        if (root.TryGetProperty("data", out var data) &&
            data.TryGetProperty("tokens", out var tokens) &&
            tokens.TryGetProperty("accessToken", out var token))
        {
            return token.GetString();
        }
        return null;
    }

    private static (HttpMethod Method, string Path) PickOperation(string scenario, Random rng) => scenario.ToLowerInvariant() switch
    {
        "health" => (HttpMethod.Get, "health/live"),
        "login" => (HttpMethod.Post, "api/v1/auth/login"),
        "files" => (HttpMethod.Get, "api/v1/files/?Page=1&PageSize=50"),
        "search" => (HttpMethod.Get, "api/v1/search?q=file&page=1&PageSize=50"),
        "fulltext" => (HttpMethod.Get, "api/v1/search/fulltext?q=file&limit=20"),
        "media" => (HttpMethod.Get, "api/v1/media/photos?page=1&PageSize=50"),
        "mixed" => rng.Next(100) switch
        {
            < 50 => (HttpMethod.Get, "api/v1/files/?Page=1&PageSize=50"),
            < 75 => (HttpMethod.Get, "api/v1/search?q=file&page=1&PageSize=50"),
            < 90 => (HttpMethod.Get, "api/v1/media/photos?page=1&PageSize=50"),
            _ => (HttpMethod.Get, "health/live")
        },
        _ => throw new ArgumentException($"未知场景 {scenario}（可选 health/login/files/search/fulltext/media/mixed）")
    };

    private static void RecordStatus(SortedDictionary<int, long> counts, int status)
    {
        lock (counts)
        {
            counts[status] = counts.TryGetValue(status, out var c) ? c + 1 : 1;
        }
    }

    private static double Percentile(List<double> sorted, double p)
    {
        if (sorted.Count == 0) return 0;
        var idx = (int)Math.Ceiling(p / 100.0 * sorted.Count) - 1;
        return sorted[Math.Clamp(idx, 0, sorted.Count - 1)];
    }

    private static double Mean(List<double> values) =>
        values.Count == 0 ? 0 : values.Average();

    private static double Round(double v) => Math.Round(v, 2);

    /// <summary>
    /// 服务端进程采样：每 500ms 记录 TotalProcessorTime 与 WorkingSet64，
    /// 结束时按墙上时间折算平均 CPU 占用率（按逻辑核数归一）。
    /// </summary>
    private sealed class ServerSampler
    {
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _task;

        private ServerSampler(string processName)
        {
            _task = Task.Run(() => SampleLoopAsync(processName));
        }

        public double? CpuPercent { get; private set; }

        public double? WorkingSetMb { get; private set; }

        public static ServerSampler Start(string processName) => new(processName);

        public (double? CpuPercent, double? WorkingSetMb) Stop()
        {
            _cts.Cancel();
            _task.Wait(TimeSpan.FromSeconds(3));
            return (CpuPercent, WorkingSetMb);
        }

        private async Task SampleLoopAsync(string processName)
        {
            var processes = SafeGetProcesses(processName);
            if (processes.Length == 0) return;

            var lastCpu = processes.Sum(p => p.TotalProcessorTime.TotalMilliseconds);
            var lastTime = DateTime.UtcNow;
            double cpuMs = 0;
            double wallMs = 0;
            long maxWorkingSet = processes.Sum(p => p.WorkingSet64);

            try
            {
                while (!_cts.IsCancellationRequested)
                {
                    await Task.Delay(500, _cts.Token);

                    processes = SafeGetProcesses(processName);
                    if (processes.Length == 0) continue;

                    var nowCpu = processes.Sum(p => p.TotalProcessorTime.TotalMilliseconds);
                    var now = DateTime.UtcNow;
                    cpuMs += nowCpu - lastCpu;
                    wallMs += (now - lastTime).TotalMilliseconds;
                    maxWorkingSet = Math.Max(maxWorkingSet, processes.Sum(p => p.WorkingSet64));
                    lastCpu = nowCpu;
                    lastTime = now;
                }
            }
            catch (OperationCanceledException)
            {
                // 采样随负载结束而停止，属预期路径
            }

            if (wallMs > 0)
            {
                CpuPercent = cpuMs / wallMs / Environment.ProcessorCount * 100;
                WorkingSetMb = maxWorkingSet / 1024.0 / 1024.0;
            }
        }

        private static Process[] SafeGetProcesses(string processName)
        {
            try
            {
                return Process.GetProcessesByName(processName);
            }
            catch
            {
                return [];
            }
        }
    }
}
