/**
 * 查询重试策略（TanStack Query 全局默认）
 *
 * 集中定义重试判断与退避计算，供 QueryProvider 使用。
 * 背景：后端瞬断（dotnet watch 热重载）后恢复时，前端积压的重试会同时
 * 打过去；固定延迟让这些重试脉冲对齐（thundering herd），曾把后端
 * 每 IP 每秒 50 次的全局限流打爆，一分钟产生一万多次 429。
 *
 * 错误对象形状说明：lib/api.ts 的响应拦截器会把 HTTP 错误统一转成
 * { code, message } 普通对象（429 → { code: 'TOO_MANY_REQUESTS' }，
 * 网络错误 → { code: 'NETWORK_ERROR' | 'TIMEOUT' }）；原始 AxiosError
 * 形状（带 response/request）在拦截器刷新分支等路径上也会出现。
 * 以下判断同时兼容两种形状。
 */

/** 认证错误（401/403）：需要用户重新登录，重试无意义 */
export function isAuthError(error: unknown): boolean {
  if (typeof error !== "object" || error === null) return false;
  const candidate = error as { code?: string; response?: { status?: number } };
  if (candidate.code?.startsWith("AUTH_")) return true;
  return candidate.response?.status === 401 || candidate.response?.status === 403;
}

/** 限流错误（429）：服务端明确要求退避，立即重试只会更密 */
export function isRateLimitError(error: unknown): boolean {
  if (typeof error !== "object" || error === null) return false;
  const candidate = error as { code?: string; response?: { status?: number } };
  return candidate.code === "TOO_MANY_REQUESTS" || candidate.response?.status === 429;
}

/** 网络错误（后端不在/超时）：需要更长的秒级退避 */
export function isNetworkError(error: unknown): boolean {
  if (typeof error !== "object" || error === null) return false;
  const candidate = error as { code?: string; request?: unknown; response?: unknown };
  if (candidate.code === "NETWORK_ERROR" || candidate.code === "TIMEOUT") return true;
  // 原始 AxiosError：发出去但没有响应
  return candidate.request !== undefined && candidate.response === undefined;
}

/**
 * 是否重试：认证错误与限流错误不重试，其余最多重试 1 次
 */
export function shouldRetry(failureCount: number, error: unknown): boolean {
  if (isAuthError(error) || isRateLimitError(error)) {
    return false;
  }
  return failureCount < 1;
}

/**
 * 重试延迟：full jitter 打散同时失败的重试脉冲；
 * 网络错误（后端瞬断）用更长的秒级基数，避免后端恢复瞬间被重试淹没
 */
export function getRetryDelay(failureCount: number, error: unknown): number {
  const base = isNetworkError(error)
    ? Math.min(2000 * 2 ** failureCount, 30000)
    : Math.min(1000 * 2 ** failureCount, 10000);
  return Math.round(Math.random() * base);
}
