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
 * 是否正在刷新 Token
 */
let isRefreshing = false;

/**
 * 等待 Token 刷新的请求队列
 */
let refreshSubscribers: Array<(token: string) => void> = [];

/**
 * 订阅 Token 刷新完成事件
 */
function subscribeTokenRefresh(callback: (token: string) => void): void {
  refreshSubscribers.push(callback);
}

/**
 * 通知所有订阅者 Token 已刷新
 */
function onTokenRefreshed(token: string): void {
  refreshSubscribers.forEach((callback) => callback(token));
  refreshSubscribers = [];
}

/**
 * 获取存储的 Access Token
 */
export function getAccessToken(): string | null {
  if (typeof window === "undefined") return null;
  return localStorage.getItem(TOKEN_KEYS.ACCESS_TOKEN);
}

/**
 * 获取存储的 Refresh Token
 */
export function getRefreshToken(): string | null {
  if (typeof window === "undefined") return null;
  return localStorage.getItem(TOKEN_KEYS.REFRESH_TOKEN);
}

/**
 * 保存 Token 到本地存储
 */
export function saveTokens(accessToken: string, refreshToken: string): void {
  if (typeof window === "undefined") return;
  localStorage.setItem(TOKEN_KEYS.ACCESS_TOKEN, accessToken);
  localStorage.setItem(TOKEN_KEYS.REFRESH_TOKEN, refreshToken);
}

/**
 * 清除本地存储的 Token
 */
export function clearTokens(): void {
  if (typeof window === "undefined") return;
  localStorage.removeItem(TOKEN_KEYS.ACCESS_TOKEN);
  localStorage.removeItem(TOKEN_KEYS.REFRESH_TOKEN);
}

/**
 * 创建 axios 实例
 */
const api: AxiosInstance = axios.create({
  baseURL: API_BASE_URL,
  timeout: 15000, // 降低超时时间，提升用户体验
  // 注意：不要在这里设置 Content-Type
  // 当发送 FormData 时，axios 会自动设置正确的 Content-Type: multipart/form-data
  // 如果在这里设置了 application/json，会覆盖 FormData 的自动检测
});

/**
 * 请求拦截器 - 添加 Authorization 头和 Accept-Language 头
 */
api.interceptors.request.use(
  (config: InternalAxiosRequestConfig) => {
    // 添加 Authorization 头
    const token = getAccessToken();
    if (token && config.headers) {
      config.headers.Authorization = `Bearer ${token}`;
    }

    // 从 Locale Store 读取当前语言，设置 Accept-Language 头部（需求 7.5）
    // 使用 getState() 而非 hook，因为这不是 React 组件内部
    const locale = useLocaleStore.getState().locale;
    if (config.headers) {
      config.headers["Accept-Language"] = locale;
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
    const originalRequest = error.config as InternalAxiosRequestConfig & {
      _retry?: boolean;
    };

    const status = error.response?.status;

    // 如果是 401 错误且不是刷新 Token 的请求
    if (
      status === 401 &&
      !originalRequest._retry &&
      !originalRequest.url?.includes("/auth/refresh")
    ) {
      const refreshToken = getRefreshToken();

      // 如果没有 Refresh Token，直接拒绝
      if (!refreshToken) {
        clearTokens();
        if (typeof window !== "undefined") {
          window.dispatchEvent(new CustomEvent("auth:logout"));
        }
        return Promise.reject(error);
      }

      // 如果正在刷新 Token，将请求加入队列等待
      if (isRefreshing) {
        return new Promise((resolve) => {
          subscribeTokenRefresh((token: string) => {
            if (originalRequest.headers) {
              originalRequest.headers.Authorization = `Bearer ${token}`;
            }
            resolve(api(originalRequest));
          });
        });
      }

      // 标记正在刷新 Token
      originalRequest._retry = true;
      isRefreshing = true;

      try {
        const { data } = await axios.post<ApiResponse<RefreshTokenResponse>>(
          `${API_BASE_URL}/auth/refresh`,
          { refreshToken }
        );

        if (data.success && data.data) {
          const { accessToken, refreshToken: newRefreshToken } = data.data;
          saveTokens(accessToken, newRefreshToken);
          onTokenRefreshed(accessToken);

          if (originalRequest.headers) {
            originalRequest.headers.Authorization = `Bearer ${accessToken}`;
          }
          return api(originalRequest);
        }
      } catch (refreshError) {
        clearTokens();
        refreshSubscribers = [];
        if (typeof window !== "undefined") {
          window.dispatchEvent(new CustomEvent("auth:logout"));
        }
        return Promise.reject(refreshError);
      } finally {
        isRefreshing = false;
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
