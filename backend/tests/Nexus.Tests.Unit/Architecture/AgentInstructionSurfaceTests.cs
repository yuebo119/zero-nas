namespace Nexus.Tests.Unit.Architecture;

/// <summary>
/// 智能体指令面守卫：2026-12-12 的盲法消融评估没有证明技能、工作流、specs、
/// knowledge 和长 steering 能提高任务得分，它们已退役到 docs/archive/agent-text。
/// 这个测试防止它们被同步脚本、知识导入 hook 或顺手复制悄悄带回来。
/// 要恢复某一组文本，先改这里的期望，并附一个能失败的用例说明它约束了什么。
/// </summary>
public class AgentInstructionSurfaceTests
{
    private static readonly string[] ForbiddenDirectories =
    [
        ".windsurf/skills",
        ".windsurf/workflows",
        ".kiro/specs",
        ".kiro/steering"
    ];

    [Fact]
    public void 根指令必须保持精简()
    {
        var agentsPath = Path.Combine(RepoPaths.Root, "AGENTS.md");
        File.Exists(agentsPath).Should().BeTrue("仓库根必须有 AGENTS.md");

        var lines = File.ReadAllLines(agentsPath).Length;
        var bytes = new FileInfo(agentsPath).Length;

        lines.Should().BeLessThanOrEqualTo(40, "根指令只保留自动化检查捕捉不到的判断");
        bytes.Should().BeLessThanOrEqualTo(4096, "根指令不应重新膨胀成规则手册");
    }

    [Fact]
    public void 已退役的指令目录不得重新出现()
    {
        var existed = ForbiddenDirectories
            .Where(d => Directory.Exists(Path.Combine(RepoPaths.Root, d)))
            .ToList();

        existed.Should().BeEmpty(
            "这些文本集未通过消融阈值；恢复前先更新本测试并说明约束：" +
            string.Join(", ", existed));
    }

    [Fact]
    public void 根目录不得重新出现_windsurfrules()
    {
        File.Exists(Path.Combine(RepoPaths.Root, ".windsurfrules"))
            .Should().BeFalse("根规则统一放在 AGENTS.md，避免两份副本漂移");
    }
}
