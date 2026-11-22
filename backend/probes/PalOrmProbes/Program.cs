using PalOrmProbes;

// ============================================================
// PalORM 迁移探针入口
//   probe1  双 SQLite 引擎同进程同库共存
//   probe2  三个最难查询的 PalORM 原型（递归 CTE / GroupBy 统计 / upsert 语义）
//   probe3  MigrateAsync 对存量库的行为（只建缺失表不 ALTER）
//   probe4  枚举列存储表示与 PalORM 解析行为（诊断）
// ============================================================

if (args.Length == 0)
{
    Console.WriteLine("用法: PalOrmProbes <probe1|probe2|probe3|probe4|probe5|probe6|probe7|probe8|probe9>");
    return 1;
}

return args[0].ToLowerInvariant() switch
{
    "probe1" => await Probe1.RunAsync(),
    "probe2" => await Probe2.RunAsync(),
    "probe3" => await Probe3.RunAsync(),
    "probe4" => await Probe4.RunAsync(),
    "probe5" => await Probe5.RunAsync(),
    "probe6" => await Probe6.RunAsync(),
    "probe7" => await Probe7.RunAsync(),
    "probe8" => await Probe8.RunBenchmarkAsync(),
    "probe9" => await Probe9.RunAsync(),
    _ => Unknown(args[0])
};

static int Unknown(string name)
{
    Console.WriteLine($"未知探针 {name}（可选 probe1/probe2/probe3/probe4）");
    return 1;
}
