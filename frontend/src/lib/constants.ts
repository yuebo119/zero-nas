/**
 * 应用常量定义
 */

import { useLocaleStore } from "@/stores/localeStore";

// 导入语言包 JSON 文件（非 React 上下文中使用）
import zhCNErrors from "../../messages/zh-CN/errors.json";
import enErrors from "../../messages/en/errors.json";

/**
 * 错误消息语言包映射
 */
const ERROR_MESSAGES_MAP: Record<string, Record<string, string>> = {
  "zh-CN": zhCNErrors as unknown as Record<string, string>,
  en: enErrors as unknown as Record<string, string>,
};

/**
 * API 基础 URL。
 * 默认相对路径：浏览器与 API 同源，由 Next rewrites 转发到后端。
 * 这样 Docker/LAN 部署不需要把服务端主机名烘进客户端 bundle。
 */
export const API_BASE_URL =
  process.env.NEXT_PUBLIC_API_URL || "/api/v1";

/**
 * API 源站（用于 SignalR：Hub 不在 /api/v1 下）。
 * 优先级：显式 NEXT_PUBLIC_API_ORIGIN > 绝对 API_BASE_URL 的 origin >
 * 开发环境 localhost:5000 > 生产环境同主机 5000 端口（compose 默认发布该端口）。
 * 反向代理部署通过 NEXT_PUBLIC_API_ORIGIN 覆盖。
 */
export function getApiOrigin(): string {
  const explicit = process.env.NEXT_PUBLIC_API_ORIGIN;
  if (explicit) {
    return explicit.replace(/\/$/, "");
  }

  const api = process.env.NEXT_PUBLIC_API_URL;
  if (api && /^https?:\/\//i.test(api)) {
    try {
      return new URL(api).origin;
    } catch {
      // 落回默认值
    }
  }

  if (typeof window === "undefined") {
    return "";
  }

  if (process.env.NODE_ENV === "development") {
    return "http://localhost:5000";
  }

  return `${window.location.protocol}//${window.location.hostname}:5000`;
}

/**
 * 构造 Hub URL（路径形如 /hubs/notification）。
 * 不能用 API_BASE_URL 拼接：后者含 /api/v1，会拼出 /api/v1/hubs/... 404。
 */
export function getHubUrl(path: string): string {
  return `${getApiOrigin()}${path}`;
}

/**
 * 应用名称
 */
export const APP_NAME = "Nexus NAS";

/**
 * 应用版本
 */
export const APP_VERSION = "0.1.0";

/**
 * 默认分页大小
 */
export const DEFAULT_PAGE_SIZE = 20;

/**
 * 最大文件上传大小（100MB）
 */
export const MAX_FILE_SIZE = 100 * 1024 * 1024;

/**
 * 分片上传阈值（10MB）
 */
export const CHUNK_UPLOAD_THRESHOLD = 10 * 1024 * 1024;

/**
 * 分片大小（5MB）
 */
export const CHUNK_SIZE = 5 * 1024 * 1024;

/**
 * Token 存储键名
 */
export const TOKEN_KEYS = {
  ACCESS_TOKEN: "nexus_access_token",
  REFRESH_TOKEN: "nexus_refresh_token",
} as const;

/**
 * 主题存储键名
 */
export const THEME_STORAGE_KEY = "nexus_theme";

/**
 * 颜色模式存储键名
 */
export const COLOR_MODE_STORAGE_KEY = "nexus_color_mode";

/**
 * 支持的图片格式
 */
export const SUPPORTED_IMAGE_FORMATS = [
  "image/jpeg",
  "image/png",
  "image/gif",
  "image/webp",
  "image/svg+xml",
  "image/bmp",
];

/**
 * 支持的视频格式
 */
export const SUPPORTED_VIDEO_FORMATS = [
  "video/mp4",
  "video/webm",
  "video/ogg",
  "video/quicktime",
];

/**
 * 支持的音频格式
 */
export const SUPPORTED_AUDIO_FORMATS = [
  "audio/mpeg",
  "audio/wav",
  "audio/ogg",
  "audio/flac",
  "audio/aac",
];

/**
 * 文件图标映射
 */
export const FILE_ICONS: Record<string, string> = {
  // 图片
  jpg: "🖼️",
  jpeg: "🖼️",
  png: "🖼️",
  gif: "🖼️",
  webp: "🖼️",
  svg: "🖼️",
  // 视频
  mp4: "🎬",
  webm: "🎬",
  mkv: "🎬",
  avi: "🎬",
  mov: "🎬",
  // 音频
  mp3: "🎵",
  wav: "🎵",
  ogg: "🎵",
  flac: "🎵",
  // 文档
  pdf: "📄",
  doc: "📝",
  docx: "📝",
  xls: "📊",
  xlsx: "📊",
  ppt: "📽️",
  pptx: "📽️",
  txt: "📃",
  md: "📃",
  // 压缩包
  zip: "📦",
  rar: "📦",
  "7z": "📦",
  tar: "📦",
  gz: "📦",
  // 代码
  js: "💻",
  ts: "💻",
  jsx: "💻",
  tsx: "💻",
  html: "🌐",
  css: "🎨",
  json: "📋",
  // 默认
  default: "📄",
  folder: "📁",
};

/**
 * 错误码消息映射（国际化）
 * 根据当前语言动态返回对应的错误消息
 * 使用 Proxy 实现惰性求值，每次访问时从当前 locale 的语言包中获取翻译
 */
export const ERROR_MESSAGES: Record<string, string> = new Proxy(
  {} as Record<string, string>,
  {
    get(_target, prop: string) {
      const locale = useLocaleStore.getState().locale;
      const messages = ERROR_MESSAGES_MAP[locale] || ERROR_MESSAGES_MAP["zh-CN"];
      return messages[prop] ?? prop;
    },
    has(_target, prop: string) {
      const locale = useLocaleStore.getState().locale;
      const messages = ERROR_MESSAGES_MAP[locale] || ERROR_MESSAGES_MAP["zh-CN"];
      return prop in messages;
    },
  }
);

/**
 * 路由路径
 */
export const ROUTES = {
  HOME: "/",
  LOGIN: "/login",
  REGISTER: "/register",
  DASHBOARD: "/dashboard",  // 仪表盘页面
  FILES: "/files",
  MEDIA: "/media",
  AI_ALBUM: "/ai-album",
  STORAGE: "/storage",
  DOCKER: "/docker",
  DOWNLOAD: "/download",
  BACKUP: "/backup",
  USERS: "/users",
  AUDIT: "/audit",
  SECURITY: "/security",
  SETTINGS: "/settings",
  HEALTH: "/health",
  SCHEDULER: "/scheduler",
} as const;
