using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Nexus.API.OpenApi;

/// <summary>
/// OpenAPI 文档转换器：为健康检查和可观测性端点添加完整的 OpenAPI 描述
/// 
/// MapHealthChecks() 和 MapPrometheusScrapingEndpoint() 返回 IEndpointConventionBuilder，
/// 不支持 Produces&lt;T&gt;() 扩展方法（仅 RouteHandlerBuilder 支持）。
/// 因此通过 Document Transformer 在 OpenAPI 文档生成阶段补充响应 Schema 和示例。
/// </summary>
public sealed class HealthCheckOpenApiTransformer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        // 为健康检查端点添加响应 Schema 和示例
        EnrichHealthEndpoint(document, "/health", "HealthCheckAll");
        EnrichHealthEndpoint(document, "/health/ready", "HealthCheckReady");
        EnrichHealthEndpoint(document, "/health/live", "HealthCheckLive");
        EnrichHealthEndpoint(document, "/health/startup", "HealthCheckStartup");

        // 为 Prometheus 指标端点添加响应描述
        EnrichMetricsEndpoint(document);

        return Task.CompletedTask;
    }

    /// <summary>
    /// 为健康检查端点补充 200 响应的 Schema 和示例
    /// </summary>
    private static void EnrichHealthEndpoint(
        OpenApiDocument document,
        string path,
        string operationId)
    {
        if (!document.Paths.TryGetValue(path, out var pathItem) || pathItem is null)
            return;

        // OpenApi v2 使用 HttpMethod 作为 Key
#pragma warning disable CS8602 // Operations 由 TryGetValue guard 保证非 null
        if (!pathItem.Operations.TryGetValue(HttpMethod.Get, out var operation))
            return;
#pragma warning restore CS8602

        // 构建健康检查响应 Schema（匹配 UIResponseWriter 输出格式）
        var healthReportSchema = CreateHealthReportSchema();

        // 200 OK 响应
        operation.Responses ??= new OpenApiResponses();
        operation.Responses["200"] = new OpenApiResponse
        {
            Description = "健康检查通过（所有组件 Healthy 或 Degraded）",
            Content = new Dictionary<string, IOpenApiMediaType>
            {
                ["application/json"] = new OpenApiMediaType
                {
                    Schema = healthReportSchema,
                    Example = CreateHealthyExample(operationId)
                }
            }
        };

        // 503 Service Unavailable 响应
        operation.Responses["503"] = new OpenApiResponse
        {
            Description = "健康检查失败（存在 Unhealthy 组件）",
            Content = new Dictionary<string, IOpenApiMediaType>
            {
                ["application/json"] = new OpenApiMediaType
                {
                    Schema = healthReportSchema,
                    Example = CreateUnhealthyExample()
                }
            }
        };

        // 受保护端点添加 401 响应
        if (operationId is "HealthCheckAll" or "HealthCheckReady")
        {
            operation.Responses["401"] = new OpenApiResponse
            {
                Description = "未认证 — 需要管理员身份认证"
            };
        }
    }

    /// <summary>
    /// 为 /metrics 端点补充 Prometheus 格式响应描述
    /// </summary>
    private static void EnrichMetricsEndpoint(OpenApiDocument document)
    {
        if (!document.Paths.TryGetValue("/metrics", out var pathItem) || pathItem is null)
            return;

#pragma warning disable CS8602
        if (!pathItem.Operations.TryGetValue(HttpMethod.Get, out var operation))
            return;
#pragma warning restore CS8602

        operation.Responses ??= new OpenApiResponses();

        // 200 OK — Prometheus 文本格式
        operation.Responses["200"] = new OpenApiResponse
        {
            Description = "Prometheus 文本格式指标数据",
            Content = new Dictionary<string, IOpenApiMediaType>
            {
                ["text/plain"] = new OpenApiMediaType
                {
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                    Example = JsonValue.Create(
                        "# HELP nexus_http_requests_total HTTP 请求总数\n" +
                        "# TYPE nexus_http_requests_total counter\n" +
                        "nexus_http_requests_total{method=\"GET\",path=\"/api/v1/files\",status_code=\"200\"} 1024\n\n" +
                        "# HELP nexus_file_operations_total 文件操作计数\n" +
                        "# TYPE nexus_file_operations_total counter\n" +
                        "nexus_file_operations_total{operation=\"upload\"} 128\n" +
                        "nexus_file_operations_total{operation=\"download\"} 512\n")
                }
            }
        };

        // 401 Unauthorized
        operation.Responses["401"] = new OpenApiResponse
        {
            Description = "未认证 — 需要管理员身份认证或有效的 API Key"
        };
    }

    /// <summary>
    /// 创建健康检查报告的 OpenAPI Schema
    /// 匹配 UIResponseWriter.WriteHealthCheckUIResponse 输出的 JSON 结构
    /// </summary>
    private static OpenApiSchema CreateHealthReportSchema()
    {
        var entryProperties = new Dictionary<string, OpenApiSchema>
        {
            ["status"] = new() { Type = JsonSchemaType.String, Description = "组件健康状态：Healthy / Degraded / Unhealthy" },
            ["description"] = new() { Type = JsonSchemaType.String | JsonSchemaType.Null, Description = "状态描述信息" },
            ["duration"] = new() { Type = JsonSchemaType.String, Description = "检查耗时（HH:mm:ss.fffffff）" },
            ["tags"] = new()
            {
                Type = JsonSchemaType.Array,
                Items = new OpenApiSchema { Type = JsonSchemaType.String },
                Description = "标签列表（ready/live/startup）"
            },
            ["data"] = new()
            {
                Type = JsonSchemaType.Object | JsonSchemaType.Null,
                AdditionalPropertiesAllowed = true,
                Description = "附加数据（如磁盘空间信息）"
            },
            ["exception"] = new() { Type = JsonSchemaType.String | JsonSchemaType.Null, Description = "异常信息" }
        };

        var entrySchema = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Properties = entryProperties.ToDictionary(kvp => kvp.Key, kvp => (IOpenApiSchema)kvp.Value)
        };

        var reportProperties = new Dictionary<string, OpenApiSchema>
        {
            ["status"] = new() { Type = JsonSchemaType.String, Description = "整体健康状态：Healthy / Degraded / Unhealthy" },
            ["totalDuration"] = new() { Type = JsonSchemaType.String, Description = "总检查耗时（HH:mm:ss.fffffff）" },
            ["entries"] = new()
            {
                Type = JsonSchemaType.Object,
                Description = "各组件健康检查结果（Key 为组件名称）",
                AdditionalPropertiesAllowed = true,
                AdditionalProperties = entrySchema
            }
        };

        return new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Properties = reportProperties.ToDictionary(kvp => kvp.Key, kvp => (IOpenApiSchema)kvp.Value)
        };
    }

    /// <summary>
    /// 创建健康状态正常时的响应示例（使用 JsonNode）
    /// </summary>
    private static JsonNode CreateHealthyExample(string operationId)
    {
        return operationId switch
        {
            "HealthCheckAll" => new JsonObject
            {
                ["status"] = "Healthy",
                ["totalDuration"] = "00:00:00.0234567",
                ["entries"] = new JsonObject
                {
                    ["sqlite"] = CreateEntryNode("Healthy", "SQLite 数据库连接正常", "ready", "startup"),
                    ["hangfire"] = CreateEntryNode("Healthy", "Hangfire 后台任务服务运行正常", "ready"),
                    ["signalr"] = CreateEntryNode("Healthy", "所有 SignalR Hub 服务已注册"),
                    ["disk-space"] = CreateDiskSpaceEntryNode(),
                    ["ai-model"] = CreateEntryNode("Healthy", "ONNX AI 模型已加载", "startup"),
                    ["liveness"] = CreateEntryNode("Healthy", "进程存活", "live")
                }
            },
            "HealthCheckReady" => new JsonObject
            {
                ["status"] = "Healthy",
                ["totalDuration"] = "00:00:00.0123456",
                ["entries"] = new JsonObject
                {
                    ["sqlite"] = CreateEntryNode("Healthy", "SQLite 数据库连接正常", "ready", "startup"),
                    ["hangfire"] = CreateEntryNode("Healthy", "Hangfire 后台任务服务运行正常", "ready"),
                    ["disk-space"] = CreateDiskSpaceEntryNode()
                }
            },
            "HealthCheckLive" => new JsonObject
            {
                ["status"] = "Healthy",
                ["totalDuration"] = "00:00:00.0001234",
                ["entries"] = new JsonObject
                {
                    ["liveness"] = CreateEntryNode("Healthy", "进程存活", "live")
                }
            },
            "HealthCheckStartup" => new JsonObject
            {
                ["status"] = "Healthy",
                ["totalDuration"] = "00:00:00.0156789",
                ["entries"] = new JsonObject
                {
                    ["sqlite"] = CreateEntryNode("Healthy", "SQLite 数据库连接正常", "ready", "startup"),
                    ["ai-model"] = CreateEntryNode("Healthy", "ONNX AI 模型已加载", "startup")
                }
            },
            _ => new JsonObject()
        };
    }

    /// <summary>
    /// 创建健康状态异常时的响应示例
    /// </summary>
    private static JsonNode CreateUnhealthyExample()
    {
        return new JsonObject
        {
            ["status"] = "Unhealthy",
            ["totalDuration"] = "00:00:05.0000000",
            ["entries"] = new JsonObject
            {
                ["sqlite"] = new JsonObject
                {
                    ["status"] = "Unhealthy",
                    ["description"] = "SQLite 数据库连接失败",
                    ["duration"] = "00:00:05.0000000",
                    ["exception"] = "Microsoft.Data.Sqlite.SqliteException: unable to open database file",
                    ["tags"] = new JsonArray("ready", "startup")
                }
            }
        };
    }

    /// <summary>
    /// 创建单个健康检查条目的 JsonNode
    /// </summary>
    private static JsonObject CreateEntryNode(string status, string description, params string[] tags)
    {
        var entry = new JsonObject
        {
            ["status"] = status,
            ["description"] = description,
            ["duration"] = "00:00:00.0012345"
        };

        if (tags.Length > 0)
        {
            var tagsArray = new JsonArray();
            foreach (var tag in tags)
                tagsArray.Add(JsonValue.Create(tag));
            entry["tags"] = tagsArray;
        }

        return entry;
    }

    /// <summary>
    /// 创建磁盘空间检查条目的 JsonNode（包含附加数据）
    /// </summary>
    private static JsonObject CreateDiskSpaceEntryNode()
    {
        return new JsonObject
        {
            ["status"] = "Healthy",
            ["description"] = "磁盘空间充足",
            ["duration"] = "00:00:00.0005678",
            ["tags"] = new JsonArray("ready"),
            ["data"] = new JsonObject
            {
                ["availableMB"] = 524288,
                ["totalMB"] = 1048576,
                ["usagePercent"] = 50.0
            }
        };
    }
}
