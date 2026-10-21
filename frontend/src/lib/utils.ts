import { type ClassValue, clsx } from "clsx";
import { twMerge } from "tailwind-merge";

/**
 * 合并 Tailwind CSS 类名
 * 使用 clsx 处理条件类名，使用 tailwind-merge 合并冲突的类名
 * 
 * @param inputs - 类名数组
 * @returns 合并后的类名字符串
 * 
 * @example
 * cn("px-2 py-1", "px-4") // => "py-1 px-4"
 * cn("text-red-500", condition && "text-blue-500") // => 根据条件返回
 */
export function cn(...inputs: ClassValue[]) {
  return twMerge(clsx(inputs));
}

/**
 * 格式化文件大小
 * 
 * @param bytes - 字节数
 * @param decimals - 小数位数，默认 2
 * @returns 格式化后的文件大小字符串
 * 
 * @example
 * formatFileSize(1024) // => "1 KB"
 * formatFileSize(1536, 1) // => "1.5 KB"
 */
export function formatFileSize(bytes: number, decimals: number = 2): string {
  if (bytes === 0) return "0 Bytes";

  const k = 1024;
  const dm = decimals < 0 ? 0 : decimals;
  const sizes = ["Bytes", "KB", "MB", "GB", "TB", "PB", "EB", "ZB", "YB"];

  const i = Math.floor(Math.log(bytes) / Math.log(k));

  return parseFloat((bytes / Math.pow(k, i)).toFixed(dm)) + " " + sizes[i];
}

/**
 * 格式化日期时间
 *
 * @param date - 日期对象或日期字符串
 * @param options - Intl.DateTimeFormat 选项；可额外传 `locale` 覆盖默认 zh-CN
 * @returns 格式化后的日期字符串
 */
export function formatDate(
  date: Date | string,
  options: Intl.DateTimeFormatOptions & { locale?: string } = {
    year: "numeric",
    month: "short",
    day: "numeric",
  }
): string {
  const d = typeof date === "string" ? new Date(date) : date;
  if (Number.isNaN(d.getTime())) return "--";
  const { locale = "zh-CN", ...intlOptions } = options;
  return new Intl.DateTimeFormat(locale, intlOptions).format(d);
}

/**
 * 格式化相对时间
 *
 * @param date - 日期对象或日期字符串
 * @param locale - 语言区域；省略时按中文输出（保持既有调用方行为），
 *                 传入 'en' 等值时输出对应语言的相对时间
 * @returns 相对时间字符串（如 "3 分钟前" / "3 minutes ago"）
 */
export function formatRelativeTime(date: Date | string, locale?: string): string {
  const d = typeof date === "string" ? new Date(date) : date;

  // 畸形日期兜底，避免渲染 Invalid Date
  if (Number.isNaN(d.getTime())) return "--";

  // 传了 locale 就走 Intl 的相对时间格式，避免英文界面出现中文「X 小时前」
  if (locale) {
    const diffMs = d.getTime() - Date.now();
    const absMs = Math.abs(diffMs);
    const rtf = new Intl.RelativeTimeFormat(locale, { numeric: "auto" });
    const MINUTE = 60_000;
    const HOUR = 60 * MINUTE;
    const DAY = 24 * HOUR;

    if (absMs < MINUTE) return rtf.format(Math.round(diffMs / 1000), "second");
    if (absMs < HOUR) return rtf.format(Math.round(diffMs / MINUTE), "minute");
    if (absMs < DAY) return rtf.format(Math.round(diffMs / HOUR), "hour");
    if (absMs < 7 * DAY) return rtf.format(Math.round(diffMs / DAY), "day");

    return formatDate(d, { locale });
  }

  const now = new Date();
  const diff = now.getTime() - d.getTime();

  const seconds = Math.floor(diff / 1000);
  const minutes = Math.floor(seconds / 60);
  const hours = Math.floor(minutes / 60);
  const days = Math.floor(hours / 24);

  if (seconds < 60) return "刚刚";
  if (minutes < 60) return `${minutes} 分钟前`;
  if (hours < 24) return `${hours} 小时前`;
  if (days < 7) return `${days} 天前`;

  return formatDate(d);
}

/**
 * 获取文件扩展名
 * 
 * @param filename - 文件名
 * @returns 文件扩展名（小写，不含点号）
 */
export function getFileExtension(filename: string): string {
  const ext = filename.split(".").pop();
  return ext ? ext.toLowerCase() : "";
}

/**
 * 根据文件扩展名获取文件类型
 * 
 * @param filename - 文件名
 * @returns 文件类型
 */
export function getFileType(
  filename: string
): "image" | "video" | "audio" | "document" | "archive" | "other" {
  const ext = getFileExtension(filename);

  const imageExts = ["jpg", "jpeg", "png", "gif", "webp", "svg", "bmp", "ico"];
  const videoExts = ["mp4", "webm", "mkv", "avi", "mov", "wmv", "flv"];
  const audioExts = ["mp3", "wav", "ogg", "flac", "aac", "m4a"];
  const documentExts = ["pdf", "doc", "docx", "xls", "xlsx", "ppt", "pptx", "txt", "md"];
  const archiveExts = ["zip", "rar", "7z", "tar", "gz", "bz2"];

  if (imageExts.includes(ext)) return "image";
  if (videoExts.includes(ext)) return "video";
  if (audioExts.includes(ext)) return "audio";
  if (documentExts.includes(ext)) return "document";
  if (archiveExts.includes(ext)) return "archive";

  return "other";
}

/**
 * 防抖函数
 * 
 * @param fn - 要防抖的函数
 * @param delay - 延迟时间（毫秒）
 * @returns 防抖后的函数
 */
export function debounce<T extends (...args: unknown[]) => unknown>(
  fn: T,
  delay: number
): (...args: Parameters<T>) => void {
  let timeoutId: ReturnType<typeof setTimeout>;

  return function (...args: Parameters<T>) {
    clearTimeout(timeoutId);
    timeoutId = setTimeout(() => fn(...args), delay);
  };
}

/**
 * 节流函数
 * 
 * @param fn - 要节流的函数
 * @param limit - 时间限制（毫秒）
 * @returns 节流后的函数
 */
export function throttle<T extends (...args: unknown[]) => unknown>(
  fn: T,
  limit: number
): (...args: Parameters<T>) => void {
  let inThrottle: boolean;

  return function (...args: Parameters<T>) {
    if (!inThrottle) {
      fn(...args);
      inThrottle = true;
      setTimeout(() => (inThrottle = false), limit);
    }
  };
}

/**
 * 生成唯一 ID
 * 
 * @returns 唯一 ID 字符串
 */
export function generateId(): string {
  return Math.random().toString(36).substring(2, 15) +
    Math.random().toString(36).substring(2, 15);
}

/**
 * 复制文本到剪贴板
 * 
 * @param text - 要复制的文本
 * @returns Promise<boolean> 是否复制成功
 */
export async function copyToClipboard(text: string): Promise<boolean> {
  try {
    await navigator.clipboard.writeText(text);
    return true;
  } catch {
    return false;
  }
}


// ============================================================================
// 存储大小格式化工具函数
// Requirements: 3.5 - 存储配额设置时，提供滑块和数字输入两种方式，并实时显示换算后的大小
// ============================================================================

/**
 * 存储单位定义
 * 使用二进制单位（1 KB = 1024 B）
 */
const STORAGE_UNITS = ['B', 'KB', 'MB', 'GB', 'TB'] as const;
type StorageUnit = typeof STORAGE_UNITS[number];

/**
 * 单位对应的字节数
 */
const UNIT_BYTES: Record<StorageUnit, number> = {
  B: 1,
  KB: 1024,
  MB: 1024 ** 2,
  GB: 1024 ** 3,
  TB: 1024 ** 4,
};

/**
 * 格式化存储大小
 * 将字节数转换为人类可读格式（B/KB/MB/GB/TB）
 * 
 * @param bytes - 字节数（非负整数）
 * @param decimals - 小数位数，默认 2
 * @returns 格式化后的存储大小字符串
 * 
 * @example
 * formatStorageSize(0) // => "0 B"
 * formatStorageSize(1024) // => "1 KB"
 * formatStorageSize(1536) // => "1.5 KB"
 * formatStorageSize(1073741824) // => "1 GB"
 * formatStorageSize(1099511627776) // => "1 TB"
 */
export function formatStorageSize(bytes: number, decimals: number = 2): string {
  // 处理负数：取绝对值
  const absBytes = Math.abs(bytes);
  
  // 处理 0 的特殊情况
  if (absBytes === 0) {
    return '0 B';
  }
  
  // 确保小数位数非负
  const dm = Math.max(0, decimals);
  
  // 计算合适的单位索引
  // 使用 log1024(bytes) 来确定单位
  const unitIndex = Math.min(
    Math.floor(Math.log(absBytes) / Math.log(1024)),
    STORAGE_UNITS.length - 1
  );
  
  // 计算该单位下的数值
  const value = absBytes / Math.pow(1024, unitIndex);
  
  // 格式化数值，移除不必要的尾随零
  const formattedValue = parseFloat(value.toFixed(dm));
  
  // 返回格式化字符串
  return `${formattedValue} ${STORAGE_UNITS[unitIndex]}`;
}

/**
 * 解析存储大小字符串
 * 将格式化的存储大小字符串解析回字节数
 * 
 * @param formatted - 格式化的存储大小字符串（如 "1 KB", "1.5 GB"）
 * @returns 字节数（非负整数）
 * @throws Error 如果格式无效
 * 
 * @example
 * parseStorageSize("1 KB") // => 1024
 * parseStorageSize("1.5 GB") // => 1610612736
 * parseStorageSize("0 B") // => 0
 * parseStorageSize("1TB") // => 1099511627776（支持无空格格式）
 * parseStorageSize("1 kb") // => 1024（大小写不敏感）
 */
export function parseStorageSize(formatted: string): number {
  // 去除首尾空格
  const trimmed = formatted.trim();
  
  // 处理空字符串
  if (trimmed === '') {
    throw new Error('存储大小字符串不能为空');
  }
  
  // 正则匹配：数字（可带小数）+ 可选空格 + 单位
  // 支持格式：1KB, 1 KB, 1.5 GB, 1.5GB
  const regex = /^(\d+(?:\.\d+)?)\s*(B|KB|MB|GB|TB)$/i;
  const match = trimmed.match(regex);
  
  if (!match) {
    throw new Error(`无效的存储大小格式: "${formatted}"。期望格式如 "1 KB", "1.5 GB"`);
  }
  
  const value = parseFloat(match[1]);
  const unit = match[2].toUpperCase() as StorageUnit;
  
  // 验证单位是否有效
  if (!(unit in UNIT_BYTES)) {
    throw new Error(`无效的存储单位: "${match[2]}"。支持的单位: B, KB, MB, GB, TB`);
  }
  
  // 计算字节数并四舍五入为整数
  const bytes = Math.round(value * UNIT_BYTES[unit]);
  
  return bytes;
}
