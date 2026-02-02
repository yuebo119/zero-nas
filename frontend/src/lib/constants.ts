/**
 * 应用常量定义
 */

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
 * 错误码消息映射
 */
export const ERROR_MESSAGES: Record<string, string> = {
  AUTH_INVALID_CREDENTIALS: "用户名或密码错误",
  AUTH_TOKEN_EXPIRED: "登录已过期，请重新登录",
  AUTH_ACCOUNT_LOCKED: "账号已被锁定，请稍后再试",
  AUTH_USERNAME_EXISTS: "用户名已存在",
  AUTH_EMAIL_EXISTS: "邮箱已被注册",
  AUTH_WEAK_PASSWORD: "密码强度不足",
  FILE_NOT_FOUND: "文件不存在",
  FILE_TOO_LARGE: "文件大小超过限制",
  FILE_TYPE_NOT_ALLOWED: "不支持的文件类型",
  STORAGE_QUOTA_EXCEEDED: "存储空间不足",
  PERMISSION_DENIED: "没有权限执行此操作",
  PATH_TRAVERSAL_DETECTED: "检测到非法路径访问",
  SHARE_LINK_EXPIRED: "分享链接已过期",
  SHARE_PASSWORD_REQUIRED: "需要输入访问密码",
  SHARE_MAX_DOWNLOADS: "已达最大下载次数",
  NETWORK_ERROR: "网络连接失败，请检查网络",
  INTERNAL_ERROR: "服务器内部错误",
};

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
} as const;
