/**
 * 重试策略单元测试
 *
 * 锁定 lib/retryPolicy 的判断与退避行为：
 * - 认证错误（401/403）与限流错误（429）不重试
 * - 其余错误最多重试 1 次
 * - 网络错误用秒级退避基数，延迟带 full jitter
 */
import {
  getRetryDelay,
  isAuthError,
  isNetworkError,
  isRateLimitError,
  shouldRetry,
} from '@/lib/retryPolicy';

describe('isAuthError', () => {
  it('应识别 AUTH_ 前缀错误码', () => {
    expect(isAuthError({ code: 'AUTH_INVALID_CREDENTIALS' })).toBe(true);
  });

  it('应识别 401/403 状态码（兼容原始 AxiosError 形状）', () => {
    expect(isAuthError({ response: { status: 401 } })).toBe(true);
    expect(isAuthError({ response: { status: 403 } })).toBe(true);
  });

  it('非认证错误应返回 false', () => {
    expect(isAuthError({ code: 'NETWORK_ERROR' })).toBe(false);
    expect(isAuthError({ response: { status: 500 } })).toBe(false);
    expect(isAuthError(null)).toBe(false);
    expect(isAuthError('boom')).toBe(false);
  });
});

describe('isRateLimitError', () => {
  it('应识别 api.ts 转换后的 TOO_MANY_REQUESTS 错误码', () => {
    expect(isRateLimitError({ code: 'TOO_MANY_REQUESTS' })).toBe(true);
  });

  it('应识别 429 状态码（兼容原始 AxiosError 形状）', () => {
    expect(isRateLimitError({ response: { status: 429 } })).toBe(true);
  });

  it('非限流错误应返回 false', () => {
    expect(isRateLimitError({ code: 'INTERNAL_ERROR' })).toBe(false);
    expect(isRateLimitError({ response: { status: 503 } })).toBe(false);
  });
});

describe('isNetworkError', () => {
  it('应识别 api.ts 转换后的 NETWORK_ERROR / TIMEOUT 错误码', () => {
    expect(isNetworkError({ code: 'NETWORK_ERROR' })).toBe(true);
    expect(isNetworkError({ code: 'TIMEOUT' })).toBe(true);
  });

  it('应识别有 request 无 response 的原始 AxiosError', () => {
    expect(isNetworkError({ request: {}, code: 'ERR_NETWORK' })).toBe(true);
  });

  it('已有响应的错误不是网络错误', () => {
    expect(isNetworkError({ request: {}, response: { status: 500 } })).toBe(false);
    expect(isNetworkError({ code: 'INTERNAL_ERROR' })).toBe(false);
  });
});

describe('shouldRetry', () => {
  it('认证错误不重试', () => {
    expect(shouldRetry(0, { code: 'AUTH_INVALID_CREDENTIALS' })).toBe(false);
    expect(shouldRetry(0, { response: { status: 401 } })).toBe(false);
    expect(shouldRetry(0, { response: { status: 403 } })).toBe(false);
  });

  it('限流错误不重试（服务端已明确要求退避）', () => {
    expect(shouldRetry(0, { code: 'TOO_MANY_REQUESTS' })).toBe(false);
    expect(shouldRetry(0, { response: { status: 429 } })).toBe(false);
  });

  it('其他错误最多重试 1 次', () => {
    expect(shouldRetry(0, { code: 'NETWORK_ERROR' })).toBe(true);
    expect(shouldRetry(1, { code: 'NETWORK_ERROR' })).toBe(false);
    expect(shouldRetry(0, new Error('boom'))).toBe(true);
    expect(shouldRetry(1, new Error('boom'))).toBe(false);
  });
});

describe('getRetryDelay', () => {
  it('网络错误使用秒级基数（上限 2 秒）', () => {
    for (let i = 0; i < 30; i++) {
      const delay = getRetryDelay(0, { code: 'NETWORK_ERROR' });
      expect(delay).toBeGreaterThanOrEqual(0);
      expect(delay).toBeLessThanOrEqual(2000);
    }
  });

  it('普通错误基数不超过 1 秒', () => {
    for (let i = 0; i < 30; i++) {
      const delay = getRetryDelay(0, { code: 'INTERNAL_ERROR' });
      expect(delay).toBeGreaterThanOrEqual(0);
      expect(delay).toBeLessThanOrEqual(1000);
    }
  });

  it('full jitter：同一错误的多次采样应有分布（重试脉冲不对齐）', () => {
    const samples = new Set<number>();
    for (let i = 0; i < 50; i++) {
      samples.add(getRetryDelay(0, { code: 'INTERNAL_ERROR' }));
    }
    expect(samples.size).toBeGreaterThan(1);
  });
});
