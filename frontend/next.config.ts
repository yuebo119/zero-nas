import type { NextConfig } from 'next';
import createNextIntlPlugin from 'next-intl/plugin';
import withBundleAnalyzerInit from '@next/bundle-analyzer';

const withBundleAnalyzer = withBundleAnalyzerInit({
  enabled: process.env.ANALYZE === 'true',
});

/**
 * next-intl 插件配置
 *
 * createNextIntlPlugin 会自动查找 src/i18n/request.ts 作为请求配置文件。
 * 该插件负责：
 * 1. 在构建时注入国际化相关的 webpack 配置
 * 2. 确保 Server Components 中可以正确使用 next-intl API
 * 3. 处理消息文件的动态导入优化
 */
const withNextIntl = createNextIntlPlugin();

const nextConfig: NextConfig = {
  // 启用 React 严格模式
  reactStrictMode: true,

  // 开发服务器跨源白名单：Next 16 对 /_next/* 内部端点（含 HMR WebSocket）校验
  // Origin，默认只放行 localhost。用 http://127.0.0.1:3200 访问时浏览器发送的
  // Origin 不在白名单，升级请求被 403，HMR 持续报 ERR_INVALID_HTTP_RESPONSE。
  allowedDevOrigins: ['127.0.0.1'],

  // TypeScript 配置
  typescript: {
    ignoreBuildErrors: false,
  },

  // 图片优化配置
  images: {
    remotePatterns: [
      {
        protocol: 'http',
        hostname: 'localhost',
        port: '5000',
        pathname: '/api/**',
      },
    ],
  },

  // 需要转译的第三方包（ESM 格式的包需要在此声明以支持 Jest 测试和 SSR）
  // next-intl 及其完整依赖链均使用 ESM 格式发布
  transpilePackages: [
    'next-intl',
    'use-intl',
    'intl-messageformat',
    'icu-minify',
    '@formatjs/fast-memoize',
    '@formatjs/ecma402-abstract',
    '@formatjs/icu-messageformat-parser',
    '@formatjs/icu-skeleton-parser',
    '@formatjs/intl-localematcher',
  ],

  // 编译优化
  compiler: {
    // 移除 console.log（生产环境）
    removeConsole:
      process.env.NODE_ENV === 'production'
        ? {
            exclude: ['error', 'warn'],
          }
        : false,
  },

  // 实验性功能
  experimental: {
    // 优化包导入 - 只导入使用的部分
    optimizePackageImports: [
      'lucide-react',
      '@radix-ui/react-dialog',
      '@radix-ui/react-dropdown-menu',
      '@radix-ui/react-popover',
      '@radix-ui/react-select',
      '@radix-ui/react-tabs',
      '@radix-ui/react-tooltip',
      'date-fns',
      'framer-motion',
    ],
  },

  // 输出配置
  output: 'standalone',

  // 压缩配置
  compress: true,

  // 生产环境源码映射（可选，调试用）
  productionBrowserSourceMaps: false,

  // 页面扩展名
  pageExtensions: ['tsx', 'ts'],

  // API 代理：将 /api/v1/* 与 /hubs/* 请求转发到后端。
  // 客户端默认使用相对路径，因此容器/LAN 部署不依赖把后端主机名烘进 bundle。
  // BACKEND_URL 只在服务端求值（compose 构建参数设为 http://backend:5000）。
  async rewrites() {
    const backendUrl = (process.env.BACKEND_URL || 'http://localhost:5000')
      .replace(/\/api\/v1\/?$/, '')
      .replace(/\/$/, '');
    return [
      {
        source: '/api/v1/:path*',
        destination: `${backendUrl}/api/v1/:path*`,
      },
      {
        source: '/hubs/:path*',
        destination: `${backendUrl}/hubs/:path*`,
      },
    ];
  },

  // 基础安全响应头。CSP 先覆盖脚本/对象/框架，避免 XSS 后任意外联与点击劫持；
  // Next 的内联脚本需要 'unsafe-inline'（未使用 nonce）。
  async headers() {
    const csp = [
      "default-src 'self'",
      "script-src 'self' 'unsafe-inline'",
      "style-src 'self' 'unsafe-inline'",
      "img-src 'self' data: blob:",
      "media-src 'self' blob:",
      "connect-src 'self' ws: wss:",
      "frame-src 'self' blob:",
      "object-src 'none'",
      "frame-ancestors 'self'",
      "base-uri 'self'",
    ].join('; ');

    return [
      {
        source: '/:path*',
        headers: [
          { key: 'Content-Security-Policy', value: csp },
          { key: 'X-Frame-Options', value: 'SAMEORIGIN' },
          { key: 'Referrer-Policy', value: 'strict-origin-when-cross-origin' },
          { key: 'X-Content-Type-Options', value: 'nosniff' },
        ],
      },
    ];
  },
};

export default withBundleAnalyzer(withNextIntl(nextConfig));
