/**
 * Jest 测试环境初始化文件
 */
import '@testing-library/jest-dom';

// Mock next-intl - 加载真实翻译文件
const fs = require('fs');
const path = require('path');

// 翻译文件缓存
const translationCache = {};

/**
 * 加载指定命名空间的翻译 JSON
 * 支持嵌套命名空间如 'security.scoreCard' → 先加载 security.json，再取 scoreCard 子对象
 */
function loadTranslation(namespace) {
  if (translationCache[namespace]) return translationCache[namespace];

  const parts = namespace.split('.');
  const rootNs = parts[0];
  const filePath = path.join(__dirname, 'messages', 'zh-CN', `${rootNs}.json`);

  try {
    const content = JSON.parse(fs.readFileSync(filePath, 'utf-8'));
    // 如果有子命名空间，逐层深入
    let result = content;
    for (let i = 1; i < parts.length; i++) {
      result = result?.[parts[i]];
    }
    translationCache[namespace] = result || {};
    return translationCache[namespace];
  } catch {
    translationCache[namespace] = {};
    return {};
  }
}

/**
 * 从翻译对象中按点分隔路径查找值
 */
function lookupKey(obj, key) {
  const parts = key.split('.');
  let current = obj;
  for (const part of parts) {
    if (current == null || typeof current !== 'object') return key;
    current = current[part];
  }
  return current != null ? current : key;
}

jest.mock('next-intl', () => ({
  useTranslations: (namespace) => {
    const messages = loadTranslation(namespace || '');
    const t = (key, params) => {
      let value = lookupKey(messages, key);
      if (typeof value !== 'string') return key;
      if (params) {
        value = Object.entries(params).reduce(
          (str, [k, v]) => str.replace(new RegExp(`\\{${k}\\}`, 'g'), String(v)),
          value
        );
      }
      return value;
    };
    t.rich = (key, params) => {
      let value = lookupKey(messages, key);
      if (typeof value !== 'string') return key;
      if (params) {
        // rich 模式下参数可能是函数（用于包裹标签），简单处理
        value = Object.entries(params).reduce((str, [k, v]) => {
          if (typeof v === 'function') {
            return str.replace(new RegExp(`<${k}>(.*?)</${k}>`, 'g'), (_, content) => v(content));
          }
          return str.replace(new RegExp(`\\{${k}\\}`, 'g'), String(v));
        }, value);
      }
      return value;
    };
    t.raw = (key) => lookupKey(messages, key);
    t.has = (key) => {
      const val = lookupKey(messages, key);
      return val !== key;
    };
    return t;
  },
  useLocale: () => 'zh-CN',
  useMessages: () => ({}),
  useNow: () => new Date(),
  useTimeZone: () => 'Asia/Shanghai',
  useFormatter: () => ({
    number: (value) => String(value),
    dateTime: (value) => String(value),
    relativeTime: (value) => String(value),
  }),
  NextIntlClientProvider: ({ children }) => children,
}));

// Mock next/navigation
jest.mock('next/navigation', () => ({
  useRouter: () => ({
    push: jest.fn(),
    replace: jest.fn(),
    back: jest.fn(),
    forward: jest.fn(),
    refresh: jest.fn(),
    prefetch: jest.fn(),
  }),
  usePathname: () => '/',
  useSearchParams: () => new URLSearchParams(),
}));

// Mock localStorage
const localStorageMock = {
  getItem: jest.fn(),
  setItem: jest.fn(),
  removeItem: jest.fn(),
  clear: jest.fn(),
};
Object.defineProperty(window, 'localStorage', {
  value: localStorageMock,
});

// Mock window.matchMedia
Object.defineProperty(window, 'matchMedia', {
  writable: true,
  value: jest.fn().mockImplementation((query) => ({
    matches: false,
    media: query,
    onchange: null,
    addListener: jest.fn(),
    removeListener: jest.fn(),
    addEventListener: jest.fn(),
    removeEventListener: jest.fn(),
    dispatchEvent: jest.fn(),
  })),
});

// 清理 mock
beforeEach(() => {
  jest.clearAllMocks();
  localStorageMock.getItem.mockClear();
  localStorageMock.setItem.mockClear();
  localStorageMock.removeItem.mockClear();
});
