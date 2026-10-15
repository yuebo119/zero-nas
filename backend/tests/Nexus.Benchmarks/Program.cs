using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Running;
using Nexus.Benchmarks;
// 用法：
//   dotnet run -c Release -- seed [--db <path>]
//     生成确定性基准库（默认 %TEMP%/nexus-bench/nexus-bench-template.db）
//
//   dotnet run -c Release -- micro
//     运行 BenchmarkDotNet 微基准（读路径 ReadBenchmarks + 写路径 WriteBenchmarks）
//
//   dotnet run -c Release -- load --base <url> [--duration 30] [--concurrency 8]
//        [--scenario mixed] [--out <json>] [--server Nexus.API]
//        [--user benchload] [--password bench-pass-123]
//     对运行中的 API 跑 HTTP 负载测试，结果写 JSON
if (args.Length == 0)
{
    Console.WriteLine("""
        用法：
          seed  [--db <path>]                          生成确定性基准库
          micro                                        运行 BenchmarkDotNet 微基准
          load  --base <url> [--duration 30]           对运行中的 API 跑 HTTP 负载测试
                [--concurrency 8] [--scenario mixed]   场景：health/login/files/search/media/mixed
                [--out <json>] [--server Nexus.API]
                [--user benchload] [--password bench-pass-123]
        """);
    return 1;
}

switch (args[0].ToLowerInvariant())
{
    case "seed":
        await SeedData.RunAsync(GetArg(args, "--db") ?? BenchmarkPaths.TemplateDb);
        return 0;

    case "micro":
        // micro 之后的参数透传给 BenchmarkDotNet（支持 --filter / --job short 等），
        // Switcher 按全程序集匹配，过滤器可同时选中读/写两类基准。
        // 关闭 JIT 优化校验器：SqlSugarCore 5.1.4.211 包体带禁用优化的 DebuggableAttribute，
        // 触发校验即静默中止（退出码 0 无产物）；本包无法重建，且三态基准使用同一份依赖，对比公平性不受影响。
        var config = DefaultConfig.Instance.WithOptions(BenchmarkDotNet.Configs.ConfigOptions.DisableOptimizationsValidator);
        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args.Skip(1).ToArray(), config);
        return 0;

    case "load":
        return await LoadTest.RunAsync(
            GetArg(args, "--base") ?? "http://localhost:5000",
            GetInt(args, "--duration", 30),
            GetInt(args, "--concurrency", 8),
            GetArg(args, "--scenario") ?? "mixed",
            GetArg(args, "--out") ?? Path.Combine(BenchmarkPaths.Directory, "load-result.json"),
            GetArg(args, "--server") ?? "Nexus.API",
            GetArg(args, "--user") ?? "benchload",
            GetArg(args, "--password") ?? "bench-pass-123");

    default:
        Console.WriteLine($"未知模式 {args[0]}（可选 seed/micro/load）");
        return 1;
}

static string? GetArg(string[] args, string name)
{
    for (var i = 0; i < args.Length - 1; i++)
    {
        if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
            return args[i + 1];
    }
    return null;
}

static int GetInt(string[] args, string name, int fallback) =>
    int.TryParse(GetArg(args, name), out var value) ? value : fallback;
