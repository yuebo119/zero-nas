/**
 * 错误处理工具
 * 统一处理 API 错误和显示错误提示
 */

import { toast } from "sonner";
import { AxiosError } from "axios";
import { ERROR_MESSAGES, ROUTES } from "./constants";
import type { ApiError, ApiResponse } from "./api";

/**
 * 获取错误消息
 * @param error - 错误对象
 * @returns 用户友好的错误消息
 */
export function getErrorMessage(error: unknown): string {
  // 处理 API 错误
  if (isApiError(error)) {
    return ERROR_MESSAGES[error.code] || error.message || "操作失败";
  }

  // 处理 Axios 错误
  if (isAxiosError(error)) {
    const apiError = error.response?.data?.error;
    if (apiError) {
      return ERROR_MESSAGES[apiError.code] || apiError.message || "操作失败";
    }

    // 处理网络错误
    if (error.code === "ERR_NETWORK") {
      return ERROR_MESSAGES.NETWORK_ERROR;
    }

    // 处理超时错误
    if (error.code === "ECONNABORTED") {
      return "请求超时，请稍后重试";
    }

    // 处理 HTTP 状态码错误
    const status = error.response?.status;
    if (status) {
      switch (status) {
        case 400:
          return "请求参数错误";
        case 401:
          return "未授权访问，请重新登录";
        case 403:
          return "没有权限执行此操作";
        case 404:
          return "请求的资源不存在";
        case 500:
          return "服务器内部错误";
        case 502:
          return "网关错误";
        case 503:
          return "服务暂时不可用";
        default:
          return `请求失败 (${status})`;
      }
    }
  }

  // 处理普通 Error 对象
  if (error instanceof Error) {
    return error.message || "操作失败";
  }

  // 处理字符串错误
  if (typeof error === "string") {
    return error;
  }

  return "操作失败";
}

/**
 * 处理 API 错误
 * 显示错误提示并处理特殊情况（如 Token 过期）
 * @param error - 错误对象
 */
export function handleApiError(error: unknown): void {
  const message = getErrorMessage(error);
  toast.error(message);

  // 处理 Token 过期 - 跳转到登录页
  if (isApiError(error) && error.code === "AUTH_TOKEN_EXPIRED") {
    redirectToLogin();
  }

  // 处理 Axios 401 错误
  if (isAxiosError(error) && error.response?.status === 401) {
    const apiError = error.response?.data?.error;
    if (apiError?.code === "AUTH_TOKEN_EXPIRED") {
      redirectToLogin();
    }
  }
}

/**
 * 显示成功提示
 * @param message - 成功消息
 */
export function showSuccess(message: string): void {
  toast.success(message);
}

/**
 * 显示警告提示
 * @param message - 警告消息
 */
export function showWarning(message: string): void {
  toast.warning(message);
}

/**
 * 显示信息提示
 * @param message - 信息消息
 */
export function showInfo(message: string): void {
  toast.info(message);
}

/**
 * 显示加载提示
 * @param message - 加载消息
 * @returns 关闭加载提示的函数
 */
export function showLoading(message: string): string | number {
  return toast.loading(message);
}

/**
 * 关闭指定的提示
 * @param toastId - 提示 ID
 */
export function dismissToast(toastId: string | number): void {
  toast.dismiss(toastId);
}

/**
 * 跳转到登录页
 */
function redirectToLogin(): void {
  if (typeof window !== "undefined") {
    // 保存当前路径，登录后可以跳转回来
    const currentPath = window.location.pathname;
    if (currentPath !== ROUTES.LOGIN && currentPath !== ROUTES.REGISTER) {
      sessionStorage.setItem("redirectAfterLogin", currentPath);
    }
    window.location.href = ROUTES.LOGIN;
  }
}

/**
 * 类型守卫：判断是否为 ApiError
 */
function isApiError(error: unknown): error is ApiError {
  return (
    typeof error === "object" &&
    error !== null &&
    "code" in error &&
    "message" in error
  );
}

/**
 * 类型守卫：判断是否为 AxiosError
 */
function isAxiosError(
  error: unknown
): error is AxiosError<ApiResponse<unknown>> {
  return (
    typeof error === "object" &&
    error !== null &&
    "isAxiosError" in error &&
    (error as AxiosError).isAxiosError === true
  );
}

/**
 * 错误边界处理函数
 * 用于 React 错误边界组件
 * @param error - 错误对象
 * @param errorInfo - 错误信息
 */
export function logErrorToService(
  error: Error,
  errorInfo?: { componentStack?: string }
): void {
  // 在开发环境下打印错误
  if (process.env.NODE_ENV === "development") {
    console.error("Error:", error);
    if (errorInfo?.componentStack) {
      console.error("Component Stack:", errorInfo.componentStack);
    }
  }

  // TODO: 在生产环境下，可以将错误发送到错误追踪服务
  // 例如 Sentry、LogRocket 等
}

/**
 * 创建带重试功能的异步函数
 * @param fn - 要执行的异步函数
 * @param maxRetries - 最大重试次数
 * @param delay - 重试延迟（毫秒）
 * @returns 带重试功能的异步函数
 */
export function withRetry<T>(
  fn: () => Promise<T>,
  maxRetries: number = 3,
  delay: number = 1000
): () => Promise<T> {
  return async () => {
    let lastError: unknown;
    for (let i = 0; i < maxRetries; i++) {
      try {
        return await fn();
      } catch (error) {
        lastError = error;
        // 如果是认证错误，不重试
        if (isAxiosError(error) && error.response?.status === 401) {
          throw error;
        }
        // 等待后重试
        if (i < maxRetries - 1) {
          await new Promise((resolve) => setTimeout(resolve, delay * (i + 1)));
        }
      }
    }
    throw lastError;
  };
}
