// Nexus.Core/Interfaces/ITemplateService.cs
// Docker Compose 模板服务接口定义

using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// Docker Compose 模板服务接口
/// 提供预置模板的查询和部署功能
/// </summary>
public interface ITemplateService
{
    /// <summary>
    /// 获取所有可用模板列表
    /// </summary>
    /// <returns>模板列表</returns>
    Task<IReadOnlyList<ComposeTemplateDto>> GetTemplatesAsync();

    /// <summary>
    /// 根据分类获取模板列表
    /// </summary>
    /// <param name="category">分类名称（database/webserver/devtools/platform）</param>
    /// <returns>模板列表</returns>
    Task<IReadOnlyList<ComposeTemplateDto>> GetTemplatesByCategoryAsync(string category);

    /// <summary>
    /// 根据 ID 获取模板详情
    /// </summary>
    /// <param name="templateId">模板 ID</param>
    /// <returns>模板详情，不存在时返回 null</returns>
    Task<ComposeTemplateDto?> GetTemplateAsync(string templateId);

    /// <summary>
    /// 从模板部署新项目
    /// </summary>
    /// <param name="templateId">模板 ID</param>
    /// <param name="request">部署请求，包含项目名称和参数值</param>
    /// <returns>创建的项目信息</returns>
    Task<ComposeProjectDto> DeployFromTemplateAsync(string templateId, DeployFromTemplateRequest request);

    /// <summary>
    /// 预览模板生成的 Compose 文件内容
    /// </summary>
    /// <param name="templateId">模板 ID</param>
    /// <param name="parameters">参数值映射</param>
    /// <returns>生成的 Compose 文件内容</returns>
    Task<string> PreviewTemplateAsync(string templateId, IReadOnlyDictionary<string, string> parameters);
}
