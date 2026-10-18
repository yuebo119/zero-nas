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

  // API 代理：将 /api/v1/* 请求转发到后端，解决 <img src> 等相对路径 404 问题
  async rewrites() {
    const backendUrl = process.env.NEXT_PUBLIC_API_URL?.replace(/\/api\/v1\/?$/, '') || 'http://localhost:5000';
    return [
      {
        source: '/api/v1/:path*',
        destination: `${backendUrl}/api/v1/:path*`,
      },
    ];
  },
};

export default withBundleAnalyzer(withNextIntl(nextConfig));
