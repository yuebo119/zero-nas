import type { Metadata, Viewport } from "next";
import { Toaster } from "sonner";
import { QueryProvider } from "@/providers";
import "./globals.css";

// 元数据配置
export const metadata: Metadata = {
  title: {
    default: "Nexus NAS",
    template: "%s | Nexus NAS",
  },
  description: "现代化个人云存储系统 - 基于操作系统的文件操作、三种主题风格、AI 智能相册、PWA 离线支持",
  keywords: ["NAS", "云存储", "文件管理", "AI相册", "个人云"],
  authors: [{ name: "Nexus NAS Team" }],
  creator: "Nexus NAS",
  // Favicon 配置
  icons: {
    icon: "/favicon.svg",
    shortcut: "/favicon.svg",
    apple: "/favicon.svg",
  },
  // PWA 相关配置
  manifest: "/manifest.json",
  appleWebApp: {
    capable: true,
    statusBarStyle: "default",
    title: "Nexus NAS",
  },
  formatDetection: {
    telephone: false,
  },
  openGraph: {
    type: "website",
    siteName: "Nexus NAS",
    title: "Nexus NAS - 现代化个人云存储系统",
    description: "基于操作系统的文件操作、三种主题风格、AI 智能相册、PWA 离线支持",
  },
};

// 视口配置
export const viewport: Viewport = {
  themeColor: [
    { media: "(prefers-color-scheme: light)", color: "#ffffff" },
    { media: "(prefers-color-scheme: dark)", color: "#0a0a0a" },
  ],
  width: "device-width",
  initialScale: 1,
  maximumScale: 1,
  userScalable: false,
};

// 根布局组件
export default function RootLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  return (
    <html lang="zh-CN" suppressHydrationWarning>
      <body
        className="font-sans antialiased"
        suppressHydrationWarning
      >
        <QueryProvider>
          {children}
          {/* 全局 Toast 通知 */}
          <Toaster 
            position="top-center" 
            richColors 
            closeButton
            toastOptions={{
              duration: 4000,
            }}
          />
        </QueryProvider>
      </body>
    </html>
  );
}
