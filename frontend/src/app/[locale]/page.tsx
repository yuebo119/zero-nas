'use client';

import { useAuthStore } from "@/stores/authStore";
import { useEffect } from "react";
import { useTranslations } from "next-intl";
import { Link, useRouter } from "@/i18n/navigation";

/**
 * 首页 - 根据登录状态显示不同内容
 * 
 * - 已登录：重定向到 Dashboard（files 页面）
 * - 未登录：显示欢迎页面
 * 
 * 国际化：使用 useTranslations 从 common 命名空间获取翻译文本
 */
export default function Home() {
  const { isAuthenticated, isLoading } = useAuthStore();
  const t = useTranslations('common');
  const router = useRouter();

  useEffect(() => {
    // 已登录用户重定向到仪表盘页面（使用本地化路由）
    if (isAuthenticated && !isLoading) {
      router.replace('/dashboard');
    }
  }, [isAuthenticated, isLoading, router]);

  // 加载中显示加载状态
  if (isLoading) {
    return (
      <main className="flex min-h-screen flex-col items-center justify-center p-24">
        <div className="w-8 h-8 border-2 border-primary border-t-transparent rounded-full animate-spin" />
      </main>
    );
  }

  // 未登录显示欢迎页面
  return (
    <main className="flex min-h-screen flex-col items-center justify-center p-24">
      <div className="z-10 w-full max-w-5xl items-center justify-between text-sm">
        {/* Logo 和标题 */}
        <div className="flex flex-col items-center justify-center gap-4 mb-12">
          <div className="flex items-center gap-3">
            <div className="w-16 h-16 rounded-2xl bg-gradient-to-br from-primary to-primary/60 flex items-center justify-center">
              <svg
                className="w-10 h-10 text-primary-foreground"
                fill="none"
                stroke="currentColor"
                viewBox="0 0 24 24"
                xmlns="http://www.w3.org/2000/svg"
              >
                <path
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  strokeWidth={2}
                  d="M5 8h14M5 8a2 2 0 110-4h14a2 2 0 110 4M5 8v10a2 2 0 002 2h10a2 2 0 002-2V8m-9 4h4"
                />
              </svg>
            </div>
            <h1 className="text-4xl font-bold bg-gradient-to-r from-primary to-primary/60 bg-clip-text text-transparent">
              {t('app.name')}
            </h1>
          </div>
          <p className="text-muted-foreground text-center max-w-md">
            {t('app.tagline')}
          </p>
        </div>

        {/* 功能特性卡片 */}
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4 mb-12">
          <FeatureCard
            title={t('features.nativeFileOps')}
            description={t('features.nativeFileOpsDesc')}
            icon="📁"
          />
          <FeatureCard
            title={t('features.threeThemes')}
            description={t('features.threeThemesDesc')}
            icon="🎨"
          />
          <FeatureCard
            title={t('features.aiAlbum')}
            description={t('features.aiAlbumDesc')}
            icon="🤖"
          />
          <FeatureCard
            title={t('features.pwaOffline')}
            description={t('features.pwaOfflineDesc')}
            icon="📱"
          />
        </div>

        {/* 操作按钮 */}
        <div className="flex flex-col sm:flex-row items-center justify-center gap-4">
          <Link
            href="/login"
            className="px-8 py-3 rounded-lg bg-primary text-primary-foreground font-medium hover:bg-primary/90 transition-colors"
          >
            {t('home.loginSystem')}
          </Link>
          <Link
            href="/register"
            className="px-8 py-3 rounded-lg border border-border text-foreground font-medium hover:bg-accent transition-colors"
          >
            {t('home.registerAccount')}
          </Link>
        </div>
      </div>
    </main>
  );
}

/**
 * 功能特性卡片组件
 */
function FeatureCard({
  title,
  description,
  icon,
}: {
  title: string;
  description: string;
  icon: string;
}) {
  return (
    <div className="p-6 rounded-xl border border-border bg-card hover:bg-accent/50 transition-colors">
      <div className="text-3xl mb-3">{icon}</div>
      <h3 className="font-semibold mb-2">{title}</h3>
      <p className="text-sm text-muted-foreground">{description}</p>
    </div>
  );
}
