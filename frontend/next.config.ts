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

// 静态导出构建（后端单文件 exe 内嵌前端）：由 scripts/build-static.js 打开
const isStaticExport = process.env.NEXT_PUBLIC_STATIC_EXPORT === 'true';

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

  // 图片优化配置：静态导出没有 Next 图片优化服务，必须 unoptimized
  images: isStaticExport
    ? { unoptimized: true }
    : {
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
  // next-intl 及其完整依赖链均使用 ESM 格式发布；fast-check 5 起为纯 ESM（仅测试使用）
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
    'fast-check',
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

  // 输出配置：默认 standalone（Docker 前后端分离）；静态导出用于后端内嵌托管
  output: isStaticExport ? 'export' : 'standalone',

  // 静态导出使用目录式 index.html，便于后端静态托管与分享页 shell 路由
  trailingSlash: isStaticExport,

  // 压缩配置
  compress: true,

  // 生产环境源码映射（可选，调试用）
  productionBrowserSourceMaps: false,

  // 页面扩展名
  pageExtensions: ['tsx', 'ts'],

  // API 代理与安全响应头：仅 standalone 服务端模式需要；静态导出由后端同源托管并设置响应头。
  ...(isStaticExport
    ? {}
    : {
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

        // 基础安全响应头。
        // 开发环境不注入 CSP：React 调试需要 eval，且前端 3200 与后端 5000 跨源，
        // 严格 connect-src 会把 HMR 之外的 SignalR 协商一并拦掉。
        // 生产 CSP 允许 http/https 连接与 ws/wss：默认部署 API 在同主机 5000 端口
        // （与页面不同源），反向代理同源部署同样适用；脚本仍限制为 self。
        async headers() {
          const headers = [
            { key: 'X-Frame-Options', value: 'SAMEORIGIN' },
            { key: 'Referrer-Policy', value: 'strict-origin-when-cross-origin' },
            { key: 'X-Content-Type-Options', value: 'nosniff' },
          ];

          if (process.env.NODE_ENV !== 'development') {
            const csp = [
              "default-src 'self'",
              "script-src 'self' 'unsafe-inline'",
              "style-src 'self' 'unsafe-inline'",
              "img-src 'self' data: blob: http: https:",
              "media-src 'self' blob: http: https:",
              "connect-src 'self' ws: wss: http: https:",
              "frame-src 'self' blob:",
              "object-src 'none'",
              "frame-ancestors 'self'",
              "base-uri 'self'",
            ].join('; ');

            headers.unshift({ key: 'Content-Security-Policy', value: csp });
          }

          return [
            {
              source: '/:path*',
              headers,
            },
          ];
        },
      }),
};

export default withBundleAnalyzer(withNextIntl(nextConfig));
