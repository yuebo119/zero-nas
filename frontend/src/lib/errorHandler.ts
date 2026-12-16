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
function interpolate(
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
