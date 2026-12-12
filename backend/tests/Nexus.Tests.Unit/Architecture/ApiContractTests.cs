using System.Text.Json;
using System.Text.Json.Serialization;
using Nexus.Core.DTOs;

namespace Nexus.Tests.Unit.Architecture;

/// <summary>
/// 统一响应契约：前端拦截器依赖 success/error/data 这三个字段名。
/// 文档里的 JSON 示例不再作为契约来源，这里直接对序列化结果断言。
/// </summary>
public class ApiContractTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    [Fact]
    public void 成功响应_必须包含success_data_timestamp()
    {
        var json = JsonSerializer.Serialize(
            ApiResponse<object>.Ok(new { value = 1 }, "操作成功"),
            JsonOptions);

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        root.GetProperty("success").GetBoolean().Should().BeTrue();
        root.TryGetProperty("data", out _).Should().BeTrue();
        root.GetProperty("message").GetString().Should().Be("操作成功");
        root.TryGetProperty("timestamp", out _).Should().BeTrue();
        root.TryGetProperty("error", out _).Should().BeFalse("成功响应不应带 error 字段");
    }

    [Fact]
    public void 失败响应_必须包含success_false与error_code()
    {
        var json = JsonSerializer.Serialize(
            ApiResponse<object>.Fail("FILE_NOT_FOUND", "文件不存在", new { fileId = "x" }),
            JsonOptions);

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        root.GetProperty("success").GetBoolean().Should().BeFalse();
        var error = root.GetProperty("error");
        error.GetProperty("code").GetString().Should().Be("FILE_NOT_FOUND");
        error.GetProperty("message").GetString().Should().Be("文件不存在");
        error.GetProperty("details").GetProperty("fileId").GetString().Should().Be("x");
    }
}
