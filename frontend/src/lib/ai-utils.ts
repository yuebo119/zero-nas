/**
 * AI 智能相册工具函数模块
 * 
 * 提供 AI 相册功能所需的核心工具函数，包括：
 * - 搜索结果排序
 * - 搜索历史管理
 * - 进度计算
 * - 认证 URL 生成
 * 
 * @module ai-utils
 * @see 需求 2.2, 2.4, 4.1, 4.3
 */

import type { SemanticSearchResult, AIProcessingStatus } from '@/types/ai';
import { getAccessToken } from '@/lib/api';
import { API_BASE_URL } from '@/lib/constants';

// ============================================================================
// 常量定义
// ============================================================================

/**
 * 搜索历史记录的最大长度
 * 超过此限制时，最旧的记录将被移除
 */
export const MAX_SEARCH_HISTORY_LENGTH = 10;

// ============================================================================
// 搜索结果排序函数
// ============================================================================

/**
 * 按相似度分数降序排列搜索结果
 * 
 * 对语义搜索结果按 score 字段进行降序排序，确保最相关的结果排在最前面。
 * 此函数不会修改原数组，而是返回一个新的排序后的数组。
 * 
 * @param results - 语义搜索结果数组
 * @returns 按分数降序排列的新数组
 * 
 * @example
 * const results = [
 *   { id: '1', name: 'photo1.jpg', thumbnailUrl: '/thumb/1', score: 0.75, takenAt: '2024-01-01' },
 *   { id: '2', name: 'photo2.jpg', thumbnailUrl: '/thumb/2', score: 0.95, takenAt: '2024-01-02' },
 *   { id: '3', name: 'photo3.jpg', thumbnailUrl: '/thumb/3', score: 0.85, takenAt: '2024-01-03' },
 * ];
 * const sorted = sortByScore(results);
 * // sorted[0].score === 0.95
 * // sorted[1].score === 0.85
 * // sorted[2].score === 0.75
 * 
 * @see 需求 2.2 - 搜索结果按相似度分数降序排列
 * @see 属性 1 - 搜索结果按分数降序排列
 */
export function sortByScore(results: SemanticSearchResult[]): SemanticSearchResult[] {
  // 创建新数组以避免修改原数组
  return [...results].sort((a, b) => b.score - a.score);
}

// ============================================================================
// 搜索历史管理函数
// ============================================================================

/**
 * 将搜索词添加到搜索历史记录
 * 
 * 实现以下逻辑：
 * 1. 新搜索词添加到历史记录的第一位
 * 2. 如果搜索词已存在，将其移动到第一位（去重）
 * 3. 历史记录长度不超过 MAX_SEARCH_HISTORY_LENGTH（10条）
 * 4. 空字符串或仅包含空白字符的搜索词将被忽略
 * 
 * @param history - 当前搜索历史记录数组
 * @param query - 要添加的搜索词
 * @returns 更新后的搜索历史记录数组
 * 
 * @example
 * // 添加新搜索词
 * const history = ['海边', '日落'];
 * const newHistory = addToSearchHistory(history, '山景');
 * // newHistory === ['山景', '海边', '日落']
 * 
 * @example
 * // 已存在的搜索词移动到第一位
 * const history = ['海边', '日落', '山景'];
 * const newHistory = addToSearchHistory(history, '日落');
 * // newHistory === ['日落', '海边', '山景']
 * 
 * @example
 * // 超过最大长度时移除最旧的记录
 * const history = ['1', '2', '3', '4', '5', '6', '7', '8', '9', '10'];
 * const newHistory = addToSearchHistory(history, '新搜索');
 * // newHistory.length === 10
 * // newHistory[0] === '新搜索'
 * // '10' 被移除
 * 
 * @see 需求 2.4 - 搜索完成后将搜索词添加到搜索历史记录
 * @see 属性 2 - 搜索历史记录管理
 */
export function addToSearchHistory(history: string[], query: string): string[] {
  // 去除首尾空白字符
  const trimmedQuery = query.trim();
  
  // 忽略空字符串
  if (trimmedQuery === '') {
    return history;
  }
  
  // 过滤掉已存在的相同搜索词（去重）
  const filteredHistory = history.filter(item => item !== trimmedQuery);
  
  // 将新搜索词添加到第一位
  const newHistory = [trimmedQuery, ...filteredHistory];
  
  // 限制历史记录长度
  return newHistory.slice(0, MAX_SEARCH_HISTORY_LENGTH);
}

// ============================================================================
// 进度计算函数
// ============================================================================

/**
 * 计算 AI 处理进度百分比
 * 
 * 根据 AI 处理状态计算进度百分比：
 * - 进度 = (已处理照片数 / 总照片数) * 100
 * - 结果范围限制在 0-100 之间
 * - 当总照片数为 0 时，返回 0
 * 
 * @param status - AI 处理状态对象
 * @returns 进度百分比（0-100 之间的数值）
 * 
 * @example
 * const status = { totalPhotos: 100, processedPhotos: 50, ... };
 * const progress = calculateProgress(status);
 * // progress === 50
 * 
 * @example
 * // 总照片数为 0 时返回 0
 * const status = { totalPhotos: 0, processedPhotos: 0, ... };
 * const progress = calculateProgress(status);
 * // progress === 0
 * 
 * @see 需求 4.1 - 显示总照片数、已处理数、待处理数的统计信息
 * @see 需求 4.3 - 显示处理进度百分比和进度条
 * @see 属性 3 - AI 处理进度计算
 */
export function calculateProgress(status: AIProcessingStatus): number {
  const { totalPhotos, processedPhotos } = status;
  
  // 处理总照片数为 0 的情况
  if (totalPhotos === 0) {
    return 0;
  }
  
  // 计算进度百分比
  const progress = (processedPhotos / totalPhotos) * 100;
  
  // 确保结果在 0-100 范围内
  // 使用 Math.min 和 Math.max 进行边界限制
  return Math.max(0, Math.min(100, progress));
}

// ============================================================================
// 认证 URL 生成函数
// ============================================================================

/**
 * 生成带认证信息的缩略图 URL
 * 
 * 为缩略图 URL 添加认证 token，用于访问需要认证的图片资源。
 * 如果 URL 已经是完整的 URL（以 http:// 或 https:// 开头），则直接添加 token。
 * 如果 URL 是相对路径，则拼接 API 基础 URL。
 * 
 * @param thumbnailUrl - 原始缩略图 URL（可以是相对路径或完整 URL）
 * @returns 带认证信息的完整 URL，如果无法获取 token 则返回原始 URL
 * 
 * @example
 * // 相对路径
 * const url = getAuthenticatedThumbnailUrl('/api/v1/files/123/thumbnail');
 * // url === 'http://localhost:5000/api/v1/files/123/thumbnail?token=xxx'
 * 
 * @example
 * // 完整 URL
 * const url = getAuthenticatedThumbnailUrl('https://example.com/thumb/123');
 * // url === 'https://example.com/thumb/123?token=xxx'
 * 
 * @see 需求 2.2 - 显示搜索结果时需要正确加载缩略图
 */
export function getAuthenticatedThumbnailUrl(thumbnailUrl: string): string {
  // 获取当前的访问令牌
  const token = getAccessToken();
  
  // 如果没有 token，返回原始 URL
  if (!token) {
    return thumbnailUrl;
  }
  
  // 判断是否为完整 URL
  const isAbsoluteUrl = thumbnailUrl.startsWith('http://') || thumbnailUrl.startsWith('https://');
  
  // 构建基础 URL
  let baseUrl: string;
  if (isAbsoluteUrl) {
    baseUrl = thumbnailUrl;
  } else {
    // 确保路径以 / 开头
    const normalizedPath = thumbnailUrl.startsWith('/') ? thumbnailUrl : `/${thumbnailUrl}`;
    
    // 如果路径已经包含 /api/v1，则只使用基础域名
    // API_BASE_URL 格式为 http://localhost:5000/api/v1
    if (normalizedPath.startsWith('/api/v1')) {
      // 从 API_BASE_URL 中提取基础域名（去掉 /api/v1 部分）
      const baseOrigin = API_BASE_URL.replace(/\/api\/v1$/, '');
      baseUrl = `${baseOrigin}${normalizedPath}`;
    } else {
      // 路径不包含 /api/v1，直接拼接
      baseUrl = `${API_BASE_URL}${normalizedPath}`;
    }
  }
  
  // 使用 URL 对象来正确处理查询参数
  try {
    const url = new URL(baseUrl);
    url.searchParams.set('token', token);
    return url.toString();
  } catch {
    // 如果 URL 解析失败，使用简单的字符串拼接
    const separator = baseUrl.includes('?') ? '&' : '?';
    return `${baseUrl}${separator}token=${encodeURIComponent(token)}`;
  }
}

// ============================================================================
// 辅助函数
// ============================================================================

/**
 * 格式化相似度分数为百分比字符串
 * 
 * 将 0-1 范围的相似度分数转换为百分比显示格式。
 * 
 * @param score - 相似度分数（0-1 范围）
 * @param decimals - 小数位数，默认 0
 * @returns 格式化后的百分比字符串
 * 
 * @example
 * formatScoreAsPercentage(0.95) // => "95%"
 * formatScoreAsPercentage(0.856, 1) // => "85.6%"
 */
export function formatScoreAsPercentage(score: number, decimals: number = 0): string {
  const percentage = score * 100;
  return `${percentage.toFixed(decimals)}%`;
}

/**
 * 检查搜索词是否有效
 * 
 * 有效的搜索词必须：
 * - 非空
 * - 去除空白后长度大于 0
 * 
 * @param query - 搜索词
 * @returns 是否为有效搜索词
 * 
 * @example
 * isValidSearchQuery('海边日落') // => true
 * isValidSearchQuery('  ') // => false
 * isValidSearchQuery('') // => false
 */
export function isValidSearchQuery(query: string): boolean {
  return query.trim().length > 0;
}
