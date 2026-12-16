namespace Nexus.Core.Exceptions;

/// <summary>
/// AI 助手未配置或配置不完整时抛出（端点映射为 400）
/// </summary>
public class AiAssistantNotConfiguredException(string message) : Exception(message)
{
}

/// <summary>
/// 上游模型服务调用失败（端点映射为 502）
/// </summary>
public class AiAssistantUpstreamException(string message, Exception? inner = null) : Exception(message, inner)
{
}
