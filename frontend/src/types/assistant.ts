/**
 * AI 助手（本地知识库问答）类型定义
 */

export interface AiAssistantStatus {
  configured: boolean;
  enabled: boolean;
  model: string | null;
  indexedDocuments: number;
}

export interface AiAssistantConfig {
  enabled: boolean;
  baseUrl: string;
  model: string;
  apiKeyConfigured: boolean;
  apiKeyMasked: string | null;
}

export interface UpdateAiAssistantConfigRequest {
  enabled?: boolean;
  baseUrl?: string;
  model?: string;
  /** null/省略 = 保持原值，空串 = 清除，非空 = 替换 */
  apiKey?: string;
}

export interface AskAiRequest {
  question: string;
  maxSources?: number;
}

export interface AskAiSource {
  fileId: string;
  fileName: string;
  snippet: string;
  score: number;
}

export interface AskAiResponse {
  answer: string;
  sources: AskAiSource[];
  usedLlm: boolean;
  model: string | null;
}

export interface AiAssistantTestResponse {
  success: boolean;
  message: string;
}
