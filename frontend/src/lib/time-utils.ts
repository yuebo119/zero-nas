/**
 * 全局时间格式化工具
 * 统一项目所有时间显示，基于系统设置的时区和格式
 */

/**
 * 时间格式化选项
 */
export interface FormatDateTimeOptions {
  /** IANA 时区标识符，默认使用浏览器时区 */
  timeZone?: string;
  /** 时间格式：24h 或 12h */
  timeFormat?: '24h' | '12h';
  /** 是否显示日期 */
  showDate?: boolean;
  /** 是否显示时间 */
  showTime?: boolean;
  /** 是否显示秒 */
  showSeconds?: boolean;
  /** 日期格式风格 */
  dateStyle?: 'full' | 'long' | 'medium' | 'short';
}

/**
 * 默认时区配置
 */
const DEFAULT_TIMEZONE = 'Asia/Shanghai';
const DEFAULT_TIME_FORMAT = '24h';

/**
 * 格式化日期时间（统一入口）
 *
 * @param dateInput - ISO 字符串、Date 对象或时间戳
 * @param options - 格式化选项
 * @param locale - 显示语言，默认 zh-CN
 * @returns 格式化后的时间字符串
 *
 * @example
 * formatDateTime('2026-02-24T03:37:37Z')
 * // => "2026/02/24 11:37:37"
 *
 * formatDateTime('2026-02-24T03:37:37Z', { showDate: false })
 * // => "11:37:37"
 *
 * formatDateTime('2026-02-24T03:37:37Z', { timeFormat: '12h' })
 * // => "2026/02/24 11:37:37 AM"
 */
export function formatDateTime(
  dateInput: string | Date | number | null | undefined,
  options: FormatDateTimeOptions = {},
  locale = 'zh-CN',
): string {
  if (!dateInput) return '-';

  try {
    const date = typeof dateInput === 'string' || typeof dateInput === 'number'
      ? new Date(dateInput)
      : dateInput;

    if (isNaN(date.getTime())) return '-';

    const {
      timeZone = DEFAULT_TIMEZONE,
      timeFormat = DEFAULT_TIME_FORMAT,
      showDate = true,
      showTime = true,
      showSeconds = false,
      dateStyle,
    } = options;

    const hour12 = timeFormat === '12h';

    // 如果指定了 dateStyle，使用简化模式
    if (dateStyle && !showTime) {
      return date.toLocaleDateString(locale, { timeZone, dateStyle });
    }

    const parts: Intl.DateTimeFormatOptions = { timeZone };

    if (showDate) {
      parts.year = 'numeric';
      parts.month = '2-digit';
      parts.day = '2-digit';
    }

    if (showTime) {
      parts.hour = '2-digit';
      parts.minute = '2-digit';
      parts.hour12 = hour12;
      if (showSeconds) {
        parts.second = '2-digit';
      }
    }

    return date.toLocaleString(locale, parts);
  } catch {
    return '-';
  }
}

/**
 * 格式化为仅日期
 */
export function formatDate(
  dateInput: string | Date | number | null | undefined,
  options: Pick<FormatDateTimeOptions, 'timeZone'> = {},
  locale = 'zh-CN',
): string {
  return formatDateTime(dateInput, { ...options, showTime: false }, locale);
}

/**
 * 格式化为仅时间
 */
export function formatTime(
  dateInput: string | Date | number | null | undefined,
  options: Pick<FormatDateTimeOptions, 'timeZone' | 'timeFormat' | 'showSeconds'> = {},
  locale = 'zh-CN',
): string {
  return formatDateTime(dateInput, { ...options, showDate: false }, locale);
}

/**
 * 格式化为相对时间（如 "5 分钟前"）
 */
export function formatRelativeTime(
  dateInput: string | Date | number | null | undefined,
  locale = 'zh-CN',
): string {
  if (!dateInput) return '-';

  try {
    const date = typeof dateInput === 'string' || typeof dateInput === 'number'
      ? new Date(dateInput)
      : dateInput;

    if (isNaN(date.getTime())) return '-';

    const now = Date.now();
    const diffMs = now - date.getTime();
    const diffSec = Math.floor(diffMs / 1000);
    const diffMin = Math.floor(diffSec / 60);
    const diffHour = Math.floor(diffMin / 60);
    const diffDay = Math.floor(diffHour / 24);

    const isZh = locale.startsWith('zh');

    if (diffSec < 60) return isZh ? '刚刚' : 'just now';
    if (diffMin < 60) return isZh ? `${diffMin} 分钟前` : `${diffMin}m ago`;
    if (diffHour < 24) return isZh ? `${diffHour} 小时前` : `${diffHour}h ago`;
    if (diffDay < 7) return isZh ? `${diffDay} 天前` : `${diffDay}d ago`;
    if (diffDay < 30) {
      const weeks = Math.floor(diffDay / 7);
      return isZh ? `${weeks} 周前` : `${weeks}w ago`;
    }

    // 超过 30 天显示完整日期
    return formatDate(date, {}, locale);
  } catch {
    return '-';
  }
}

/**
 * 格式化日期时间带相对时间提示
 * 适用于表格等需要完整时间但也想显示相对时间的场景
 *
 * @returns { formatted: 完整时间, relative: 相对时间 }
 */
export function formatDateTimeWithRelative(
  dateInput: string | Date | number | null | undefined,
  options: FormatDateTimeOptions = {},
  locale = 'zh-CN',
): { formatted: string; relative: string } {
  return {
    formatted: formatDateTime(dateInput, options, locale),
    relative: formatRelativeTime(dateInput, locale),
  };
}
