'use client';

import { useState } from 'react';
import Link from 'next/link';
import { usePathname } from 'next/navigation';
import { cn } from '@/lib/utils';
import { useThemeStore } from '@/stores/themeStore';
import {
  Home,
  FolderOpen,
  Image,
  Sparkles,
  HardDrive,
  Container,
  Download,
  Archive,
  Users,
  FileText,
  Shield,
  Settings,
  ChevronLeft,
  ChevronRight,
  Link2,
} from 'lucide-react';

/**
 * 侧边栏组件
 * 提供主导航菜单，支持折叠/展开
 * 根据主题自动调整样式
 */

interface NavItem {
  title: string;
  href: string;
  icon: React.ComponentType<{ className?: string }>;
  badge?: string;
}

const navItems: NavItem[] = [
  { title: '仪表盘', href: '/', icon: Home },
  { title: '文件管理', href: '/files', icon: FolderOpen },
  { title: '分享管理', href: '/shares', icon: Link2 },
  { title: '媒体中心', href: '/media', icon: Image },
  { title: 'AI 相册', href: '/ai-album', icon: Sparkles },
  { title: '存储管理', href: '/storage', icon: HardDrive },
  { title: 'Docker', href: '/docker', icon: Container },
  { title: '下载中心', href: '/download', icon: Download },
  { title: '备份恢复', href: '/backup', icon: Archive },
];

const adminItems: NavItem[] = [
  { title: '用户管理', href: '/users', icon: Users },
  { title: '审计日志', href: '/audit', icon: FileText },
  { title: '安全中心', href: '/security', icon: Shield },
  { title: '系统设置', href: '/settings', icon: Settings },
];

interface SidebarProps {
  className?: string;
}

export function Sidebar({ className }: SidebarProps) {
  const pathname = usePathname();
  const [collapsed, setCollapsed] = useState(false);
  const theme = useThemeStore((state) => state.theme);

  const isActive = (href: string) => {
    if (href === '/') {
      return pathname === '/';
    }
    return pathname.startsWith(href);
  };

  // 根据主题获取侧边栏样式
  const getSidebarStyles = () => {
    switch (theme) {
      case 'spaceos':
        return {
          sidebar: 'bg-gradient-to-b from-[hsl(var(--sidebar))] to-[hsl(220,25%,4%)] border-r border-[hsl(220,20%,15%)]',
          logo: 'bg-gradient-to-br from-[hsl(250,100%,65%)] to-[hsl(280,100%,70%)]',
          activeItem: 'bg-gradient-to-r from-[hsl(250,100%,65%)] to-[hsl(280,100%,70%)] text-white shadow-lg shadow-purple-500/20',
          hoverItem: 'hover:bg-[hsl(220,20%,15%)] hover:text-[hsl(var(--sidebar-foreground))]',
          divider: 'border-[hsl(220,20%,15%)]',
          storageBar: 'bg-gradient-to-r from-[hsl(250,100%,65%)] to-[hsl(280,100%,70%)]',
        };
      case 'apple':
        return {
          sidebar: 'bg-[hsl(var(--sidebar))] border-r border-[hsl(var(--border))] backdrop-blur-xl',
          logo: 'bg-[hsl(211,100%,50%)]',
          activeItem: 'bg-[hsl(211,100%,50%)] text-white',
          hoverItem: 'hover:bg-[hsl(var(--accent))] hover:text-[hsl(var(--accent-foreground))]',
          divider: 'border-[hsl(var(--border))]',
          storageBar: 'bg-[hsl(211,100%,50%)]',
        };
      case 'minimal':
      default:
        return {
          sidebar: 'bg-[hsl(var(--sidebar))] border-r border-[hsl(var(--border))]',
          logo: 'bg-[hsl(var(--primary))]',
          activeItem: 'bg-[hsl(var(--primary))] text-[hsl(var(--primary-foreground))]',
          hoverItem: 'hover:bg-[hsl(var(--accent))] hover:text-[hsl(var(--accent-foreground))]',
          divider: 'border-[hsl(var(--border))]',
          storageBar: 'bg-[hsl(var(--primary))]',
        };
    }
  };

  const styles = getSidebarStyles();

  return (
    <aside
      className={cn(
        'flex flex-col transition-all duration-300',
        styles.sidebar,
        collapsed ? 'w-16' : 'w-64',
        className
      )}
    >
      {/* Logo */}
      <div className={cn('flex h-16 items-center justify-between border-b px-4', styles.divider)}>
        {!collapsed && (
          <Link href="/" className="flex items-center gap-2">
            <div className={cn('flex h-8 w-8 items-center justify-center rounded-lg', styles.logo)}>
              <span className="text-lg font-bold text-white">N</span>
            </div>
            <span className="text-lg font-semibold">Nexus NAS</span>
          </Link>
        )}
        <button
          onClick={() => setCollapsed(!collapsed)}
          className="flex h-8 w-8 items-center justify-center rounded-md hover:bg-accent"
          aria-label={collapsed ? '展开侧边栏' : '折叠侧边栏'}
        >
          {collapsed ? (
            <ChevronRight className="h-4 w-4" />
          ) : (
            <ChevronLeft className="h-4 w-4" />
          )}
        </button>
      </div>

      {/* 主导航 */}
      <nav className="flex-1 space-y-1 p-2">
        <div className="space-y-1">
          {navItems.map((item) => (
            <Link
              key={item.href}
              href={item.href}
              className={cn(
                'flex items-center gap-3 rounded-lg px-3 py-2 text-sm transition-all duration-200',
                isActive(item.href)
                  ? styles.activeItem
                  : cn('text-muted-foreground', styles.hoverItem),
                collapsed && 'justify-center px-2'
              )}
              title={collapsed ? item.title : undefined}
            >
              <item.icon className="h-5 w-5 flex-shrink-0" />
              {!collapsed && <span>{item.title}</span>}
              {!collapsed && item.badge && (
                <span className="ml-auto rounded-full bg-primary/20 px-2 py-0.5 text-xs">
                  {item.badge}
                </span>
              )}
            </Link>
          ))}
        </div>

        {/* 分隔线 */}
        <div className={cn('my-4 border-t', styles.divider)} />

        {/* 管理员导航 */}
        <div className="space-y-1">
          {!collapsed && (
            <p className="px-3 py-2 text-xs font-medium text-muted-foreground">
              管理
            </p>
          )}
          {adminItems.map((item) => (
            <Link
              key={item.href}
              href={item.href}
              className={cn(
                'flex items-center gap-3 rounded-lg px-3 py-2 text-sm transition-all duration-200',
                isActive(item.href)
                  ? styles.activeItem
                  : cn('text-muted-foreground', styles.hoverItem),
                collapsed && 'justify-center px-2'
              )}
              title={collapsed ? item.title : undefined}
            >
              <item.icon className="h-5 w-5 flex-shrink-0" />
              {!collapsed && <span>{item.title}</span>}
            </Link>
          ))}
        </div>
      </nav>

      {/* 底部存储信息 */}
      {!collapsed && (
        <div className={cn('border-t p-4', styles.divider)}>
          <div className="space-y-2">
            <div className="flex items-center justify-between text-sm">
              <span className="text-muted-foreground">存储空间</span>
              <span className="font-medium">45%</span>
            </div>
            <div className="h-2 overflow-hidden rounded-full bg-secondary">
              <div
                className={cn('h-full transition-all', styles.storageBar)}
                style={{ width: '45%' }}
              />
            </div>
            <p className="text-xs text-muted-foreground">
              4.5 GB / 10 GB
            </p>
          </div>
        </div>
      )}
    </aside>
  );
}
