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
 * API 基础 URL
 */
export const API_BASE_URL =
  process.env.NEXT_PUBLIC_API_URL || "http://localhost:5000/api/v1";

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
