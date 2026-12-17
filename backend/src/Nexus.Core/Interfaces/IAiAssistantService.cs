using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// AI 知识库问答服务（检索增强生成）：
/// 用 Lucene 全文索引在用户自己的文件名/正文/OCR 文字中召回资料，
/// 再把片段交给 OpenAI 兼容的对话模型（本地 Ollama / llama.cpp / vLLM 或远端服务）生成带引用的回答。
/// </summary>
public interface IAiAssistantService
{
    /// <summary>普通用户可见的助手状态（是否可用、模型名、索引文档数）</summary>
    Task<AiAssistantStatusDto> GetStatusAsync(CancellationToken ct = default);

    /// <summary>管理员读取配置（API Key 仅返回掩码）</summary>
    Task<AiAssistantConfigDto> GetConfigAsync(CancellationToken ct = default);

    /// <summary>管理员更新配置（null 字段保持原值）</summary>
    Task<AiAssistantConfigDto> UpdateConfigAsync(UpdateAiAssistantConfigRequest request, CancellationToken ct = default);

    /// <summary>在指定用户自己的文件范围内检索并回答问题</summary>
    Task<AskAiResponse> AskAsync(string userId, AskAiRequest request, CancellationToken ct = default);

    /// <summary>
    /// 准备流式问答：先完成校验与检索，返回来源与增量文本流（未命中时不调用模型）
    /// </summary>
    Task<AiAssistantStreamPlan> PrepareStreamAsync(string userId, AskAiRequest request, CancellationToken ct = default);

    /// <summary>用当前已保存配置向模型发一次最小请求验证连通性</summary>
    Task<AiAssistantTestResponse> TestConnectionAsync(CancellationToken ct = default);
}

/// <summary>
/// 对话模型调用抽象（OpenAI Chat Completions 兼容协议）
/// </summary>
public interface ILlmClient
{
    Task<string> ChatAsync(LlmChatRequest request, CancellationToken ct = default);

    /// <summary>流式补全：逐段产出模型增量的文本内容</summary>
    IAsyncEnumerable<string> ChatStreamAsync(LlmChatRequest request, CancellationToken ct = default);
}

/// <summary>
/// 一次对话补全请求（system + 可选历史消息 + user）
/// </summary>
public record LlmChatRequest(
    string BaseUrl,
    string Model,
    string ApiKey,
    string SystemPrompt,
    string UserPrompt,
    IReadOnlyList<LlmChatMessage>? History = null);

/// <summary>
/// 发给模型的历史消息（role 仅 user/assistant）
/// </summary>
public record LlmChatMessage(string Role, string Content);
