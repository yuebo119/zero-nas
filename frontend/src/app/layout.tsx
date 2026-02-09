/**
 * 根布局 - 最小化壳
 *
 * 国际化重构后，根布局仅作为 Next.js App Router 的入口壳。
 * 所有实际的 providers、样式和 html/body 标签由 [locale]/layout.tsx 管理。
 *
 * 注意：
 * - 不包含 <html> 或 <body> 标签（由 [locale]/layout.tsx 提供）
 * - 不包含任何 providers 或全局样式
 * - 仅透传 children 到 [locale] 路由段
 */
export default function RootLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  return children;
}
