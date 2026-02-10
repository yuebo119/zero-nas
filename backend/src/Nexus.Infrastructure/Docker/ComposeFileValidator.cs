// Nexus.Infrastructure/Docker/ComposeFileValidator.cs
// Compose 文件验证器实现

using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Nexus.Infrastructure.Docker;

/// <summary>
/// Compose 文件验证器实现
/// 负责 YAML 语法验证和 Docker Compose v3.x 规范验证
/// </summary>
public class ComposeFileValidator : IComposeFileValidator
{
    private readonly ILogger<ComposeFileValidator> _logger;
    
    // Docker Compose v3.x 支持的顶级键
    private static readonly HashSet<string> ValidTopLevelKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "version", "services", "networks", "volumes", "configs", "secrets", "name"
    };
    
    // 服务定义中支持的键
    private static readonly HashSet<string> ValidServiceKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "image", "build", "command", "entrypoint", "container_name", "depends_on",
        "deploy", "environment", "env_file", "expose", "external_links", "extra_hosts",
        "healthcheck", "hostname", "labels", "links", "logging", "network_mode",
        "networks", "pid", "ports", "profiles", "restart", "secrets", "security_opt",
        "stdin_open", "stop_grace_period", "stop_signal", "sysctls", "tmpfs", "tty",
        "ulimits", "user", "userns_mode", "volumes", "volumes_from", "working_dir",
        "cap_add", "cap_drop", "cgroup_parent", "configs", "cpu_count", "cpu_percent",
        "cpu_shares", "cpu_period", "cpu_quota", "cpu_rt_runtime", "cpu_rt_period",
        "cpus", "cpuset", "devices", "device_cgroup_rules", "dns", "dns_opt", "dns_search",
        "domainname", "init", "ipc", "isolation", "mac_address", "mem_limit",
        "mem_reservation", "mem_swappiness", "memswap_limit", "oom_kill_disable",
        "oom_score_adj", "platform", "privileged", "pull_policy", "read_only",
        "runtime", "scale", "shm_size", "storage_opt"
    };

    public ComposeFileValidator(ILogger<ComposeFileValidator> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc />
    public ComposeValidationResult Validate(string composeContent)
    {
        if (string.IsNullOrWhiteSpace(composeContent))
        {
            return new ComposeValidationResult(
                IsValid: false,
                Errors: new[] { new ComposeValidationError(1, "Compose 文件内容不能为空") },
                ServicePreviews: null
            );
        }

        var errors = new List<ComposeValidationError>();

        // 1. 验证 YAML 语法
        var yamlErrors = ValidateYamlSyntax(composeContent);
        errors.AddRange(yamlErrors);

        if (errors.Count > 0)
        {
            return new ComposeValidationResult(false, errors, null);
        }

        // 2. 验证 Compose 规范
        var specErrors = ValidateComposeSpec(composeContent);
        errors.AddRange(specErrors);

        if (errors.Count > 0)
        {
            return new ComposeValidationResult(false, errors, null);
        }

        // 3. 解析服务预览
        var servicePreviews = ParseServicePreviews(composeContent);

        return new ComposeValidationResult(true, Array.Empty<ComposeValidationError>(), servicePreviews);
    }

    /// <inheritdoc />
    public IReadOnlyList<ComposeValidationError> ValidateYamlSyntax(string yamlContent)
    {
        var errors = new List<ComposeValidationError>();

        try
        {
            using var reader = new StringReader(yamlContent);
            var yaml = new YamlStream();
            yaml.Load(reader);
        }
        catch (YamlException ex)
        {
            var line = ex.Start.Line > 0 ? (int)ex.Start.Line : 1;
            errors.Add(new ComposeValidationError(line, $"YAML 语法错误: {ex.Message}"));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "YAML 解析时发生未知错误");
            errors.Add(new ComposeValidationError(1, $"YAML 解析错误: {ex.Message}"));
        }

        return errors;
    }

    /// <inheritdoc />
    public IReadOnlyList<ComposeValidationError> ValidateComposeSpec(string composeContent)
    {
        var errors = new List<ComposeValidationError>();

        try
        {
            using var reader = new StringReader(composeContent);
            var yaml = new YamlStream();
            yaml.Load(reader);

            if (yaml.Documents.Count == 0)
            {
                errors.Add(new ComposeValidationError(1, "Compose 文件为空"));
                return errors;
            }

            var root = yaml.Documents[0].RootNode as YamlMappingNode;
            if (root == null)
            {
                errors.Add(new ComposeValidationError(1, "Compose 文件根节点必须是映射类型"));
                return errors;
            }

            // 验证顶级键
            foreach (var entry in root.Children)
            {
                var key = (entry.Key as YamlScalarNode)?.Value ?? string.Empty;
                if (!ValidTopLevelKeys.Contains(key))
                {
                    var line = (int)entry.Key.Start.Line;
                    errors.Add(new ComposeValidationError(line, $"未知的顶级键: '{key}'"));
                }
            }

            // 检查是否有 services 定义
            var servicesNode = GetChildNode(root, "services") as YamlMappingNode;
            if (servicesNode == null)
            {
                errors.Add(new ComposeValidationError(1, "Compose 文件必须包含 'services' 定义"));
                return errors;
            }

            if (servicesNode.Children.Count == 0)
            {
                var line = (int)servicesNode.Start.Line;
                errors.Add(new ComposeValidationError(line, "'services' 节点不能为空"));
                return errors;
            }

            // 验证每个服务
            foreach (var serviceEntry in servicesNode.Children)
            {
                var serviceName = (serviceEntry.Key as YamlScalarNode)?.Value ?? "unknown";
                var serviceNode = serviceEntry.Value as YamlMappingNode;

                if (serviceNode == null)
                {
                    var line = (int)serviceEntry.Key.Start.Line;
                    errors.Add(new ComposeValidationError(line, $"服务 '{serviceName}' 的定义必须是映射类型"));
                    continue;
                }

                // 验证服务必须有 image 或 build
                var hasImage = HasChildNode(serviceNode, "image");
                var hasBuild = HasChildNode(serviceNode, "build");

                if (!hasImage && !hasBuild)
                {
                    var line = (int)serviceEntry.Key.Start.Line;
                    errors.Add(new ComposeValidationError(line, $"服务 '{serviceName}' 必须指定 'image' 或 'build'"));
                }

                // 验证服务键
                foreach (var keyEntry in serviceNode.Children)
                {
                    var key = (keyEntry.Key as YamlScalarNode)?.Value ?? string.Empty;
                    if (!ValidServiceKeys.Contains(key))
                    {
                        var line = (int)keyEntry.Key.Start.Line;
                        errors.Add(new ComposeValidationError(line, $"服务 '{serviceName}' 包含未知的键: '{key}'"));
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "验证 Compose 规范时发生错误");
            errors.Add(new ComposeValidationError(1, $"验证错误: {ex.Message}"));
        }

        return errors;
    }

    /// <inheritdoc />
    public IReadOnlyList<ComposeServicePreview>? ParseServicePreviews(string composeContent)
    {
        try
        {
            using var reader = new StringReader(composeContent);
            var yaml = new YamlStream();
            yaml.Load(reader);

            if (yaml.Documents.Count == 0)
                return null;

            var root = yaml.Documents[0].RootNode as YamlMappingNode;
            if (root == null)
                return null;

            var servicesNode = GetChildNode(root, "services") as YamlMappingNode;
            if (servicesNode == null)
                return null;

            var previews = new List<ComposeServicePreview>();

            foreach (var serviceEntry in servicesNode.Children)
            {
                var serviceName = (serviceEntry.Key as YamlScalarNode)?.Value ?? "unknown";
                var serviceNode = serviceEntry.Value as YamlMappingNode;

                if (serviceNode == null)
                    continue;

                var image = GetScalarValue(serviceNode, "image") ?? "build";
                var ports = GetSequenceValues(serviceNode, "ports");
                var volumes = GetSequenceValues(serviceNode, "volumes");
                var dependsOn = GetDependsOnValues(serviceNode);

                previews.Add(new ComposeServicePreview(
                    Name: serviceName,
                    Image: image,
                    Ports: ports,
                    Volumes: volumes,
                    DependsOn: dependsOn
                ));
            }

            return previews;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "解析服务预览时发生错误");
            return null;
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<string> GetServiceNames(string composeContent)
    {
        try
        {
            using var reader = new StringReader(composeContent);
            var yaml = new YamlStream();
            yaml.Load(reader);

            if (yaml.Documents.Count == 0)
                return Array.Empty<string>();

            var root = yaml.Documents[0].RootNode as YamlMappingNode;
            if (root == null)
                return Array.Empty<string>();

            var servicesNode = GetChildNode(root, "services") as YamlMappingNode;
            if (servicesNode == null)
                return Array.Empty<string>();

            return servicesNode.Children
                .Select(e => (e.Key as YamlScalarNode)?.Value ?? string.Empty)
                .Where(n => !string.IsNullOrEmpty(n))
                .ToList();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    /// <inheritdoc />
    public string? GetFirstServiceName(string composeContent)
    {
        var names = GetServiceNames(composeContent);
        return names.Count > 0 ? names[0] : null;
    }

    /// <inheritdoc />
    public bool HasValidServices(string composeContent)
    {
        return GetServiceNames(composeContent).Count > 0;
    }

    #region 辅助方法

    private static YamlNode? GetChildNode(YamlMappingNode parent, string key)
    {
        foreach (var entry in parent.Children)
        {
            var nodeKey = (entry.Key as YamlScalarNode)?.Value;
            if (string.Equals(nodeKey, key, StringComparison.OrdinalIgnoreCase))
            {
                return entry.Value;
            }
        }
        return null;
    }

    private static bool HasChildNode(YamlMappingNode parent, string key)
    {
        return GetChildNode(parent, key) != null;
    }

    private static string? GetScalarValue(YamlMappingNode parent, string key)
    {
        var node = GetChildNode(parent, key);
        return (node as YamlScalarNode)?.Value;
    }

    private static IReadOnlyList<string> GetSequenceValues(YamlMappingNode parent, string key)
    {
        var node = GetChildNode(parent, key);
        if (node is YamlSequenceNode sequence)
        {
            return sequence.Children
                .Select(n => n switch
                {
                    YamlScalarNode scalar => scalar.Value ?? string.Empty,
                    YamlMappingNode mapping => GetMappingAsString(mapping),
                    _ => string.Empty
                })
                .Where(s => !string.IsNullOrEmpty(s))
                .ToList();
        }
        return Array.Empty<string>();
    }

    private static IReadOnlyList<string> GetDependsOnValues(YamlMappingNode serviceNode)
    {
        var node = GetChildNode(serviceNode, "depends_on");
        
        // depends_on 可以是列表或映射
        if (node is YamlSequenceNode sequence)
        {
            return sequence.Children
                .OfType<YamlScalarNode>()
                .Select(n => n.Value ?? string.Empty)
                .Where(s => !string.IsNullOrEmpty(s))
                .ToList();
        }
        
        if (node is YamlMappingNode mapping)
        {
            return mapping.Children
                .Select(e => (e.Key as YamlScalarNode)?.Value ?? string.Empty)
                .Where(s => !string.IsNullOrEmpty(s))
                .ToList();
        }
        
        return Array.Empty<string>();
    }

    private static string GetMappingAsString(YamlMappingNode mapping)
    {
        // 对于复杂的映射（如 volumes 的长格式），返回简化表示
        var source = GetScalarValue(mapping, "source") ?? GetScalarValue(mapping, "target");
        var target = GetScalarValue(mapping, "target");
        
        if (!string.IsNullOrEmpty(source) && !string.IsNullOrEmpty(target))
        {
            return $"{source}:{target}";
        }
        
        return string.Empty;
    }

    #endregion
}
