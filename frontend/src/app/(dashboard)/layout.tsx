"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { AuthGuard } from "@/components/auth";
import { useAuthStore } from "@/stores/authStore";
import { useAuth } from "@/hooks/useAuth";
import { useSignalR } from "@/hooks/useSignalR";
import { ROUTES } from "@/lib/constants";
import { useState, useEffect } from "react";
import { NotificationCenter } from "@/components/notifications";
import { ThemeSwitcher } from "@/components/theme";

/**
 * 导航项配置
 */
interface NavItemConfig {
  href: string;
  icon: string;
  label: string;
  adminOnly?: boolean;
}

/**
 * 主导航项
 */
const mainNavItems: NavItemConfig[] = [
  { href: ROUTES.DASHBOARD, icon: "📊", label: "仪表盘" },
  { href: ROUTES.FILES, icon: "📁", label: "文件管理" },
  { href: "/shares", icon: "🔗", label: "分享管理" },
  { href: ROUTES.MEDIA, icon: "🖼️", label: "媒体中心" },
  { href: ROUTES.AI_ALBUM, icon: "🤖", label: "AI 相册" },
  { href: ROUTES.STORAGE, icon: "💾", label: "存储管理" },
  { href: ROUTES.DOCKER, icon: "🐳", label: "Docker" },
  { href: ROUTES.DOWNLOAD, icon: "⬇️", label: "下载中心" },
  { href: ROUTES.BACKUP, icon: "💿", label: "备份恢复" },
];

/**
 * 系统导航项
 */
const systemNavItems: NavItemConfig[] = [
  { href: ROUTES.USERS, icon: "👥", label: "用户管理", adminOnly: true },
  { href: ROUTES.AUDIT, icon: "📋", label: "审计日志", adminOnly: true },
  { href: ROUTES.SECURITY, icon: "🔒", label: "安全中心", adminOnly: true },
  { href: ROUTES.SETTINGS, icon: "⚙️", label: "系统设置" },
];

/**
 * 仪表盘路由组布局
 * 
 * 用于仪表盘、文件管理、媒体中心等需要侧边栏的页面
 * 包含：
 * - 路由守卫（认证保护）
 * - 侧边栏导航
 * - 顶部导航栏
 * - 主内容区域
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
  const { user } = useAuthStore();
  const { logout } = useAuth();
  const { subscribeToFolder, unsubscribeFromFolder } = useSignalR();
  const [isMobileMenuOpen, setIsMobileMenuOpen] = useState(false);
  const [isUserMenuOpen, setIsUserMenuOpen] = useState(false);

  // 检查是否为管理员
  const isAdmin = user?.role === "admin";

  // 订阅根文件夹变更通知
  useEffect(() => {
    subscribeToFolder(null);
    return () => {
      unsubscribeFromFolder(null);
    };
  }, [subscribeToFolder, unsubscribeFromFolder]);

  // 过滤导航项（非管理员不显示管理员专属项）
  const filteredSystemNavItems = systemNavItems.filter(
    (item) => !item.adminOnly || isAdmin
  );

  /**
   * 处理登出
   */
  const handleLogout = async () => {
    setIsUserMenuOpen(false);
    await logout();
  };

  /**
   * 格式化存储使用量
   */
  const formatStorage = (bytes: number): string => {
    if (bytes < 1024) return `${bytes} B`;
    if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
    if (bytes < 1024 * 1024 * 1024) return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
    return `${(bytes / (1024 * 1024 * 1024)).toFixed(1)} GB`;
  };

  return (
    <div className="min-h-screen bg-background">
      {/* 移动端遮罩 */}
      {isMobileMenuOpen && (
        <div
          className="fixed inset-0 z-30 bg-black/50 lg:hidden"
          onClick={() => setIsMobileMenuOpen(false)}
        />
      )}

      {/* 侧边栏 */}
      <aside
        className={`fixed left-0 top-0 z-40 h-screen w-64 border-r border-border bg-sidebar transform transition-transform duration-200 ease-in-out lg:translate-x-0 ${
          isMobileMenuOpen ? "translate-x-0" : "-translate-x-full"
        }`}
      >
        <div className="flex h-full flex-col">
          {/* Logo */}
          <div className="flex h-16 items-center gap-2 border-b border-sidebar-border px-6">
            <div className="w-8 h-8 rounded-lg bg-gradient-to-br from-primary to-primary/60 flex items-center justify-center">
              <svg
                className="w-5 h-5 text-primary-foreground"
                fill="none"
                stroke="currentColor"
                viewBox="0 0 24 24"
              >
                <path
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  strokeWidth={2}
                  d="M5 8h14M5 8a2 2 0 110-4h14a2 2 0 110 4M5 8v10a2 2 0 002 2h10a2 2 0 002-2V8m-9 4h4"
                />
              </svg>
            </div>
            <span className="font-semibold text-sidebar-foreground">
              Nexus NAS
            </span>
            {/* 移动端关闭按钮 */}
            <button
              className="ml-auto lg:hidden p-1 hover:bg-sidebar-accent rounded"
              onClick={() => setIsMobileMenuOpen(false)}
            >
              <svg
                className="w-5 h-5"
                fill="none"
                stroke="currentColor"
                viewBox="0 0 24 24"
              >
                <path
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  strokeWidth={2}
                  d="M6 18L18 6M6 6l12 12"
                />
              </svg>
            </button>
          </div>

          {/* 导航菜单 */}
          <nav className="flex-1 space-y-1 p-4 overflow-y-auto">
            {/* 主导航 */}
            {mainNavItems.map((item) => (
              <NavItem
                key={item.href}
                href={item.href}
                icon={item.icon}
                label={item.label}
                isActive={pathname === item.href || pathname.startsWith(`${item.href}/`)}
                onClick={() => setIsMobileMenuOpen(false)}
              />
            ))}

            {/* 分隔线 */}
            <div className="pt-4 mt-4 border-t border-sidebar-border">
              {/* 系统导航 */}
              {filteredSystemNavItems.map((item) => (
                <NavItem
                  key={item.href}
                  href={item.href}
                  icon={item.icon}
                  label={item.label}
                  isActive={pathname === item.href || pathname.startsWith(`${item.href}/`)}
                  onClick={() => setIsMobileMenuOpen(false)}
                />
              ))}
            </div>
          </nav>

          {/* 用户信息 */}
          <div className="border-t border-sidebar-border p-4">
            {/* 存储使用情况 */}
            {user && (
              <div className="mb-3 px-3">
                <div className="flex items-center justify-between text-xs text-sidebar-foreground/60 mb-1">
                  <span>存储空间</span>
                  <span>
                    {formatStorage(user.storageUsed)} / {formatStorage(user.storageQuota)}
                  </span>
                </div>
                <div className="h-1.5 bg-sidebar-accent rounded-full overflow-hidden">
                  <div
                    className={`h-full transition-all duration-300 ${
                      user.storageUsagePercent > 90
                        ? "bg-destructive"
                        : user.storageUsagePercent > 70
                        ? "bg-yellow-500"
                        : "bg-primary"
                    }`}
                    style={{ width: `${Math.min(user.storageUsagePercent, 100)}%` }}
                  />
                </div>
              </div>
            )}

            {/* 用户卡片 */}
            <div className="relative">
              <button
                className="w-full flex items-center gap-3 p-2 rounded-md hover:bg-sidebar-accent transition-colors"
                onClick={() => setIsUserMenuOpen(!isUserMenuOpen)}
              >
                <div className="w-10 h-10 rounded-full bg-sidebar-accent flex items-center justify-center overflow-hidden">
                  {user?.avatar ? (
                    <img
                      src={user.avatar}
                      alt={user.username}
                      className="w-full h-full object-cover"
                    />
                  ) : (
                    <span className="text-sm">
                      {user?.username?.charAt(0).toUpperCase() || "👤"}
                    </span>
                  )}
                </div>
                <div className="flex-1 min-w-0 text-left">
                  <p className="text-sm font-medium text-sidebar-foreground truncate">
                    {user?.username || "用户"}
                  </p>
                  <p className="text-xs text-sidebar-foreground/60 truncate">
                    {user?.email || ""}
                  </p>
                </div>
                <svg
                  className={`w-4 h-4 text-sidebar-foreground/60 transition-transform ${
                    isUserMenuOpen ? "rotate-180" : ""
                  }`}
                  fill="none"
                  stroke="currentColor"
                  viewBox="0 0 24 24"
                >
                  <path
                    strokeLinecap="round"
                    strokeLinejoin="round"
                    strokeWidth={2}
                    d="M19 9l-7 7-7-7"
                  />
                </svg>
              </button>

              {/* 用户菜单下拉 */}
              {isUserMenuOpen && (
                <div className="absolute bottom-full left-0 right-0 mb-2 py-1 bg-popover border border-border rounded-md shadow-lg">
                  <Link
                    href={ROUTES.SETTINGS}
                    className="flex items-center gap-2 px-3 py-2 text-sm hover:bg-accent transition-colors"
                    onClick={() => setIsUserMenuOpen(false)}
                  >
                    <svg
                      className="w-4 h-4"
                      fill="none"
                      stroke="currentColor"
                      viewBox="0 0 24 24"
                    >
                      <path
                        strokeLinecap="round"
                        strokeLinejoin="round"
                        strokeWidth={2}
                        d="M16 7a4 4 0 11-8 0 4 4 0 018 0zM12 14a7 7 0 00-7 7h14a7 7 0 00-7-7z"
                      />
                    </svg>
                    个人设置
                  </Link>
                  <button
                    className="w-full flex items-center gap-2 px-3 py-2 text-sm text-destructive hover:bg-accent transition-colors"
                    onClick={handleLogout}
                  >
                    <svg
                      className="w-4 h-4"
                      fill="none"
                      stroke="currentColor"
                      viewBox="0 0 24 24"
                    >
                      <path
                        strokeLinecap="round"
                        strokeLinejoin="round"
                        strokeWidth={2}
                        d="M17 16l4-4m0 0l-4-4m4 4H7m6 4v1a3 3 0 01-3 3H6a3 3 0 01-3-3V7a3 3 0 013-3h4a3 3 0 013 3v1"
                      />
                    </svg>
                    退出登录
                  </button>
                </div>
              )}
            </div>
          </div>
        </div>
      </aside>

      {/* 主内容区域 */}
      <main className="lg:pl-64">
        {/* 顶部导航栏 */}
        <header className="sticky top-0 z-30 flex h-16 items-center gap-4 border-b border-border bg-background/95 backdrop-blur supports-[backdrop-filter]:bg-background/60 px-6">
          {/* 移动端菜单按钮 */}
          <button
            className="lg:hidden p-2 hover:bg-accent rounded-md"
            onClick={() => setIsMobileMenuOpen(true)}
          >
            <svg
              className="w-5 h-5"
              fill="none"
              stroke="currentColor"
              viewBox="0 0 24 24"
            >
              <path
                strokeLinecap="round"
                strokeLinejoin="round"
                strokeWidth={2}
                d="M4 6h16M4 12h16M4 18h16"
              />
            </svg>
          </button>

          {/* 搜索框 */}
          <div className="flex-1 max-w-md">
            <div className="relative">
              <svg
                className="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-muted-foreground"
                fill="none"
                stroke="currentColor"
                viewBox="0 0 24 24"
              >
                <path
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  strokeWidth={2}
                  d="M21 21l-6-6m2-5a7 7 0 11-14 0 7 7 0 0114 0z"
                />
              </svg>
              <input
                type="text"
                placeholder="搜索文件、设置... (Ctrl+K)"
                className="w-full h-9 pl-9 pr-4 rounded-md border border-input bg-transparent text-sm placeholder:text-muted-foreground focus:outline-none focus:ring-1 focus:ring-ring"
              />
            </div>
          </div>

          {/* 右侧操作区 */}
          <div className="flex items-center gap-2">
            {/* 通知中心 */}
            <NotificationCenter />

            {/* 主题切换 */}
            <ThemeSwitcher />
          </div>
        </header>

        {/* 页面内容 */}
        <div className="p-6">{children}</div>
      </main>
    </div>
  );
}

/**
 * 导航项组件
 */
function NavItem({
  href,
  icon,
  label,
  isActive,
  onClick,
}: {
  href: string;
  icon: string;
  label: string;
  isActive: boolean;
  onClick?: () => void;
}) {
  return (
    <Link
      href={href}
      onClick={onClick}
      className={`flex items-center gap-3 px-3 py-2 rounded-md text-sm transition-colors ${
        isActive
          ? "bg-sidebar-accent text-sidebar-accent-foreground font-medium"
          : "text-sidebar-foreground/80 hover:bg-sidebar-accent hover:text-sidebar-accent-foreground"
      }`}
    >
      <span>{icon}</span>
      <span>{label}</span>
    </Link>
  );
}
