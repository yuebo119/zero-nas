import type { ReactNode } from 'react';

/**
 * 分享页动态段 [token] 的静态导出壳层：
 * 静态导出无法枚举任意分享 token，这里仅预生成一个占位 token；
 * 后端把 /{locale}/s/{token} 重写到该占位 HTML，页面从 location.pathname 读取真实 token。
 */
export function generateStaticParams() {
  return [{ token: 'share' }];
}

export default function ShareTokenLayout({ children }: { children: ReactNode }) {
  return children;
}
