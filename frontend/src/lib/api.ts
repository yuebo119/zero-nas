/**
 * API 客户端配置
 * 基于 axios 实现，支持 Token 自动刷新和统一错误处理
 */

import axios, {
  AxiosError,
  AxiosInstance,
  InternalAxiosRequestConfig,
} from "axios";
import { API_BASE_URL, TOKEN_KEYS } from "./constants";
import { useLocaleStore } from "@/stores/localeStore";

// 导入语言包 JSON 文件（非 React 上下文中使用）
import zhCNErrors from "../../messages/zh-CN/errors.json";
import enErrors from "../../messages/en/errors.json";

/**
 * 获取当前语言的错误消息
 */
function getLocalizedErrorMessage(key: 'defaultError' | 'requestFailed' | 'uploadFailed'): string {
  const locale = useLocaleStore.getState().locale;
  const messages = locale === 'en' ? enErrors : zhCNErrors;
  return messages[key];
}

/**
 * API 响应基础结构
 */
export interface ApiResponse<T> {
  /** 是否成功 */
  success: boolean;
  /** 响应数据 */
  data?: T;
  /** 响应消息 */
  message?: string;
  /** 错误信息 */
  error?: ApiError;
  /** 时间戳 */
  timestamp: string;
}

/**
 * API 错误结构
 */
export interface ApiError {
  /** 错误码 */
  code: string;
  /** 错误消息 */
  message: string;
  /** 错误详情 */
  details?: unknown;
}

/**
 * Token 刷新响应
 */
interface RefreshTokenResponse {
  accessToken: string;
  refreshToken: string;
  expiresIn: number;
}

/**
 * 网络重试配置
 * 仅对幂等 GET 请求自动重试，避免网络瞬断导致用户体验下降
 */
const RETRY_CONFIG = {
  maxRetries: 2,
  baseDelayMs: 1000,
  retryableStatuses: new Set([502, 503, 504]),
};

/**
 * 判断请求是否可以重试
 */
function isRetryable(error: AxiosError): boolean {
  const method = error.config?.method?.toUpperCase();
  if (method !== 'GET') return false;

  // 网络错误（无响应）
  if (!error.response) return true;

  // 服务器瞭时不可用
  return RETRY_CONFIG.retryableStatuses.has(error.response.status);
}

/**
 * 延迟指定毫秒数
 */
function delay(ms: number): Promise<void> {
  return new Promise(resolve => setTimeout(resolve, ms));
}

/**
 * 全局刷新单飞。拦截器、认证 Hook 与不同标签页的定时器必须复用同一 Promise，
 * 否则并发携带同一个 Refresh Token 会触发后端家族撤销。
 */
let refreshPromise: Promise<RefreshTokenResponse> | null = null;

/**
 * 刷新 Cookie 会话。失败时统一清理并广播登出事件。
 */
export function refreshAuthTokens(): Promise<RefreshTokenResponse> {
  if (refreshPromise) return refreshPromise;

  const request = () => axios.post<ApiResponse<RefreshTokenResponse>>(
    `${API_BASE_URL}/auth/refresh`,
    {},
    { withCredentials: true }
  );
  // 跨标签页串行化：第一个标签页更新 Cookie 后，后续标签页在锁内使用新 Cookie。
  const supportsLocks = typeof navigator !== 'undefined' && 'locks' in navigator;
  const refreshRequest = supportsLocks
    ? navigator.locks.request('nexus-auth-refresh', request)
    : request();

  refreshPromise = refreshRequest.then(({ data }) => {
    if (!data.success || !data.data) {
      throw new Error('Token 刷新失败');
    }
    saveTokens(data.data.accessToken, data.data.refreshToken);
    onTokenRefreshed(data.data.accessToken);
    return data.data;
  }).catch((error) => {
    clearTokens();
    onTokenRefreshFailed(error);
    if (typeof window !== "undefined") {
      window.dispatchEvent(new CustomEvent("auth:logout"));
    }
    throw error;
  }).finally(() => {
    refreshPromise = null;
  });

  return refreshPromise;
}

/**
 * 等待 Token 刷新的请求队列
 * 刷新失败时必须逐个 reject：旧实现只清空数组，队列里的 Promise 永不 settle，
 * 认证检查（/users/me）会永久悬挂，页面一直转圈。
 */
interface RefreshWaiter {
  resolve: () => void;
  reject: (reason: unknown) => void;
}

let refreshSubscribers: RefreshWaiter[] = [];

/**
 * 订阅 Token 刷新完成事件
 */
function subscribeTokenRefresh(resolve: () => void, reject: (reason: unknown) => void): void {
  refreshSubscribers.push({ resolve, reject });
}

/**
 * 通知所有订阅者 Token 已刷新
 */
function onTokenRefreshed(_token: string): void {
  const waiters = refreshSubscribers;
  refreshSubscribers = [];
  waiters.forEach((waiter) => waiter.resolve());
}

/**
 * 通知所有订阅者刷新失败
 */
function onTokenRefreshFailed(reason: unknown): void {
  const waiters = refreshSubscribers;
  refreshSubscribers = [];
  waiters.forEach((waiter) => waiter.reject(reason));
}

/**
 * @deprecated Cookie 模式下不再使用 localStorage 存储 Token
 */
export function getAccessToken(): string | null {
  return null;
}

/**
 * @deprecated Cookie 模式下不再使用 localStorage 存储 Token
 */
export function getRefreshToken(): string | null {
  return null;
}

/**
 * @deprecated Cookie 模式下 Token 由 httpOnly Cookie 管理，此函数为空操作
 */
export function saveTokens(_accessToken: string, _refreshToken: string): void {
  // Cookie 模式：Token 由后端 Set-Cookie 管理，前端不存储
}

/**
 * 清除本地存储的旧 Token（迁移期间清理残留）
 */
export function clearTokens(): void {
  if (typeof window === "undefined") return;
  localStorage.removeItem(TOKEN_KEYS.ACCESS_TOKEN);
  localStorage.removeItem(TOKEN_KEYS.REFRESH_TOKEN);
}

/**
 * 从 Cookie 读取 CSRF Token
 */
function getCsrfToken(): string | null {
  if (typeof document === 'undefined') return null;
  const match = document.cookie.match(/(?:^|;\s*)nexus_csrf_token=([^;]*)/);
  return match ? decodeURIComponent(match[1]) : null;
}

/**
 * 创建 axios 实例
 * withCredentials: true 确保 Cookie 自动发送
 */
const api: AxiosInstance = axios.create({
  baseURL: API_BASE_URL,
  timeout: 15000,
  withCredentials: true,
});

/**
 * 请求拦截器 - 添加 CSRF Token、Accept-Language 头、Authorization 头（向后兼容）
 */
api.interceptors.request.use(
  (config: InternalAxiosRequestConfig) => {
    if (config.headers) {
      // CSRF Double Submit: 将 Cookie 中的 CSRF Token 放入请求头
      const csrfToken = getCsrfToken();
      if (csrfToken) {
        config.headers['X-CSRF-Token'] = csrfToken;
      }

      // 从 Locale Store 读取当前语言，设置 Accept-Language 头部
      const locale = useLocaleStore.getState().locale;
      config.headers['Accept-Language'] = locale;
    }

    return config;
  },
  (error: AxiosError) => {
    return Promise.reject(error);
  }
);

/**
 * 将 HTTP 错误状态码转换为用户友好的错误对象
 */
function createHttpError(status: number, serverError?: ApiError): ApiError {
  if (serverError) {
    return serverError;
  }

  const locale = useLocaleStore.getState().locale;
  const isEn = locale === 'en';

  switch (status) {
    case 400:
      return { code: 'BAD_REQUEST', message: isEn ? 'Invalid request' : '请求参数错误' };
    case 403:
      return { code: 'FORBIDDEN', message: isEn ? 'Access denied' : '没有权限执行此操作' };
    case 404:
      return { code: 'NOT_FOUND', message: isEn ? 'Resource not found' : '请求的资源不存在' };
    case 409:
      return { code: 'CONFLICT', message: isEn ? 'Resource conflict' : '资源冲突' };
    case 413:
      return { code: 'PAYLOAD_TOO_LARGE', message: isEn ? 'File too large' : '文件过大' };
    case 429:
      return { code: 'TOO_MANY_REQUESTS', message: isEn ? 'Too many requests, please try later' : '请求过于频繁，请稍后再试' };
    case 500:
      return { code: 'INTERNAL_ERROR', message: isEn ? 'Server error, please try later' : '服务器内部错误，请稍后再试' };
    case 502:
    case 503:
    case 504:
      return { code: 'SERVICE_UNAVAILABLE', message: isEn ? 'Service temporarily unavailable' : '服务暂时不可用，请稍后再试' };
    default:
      return { code: 'UNKNOWN_ERROR', message: isEn ? `Request failed (${status})` : `请求失败 (${status})` };
  }
}

/**
 * 响应拦截器 - 处理 Token 刷新和统一错误处理
 */
api.interceptors.response.use(
  (response) => response,
  async (error: AxiosError<ApiResponse<unknown>>) => {
    // 暂停/取消是调用方主动控制的生命周期，不能改写成 NETWORK_ERROR。
    if (axios.isCancel(error)) {
      return Promise.reject(error);
    }

    const originalRequest = error.config as InternalAxiosRequestConfig & {
      _retry?: boolean;
    };

    const status = error.response?.status;

    // 如果是 401 错误，且不是「认证入口」请求
    // /auth/login、/auth/register 的 401 是业务结果（密码错误、需要 2FA 验证码），
    // 不是 token 过期：绝不能触发刷新流程，否则会被 refresh 失败覆盖成通用错误，
    // 登录页拿不到 AUTH_2FA_REQUIRED / AUTH_INVALID_CREDENTIALS。
    const isAuthEntry = /\/auth\/(login|register|refresh)(?:$|\?)/.test(originalRequest.url ?? "");
    if (
      status === 401 &&
      !originalRequest._retry &&
      !isAuthEntry
    ) {
      // 如果正在刷新 Token，将请求加入队列等待
      if (refreshPromise) {
        return new Promise((resolve, reject) => {
          subscribeTokenRefresh(() => {
            resolve(api(originalRequest));
          }, reject);
        });
      }

      originalRequest._retry = true;
      try {
        await refreshAuthTokens();
        return api(originalRequest);
      } catch (refreshError) {
        return Promise.reject(refreshError);
      }
    }

    // 自动重试：幂等 GET 请求在网络错误/超时/502-504 时自动重试
    if (isRetryable(error) && originalRequest) {
      const retryCount = (originalRequest as unknown as { _retryCount?: number })._retryCount ?? 0;
      if (retryCount < RETRY_CONFIG.maxRetries) {
        (originalRequest as unknown as { _retryCount: number })._retryCount = retryCount + 1;
        const delayMs = RETRY_CONFIG.baseDelayMs * Math.pow(2, retryCount);
        await delay(delayMs);
        return api(originalRequest);
      }
    }

    // 统一错误处理：将 AxiosError 转换为标准 ApiError 再抛出
    if (status) {
      const serverError = error.response?.data?.error;
      const apiError = createHttpError(status, serverError);
      return Promise.reject(apiError);
    }

    // 网络错误或超时（无 status）
    if (error.code === 'ECONNABORTED' || error.message?.includes('timeout')) {
      const isEn = useLocaleStore.getState().locale === 'en';
      return Promise.reject({
        code: 'TIMEOUT',
        message: isEn ? 'Request timeout, please try later' : '请求超时，请稍后再试',
      } as ApiError);
    }

    // 无网络
    if (!error.response) {
      const isEn = useLocaleStore.getState().locale === 'en';
      return Promise.reject({
        code: 'NETWORK_ERROR',
        message: isEn ? 'Network error, please check your connection' : '网络连接失败，请检查网络',
      } as ApiError);
    }

    return Promise.reject(error);
  }
);

export { api };

/**
 * 封装 GET 请求
 */
export async function get<T>(
  url: string,
  params?: Record<string, unknown>
): Promise<T> {
  const response = await api.get<ApiResponse<T>>(url, { params });
  if (response.data.success && response.data.data !== undefined) {
    return response.data.data;
  }
  throw response.data.error || new Error(getLocalizedErrorMessage('requestFailed'));
}

/**
 * 封装 POST 请求
 */
export async function post<T>(
  url: string,
  data?: unknown
): Promise<T> {
  const response = await api.post<ApiResponse<T>>(url, data);
  if (response.data.success && response.data.data !== undefined) {
    return response.data.data;
  }
  throw response.data.error || new Error(getLocalizedErrorMessage('requestFailed'));
}

/**
 * 封装 PUT 请求
 */
export async function put<T>(
  url: string,
  data?: unknown
): Promise<T> {
  const response = await api.put<ApiResponse<T>>(url, data);
  if (response.data.success && response.data.data !== undefined) {
    return response.data.data;
  }
  throw response.data.error || new Error(getLocalizedErrorMessage('requestFailed'));
}

/**
 * 封装 DELETE 请求
 */
export async function del<T = void>(
  url: string,
  params?: Record<string, unknown>
): Promise<T> {
  const response = await api.delete<ApiResponse<T>>(url, { params });
  if (response.data.success) {
    return response.data.data as T;
  }
  throw response.data.error || new Error(getLocalizedErrorMessage('requestFailed'));
}

/**
 * 文件上传请求
 */
export async function uploadFile<T>(
  url: string,
  file: File,
  onProgress?: (percent: number) => void
): Promise<T> {
  const formData = new FormData();
  formData.append("file", file);

  const response = await api.post<ApiResponse<T>>(url, formData, {
    onUploadProgress: (progressEvent) => {
      if (progressEvent.total && onProgress) {
        const percent = Math.round(
          (progressEvent.loaded * 100) / progressEvent.total
        );
        onProgress(percent);
      }
    },
  });

  if (response.data.success && response.data.data !== undefined) {
    return response.data.data;
  }
  throw response.data.error || new Error(getLocalizedErrorMessage('uploadFailed'));
}
