import type { Metadata, Viewport } from 'next';
import { NextIntlClientProvider, hasLocale } from 'next-intl';
import { getMessages, setRequestLocale } from 'next-intl/server';
import { notFound } from 'next/navigation';
import { Toaster } from 'sonner';
import { QueryProvider, ThemeProvider } from '@/providers';
import { ErrorBoundary } from '@/components/common/ErrorBoundary';
import { PwaRegister } from '@/components/common/PwaRegister';
import { routing } from '@/i18n/routing';
import './globals.css';

/**
 * 元数据配置
 *
 * 定义页面的 SEO 元数据，包括标题、描述、关键词等。
 * 使用 Next.js 的 Metadata API 自动生成 <head> 标签。
 */
export const metadata: Metadata = {
  title: {
    default: 'Nexus NAS',
    template: '%s | Nexus NAS',
  },
  description:
    '现代化个人云存储系统 - 基于操作系统的文件操作、三种主题风格、AI 智能相册、PWA 离线支持',
  keywords: ['NAS', '云存储', '文件管理', 'AI相册', '个人云'],
  authors: [{ name: 'Nexus NAS Team' }],
  creator: 'Nexus NAS',
  icons: {
    icon: '/favicon.svg',
    shortcut: '/favicon.svg',
    apple: '/favicon.svg',
  },
  manifest: '/manifest.json',
  appleWebApp: {
    capable: true,
    statusBarStyle: 'default',
    title: 'Nexus NAS',
  },
  formatDetection: {
    telephone: false,
  },
  openGraph: {
    type: 'website',
    siteName: 'Nexus NAS',
    title: 'Nexus NAS - 现代化个人云存储系统',
    description:
      '基于操作系统的文件操作、三种主题风格、AI 智能相册、PWA 离线支持',
  },
};

/**
 * 视口配置
 *
 * 定义页面的视口设置，包括主题色、缩放等。
 */
export const viewport: Viewport = {
  themeColor: [
    { media: '(prefers-color-scheme: light)', color: '#ffffff' },
    { media: '(prefers-color-scheme: dark)', color: '#0a0a0a' },
  ],
  width: 'device-width',
  initialScale: 1,
  maximumScale: 5,
  userScalable: true,
};

/**
 * Locale 布局组件
 *
 * 作为 [locale] 动态路由段的根布局，负责：
 * 1. 验证 locale 参数是否在支持列表中
 * 2. 加载对应语言的消息文件
 * 3. 包裹 NextIntlClientProvider 提供国际化上下文
 * 4. 包裹 QueryProvider 和 ThemeProvider 提供全局状态
 * 5. 渲染 html/body 标签和全局样式
 */
export function generateStaticParams() {
  return routing.locales.map((locale) => ({ locale }));
}

export default async function LocaleLayout({
  children,
  params,
}: {
  children: React.ReactNode;
  params: Promise<{ locale: string }>;
}) {
  // 从路由参数中获取 locale
  const { locale } = await params;

  // 验证 locale 是否在支持列表中，不支持则返回 404
  if (!hasLocale(routing.locales, locale)) {
    notFound();
  }

  // 启用静态渲染：静态导出（单文件 exe）下 next-intl 需要显式 locale 上下文
  setRequestLocale(locale);

  // 加载当前 locale 的所有消息文件
  const messages = await getMessages();

  return (
    <html lang={locale} suppressHydrationWarning>
      <head>
        {/* 预连接到 API 服务器 */}
        {process.env.NEXT_PUBLIC_API_URL && (
          <>
            <link rel="preconnect" href={process.env.NEXT_PUBLIC_API_URL} />
            <link rel="dns-prefetch" href={process.env.NEXT_PUBLIC_API_URL} />
          </>
        )}
      </head>
      <body className="font-sans antialiased" suppressHydrationWarning>
        <NextIntlClientProvider locale={locale} messages={messages}>
          <QueryProvider>
            <ThemeProvider>
              <ErrorBoundary>
                {children}
              </ErrorBoundary>
              {/* PWA：生产环境注册 Service Worker（离线缓存 + 可安装） */}
              <PwaRegister />
            </ThemeProvider>
            {/* 全局 Toast 通知 - 优化配置 */}
            <Toaster
              position="top-center"
              richColors
              closeButton
              toastOptions={{
                duration: 3000,
                className: 'text-sm',
              }}
              visibleToasts={3}
              gap={8}
            />
          </QueryProvider>
        </NextIntlClientProvider>
      </body>
    </html>
  );
}
