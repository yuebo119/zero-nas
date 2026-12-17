namespace Nexus.Core.DTOs;

/// <summary>
/// AI 助手配置（管理员视图）。API Key 永不返回明文，只暴露是否已配置与掩码。
/// </summary>
public record AiAssistantConfigDto(
    bool Enabled,
    string BaseUrl,
    string Model,
    bool ApiKeyConfigured,
    string? ApiKeyMasked);

/// <summary>
/// 更新 AI 助手配置。ApiKey 为 null 表示保持原值，空字符串表示清除，
/// 非空字符串表示替换（仅在保存时落库，不会再回传给前端）。
/// </summary>
public record UpdateAiAssistantConfigRequest
{
    public bool? Enabled { get; init; }
    public string? BaseUrl { get; init; }
    public string? Model { get; init; }
    public string? ApiKey { get; init; }
}

/// <summary>
/// AI 助手运行状态（普通用户可见，不含端点与密钥）
/// </summary>
public record AiAssistantStatusDto(
    bool Configured,
    bool Enabled,
    string? Model,
    int IndexedDocuments);

/// <summary>
/// 知识库问答请求
/// </summary>
public record AskAiRequest
{
    public string Question { get; init; } = string.Empty;

    /// <summary>最多检索几篇资料作为上下文（默认 4，范围 1-8）</summary>
    public int? MaxSources { get; init; }

    /// <summary>
    /// 最近几轮对话历史（可选，用于多轮追问）；服务端只接受 user/assistant 角色并截断长度
    /// </summary>
    public List<AskAiMessage>? History { get; init; }
}

/// <summary>
/// 一轮历史对话消息
/// </summary>
public record AskAiMessage
{
    public string Role { get; init; } = "user";
    public string Content { get; init; } = string.Empty;
}

/// <summary>
/// 回答引用的资料片段
/// </summary>
public record AskAiSourceDto(
    string FileId,
    string FileName,
    string Snippet,
    float Score);

/// <summary>
/// 知识库问答响应；UsedLlm=false 表示未调用模型（例如未检索到相关资料）
/// </summary>
public record AskAiResponse(
    string Answer,
    List<AskAiSourceDto> Sources,
    bool UsedLlm,
    string? Model);

/// <summary>
/// 模型连接测试结果
/// </summary>
public record AiAssistantTestResponse(bool Success, string Message);

/// <summary>
/// 流式问答规划：来源在开头即可推给前端；无命中时 ImmediateAnswer 直接返回文本，
/// 有命中时 Deltas 为上游模型的增量文本流。
/// </summary>
public record AiAssistantStreamPlan(
    bool UsedLlm,
    string? ImmediateAnswer,
    List<AskAiSourceDto> Sources,
    string Model,
    IAsyncEnumerable<string>? Deltas);
