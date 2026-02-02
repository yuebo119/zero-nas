'use client';

import { useState } from 'react';
import { useAuth } from '@/hooks/useAuth';
import { Button } from '@/components/ui/button';
import { GlobalSearch } from '@/components/common/GlobalSearch';
import {
  Search,
  Bell,
  Upload,
  Sun,
  Moon,
  User,
  LogOut,
  Settings,
} from 'lucide-react';
import { cn } from '@/lib/utils';

/**
 * 顶部导航栏组件
 * 提供搜索、通知、用户菜单等功能
 */

interface HeaderProps {
  className?: string;
}

export function Header({ className }: HeaderProps) {
  const { user, logout } = useAuth();
  const [showUserMenu, setShowUserMenu] = useState(false);
  const [isDark, setIsDark] = useState(true);
  // showSearch 和 setShowSearch 已移除，未使用

  const handleLogout = async () => {
    await logout();
    window.location.href = '/login';
  };

  // 打开全局搜索
  const openSearch = () => {
    // 触发 Cmd+K 事件来打开搜索
    const event = new KeyboardEvent('keydown', {
      key: 'k',
      metaKey: true,
      ctrlKey: true,
      bubbles: true,
    });
    document.dispatchEvent(event);
  };

  return (
    <>
      <header
        className={cn(
          'flex h-16 items-center justify-between border-b bg-card px-6',
          className
        )}
      >
        {/* 搜索框 - 点击打开全局搜索 */}
        <div className="flex flex-1 items-center gap-4">
          <button
            onClick={openSearch}
            className="relative w-full max-w-md flex items-center gap-2 rounded-md border bg-background px-3 py-2 text-sm text-muted-foreground hover:bg-accent/50 transition-colors"
          >
            <Search className="h-4 w-4" />
            <span>搜索文件、设置...</span>
            <kbd className="ml-auto hidden sm:inline-flex h-5 items-center gap-1 rounded border bg-muted px-1.5 font-mono text-xs">
              <span className="text-xs">⌘</span>K
            </kbd>
          </button>
        </div>

        {/* 右侧操作区 */}
        <div className="flex items-center gap-2">
          {/* 上传按钮 */}
          <Button variant="outline" size="sm" className="gap-2">
            <Upload className="h-4 w-4" />
            <span className="hidden sm:inline">上传</span>
          </Button>

          {/* 主题切换 */}
          <Button
            variant="ghost"
            size="icon"
            onClick={() => setIsDark(!isDark)}
            aria-label="切换主题"
          >
            {isDark ? (
              <Sun className="h-5 w-5" />
            ) : (
              <Moon className="h-5 w-5" />
            )}
          </Button>

          {/* 通知 */}
          <Button variant="ghost" size="icon" className="relative" aria-label="通知">
            <Bell className="h-5 w-5" />
            <span className="absolute right-1 top-1 h-2 w-2 rounded-full bg-red-500" />
          </Button>

          {/* 用户菜单 */}
          <div className="relative">
            <Button
              variant="ghost"
              size="icon"
              onClick={() => setShowUserMenu(!showUserMenu)}
              className="rounded-full"
              aria-label="用户菜单"
            >
              {user?.avatar ? (
                <img
                  src={user.avatar}
                  alt={user.username}
                  className="h-8 w-8 rounded-full"
                />
              ) : (
                <div className="flex h-8 w-8 items-center justify-center rounded-full bg-primary text-primary-foreground">
                  {user?.username?.charAt(0).toUpperCase() || 'U'}
                </div>
              )}
            </Button>

            {/* 下拉菜单 */}
            {showUserMenu && (
              <div className="absolute right-0 top-full z-50 mt-2 w-56 rounded-lg border bg-card p-2 shadow-lg">
                <div className="border-b px-3 py-2">
                  <p className="font-medium">{user?.username || '用户'}</p>
                  <p className="text-sm text-muted-foreground">
                    {user?.email || 'user@example.com'}
                  </p>
                </div>
                <div className="py-1">
                  <button
                    className="flex w-full items-center gap-2 rounded-md px-3 py-2 text-sm hover:bg-accent"
                    onClick={() => setShowUserMenu(false)}
                  >
                    <User className="h-4 w-4" />
                    个人资料
                  </button>
                  <button
                    className="flex w-full items-center gap-2 rounded-md px-3 py-2 text-sm hover:bg-accent"
                    onClick={() => setShowUserMenu(false)}
                  >
                    <Settings className="h-4 w-4" />
                    设置
                  </button>
                </div>
                <div className="border-t py-1">
                  <button
                    className="flex w-full items-center gap-2 rounded-md px-3 py-2 text-sm text-red-500 hover:bg-accent"
                    onClick={handleLogout}
                  >
                    <LogOut className="h-4 w-4" />
                    退出登录
                  </button>
                </div>
              </div>
            )}
          </div>
        </div>
      </header>

      {/* 全局搜索组件 */}
      <GlobalSearch />
    </>
  );
}
