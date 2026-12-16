'use client';

import { memo, useMemo, useCallback } from 'react';
import { useTranslations } from 'next-intl';
import { Link, usePathname } from '@/i18n/navigation';
import { useAuthStore } from '@/stores/authStore';
import { usePermissionStore } from '@/stores/permissionStore';
import { usePublicSiteSettings } from '@/hooks/useSettings';
import { ROUTES } from '@/lib/constants';
import { FeaturePermission, UserRole } from '@/types/user';

/**
 * 导航项配置
 */
interface NavItemConfig {
  href: string;
  icon: string;
  /** 翻译键（对应 common.nav 命名空间下的键名） */
  labelKey: string;
  /** 仅管理员可见（已废弃，使用 roles 或 permissions） */
  adminOnly?: boolean;
  /** 允许访问的角色列表 */
  roles?: UserRole[];
  /** 需要的权限（满足任一即可） */
  permissions?: FeaturePermission[];
  /** 最低角色级别 */
  minRole?: UserRole;
}

/**
 * 角色级别映射（数值越小级别越高）
 */
const ROLE_LEVEL: Record<UserRole, number> = {
  admin: 0,
  power: 1,
  user: 2,
  guest: 3,
};

/**
 * 主导航项 - 静态配置，不会变化
 * label 改为 labelKey，使用翻译键替代硬编码中文
 */
const mainNavItems: NavItemConfig[] = [
  { href: ROUTES.DASHBOARD, icon: '📊', labelKey: 'dashboard' },
  { 
    href: ROUTES.FILES, 
    icon: '📁', 
    labelKey: 'files',
    permissions: [FeaturePermission.FileRead],
  },
  { 
    href: '/shares', 
    icon: '🔗', 
    labelKey: 'shares',
    permissions: [FeaturePermission.ShareCreate, FeaturePermission.ShareManage],
  },
  { 
    href: ROUTES.MEDIA, 
    icon: '🖼️', 
    labelKey: 'media',
    permissions: [FeaturePermission.FileRead],
  },
  { 
    href: ROUTES.AI_ALBUM, 
    icon: '🤖', 
    labelKey: 'aiAlbum',
    permissions: [FeaturePermission.AIAlbumView],
  },
  { 
    href: ROUTES.ASSISTANT, 
    icon: '✨', 
    labelKey: 'assistant',
    permissions: [FeaturePermission.AIAlbumView],
  },
  { 
    href: ROUTES.STORAGE, 
    icon: '💾', 
    labelKey: 'storage',
    minRole: 'power',
  },
  { 
    href: ROUTES.DOCKER, 
    icon: '🐳', 
    labelKey: 'docker',
    permissions: [FeaturePermission.DockerView],
  },
  { 
    href: ROUTES.DOWNLOAD, 
    icon: '⬇️', 
    labelKey: 'download',
    permissions: [FeaturePermission.DownloadView],
  },
  { 
    href: ROUTES.BACKUP, 
    icon: '💿', 
    labelKey: 'backup',
    permissions: [FeaturePermission.BackupView],
  },
];

/**
 * 系统导航项 - 静态配置
 */
const systemNavItems: NavItemConfig[] = [
  { 
    href: ROUTES.HEALTH, 
    icon: '🩺', 
    labelKey: 'health', 
    adminOnly: true,
    permissions: [FeaturePermission.SettingsView],
  },
  { 
    href: ROUTES.USERS, 
    icon: '👥', 
    labelKey: 'users', 
    adminOnly: true,
    permissions: [FeaturePermission.UserView],
  },
  { 
    href: ROUTES.AUDIT, 
    icon: '📋', 
    labelKey: 'audit', 
    adminOnly: true,
    permissions: [FeaturePermission.AuditView],
  },
  { 
    href: ROUTES.SCHEDULER, 
    icon: '⏱️', 
    labelKey: 'scheduler', 
    adminOnly: true,
    permissions: [FeaturePermission.SettingsView],
  },
  { 
    href: ROUTES.SECURITY, 
    icon: '🔒', 
    labelKey: 'security', 
    adminOnly: true,
    permissions: [FeaturePermission.SettingsView],
  },
  { 
    href: ROUTES.SETTINGS, 
    icon: '⚙️', 
    labelKey: 'settings',
    permissions: [FeaturePermission.SettingsView],
  },
];

/**
 * 格式化存储使用量
 */
function formatStorage(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  if (bytes < 1024 * 1024 * 1024) return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
  return `${(bytes / (1024 * 1024 * 1024)).toFixed(1)} GB`;
}

/**
 * 导航项组件 - 使用 memo 避免不必要的重渲染
 */
const NavItem = memo(function NavItem({
  href: _href,
  icon,
  label,
  isActive,
  isPending,
  onClick,
}: {
  href: string;
  icon: string;
  label: string;
  isActive: boolean;
  isPending?: boolean;
  onClick?: () => void;
}) {
  return (
    <button
      onClick={onClick}
      className={`w-full flex items-center gap-3 px-3 py-2 rounded-md text-sm transition-all duration-150 ${
        isActive
          ? 'bg-sidebar-accent text-sidebar-accent-foreground font-medium'
          : isPending
          ? 'bg-sidebar-accent/50 text-sidebar-accent-foreground'
          : 'text-sidebar-foreground/80 hover:bg-sidebar-accent hover:text-sidebar-accent-foreground'
      }`}
    >
      <span className={isPending ? 'animate-pulse' : ''}>{icon}</span>
      <span>{label}</span>
      {isPending && (
        <span className="ml-auto">
          <svg className="w-4 h-4 animate-spin" viewBox="0 0 24 24" fill="none">
            <circle className="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" strokeWidth="4" />
            <path className="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8V0C5.373 0 0 5.373 0 12h4zm2 5.291A7.962 7.962 0 014 12H0c0 3.042 1.135 5.824 3 7.938l3-2.647z" />
          </svg>
        </span>
      )}
    </button>
  );
});

/**
 * 用户信息卡片 - 独立组件
 * 使用 useTranslations 获取翻译文本
 */
const UserCard = memo(function UserCard({
  isOpen,
  onToggle,
  onLogout,
}: {
  isOpen: boolean;
  onToggle: () => void;
  onLogout: () => void;
}) {
  const user = useAuthStore((state) => state.user);
  const t = useTranslations('common');

  return (
    <div className="relative">
      <button
        className="w-full flex items-center gap-3 p-2 rounded-md hover:bg-sidebar-accent transition-colors"
        onClick={onToggle}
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
              {user?.username?.charAt(0).toUpperCase() || '👤'}
            </span>
          )}
        </div>
        <div className="flex-1 min-w-0 text-left">
          <p className="text-sm font-medium text-sidebar-foreground truncate">
            {user?.username || t('user.defaultName')}
          </p>
          <p className="text-xs text-sidebar-foreground/60 truncate">
            {user?.email || ''}
          </p>
        </div>
        <svg
          className={`w-4 h-4 text-sidebar-foreground/60 transition-transform ${
            isOpen ? 'rotate-180' : ''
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

      {isOpen && (
        <div className="absolute bottom-full left-0 right-0 mb-2 py-1 bg-popover border border-border rounded-md shadow-lg">
          <Link
            href={ROUTES.SETTINGS}
            className="flex items-center gap-2 px-3 py-2 text-sm hover:bg-accent transition-colors"
            onClick={onToggle}
          >
            <svg className="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
              <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M16 7a4 4 0 11-8 0 4 4 0 018 0zM12 14a7 7 0 00-7 7h14a7 7 0 00-7-7z" />
            </svg>
            {t('nav.personalSettings')}
          </Link>
          <button
            className="w-full flex items-center gap-2 px-3 py-2 text-sm text-destructive hover:bg-accent transition-colors"
            onClick={onLogout}
          >
            <svg className="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
              <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M17 16l4-4m0 0l-4-4m4 4H7m6 4v1a3 3 0 01-3 3H6a3 3 0 01-3-3V7a3 3 0 013-3h4a3 3 0 013 3v1" />
            </svg>
            {t('user.logout')}
          </button>
        </div>
      )}
    </div>
  );
});

/**
 * 存储使用情况 - 独立组件
 * 使用 useTranslations 获取翻译文本
 */
const StorageUsage = memo(function StorageUsage() {
  const user = useAuthStore((state) => state.user);
  const t = useTranslations('common');

  if (!user) return null;

  const unlimited = user.storageQuota < 0;

  return (
    <div className="mb-3 px-3">
      <div className="flex items-center justify-between text-xs text-sidebar-foreground/60 mb-1">
        <span>{t('user.storageSpace')}</span>
        <span>
          {formatStorage(user.storageUsed)} /{' '}
          {unlimited ? t('user.unlimited') : formatStorage(user.storageQuota)}
        </span>
      </div>
      <div className="h-1.5 bg-sidebar-accent rounded-full overflow-hidden">
        <div
          className={`h-full transition-all duration-300 ${
            user.storageUsagePercent > 90
              ? 'bg-destructive'
              : user.storageUsagePercent > 70
              ? 'bg-yellow-500'
              : 'bg-primary'
          }`}
          style={{ width: `${Math.min(user.storageUsagePercent, 100)}%` }}
        />
      </div>
    </div>
  );
});

interface DashboardSidebarProps {
  isMobileMenuOpen: boolean;
  onCloseMobileMenu: () => void;
  pendingPath: string | null;
  onNavigate: (href: string) => void;
  isUserMenuOpen: boolean;
  onToggleUserMenu: () => void;
  onLogout: () => void;
}

/**
 * Dashboard 侧边栏组件
 * 独立出来以减少主布局的复杂度，提高渲染性能
 * 
 * 国际化：使用 useTranslations 从 common.nav 命名空间获取导航文本
 */
export const DashboardSidebar = memo(function DashboardSidebar({
  isMobileMenuOpen,
  onCloseMobileMenu,
  pendingPath,
  onNavigate,
  isUserMenuOpen,
  onToggleUserMenu,
  onLogout,
}: DashboardSidebarProps) {
  const pathname = usePathname();
  const user = useAuthStore((state) => state.user);
  const { hasAnyPermission } = usePermissionStore();
  const { data: siteSettings } = usePublicSiteSettings();
  const isAdmin = user?.role === 'admin';
  const userRole = user?.role || 'guest';
  const t = useTranslations('common.nav');

  /**
   * 检查导航项是否可见
   */
  const isNavItemVisible = useCallback(
    (item: NavItemConfig): boolean => {
      // 管理员可以看到所有项
      if (isAdmin) return true;

      // 检查 adminOnly（向后兼容）
      if (item.adminOnly && !isAdmin) return false;

      // 检查角色列表
      if (item.roles && item.roles.length > 0) {
        if (!item.roles.includes(userRole)) return false;
      }

      // 检查最低角色级别
      if (item.minRole) {
        const userLevel = ROLE_LEVEL[userRole];
        const requiredLevel = ROLE_LEVEL[item.minRole];
        if (userLevel > requiredLevel) return false;
      }

      // 检查权限
      if (item.permissions && item.permissions.length > 0) {
        if (!hasAnyPermission(item.permissions)) return false;
      }

      return true;
    },
    [isAdmin, userRole, hasAnyPermission]
  );

  // 使用 useMemo 缓存过滤后的主导航项
  const filteredMainNavItems = useMemo(
    () => mainNavItems.filter(isNavItemVisible),
    [isNavItemVisible]
  );

  // 使用 useMemo 缓存过滤后的系统导航项
  const filteredSystemNavItems = useMemo(
    () => systemNavItems.filter(isNavItemVisible),
    [isNavItemVisible]
  );

  return (
    <aside
      className={`fixed left-0 top-0 z-40 h-screen w-64 border-r border-sidebar-border bg-sidebar transform transition-transform duration-200 ease-in-out lg:translate-x-0 ${
        isMobileMenuOpen ? 'translate-x-0' : '-translate-x-full'
      }`}
    >
      <div className="flex h-full flex-col">
        {/* Logo 与站点名（来自公开站点设置，未配置时回退默认） */}
        <div className="flex h-16 items-center gap-2 border-b border-sidebar-border px-6">
          {siteSettings?.logo ? (
            <img
              src={siteSettings.logo}
              alt={siteSettings.name || 'logo'}
              className="w-8 h-8 rounded-lg object-cover"
            />
          ) : (
            <div className="w-8 h-8 rounded-lg bg-sidebar-primary flex items-center justify-center">
              <svg
                className="w-5 h-5 text-sidebar-primary-foreground"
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
          )}
          <span className="font-semibold text-sidebar-foreground truncate">
            {siteSettings?.name || 'Nexus NAS'}
          </span>
          {/* 移动端关闭按钮 */}
          <button
            className="ml-auto lg:hidden p-1 hover:bg-sidebar-accent rounded text-sidebar-foreground"
            onClick={onCloseMobileMenu}
          >
            <svg className="w-5 h-5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
              <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M6 18L18 6M6 6l12 12" />
            </svg>
          </button>
        </div>

        {/* 导航菜单 */}
        <nav className="flex-1 space-y-1 p-4 overflow-y-auto">
          {/* 主导航 */}
          {filteredMainNavItems.map((item) => (
            <NavItem
              key={item.href}
              href={item.href}
              icon={item.icon}
              label={t(item.labelKey)}
              isActive={pathname === item.href || pathname.startsWith(`${item.href}/`)}
              isPending={pendingPath === item.href}
              onClick={() => onNavigate(item.href)}
            />
          ))}

          {/* 分隔线 - 仅在有系统导航项时显示 */}
          {filteredSystemNavItems.length > 0 && (
            <div className="pt-4 mt-4 border-t border-sidebar-border">
              {/* 系统导航 */}
              {filteredSystemNavItems.map((item) => (
                <NavItem
                  key={item.href}
                  href={item.href}
                  icon={item.icon}
                  label={t(item.labelKey)}
                  isActive={pathname === item.href || pathname.startsWith(`${item.href}/`)}
                  isPending={pendingPath === item.href}
                  onClick={() => onNavigate(item.href)}
                />
              ))}
            </div>
          )}
        </nav>

        {/* 用户信息 */}
        <div className="border-t border-sidebar-border p-4">
          <StorageUsage />
          <UserCard
            isOpen={isUserMenuOpen}
            onToggle={onToggleUserMenu}
            onLogout={onLogout}
          />
        </div>
      </div>
    </aside>
  );
});
