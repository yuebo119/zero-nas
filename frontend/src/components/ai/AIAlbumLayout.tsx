/**
 * AI 相册页面布局组件
 * 提供统一的页面结构：顶部导航 + 主内容区 + 侧边状态区
 * 支持响应式布局，移动端使用底部导航
 * Requirements: 2.1, 9.1
 */

'use client';

import React, { useState, useCallback } from 'react';
import { motion, AnimatePresence } from 'framer-motion';
import { cn } from '@/lib/utils';
import { Button } from '@/components/ui/button';
import { ScrollArea } from '@/components/ui/scroll-area';
import { useTranslations } from 'next-intl';
import {
  Users,
  Search,
  Tags,
  Settings,
  ChevronLeft,
  ChevronRight,
  Menu,
  X,
  Sparkles,
  Brain,
  ImageIcon,
} from 'lucide-react';
import { useIsMobile, useIsTablet } from '@/hooks/useMediaQuery';

/**
 * 视图模式类型
 */
export type ViewMode = 'persons' | 'person-detail' | 'search' | 'tags';

/**
 * 导航项配置
 */
interface _NavItem {
  id: ViewMode;
  label: string;
  icon: React.ReactNode;
  description?: string;
}

/**
 * 布局组件属性
 */
export interface AIAlbumLayoutProps {
  /** 主内容区 */
  children: React.ReactNode;
  /** 侧边栏内容（状态卡片等） */
  sidebar?: React.ReactNode;
  /** 顶部导航区内容 */
  header?: React.ReactNode;
  /** 当前视图模式 */
  viewMode?: ViewMode;
  /** 视图模式变更回调 */
  onViewModeChange?: (mode: ViewMode) => void;
  /** 是否显示返回按钮 */
  showBackButton?: boolean;
  /** 返回按钮点击回调 */
  onBack?: () => void;
  /** 页面标题 */
  title?: string;
  /** 页面副标题 */
  subtitle?: string;
}

/**
 * 导航项列表（使用翻译键）
 */
const NAV_ITEM_KEYS: { id: ViewMode; labelKey: string; icon: React.ReactNode; descKey: string }[] = [
  {
    id: 'persons',
    labelKey: 'layout.persons',
    icon: <Users className="h-5 w-5" />,
    descKey: 'layout.browsePersons',
  },
  {
    id: 'search',
    labelKey: 'layout.search',
    icon: <Search className="h-5 w-5" />,
    descKey: 'layout.searchPhotos',
  },
  {
    id: 'tags',
    labelKey: 'layout.tags',
    icon: <Tags className="h-5 w-5" />,
    descKey: 'layout.browseTags',
  },
];

/**
 * AI 相册页面布局组件
 */
export function AIAlbumLayout({
  children,
  sidebar,
  header,
  viewMode = 'persons',
  onViewModeChange,
  showBackButton = false,
  onBack,
  title,
  subtitle,
}: AIAlbumLayoutProps) {
  const t = useTranslations('ai');
  const isMobile = useIsMobile();
  const isTablet = useIsTablet();
  const [sidebarCollapsed, setSidebarCollapsed] = useState(false);
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);

  // 切换侧边栏折叠状态
  const toggleSidebar = useCallback(() => {
    setSidebarCollapsed((prev) => !prev);
  }, []);

  // 切换移动端菜单
  const toggleMobileMenu = useCallback(() => {
    setMobileMenuOpen((prev) => !prev);
  }, []);

  // 处理导航点击
  const handleNavClick = useCallback(
    (mode: ViewMode) => {
      onViewModeChange?.(mode);
      setMobileMenuOpen(false);
    },
    [onViewModeChange]
  );

  // 渲染导航项
  const renderNavItem = (item: typeof NAV_ITEM_KEYS[0], isActive: boolean) => (
    <Button
      key={item.id}
      variant={isActive ? 'secondary' : 'ghost'}
      className={cn(
        'w-full justify-start gap-3 h-11',
        isActive && 'bg-primary/10 text-primary'
      )}
      onClick={() => handleNavClick(item.id)}
    >
      {item.icon}
      <span className="flex-1 text-left">{t(item.labelKey)}</span>
    </Button>
  );

  // 移动端底部导航
  const renderMobileBottomNav = () => (
    <motion.nav
      initial={{ y: 100 }}
      animate={{ y: 0 }}
      className="fixed bottom-0 left-0 right-0 z-50 bg-background/95 backdrop-blur-lg border-t safe-area-bottom"
    >
      <div className="flex items-center justify-around h-16 px-2">
        {NAV_ITEM_KEYS.map((item) => {
          const isActive = viewMode === item.id;
          return (
            <Button
              key={item.id}
              variant="ghost"
              className={cn(
                'flex-1 flex-col gap-1 h-14 rounded-xl',
                isActive && 'bg-primary/10 text-primary'
              )}
              onClick={() => handleNavClick(item.id)}
            >
              {item.icon}
              <span className="text-xs">{t(item.labelKey)}</span>
            </Button>
          );
        })}
        <Button
          variant="ghost"
          className="flex-1 flex-col gap-1 h-14 rounded-xl"
          onClick={toggleMobileMenu}
        >
          <Settings className="h-5 w-5" />
          <span className="text-xs">{t('layout.more')}</span>
        </Button>
      </div>
    </motion.nav>
  );

  // 移动端菜单抽屉
  const renderMobileMenu = () => (
    <AnimatePresence>
      {mobileMenuOpen && (
        <>
          {/* 遮罩层 */}
          <motion.div
            initial={{ opacity: 0 }}
            animate={{ opacity: 1 }}
            exit={{ opacity: 0 }}
            className="fixed inset-0 z-50 bg-black/50"
            onClick={toggleMobileMenu}
          />
          {/* 菜单面板 */}
          <motion.div
            initial={{ y: '100%' }}
            animate={{ y: 0 }}
            exit={{ y: '100%' }}
            transition={{ type: 'spring', damping: 25, stiffness: 300 }}
            className="fixed bottom-0 left-0 right-0 z-50 bg-background rounded-t-3xl max-h-[80vh] overflow-hidden"
          >
            <div className="p-4">
              {/* 拖动指示器 */}
              <div className="w-12 h-1.5 bg-muted rounded-full mx-auto mb-4" />
              
              {/* 标题 */}
              <div className="flex items-center justify-between mb-4">
                <h3 className="text-lg font-semibold">{t('layout.albumSettings')}</h3>
                <Button variant="ghost" size="icon" onClick={toggleMobileMenu}>
                  <X className="h-5 w-5" />
                </Button>
              </div>
              
              {/* 侧边栏内容 */}
              <ScrollArea className="h-[60vh]">
                {sidebar}
              </ScrollArea>
            </div>
          </motion.div>
        </>
      )}
    </AnimatePresence>
  );

  // 桌面端侧边栏
  const renderDesktopSidebar = () => (
    <motion.aside
      initial={false}
      animate={{ width: sidebarCollapsed ? 64 : 280 }}
      transition={{ type: 'spring', damping: 25, stiffness: 300 }}
      className={cn(
        'hidden lg:flex flex-col border-r bg-muted/30',
        'h-[calc(100vh-4rem)]'
      )}
    >
      {/* 侧边栏头部 */}
      <div className="flex items-center justify-between p-4 border-b">
        {!sidebarCollapsed && (
          <div className="flex items-center gap-2">
            <div className="p-2 rounded-lg bg-primary/10">
              <Brain className="h-5 w-5 text-primary" />
            </div>
            <span className="font-semibold">{t('layout.album')}</span>
          </div>
        )}
        <Button
          variant="ghost"
          size="icon"
          onClick={toggleSidebar}
          aria-label={t('layout.toggleSidebar')}
          aria-expanded={!sidebarCollapsed}
          className="shrink-0"
        >
          {sidebarCollapsed ? (
            <ChevronRight className="h-4 w-4" />
          ) : (
            <ChevronLeft className="h-4 w-4" />
          )}
        </Button>
      </div>

      {/* 导航列表 */}
      <nav className="flex-1 p-2 space-y-1">
        {NAV_ITEM_KEYS.map((item) => {
          const isActive = viewMode === item.id;
          if (sidebarCollapsed) {
            return (
              <Button
                key={item.id}
                variant={isActive ? 'secondary' : 'ghost'}
                size="icon"
                className={cn(
                  'w-full h-11',
                  isActive && 'bg-primary/10 text-primary'
                )}
                onClick={() => handleNavClick(item.id)}
                title={t(item.labelKey)}
              >
                {item.icon}
              </Button>
            );
          }
          return renderNavItem(item, isActive);
        })}
      </nav>

      {/* 侧边栏内容（状态卡片等） */}
      {!sidebarCollapsed && sidebar && (
        <div className="p-4 border-t">
          <ScrollArea className="h-[300px]">{sidebar}</ScrollArea>
        </div>
      )}
    </motion.aside>
  );

  // 平板端侧边栏（可折叠）
  const renderTabletSidebar = () => (
    <motion.aside
      initial={false}
      animate={{ width: sidebarCollapsed ? 0 : 280 }}
      transition={{ type: 'spring', damping: 25, stiffness: 300 }}
      className={cn(
        'hidden md:flex lg:hidden flex-col border-r bg-muted/30 overflow-hidden',
        'h-[calc(100vh-4rem)]'
      )}
    >
      {!sidebarCollapsed && (
        <>
          {/* 导航列表 */}
          <nav className="flex-1 p-2 space-y-1">
            {NAV_ITEM_KEYS.map((item) => renderNavItem(item, viewMode === item.id))}
          </nav>

          {/* 侧边栏内容 */}
          {sidebar && (
            <div className="p-4 border-t">
              <ScrollArea className="h-[300px]">{sidebar}</ScrollArea>
            </div>
          )}
        </>
      )}
    </motion.aside>
  );

  return (
    <div className="flex flex-col h-full">
      {/* 顶部导航区 */}
      <header className="sticky top-0 z-40 bg-background/95 backdrop-blur-lg border-b">
        <div className="flex items-center h-16 px-4 gap-4">
          {/* 返回按钮 */}
          {showBackButton && (
            <Button variant="ghost" size="icon" onClick={onBack}>
              <ChevronLeft className="h-5 w-5" />
            </Button>
          )}

          {/* 移动端菜单按钮 */}
          {isMobile && !showBackButton && (
            <Button variant="ghost" size="icon" onClick={toggleMobileMenu}>
              <Menu className="h-5 w-5" />
            </Button>
          )}

          {/* 平板端侧边栏切换按钮 */}
          {isTablet && (
            <Button variant="ghost" size="icon" onClick={toggleSidebar}>
              <Menu className="h-5 w-5" />
            </Button>
          )}

          {/* 标题区域 */}
          <div className="flex-1 min-w-0">
            <div className="flex items-center gap-2">
              <Sparkles className="h-5 w-5 text-primary shrink-0" />
              <h1 className="text-lg font-semibold truncate">{title}</h1>
            </div>
            {subtitle && (
              <p className="text-sm text-muted-foreground truncate">{subtitle}</p>
            )}
          </div>

          {/* 自定义头部内容 */}
          {header}
        </div>
      </header>

      {/* 主体区域 */}
      <div className="flex flex-1 overflow-hidden">
        {/* 桌面端侧边栏 */}
        {renderDesktopSidebar()}

        {/* 平板端侧边栏 */}
        {renderTabletSidebar()}

        {/* 主内容区 */}
        <main
          className={cn(
            'flex-1 overflow-auto',
            isMobile && 'pb-20' // 为底部导航留出空间
          )}
        >
          {children}
        </main>
      </div>

      {/* 移动端底部导航 */}
      {isMobile && renderMobileBottomNav()}

      {/* 移动端菜单抽屉 */}
      {isMobile && renderMobileMenu()}
    </div>
  );
}
