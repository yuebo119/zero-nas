import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  /* 配置选项 */
  
  // 启用 React 严格模式
  reactStrictMode: true,
  
  // ESLint 配置 - 构建时忽略警告
  eslint: {
    ignoreDuringBuilds: true,
  },
  
  // TypeScript 配置 - 构建时忽略类型错误（开发阶段）
  typescript: {
    ignoreBuildErrors: false,
  },
  
  // 图片优化配置
  images: {
    // 允许的远程图片域名
    remotePatterns: [
      {
        protocol: 'http',
        hostname: 'localhost',
        port: '5000',
        pathname: '/api/**',
      },
    ],
  },
  
  // 实验性功能
  experimental: {
    // 启用 Turbopack（可选，用于更快的开发体验）
    // turbo: {},
  },
};

export default nextConfig;
