/**
 * 错误处理工具
 * 统一处理 API 错误和显示错误提示
 *
 * 国际化：由于 errorHandler 在非 React 组件上下文中使用，
 * 通过直接导入语言包 JSON 文件 + localeStore 获取当前语言来实现翻译。
 */

import { toast } from "sonner";
import { AxiosError } from "axios";
import { ROUTES } from "./constants";
import { useLocaleStore } from "@/stores/localeStore";
import type { ApiError, ApiResponse } from "./api";

// 导入语言包 JSON 文件（非 React 上下文中使用）
import zhCNErrors from "../../messages/zh-CN/errors.json";
import enErrors from "../../messages/en/errors.json";

/**
 * 错误消息语言包类型
 */
type ErrorMessages = typeof zhCNErrors;

/**
 * 语言包映射
 */
const ERROR_MESSAGES_MAP: Record<string, ErrorMessages> = {
  "zh-CN": zhCNErrors,
  en: enErrors,
};

/**
 * 获取当前语言的错误消息语言包
 * @returns 当前语言对应的错误消息对象
 */
function getErrorMessages(): ErrorMessages {
  const locale = useLocaleStore.getState().locale;
  return ERROR_MESSAGES_MAP[locale] || ERROR_MESSAGES_MAP["zh-CN"];
}

/**
 * 简单的模板插值函数
 * 将 {key} 占位符替换为对应的值
 * @param template - 模板字符串
 * @param variables - 变量映射
 * @returns 插值后的字符串
 */
export function interpolate(
  template: string,
  variables: Record<string, string | number>
): string {
  return template.replace(/\{(\w+)\}/g, (_, key) => {
    return key in variables ? String(variables[key]) : `{${key}}`;
  });
}

/**
 * 根据错误码获取翻译后的错误消息
 * @param code - 错误码
 * @returns 翻译后的错误消息
 */
export function getTranslatedErrorMessage(code: string): string | undefined {
  const messages = getErrorMessages();
  // 错误码是顶层键（如 AUTH_INVALID_CREDENTIALS）
  return (messages as Record<string, unknown>)[code] as string | undefined;
}

/**
 * 根据 HTTP 状态码获取翻译后的错误消息
 * @param status - HTTP 状态码
 * @returns 翻译后的错误消息
 */
function getHttpStatusMessage(status: number): string {
  const messages = getErrorMessages();
  const statusStr = String(status);
  const httpStatus = messages.httpStatus as Record<string, string>;
  if (statusStr in httpStatus) {
    return httpStatus[statusStr];
  }
  return interpolate(httpStatus.unknown, { status });
}

/**
 * 获取错误消息
 * @param error - 错误对象
 * @returns 用户友好的错误消息
 */
export function getErrorMessage(error: unknown): string {
  const messages = getErrorMessages();

  // 处理 API 错误
  if (isApiError(error)) {
    return (
      getTranslatedErrorMessage(error.code) ||
      error.message ||
      messages.defaultError
    );
  }

  // 处理 Axios 错误
  if (isAxiosError(error)) {
    const apiError = error.response?.data?.error;
    if (apiError) {
      return (
        getTranslatedErrorMessage(apiError.code) ||
        apiError.message ||
        messages.defaultError
      );
    }

    // 处理网络错误
    if (error.code === "ERR_NETWORK") {
      return messages.NETWORK_ERROR;
    }

    // 处理超时错误
    if (error.code === "ECONNABORTED") {
      return messages.requestTimeout;
    }

    // 处理 HTTP 状态码错误
    const status = error.response?.status;
    if (status) {
      return getHttpStatusMessage(status);
    }
  }

  // 处理普通 Error 对象
  if (error instanceof Error) {
    return error.message || messages.defaultError;
  }

  // 处理字符串错误
  if (typeof error === "string") {
    return error;
  }

  return messages.defaultError;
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

  // 生产环境：上报错误到后端审计日志
  reportErrorToBackend({
    type: "react_error_boundary",
    message: error.message,
    stack: error.stack,
    componentStack: errorInfo?.componentStack,
  });
}

/**
 * 错误上报载荷
 */
interface ErrorReport {
  type: "react_error_boundary" | "unhandled_rejection" | "global_error" | "api_error";
  message: string;
  stack?: string;
  componentStack?: string;
  url?: string;
  extra?: Record<string, unknown>;
}

/**
 * 错误上报队列（防止高频重复上报）
 */
const _reportedErrors = new Set<string>();
const MAX_REPORTED_CACHE = 100;
const REPORT_DEBOUNCE_MS = 5000;

/**
 * 将前端错误上报到后端
 * 特性：去重（相同错误 5s 内不重复上报）、静默失败、限制队列大小
 */
function reportErrorToBackend(report: ErrorReport): void {
  if (typeof window === "undefined") return;

  const fingerprint = `${report.type}:${report.message}`;
  if (_reportedErrors.has(fingerprint)) return;

  _reportedErrors.add(fingerprint);
  if (_reportedErrors.size > MAX_REPORTED_CACHE) {
    const first = _reportedErrors.values().next().value;
    if (first) _reportedErrors.delete(first);
  }
  setTimeout(() => _reportedErrors.delete(fingerprint), REPORT_DEBOUNCE_MS);

  const payload = {
    ...report,
    url: window.location.href,
    userAgent: navigator.userAgent,
    timestamp: new Date().toISOString(),
  };

  // 使用 sendBeacon 确保页面卸载时也能发送
  const blob = new Blob([JSON.stringify(payload)], { type: "application/json" });
  const sent = navigator.sendBeacon?.("/api/v1/system/client-errors", blob);

  // sendBeacon 不可用或失败时，降级为 fetch
  if (!sent) {
    fetch("/api/v1/system/client-errors", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(payload),
      keepalive: true,
    }).catch(() => {
      // 静默失败 — 错误上报本身不应产生用户可见错误
    });
  }
}

/**
 * 注册全局错误监听器
 * 在应用入口调用一次即可
 */
export function initGlobalErrorTracking(): void {
  if (typeof window === "undefined") return;

  // 捕获未处理的 Promise rejection
  window.addEventListener("unhandledrejection", (event) => {
    const error = event.reason;
    reportErrorToBackend({
      type: "unhandled_rejection",
      message: error instanceof Error ? error.message : String(error),
      stack: error instanceof Error ? error.stack : undefined,
    });
  });

  // 捕获全局 JS 错误
  window.addEventListener("error", (event) => {
    reportErrorToBackend({
      type: "global_error",
      message: event.message,
      stack: event.error?.stack,
      extra: {
        filename: event.filename,
        lineno: event.lineno,
        colno: event.colno,
      },
    });
  });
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
