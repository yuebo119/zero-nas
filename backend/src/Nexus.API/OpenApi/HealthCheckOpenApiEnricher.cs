using System.Text.Json.Nodes;
using Microsoft.OpenApi;

namespace Nexus.API.OpenApi;

/// <summary>
/// 健康检查与可观测性端点的 OpenAPI 文档增强器
/// 
/// MapHealthChecks() 和 MapPrometheusScrapingEndpoint() 返回 IEndpointConventionBuilder，
/// 不支持 Produces&lt;T&gt;() 扩展方法。通过 Document Transformer delegate 调用此类，
/// 在 OpenAPI 文档生成阶段补充响应 Schema 和示例，确保 Scalar 文档正确显示。
/// </summary>
public static class HealthCheckOpenApiEnricher
{
    /// <summary>
    /// 增强 OpenAPI 文档，为健康检查和指标端点添加响应描述
    /// </summary>
    public static void EnrichDocument(OpenApiDocument document)
    {
        EnrichHealthEndpoint(document, "/health", "HealthCheckAll");
        EnrichHealthEndpoint(document, "/health/ready", "HealthCheckReady");
        EnrichHealthEndpoint(document, "/health/live", "HealthCheckLive");
        EnrichHealthEndpoint(document, "/health/startup", "HealthCheckStartup");
        EnrichMetricsEndpoint(document);
    }

    private static void EnrichHealthEndpoint(
        OpenApiDocument document, string path, string operationId)
    {
        if (!document.Paths.TryGetValue(path, out var pathItem) || pathItem is null)
            return;
#pragma warning disable CS8602 // Operations 由 TryGetValue guard 保证非 null
        if (!pathItem.Operations.TryGetValue(HttpMethod.Get, out var operation))
            return;
#pragma warning restore CS8602

        var schema = CreateHealthReportSchema();

        operation.Responses ??= [];
        operation.Responses["200"] = new OpenApiResponse
        {
            Description = "健康检查通过（所有组件 Healthy 或 Degraded）",
            Content = new Dictionary<string, IOpenApiMediaType>
            {
                ["application/json"] = new OpenApiMediaType
                {
                    Schema = schema,
                    Example = CreateHealthyExample(operationId)
                }
            }
        };
        operation.Responses["503"] = new OpenApiResponse
        {
            Description = "健康检查失败（存在 Unhealthy 组件）",
            Content = new Dictionary<string, IOpenApiMediaType>
            {
                ["application/json"] = new OpenApiMediaType
                {
                    Schema = schema,
                    Example = CreateUnhealthyExample()
                }
            }
        };

        if (operationId is "HealthCheckAll" or "HealthCheckReady")
        {
            operation.Responses["401"] = new OpenApiResponse
            {
                Description = "未认证 — 需要管理员身份认证"
            };
        }
    }

    private static void EnrichMetricsEndpoint(OpenApiDocument document)
    {
        if (!document.Paths.TryGetValue("/metrics", out var pathItem) || pathItem is null)
            return;
#pragma warning disable CS8602
        if (!pathItem.Operations.TryGetValue(HttpMethod.Get, out var operation))
            return;
#pragma warning restore CS8602

        operation.Responses ??= [];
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
        operation.Responses["401"] = new OpenApiResponse
        {
            Description = "未认证 — 需要管理员身份认证或有效的 API Key"
        };
    }

    private static OpenApiSchema CreateHealthReportSchema()
    {
        var entrySchema = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["status"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "组件健康状态：Healthy / Degraded / Unhealthy" },
                ["description"] = new OpenApiSchema { Type = JsonSchemaType.String | JsonSchemaType.Null, Description = "状态描述信息" },
                ["duration"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "检查耗时（HH:mm:ss.fffffff）" },
                ["tags"] = new OpenApiSchema
                {
                    Type = JsonSchemaType.Array,
                    Items = new OpenApiSchema { Type = JsonSchemaType.String },
                    Description = "标签列表（ready/live/startup）"
                },
                ["data"] = new OpenApiSchema
                {
                    Type = JsonSchemaType.Object | JsonSchemaType.Null,
                    AdditionalPropertiesAllowed = true,
                    Description = "附加数据（如磁盘空间信息）"
                },
                ["exception"] = new OpenApiSchema { Type = JsonSchemaType.String | JsonSchemaType.Null, Description = "异常信息" }
            }
        };

        return new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["status"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "整体健康状态：Healthy / Degraded / Unhealthy" },
                ["totalDuration"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "总检查耗时（HH:mm:ss.fffffff）" },
                ["entries"] = new OpenApiSchema
                {
                    Type = JsonSchemaType.Object,
                    Description = "各组件健康检查结果（Key 为组件名称）",
                    AdditionalPropertiesAllowed = true,
                    AdditionalProperties = entrySchema
                }
            }
        };
    }

    private static JsonNode CreateHealthyExample(string operationId) => operationId switch
    {
        "HealthCheckAll" => new JsonObject
        {
            ["status"] = "Healthy",
            ["totalDuration"] = "00:00:00.0234567",
            ["entries"] = new JsonObject
            {
                ["sqlite"] = Entry("Healthy", "SQLite 数据库连接正常", "ready", "startup"),
                ["hangfire"] = Entry("Healthy", "Hangfire 后台任务服务运行正常", "ready"),
                ["signalr"] = Entry("Healthy", "所有 SignalR Hub 服务已注册"),
                ["disk-space"] = DiskSpaceEntry(),
                ["ai-model"] = Entry("Healthy", "ONNX AI 模型已加载", "startup"),
                ["liveness"] = Entry("Healthy", "进程存活", "live")
            }
        },
        "HealthCheckReady" => new JsonObject
        {
            ["status"] = "Healthy",
            ["totalDuration"] = "00:00:00.0123456",
            ["entries"] = new JsonObject
            {
                ["sqlite"] = Entry("Healthy", "SQLite 数据库连接正常", "ready", "startup"),
                ["hangfire"] = Entry("Healthy", "Hangfire 后台任务服务运行正常", "ready"),
                ["disk-space"] = DiskSpaceEntry()
            }
        },
        "HealthCheckLive" => new JsonObject
        {
            ["status"] = "Healthy",
            ["totalDuration"] = "00:00:00.0001234",
            ["entries"] = new JsonObject
            {
                ["liveness"] = Entry("Healthy", "进程存活", "live")
            }
        },
        "HealthCheckStartup" => new JsonObject
        {
            ["status"] = "Healthy",
            ["totalDuration"] = "00:00:00.0156789",
            ["entries"] = new JsonObject
            {
                ["sqlite"] = Entry("Healthy", "SQLite 数据库连接正常", "ready", "startup"),
                ["ai-model"] = Entry("Healthy", "ONNX AI 模型已加载", "startup")
            }
        },
        _ => new JsonObject()
    };

    private static JsonNode CreateUnhealthyExample() => new JsonObject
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

    private static JsonObject Entry(string status, string description, params string[] tags)
    {
        var obj = new JsonObject
        {
            ["status"] = status,
            ["description"] = description,
            ["duration"] = "00:00:00.0012345"
        };
        if (tags.Length > 0)
        {
            var arr = new JsonArray();
            foreach (var t in tags) arr.Add(JsonValue.Create(t));
            obj["tags"] = arr;
        }
        return obj;
    }

    private static JsonObject DiskSpaceEntry() => new()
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
