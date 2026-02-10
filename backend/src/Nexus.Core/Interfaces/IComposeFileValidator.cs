// Nexus.Core/Interfaces/IComposeFileValidator.cs
// Compose 文件验证器接口定义

using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// Compose 文件验证器接口
/// 负责 YAML 语法验证和 Docker Compose 规范验证
/// </summary>
public interface IComposeFileValidator
{
    /// <summary>
    /// 验证 Compose 文件内容
    /// </summary>
    /// <param name="composeContent">Compose 文件内容（YAML）</param>
    /// <returns>验证结果</returns>
    ComposeValidationResult Validate(string composeContent);

    /// <summary>
    /// 验证 YAML 语法
    /// </summary>
    /// <param name="yamlContent">YAML 内容</param>
    /// <returns>验证错误列表，空列表表示语法正确</returns>
    IReadOnlyList<ComposeValidationError> ValidateYamlSyntax(string yamlContent);

    /// <summary>
    /// 验证 Docker Compose 规范合规性
    /// </summary>
    /// <param name="composeContent">Compose 文件内容</param>
    /// <returns>验证错误列表</returns>
    IReadOnlyList<ComposeValidationError> ValidateComposeSpec(string composeContent);

    /// <summary>
    /// 解析服务预览信息
    /// </summary>
    /// <param name="composeContent">Compose 文件内容</param>
    /// <returns>服务预览列表，解析失败返回 null</returns>
    IReadOnlyList<ComposeServicePreview>? ParseServicePreviews(string composeContent);

    /// <summary>
    /// 获取 Compose 文件中定义的服务名称列表
    /// </summary>
    /// <param name="composeContent">Compose 文件内容</param>
    /// <returns>服务名称列表</returns>
    IReadOnlyList<string> GetServiceNames(string composeContent);

    /// <summary>
    /// 获取 Compose 文件中的第一个服务名称
    /// </summary>
    /// <param name="composeContent">Compose 文件内容</param>
    /// <returns>第一个服务名称，不存在时返回 null</returns>
    string? GetFirstServiceName(string composeContent);

    /// <summary>
    /// 检查 Compose 文件是否包含有效的 services 定义
    /// </summary>
    /// <param name="composeContent">Compose 文件内容</param>
    /// <returns>是否有效</returns>
    bool HasValidServices(string composeContent);
}
