'use client';

import { useState, useEffect, useTransition, useCallback } from 'react';
import { usePathname, useRouter } from '@/i18n/navigation';
import { AuthGuard } from '@/components/auth';
import { useAuth } from '@/hooks/useAuth';
import { useSignalR } from '@/hooks/useSignalR';
import { DashboardSidebar } from '@/components/layout/DashboardSidebar';
import { DashboardHeader } from '@/components/layout/DashboardHeader';

/**
 * 仪表盘路由组布局
 * 
 * 优化点：
 * 1. 侧边栏和顶部栏独立成 memo 组件
 * 2. 使用 useTransition 实现流畅导航
 * 3. 减少主布局的状态和逻辑
 */
export default function DashboardLayout({
  children,
}: {
  children: React.ReactNode;
}) {
  return (
    <AuthGuard>
      <DashboardContent>{children}</DashboardContent>
    </AuthGuard>
  );
}

/**
 * 仪表盘内容组件
 */
function DashboardContent({ children }: { children: React.ReactNode }) {
  const pathname = usePathname();
  const router = useRouter();
  const { logout } = useAuth();
  const { subscribeToFolder, unsubscribeFromFolder } = useSignalR();
  
  // UI 状态
  const [isMobileMenuOpen, setIsMobileMenuOpen] = useState(false);
  const [isUserMenuOpen, setIsUserMenuOpen] = useState(false);
  
  // 导航状态
  const [isPending, startTransition] = useTransition();
  const [pendingPath, setPendingPath] = useState<string | null>(null);

  // 优化的导航处理函数
  const handleNavigation = useCallback((href: string) => {
    if (href === pathname) return;
    setPendingPath(href);
    setIsMobileMenuOpen(false);
    startTransition(() => {
      router.push(href);
    });
  }, [pathname, router]);

  // 导航完成后清除 pending 状态
  useEffect(() => {
    if (!isPending) {
      setPendingPath(null);
    }
  }, [isPending]);

  // 订阅根文件夹变更通知
  useEffect(() => {
    subscribeToFolder(null);
    return () => {
      unsubscribeFromFolder(null);
    };
  }, [subscribeToFolder, unsubscribeFromFolder]);

  // 处理登出
  const handleLogout = useCallback(async () => {
    setIsUserMenuOpen(false);
    await logout();
  }, [logout]);

  // UI 回调
  const openMobileMenu = useCallback(() => setIsMobileMenuOpen(true), []);
  const closeMobileMenu = useCallback(() => setIsMobileMenuOpen(false), []);
  const toggleUserMenu = useCallback(() => setIsUserMenuOpen((prev) => !prev), []);

  return (
    <div className="min-h-screen bg-background">
      {/* 移动端遮罩 */}
      {isMobileMenuOpen && (
        <div
          className="fixed inset-0 z-30 bg-black/50 lg:hidden"
          onClick={closeMobileMenu}
        />
      )}

      {/* 侧边栏 */}
      <DashboardSidebar
        isMobileMenuOpen={isMobileMenuOpen}
        onCloseMobileMenu={closeMobileMenu}
        pendingPath={pendingPath}
        onNavigate={handleNavigation}
        isUserMenuOpen={isUserMenuOpen}
        onToggleUserMenu={toggleUserMenu}
        onLogout={handleLogout}
      />

      {/* 主内容区域 */}
      <main className="lg:pl-64">
        {/* 顶部导航栏 */}
        <DashboardHeader onOpenMobileMenu={openMobileMenu} />

        {/* 页面内容 */}
        <div className="p-6">{children}</div>
      </main>
    </div>
  );
}
