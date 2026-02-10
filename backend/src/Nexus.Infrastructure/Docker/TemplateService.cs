// Nexus.Infrastructure/Docker/TemplateService.cs
// Docker Compose 模板服务实现

using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Data;

namespace Nexus.Infrastructure.Docker;

/// <summary>
/// Docker Compose 模板服务实现
/// 提供预置模板的查询、参数替换和部署功能
/// </summary>
public partial class TemplateService : ITemplateService
{
    private readonly AppDbContext _dbContext;
    private readonly IComposeService _composeService;
    private readonly ILogger<TemplateService> _logger;

    /// <summary>
    /// 有效的模板分类集合
    /// </summary>
    public static readonly IReadOnlySet<string> ValidCategories = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "database",   // 数据库
        "webserver",  // Web 服务器
        "devtools",   // 开发工具
        "platform"    // 应用平台
    };

    /// <summary>
    /// 参数占位符正则表达式：匹配 ${PARAM_NAME} 或 ${PARAM_NAME:-default} 格式
    /// </summary>
    [GeneratedRegex(@"\$\{([A-Za-z_][A-Za-z0-9_]*)(?::-(.*?))?\}", RegexOptions.Compiled)]
    private static partial Regex PlaceholderRegex();

    public TemplateService(
        AppDbContext dbContext,
        IComposeService composeService,
        ILogger<TemplateService> logger)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _composeService = composeService ?? throw new ArgumentNullException(nameof(composeService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    #region 模板查询

    /// <inheritdoc />
    public async Task<IReadOnlyList<ComposeTemplateDto>> GetTemplatesAsync()
    {
        var templates = await _dbContext.ComposeTemplates
            .OrderBy(t => t.Category)
            .ThenBy(t => t.Name)
            .ToListAsync();

        return templates.Select(MapToDto).ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ComposeTemplateDto>> GetTemplatesByCategoryAsync(string category)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(category);

        var normalizedCategory = category.Trim().ToLowerInvariant();

        if (!ValidCategories.Contains(normalizedCategory))
        {
            _logger.LogWarning("无效的模板分类: {Category}", category);
            return Array.Empty<ComposeTemplateDto>();
        }

        var templates = await _dbContext.ComposeTemplates
            .Where(t => t.Category == normalizedCategory)
            .OrderBy(t => t.Name)
            .ToListAsync();

        return templates.Select(MapToDto).ToList();
    }

    /// <inheritdoc />
    public async Task<ComposeTemplateDto?> GetTemplateAsync(string templateId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(templateId);

        var template = await _dbContext.ComposeTemplates
            .FirstOrDefaultAsync(t => t.Id == templateId);

        return template is null ? null : MapToDto(template);
    }

    #endregion

    #region 模板部署

    /// <inheritdoc />
    public async Task<ComposeProjectDto> DeployFromTemplateAsync(
        string templateId,
        DeployFromTemplateRequest request)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(templateId);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.ProjectName);

        // 获取模板
        var template = await _dbContext.ComposeTemplates
            .FirstOrDefaultAsync(t => t.Id == templateId);

        if (template is null)
        {
            throw new KeyNotFoundException($"模板不存在: {templateId}");
        }

        _logger.LogInformation(
            "从模板部署项目: 模板={TemplateName}, 项目名={ProjectName}",
            template.Name, request.ProjectName);

        // 替换参数生成最终的 Compose 文件内容
        var parameters = request.Parameters ?? new Dictionary<string, string>();
        var composeContent = ReplaceParameters(template.ComposeContent, parameters);

        // 生成环境变量列表
        var envVars = BuildEnvironmentVariables(template, parameters);

        // 通过 ComposeService 创建项目
        var createRequest = new CreateComposeProjectRequest(
            Name: request.ProjectName,
            Description: $"从模板 [{template.Name}] 部署",
            ComposeContent: composeContent,
            Environment: envVars
        );

        var project = await _composeService.CreateProjectAsync(createRequest);

        _logger.LogInformation(
            "模板部署项目创建成功: 项目ID={ProjectId}, 项目名={ProjectName}",
            project.Id, project.Name);

        return project;
    }

    /// <inheritdoc />
    public async Task<string> PreviewTemplateAsync(
        string templateId,
        IReadOnlyDictionary<string, string> parameters)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(templateId);
        ArgumentNullException.ThrowIfNull(parameters);

        var template = await _dbContext.ComposeTemplates
            .FirstOrDefaultAsync(t => t.Id == templateId);

        if (template is null)
        {
            throw new KeyNotFoundException($"模板不存在: {templateId}");
        }

        return ReplaceParameters(template.ComposeContent, parameters);
    }

    #endregion

    #region 参数替换

    /// <summary>
    /// 替换 Compose 文件内容中的参数占位符
    /// 支持 ${PARAM_NAME} 和 ${PARAM_NAME:-default} 两种格式
    /// </summary>
    /// <param name="content">包含占位符的 Compose 文件内容</param>
    /// <param name="parameters">参数值映射</param>
    /// <returns>替换后的内容</returns>
    public static string ReplaceParameters(
        string content,
        IReadOnlyDictionary<string, string> parameters)
    {
        if (string.IsNullOrEmpty(content))
        {
            return content;
        }

        return PlaceholderRegex().Replace(content, match =>
        {
            var paramName = match.Groups[1].Value;
            var hasDefault = match.Groups[2].Success;
            var defaultValue = hasDefault ? match.Groups[2].Value : string.Empty;

            // 优先使用用户提供的参数值
            if (parameters.TryGetValue(paramName, out var value) && !string.IsNullOrEmpty(value))
            {
                return value;
            }

            // 使用默认值
            return defaultValue;
        });
    }

    /// <summary>
    /// 检查内容中是否还有未替换的占位符
    /// </summary>
    /// <param name="content">要检查的内容</param>
    /// <returns>是否包含未替换的占位符</returns>
    public static bool HasUnresolvedPlaceholders(string content)
    {
        if (string.IsNullOrEmpty(content))
        {
            return false;
        }

        // 检查是否存在没有默认值且未被替换的占位符
        // 注意：${PARAM:-} 这种空默认值的情况被视为已解析
        var matches = PlaceholderRegex().Matches(content);
        return matches.Count > 0;
    }

    #endregion

    #region 辅助方法

    /// <summary>
    /// 将模板实体映射为 DTO
    /// </summary>
    private static ComposeTemplateDto MapToDto(ComposeTemplate template)
    {
        var parameters = DeserializeParameters(template.Parameters);

        return new ComposeTemplateDto(
            Id: template.Id,
            Name: template.Name,
            Description: template.Description,
            Category: template.Category,
            Icon: template.Icon,
            ComposeContent: template.ComposeContent,
            Parameters: parameters
        );
    }

    /// <summary>
    /// 反序列化模板参数定义 JSON
    /// </summary>
    private static IReadOnlyList<TemplateParameterDto> DeserializeParameters(string? parametersJson)
    {
        if (string.IsNullOrWhiteSpace(parametersJson))
        {
            return Array.Empty<TemplateParameterDto>();
        }

        try
        {
            var parameters = JsonSerializer.Deserialize<List<TemplateParameterDto>>(
                parametersJson,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

            return (IReadOnlyList<TemplateParameterDto>?)parameters ?? Array.Empty<TemplateParameterDto>();
        }
        catch (JsonException)
        {
            return Array.Empty<TemplateParameterDto>();
        }
    }

    /// <summary>
    /// 根据模板和用户参数构建环境变量列表
    /// </summary>
    private static IReadOnlyList<ComposeEnvVarDto> BuildEnvironmentVariables(
        ComposeTemplate template,
        IReadOnlyDictionary<string, string> userParameters)
    {
        var envVars = new Dictionary<string, ComposeEnvVarDto>(StringComparer.OrdinalIgnoreCase);

        // 1. 先加载模板的默认环境变量
        if (!string.IsNullOrWhiteSpace(template.DefaultEnv))
        {
            try
            {
                var defaultEnv = JsonSerializer.Deserialize<Dictionary<string, string>>(
                    template.DefaultEnv,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (defaultEnv != null)
                {
                    foreach (var (key, value) in defaultEnv)
                    {
                        envVars[key] = new ComposeEnvVarDto(
                            Key: key,
                            Value: value,
                            IsSensitive: IsSensitiveParameterName(key)
                        );
                    }
                }
            }
            catch (JsonException)
            {
                // 默认环境变量 JSON 解析失败，忽略
            }
        }

        // 2. 用户参数覆盖默认值
        foreach (var (key, value) in userParameters)
        {
            if (!string.IsNullOrEmpty(key))
            {
                envVars[key] = new ComposeEnvVarDto(
                    Key: key,
                    Value: value,
                    IsSensitive: IsSensitiveParameterName(key)
                );
            }
        }

        return envVars.Values.ToList();
    }

    /// <summary>
    /// 检测参数名是否为敏感参数
    /// 包含 PASSWORD、SECRET、KEY、TOKEN 关键词的参数名视为敏感参数
    /// </summary>
    public static bool IsSensitiveParameterName(string parameterName)
    {
        if (string.IsNullOrWhiteSpace(parameterName))
        {
            return false;
        }

        var upper = parameterName.ToUpperInvariant();
        return upper.Contains("PASSWORD")
            || upper.Contains("SECRET")
            || upper.Contains("KEY")
            || upper.Contains("TOKEN");
    }

    #endregion
}
