/**
 * 搜索相关类型定义
 */

import type { Pagination } from './file';

/**
 * 搜索结果项类型
 */
export type SearchResultType = 'file' | 'folder' | 'image' | 'video' | 'audio' | 'setting' | 'document';

/**
 * 搜索结果项
 */
export interface SearchResultItem {
  /** 项目 ID */
  id: string;
  /** 类型 */
  type: SearchResultType;
  /** 标题/名称 */
  title: string;
  /** 路径 */
  path?: string;
  /** MIME 类型 */
  mimeType?: string;
  /** 文件大小 */
  size?: number;
  /** 缩略图 URL */
  thumbnailUrl?: string;
  /** 高亮文本（包含 <mark> 标签） */
  highlight?: string;
  /** 相关性得分 */
  score: number;
  /** 更新时间 */
  updatedAt: string;
}

/**
 * 搜索响应
 */
export interface SearchResponse {
  /** 搜索结果列表 */
  items: SearchResultItem[];
  /** 分页信息 */
  pagination: Pagination;
  /** 搜索耗时（毫秒） */
  elapsedMs: number;
  /** 搜索关键词 */
  query: string;
}

/**
 * 搜索建议类型
 */
export type SuggestionType = 'recent' | 'popular' | 'file' | 'folder' | 'setting';

/**
 * 搜索建议
 */
export interface SearchSuggestion {
  /** 建议文本 */
  text: string;
  /** 建议类型 */
  type: SuggestionType;
  /** 匹配次数/热度 */
  count: number;
}

/**
 * 搜索建议响应
 */
export interface SearchSuggestionsResponse {
  /** 建议列表 */
  suggestions: SearchSuggestion[];
}

/**
 * 搜索历史记录
 */
export interface SearchHistoryItem {
  /** 记录 ID */
  id: string;
  /** 搜索关键词 */
  query: string;
  /** 搜索时间 */
  searchedAt: string;
  /** 结果数量 */
  resultCount: number;
}

/**
 * 搜索历史响应
 */
export interface SearchHistoryResponse {
  /** 历史记录列表 */
  items: SearchHistoryItem[];
}

/**
 * 搜索请求参数
 */
export interface SearchRequest {
  /** 搜索关键词 */
  q: string;
  /** 类型过滤 */
  type?: SearchResultType;
  /** 页码 */
  page?: number;
  /** 每页数量 */
  pageSize?: number;
  /** 是否包含已删除的文件 */
  includeDeleted?: boolean;
}
