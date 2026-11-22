/**
 * 国际化工具函数库
 *
 * 提供语言解析、Accept-Language 头部解析、文件大小格式化、
 * 变量插值等国际化相关的纯函数工具。
 * 这些函数独立于 next-intl 框架，可用于单元测试和属性测试。
 */

/**
 * Accept-Language 头部中单个语言条目的解析结果
 */
export interface AcceptLanguageEntry {
  /** 语言标识符，如 'zh-CN'、'en'、'en-US' */
  locale: string;
  /** 质量因子（q 值），范围 0-1，默认为 1 */
  quality: number;
}

/**
 * 解析 HTTP Accept-Language 头部字符串
 *
 * 将 Accept-Language 头部解析为语言条目数组，按质量因子降序排列。
 * 遵循 RFC 7231 Section 5.3.5 规范。
 *
 * @param acceptLanguage - Accept-Language 头部值，如 'zh-CN,zh;q=0.9,en;q=0.8'
 * @returns 按质量因子降序排列的语言条目数组
 *
 * @example
 * parseAcceptLanguage('zh-CN,zh;q=0.9,en;q=0.8')
 * // => [{ locale: 'zh-CN', quality: 1 }, { locale: 'zh', quality: 0.9 }, { locale: 'en', quality: 0.8 }]
 */
export function parseAcceptLanguage(
  acceptLanguage: string
): AcceptLanguageEntry[] {
  if (!acceptLanguage || acceptLanguage.trim() === '') {
    return [];
  }

  return acceptLanguage
    .split(',')
    .map((part) => {
      const trimmed = part.trim();
      if (!trimmed) return null;

      const [locale, ...params] = trimmed.split(';');
      let quality = 1;

      for (const param of params) {
        const match = param.trim().match(/^q\s*=\s*(\d+(?:\.\d+)?)$/);
        if (match) {
          const parsed = parseFloat(match[1]);
          // 质量因子必须在 0-1 范围内
          if (parsed >= 0 && parsed <= 1) {
            quality = parsed;
          }
        }
      }

      const trimmedLocale = locale.trim();
      if (!trimmedLocale) return null;

      return { locale: trimmedLocale, quality };
    })
    .filter((entry): entry is AcceptLanguageEntry => entry !== null)
    .sort((a, b) => b.quality - a.quality);
}

/**
 * 解析请求的语言标识符，匹配支持的 Locale 列表
 *
 * 实现语言检测的核心匹配逻辑：
 * 1. 精确匹配：如果请求的语言与支持的 Locale 完全一致，直接返回
 * 2. 前缀匹配：如果请求的语言是某个支持 Locale 的前缀（如 'zh' 匹配 'zh-CN'），返回该 Locale
 * 3. 回退：如果没有任何匹配，返回默认 Locale
 *
 * @param requested - 请求的语言标识符（单个），如 'zh-CN'、'en'、'fr'
 * @param supported - 支持的 Locale 列表，如 ['zh-CN', 'en']
 * @param defaultLocale - 默认 Locale，当无匹配时回退使用
 * @returns 匹配到的 Locale 或默认 Locale
 *
 * @example
 * resolveLocale('zh-CN', ['zh-CN', 'en'], 'zh-CN') // => 'zh-CN'
 * resolveLocale('en', ['zh-CN', 'en'], 'zh-CN')     // => 'en'
 * resolveLocale('fr', ['zh-CN', 'en'], 'zh-CN')     // => 'zh-CN'（回退到默认）
 * resolveLocale('zh', ['zh-CN', 'en'], 'zh-CN')     // => 'zh-CN'（前缀匹配）
 */
export function resolveLocale(
  requested: string,
  supported: string[],
  defaultLocale: string
): string {
  if (!requested || requested.trim() === '') {
    return defaultLocale;
  }

  const normalizedRequested = requested.trim().toLowerCase();

  // 1. 精确匹配（大小写不敏感）
  for (const locale of supported) {
    if (locale.toLowerCase() === normalizedRequested) {
      return locale;
    }
  }

  // 2. 前缀匹配：请求的语言是支持 Locale 的前缀
  //    例如 'zh' 匹配 'zh-CN'，'en' 匹配 'en-US'
  for (const locale of supported) {
    const localeLower = locale.toLowerCase();
    if (localeLower.startsWith(normalizedRequested + '-')) {
      return locale;
    }
  }

  // 3. 反向前缀匹配：支持的 Locale 是请求语言的前缀
  //    例如请求 'en-US' 匹配支持的 'en'
  for (const locale of supported) {
    const localeLower = locale.toLowerCase();
    if (normalizedRequested.startsWith(localeLower + '-')) {
      return locale;
    }
  }

  // 4. 无匹配，回退到默认 Locale
  return defaultLocale;
}

/**
 * 从 Accept-Language 头部解析并匹配最佳 Locale
 *
 * 综合 parseAcceptLanguage 和 resolveLocale 的功能：
 * 1. 解析 Accept-Language 头部为语言条目列表（按质量因子排序）
 * 2. 按优先级逐个尝试匹配支持的 Locale
 * 3. 返回第一个匹配的 Locale，或回退到默认 Locale
 *
 * @param acceptLanguage - Accept-Language 头部值
 * @param supported - 支持的 Locale 列表
 * @param defaultLocale - 默认 Locale
 * @returns 匹配到的最佳 Locale
 *
 * @example
 * resolveLocaleFromAcceptLanguage('zh-CN,en;q=0.8', ['zh-CN', 'en'], 'zh-CN')
 * // => 'zh-CN'
 *
 * resolveLocaleFromAcceptLanguage('fr,de;q=0.9', ['zh-CN', 'en'], 'zh-CN')
 * // => 'zh-CN'（无匹配，回退到默认）
 */
export function resolveLocaleFromAcceptLanguage(
  acceptLanguage: string,
  supported: string[],
  defaultLocale: string
): string {
  const entries = parseAcceptLanguage(acceptLanguage);

  for (const entry of entries) {
    const resolved = resolveLocale(entry.locale, supported, '');
    if (resolved !== '') {
      return resolved;
    }
  }

  return defaultLocale;
}

/**
 * 路径 Locale 解析结果
 *
 * 描述对给定路径进行 Locale 前缀分析后的结果，
 * 包括是否需要重定向以及重定向的目标路径。
 */
export interface LocalePathResolution {
  /** 是否需要重定向 */
  shouldRedirect: boolean;
  /** 重定向的目标路径（仅当 shouldRedirect 为 true 时有意义） */
  redirectPath: string;
  /** 解析出的 Locale（有效前缀时为该 Locale，否则为默认 Locale） */
  resolvedLocale: string;
}

/**
 * 解析路径的 Locale 前缀，判断是否需要重定向
 *
 * 模拟 next-intl 中间件在 `localePrefix: 'as-needed'` 策略下的路由重定向逻辑：
 *
 * 1. 提取路径的第一段作为可能的 Locale 前缀
 * 2. 如果前缀是有效的支持 Locale：
 *    - 如果是默认 Locale（zh-CN），重定向到去掉前缀的路径（因为 as-needed 策略下默认语言不需要前缀）
 *    - 如果是非默认 Locale（如 en），不需要重定向，路径正确
 * 3. 如果前缀是无效的 Locale（如 /fr/files）：
 *    - 重定向到去掉无效前缀的路径（回退到默认 Locale，不需要前缀）
 * 4. 如果路径没有 Locale 前缀（如 /files）：
 *    - 不需要重定向，使用默认 Locale（as-needed 策略下默认语言不显示前缀）
 *
 * @param path - 请求路径，如 '/files'、'/en/files'、'/fr/files'
 * @param supportedLocales - 支持的 Locale 列表，如 ['zh-CN', 'en']
 * @param defaultLocale - 默认 Locale，如 'zh-CN'
 * @returns Locale 路径解析结果
 *
 * @example
 * // 无前缀路径 → 不需要重定向，使用默认 Locale
 * resolveLocalePath('/files', ['zh-CN', 'en'], 'zh-CN')
 * // => { shouldRedirect: false, redirectPath: '/files', resolvedLocale: 'zh-CN' }
 *
 * // 有效非默认 Locale 前缀 → 不需要重定向
 * resolveLocalePath('/en/files', ['zh-CN', 'en'], 'zh-CN')
 * // => { shouldRedirect: false, redirectPath: '/en/files', resolvedLocale: 'en' }
 *
 * // 默认 Locale 前缀 → 重定向到去掉前缀的路径
 * resolveLocalePath('/zh-CN/files', ['zh-CN', 'en'], 'zh-CN')
 * // => { shouldRedirect: true, redirectPath: '/files', resolvedLocale: 'zh-CN' }
 *
 * // 无效 Locale 前缀 → 重定向到去掉无效前缀的路径
 * resolveLocalePath('/fr/files', ['zh-CN', 'en'], 'zh-CN')
 * // => { shouldRedirect: true, redirectPath: '/files', resolvedLocale: 'zh-CN' }
 */
export function resolveLocalePath(
  path: string,
  supportedLocales: string[],
  defaultLocale: string
): LocalePathResolution {
  // 规范化路径：确保以 / 开头
  const normalizedPath = path.startsWith('/') ? path : `/${path}`;

  // 提取路径段（去掉开头的空字符串）
  const segments = normalizedPath.split('/').filter(Boolean);

  // 如果路径为空或只有根路径 /
  if (segments.length === 0) {
    return {
      shouldRedirect: false,
      redirectPath: '/',
      resolvedLocale: defaultLocale,
    };
  }

  // 提取第一段作为可能的 Locale 前缀
  const firstSegment = segments[0];
  const restSegments = segments.slice(1);
  const restPath = restSegments.length > 0 ? `/${restSegments.join('/')}` : '/';

  // 检查第一段是否是有效的支持 Locale（大小写不敏感）
  const matchedLocale = supportedLocales.find(
    (locale) => locale.toLowerCase() === firstSegment.toLowerCase()
  );

  if (matchedLocale) {
    // 第一段是有效的支持 Locale
    if (matchedLocale === defaultLocale) {
      // 默认 Locale 前缀：as-needed 策略下应去掉前缀
      return {
        shouldRedirect: true,
        redirectPath: restPath,
        resolvedLocale: defaultLocale,
      };
    } else {
      // 非默认 Locale 前缀：路径正确，不需要重定向
      return {
        shouldRedirect: false,
        redirectPath: normalizedPath,
        resolvedLocale: matchedLocale,
      };
    }
  }

  // 检查第一段是否看起来像一个 Locale 前缀（符合 BCP 47 格式）
  // 如果是无效的 Locale 前缀，需要重定向到去掉该前缀的路径
  const localePattern = /^[a-z]{2}(-[a-z]{2,})?$/i;
  if (localePattern.test(firstSegment)) {
    // 看起来像 Locale 前缀但不在支持列表中 → 无效前缀，重定向
    return {
      shouldRedirect: true,
      redirectPath: restPath,
      resolvedLocale: defaultLocale,
    };
  }

  // 第一段不是 Locale 前缀（如 /files、/settings）
  // 无前缀路径，使用默认 Locale，不需要重定向
  return {
    shouldRedirect: false,
    redirectPath: normalizedPath,
    resolvedLocale: defaultLocale,
  };
}

/**
 * 根据 Locale 格式化数字为人类可读的字符串
 *
 * 使用 Intl.NumberFormat 根据指定的 Locale 格式化数字，
 * 等价于 next-intl 的 format.number() 行为（底层均使用 Intl.NumberFormat）。
 *
 * 特殊情况处理：
 * - NaN：返回 Intl.NumberFormat 对 NaN 的默认格式化结果
 * - Infinity / -Infinity：返回 Intl.NumberFormat 对 Infinity 的默认格式化结果
 * - 0：返回 "0"
 *
 * @param value - 要格式化的数字
 * @param locale - 语言区域标识符，如 'zh-CN'、'en'
 * @param options - 可选的 Intl.NumberFormatOptions 配置
 * @returns 格式化后的数字字符串
 *
 * @example
 * formatNumber(1234.56, 'zh-CN')       // => '1,234.56'
 * formatNumber(1234.56, 'en')          // => '1,234.56'
 * formatNumber(0.5, 'en', { style: 'percent' }) // => '50%'
 * formatNumber(0, 'zh-CN')             // => '0'
 */
export function formatNumber(
  value: number,
  locale: string,
  options?: Intl.NumberFormatOptions
): string {
  return new Intl.NumberFormat(locale, options).format(value);
}

/**
 * 文件大小单位列表
 *
 * 按照 1024 进制递增的存储单位，从字节到太字节。
 * 中英文环境下单位名称一致，均使用国际通用缩写。
 */
const FILE_SIZE_UNITS = ['B', 'KB', 'MB', 'GB', 'TB'] as const;

/**
 * 格式化文件大小为人类可读的字符串
 *
 * 将字节数转换为合适的单位（B/KB/MB/GB/TB），并根据 Locale 进行数字格式化。
 * 使用 1024 进制进行单位换算，最多保留 2 位小数。
 *
 * 特殊情况处理：
 * - 负数：视为无效输入，返回 '0 B'
 * - 0：返回 '0 B'
 * - 非常大的数值：最高单位为 TB，超过 1024 TB 仍使用 TB
 * - NaN / Infinity：返回 '0 B'
 *
 * @param bytes - 文件大小（字节数），应为非负整数
 * @param locale - 语言区域标识符，用于数字格式化（如 'zh-CN'、'en'）
 * @returns 格式化后的文件大小字符串，如 '1.5 GB'、'256 KB'
 *
 * @example
 * formatFileSize(0, 'zh-CN')           // => '0 B'
 * formatFileSize(1024, 'en')           // => '1 KB'
 * formatFileSize(1536, 'zh-CN')        // => '1.5 KB'
 * formatFileSize(1073741824, 'en')     // => '1 GB'
 * formatFileSize(1099511627776, 'en')  // => '1 TB'
 */
export function formatFileSize(bytes: number, locale: string): string {
  // 防御性处理：NaN、Infinity、负数
  if (!Number.isFinite(bytes) || bytes < 0) {
    return (
      new Intl.NumberFormat(locale, { maximumFractionDigits: 2 }).format(0) +
      ' ' +
      FILE_SIZE_UNITS[0]
    );
  }

  let size = bytes;
  let unitIndex = 0;

  // 按 1024 进制逐级换算，直到找到合适的单位
  while (size >= 1024 && unitIndex < FILE_SIZE_UNITS.length - 1) {
    size /= 1024;
    unitIndex++;
  }

  // 使用 Intl.NumberFormat 根据 Locale 格式化数字部分
  const formattedNumber = new Intl.NumberFormat(locale, {
    maximumFractionDigits: 2,
  }).format(size);

  return formattedNumber + ' ' + FILE_SIZE_UNITS[unitIndex];
}



/**
 * 模板变量插值函数
 *
 * 将模板字符串中的 `{variableName}` 占位符替换为对应的变量值。
 * 支持任意数量的变量，占位符格式为花括号包裹的变量名。
 *
 * 行为规则：
 * - 匹配到的占位符会被替换为对应的变量值
 * - 未提供对应变量的占位符保持原样不变（不会被清除）
 * - 变量名区分大小写
 * - 支持同一变量在模板中出现多次
 * - 空模板返回空字符串
 * - 空变量对象不会修改模板
 *
 * @param template - 包含 `{variableName}` 占位符的模板字符串
 * @param variables - 变量名到值的映射对象
 * @returns 替换占位符后的结果字符串
 *
 * @example
 * interpolate('你好，{name}！', { name: '张三' })
 * // => '你好，张三！'
 *
 * interpolate('{count} files in {folder}', { count: '42', folder: 'Documents' })
 * // => '42 files in Documents'
 *
 * interpolate('{a} and {a}', { a: 'x' })
 * // => 'x and x'
 *
 * interpolate('{missing} placeholder', {})
 * // => '{missing} placeholder'（未提供的变量保持原样）
 */
export function interpolate(
  template: string,
  variables: Record<string, string>
): string {
  if (!template) {
    return '';
  }

  // 使用正则匹配 {variableName} 格式的占位符
  // 变量名支持字母、数字、下划线和连字符
  return template.replace(
    /\{([a-zA-Z_][\w-]*)\}/g,
    (match, variableName: string) => {
      // 如果变量存在于映射中，替换为对应值；否则保持原样
      if (Object.prototype.hasOwnProperty.call(variables, variableName)) {
        return variables[variableName];
      }
      return match;
    }
  );
}

/**
 * 根据点分隔的键路径从嵌套的翻译 JSON 对象中查找翻译文本
 *
 * 模拟 next-intl 的 useTranslations Hook 的核心查找逻辑：
 * 给定一个嵌套的 Message_Bundle 对象和一个点分隔的键路径，
 * 逐层深入对象，返回最终的叶子节点值。
 *
 * @param messages - 嵌套的翻译 JSON 对象（Message_Bundle）
 * @param keyPath - 点分隔的键路径，如 "nav.dashboard"、"actions.save"
 * @returns 对应的翻译文本，如果路径不存在则返回 undefined
 *
 * @example
 * const messages = { nav: { dashboard: "仪表盘" } };
 * lookupTranslation(messages, "nav.dashboard") // => "仪表盘"
 * lookupTranslation(messages, "nav.missing")   // => undefined
 */
export function lookupTranslation(
  messages: Record<string, unknown>,
  keyPath: string
): unknown {
  const parts = keyPath.split('.');
  let current: unknown = messages;

  for (const part of parts) {
    if (current === null || current === undefined || typeof current !== 'object') {
      return undefined;
    }
    current = (current as Record<string, unknown>)[part];
  }

  return current;
}

/**
 * 带回退的翻译键查找函数
 *
 * 模拟 next-intl 的翻译回退逻辑（对应 Requirements 1.4）：
 * 1. 首先在当前 Locale 的 messages 中查找翻译键
 * 2. 如果当前 Locale 中找不到（返回 undefined），则回退到 fallbackMessages（默认 Locale）中查找
 * 3. 如果两者都找不到，返回 undefined
 *
 * 这是一个纯函数，不依赖任何框架上下文，可用于属性测试验证回退行为。
 *
 * @param messages - 当前 Locale 的翻译 JSON 对象
 * @param fallbackMessages - 默认 Locale（zh-CN）的翻译 JSON 对象，作为回退
 * @param keyPath - 点分隔的键路径，如 "nav.dashboard"
 * @returns 翻译文本：优先返回当前 Locale 的值，找不到则返回默认 Locale 的值，都找不到返回 undefined
 *
 * @example
 * const messages = { nav: { dashboard: "Dashboard" } };
 * const fallback = { nav: { dashboard: "仪表盘", settings: "设置" } };
 *
 * // 当前 Locale 存在 → 返回当前 Locale 的值
 * lookupTranslationWithFallback(messages, fallback, "nav.dashboard")
 * // => "Dashboard"
 *
 * // 当前 Locale 不存在，回退到默认 Locale → 返回默认 Locale 的值
 * lookupTranslationWithFallback(messages, fallback, "nav.settings")
 * // => "设置"
 *
 * // 两者都不存在 → 返回 undefined
 * lookupTranslationWithFallback(messages, fallback, "nav.missing")
 * // => undefined
 */
export function lookupTranslationWithFallback(
  messages: Record<string, unknown>,
  fallbackMessages: Record<string, unknown>,
  keyPath: string
): unknown {
  // 1. 先在当前 Locale 的 messages 中查找
  const result = lookupTranslation(messages, keyPath);

  // 2. 如果找到了（非 undefined），直接返回
  if (result !== undefined) {
    return result;
  }

  // 3. 当前 Locale 找不到，回退到默认 Locale 的 fallbackMessages
  return lookupTranslation(fallbackMessages, keyPath);
}

/**
 * 带已保存偏好的 Locale 解析函数
 *
 * 模拟 Locale_Detector 的完整优先级逻辑（对应 Requirements 3.4）：
 * 1. 如果有已保存的语言偏好（savedLocale），且该偏好在支持列表中，直接使用
 * 2. 否则，从浏览器 Accept-Language 头部检测
 * 3. 最后回退到默认 Locale
 *
 * 这是一个纯函数，不依赖任何框架上下文或浏览器 API，
 * 可用于属性测试验证已保存偏好的优先级行为。
 *
 * @param savedLocale - 已保存的语言偏好（来自 localStorage 或后端用户设置），null 表示无保存偏好
 * @param browserAcceptLanguage - 浏览器 Accept-Language 头部值
 * @param supported - 支持的 Locale 列表，如 ['zh-CN', 'en']
 * @param defaultLocale - 默认 Locale，当无匹配时回退使用
 * @returns 解析后的最终 Locale
 *
 * @example
 * // 有已保存偏好 → 使用已保存偏好
 * resolveLocaleWithSavedPreference('en', 'zh-CN', ['zh-CN', 'en'], 'zh-CN')
 * // => 'en'
 *
 * // 无已保存偏好 → 从浏览器语言检测
 * resolveLocaleWithSavedPreference(null, 'en', ['zh-CN', 'en'], 'zh-CN')
 * // => 'en'
 *
 * // 无已保存偏好且浏览器语言不支持 → 回退到默认
 * resolveLocaleWithSavedPreference(null, 'fr', ['zh-CN', 'en'], 'zh-CN')
 * // => 'zh-CN'
 */
export function resolveLocaleWithSavedPreference(
  savedLocale: string | null,
  browserAcceptLanguage: string,
  supported: string[],
  defaultLocale: string
): string {
  // 1. 优先使用已保存的语言偏好（需求 3.4）
  if (savedLocale !== null && savedLocale.trim() !== '') {
    const resolved = resolveLocale(savedLocale, supported, '');
    if (resolved !== '') {
      return resolved;
    }
  }

  // 2. 从浏览器 Accept-Language 头部检测
  return resolveLocaleFromAcceptLanguage(
    browserAcceptLanguage,
    supported,
    defaultLocale
  );
}

// ============================================================================
// 日期格式化（locale 感知）
// ============================================================================

/**
 * 按语言区域格式化日期
 *
 * 用途：替换散落在组件里的 `toLocaleDateString('zh-CN')` 硬编码，
 * 否则英文界面会显示「2026年9月5日」这类中文日期。
 *
 * @param value - 日期对象或可解析的日期字符串；null/undefined/非法值返回 fallback
 * @param locale - 语言区域标识符（如 'zh-CN'、'en'）
 * @param options - Intl.DateTimeFormat 选项，默认只输出年月日
 * @param fallback - 无效日期时的占位符，默认 '-'
 *
 * @example
 * formatDateByLocale('2026-09-05T00:00:00Z', 'en')    // => 'Sep 5, 2026'
 * formatDateByLocale(null, 'en')                       // => '-'
 */
export function formatDateByLocale(
  value: Date | string | null | undefined,
  locale: string,
  options: Intl.DateTimeFormatOptions = { year: 'numeric', month: 'short', day: 'numeric' },
  fallback = '-'
): string {
  if (value === null || value === undefined || value === '') return fallback;
  const date = value instanceof Date ? value : new Date(value);
  if (Number.isNaN(date.getTime())) return fallback;
  return new Intl.DateTimeFormat(locale, options).format(date);
}

/**
 * 按语言区域格式化日期时间（含时分）
 *
 * @example
 * formatDateTimeByLocale('2026-09-05T12:30:00Z', 'en')  // => 'Sep 5, 2026, 08:30 PM'
 */
export function formatDateTimeByLocale(
  value: Date | string | null | undefined,
  locale: string,
  options: Intl.DateTimeFormatOptions = {
    year: 'numeric',
    month: 'short',
    day: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  },
  fallback = '-'
): string {
  return formatDateByLocale(value, locale, options, fallback);
}

/**
 * 按语言区域格式化相对时间（如「3 小时前」/「3 hours ago」）
 *
 * 用 Intl.RelativeTimeFormat，避免各页面各自拼中文「X 分钟前」。
 * 超过 30 天回退为绝对日期，避免「1 年前」这类信息量过低的输出。
 *
 * @example
 * formatRelativeTimeByLocale(Date.now() - 3_600_000, 'en')  // => '1 hour ago'
 */
export function formatRelativeTimeByLocale(
  value: Date | string | null | undefined,
  locale: string,
  fallback = '-'
): string {
  if (value === null || value === undefined || value === '') return fallback;
  const date = value instanceof Date ? value : new Date(value);
  if (Number.isNaN(date.getTime())) return fallback;

  const diffMs = date.getTime() - Date.now();
  const absMs = Math.abs(diffMs);
  const rtf = new Intl.RelativeTimeFormat(locale, { numeric: 'auto' });

  const MINUTE = 60_000;
  const HOUR = 60 * MINUTE;
  const DAY = 24 * HOUR;

  if (absMs < MINUTE) return rtf.format(Math.round(diffMs / 1000), 'second');
  if (absMs < HOUR) return rtf.format(Math.round(diffMs / MINUTE), 'minute');
  if (absMs < DAY) return rtf.format(Math.round(diffMs / HOUR), 'hour');
  if (absMs < 30 * DAY) return rtf.format(Math.round(diffMs / DAY), 'day');

  return formatDateByLocale(date, locale, undefined, fallback);
}
