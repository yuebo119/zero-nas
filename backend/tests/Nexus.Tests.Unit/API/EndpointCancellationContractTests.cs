using System.Reflection;
using System.Threading;
using Microsoft.AspNetCore.Http;

namespace Nexus.Tests.Unit.API;

/// <summary>
/// 端点取消令牌契约测试。
/// 背景：这批端点原先完全不声明 CancellationToken，客户端断开后长耗时操作
/// （全盘扫描、哈希计算、快照恢复）会继续跑完。逐文件补参数容易在后续新增
/// handler 时被漏掉，这里用反射把「所有异步 handler 必须声明取消令牌」钉住。
/// </summary>
public class EndpointCancellationContractTests
{
    /// <summary>
    /// 已接入取消令牌的端点文件。
    /// 新增文件时把类型加进来即可自动纳入约束。
    /// </summary>
    private static readonly Type[] EnforcedEndpointTypes =
    [
        typeof(Nexus.API.Endpoints.StorageEndpoints),
        typeof(Nexus.API.Endpoints.SnapshotEndpoints),
        typeof(Nexus.API.Endpoints.AuditEndpoints)
    ];

    public static TheoryData<Type> Types()
    {
        var data = new TheoryData<Type>();
        foreach (var type in EnforcedEndpointTypes)
        {
            data.Add(type);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Types))]
    public void 所有异步handler_必须声明取消令牌参数(Type endpointType)
    {
        var handlers = endpointType
            .GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
            .Where(m => m.ReturnType == typeof(Task<IResult>))
            .ToList();

        handlers.Should().NotBeEmpty($"{endpointType.Name} 应当有异步 handler");

        var missing = handlers
            .Where(m => !m.GetParameters().Any(p => p.ParameterType == typeof(CancellationToken)))
            .Select(m => m.Name)
            .ToList();

        missing.Should().BeEmpty(
            $"{endpointType.Name} 中这些 handler 未声明 CancellationToken: {string.Join(", ", missing)}");
    }
}