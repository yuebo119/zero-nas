'use client';

import { useTranslations } from 'next-intl';
import { ChevronRight, ChevronLeft, Home, MoreHorizontal, Folder } from 'lucide-react';
import { cn } from '@/lib/utils';
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu';
import {
  Tooltip,
  TooltipContent,
  TooltipProvider,
  TooltipTrigger,
} from '@/components/ui/tooltip';
import { Button } from '@/components/ui/button';
import type { Breadcrumb } from '@/types/file';

/**
 * 面包屑导航项接口（扩展）
 */
interface BreadcrumbItem {
  /** 文件夹 ID，null 表示根目录 */
  id: string | null;
  /** 文件夹名称 */
  name: string;
  /** 完整路径（用于工具提示） */
  path?: string;
}

/**
 * 面包屑导航组件属性
 */
interface BreadcrumbsProps {
  /** 面包屑数据 */
  breadcrumbs: Breadcrumb[];
  /** 根目录名称 */
  rootName?: string;
  /** 最大可见项数，超出则折叠，默认为 4 */
  maxVisible?: number;
  /** 点击面包屑项的回调 */
  onNavigate: (folderId: string | null) => void;
  /** 自定义类名 */
  className?: string;
}

/**
 * 面包屑导航组件
 * 
 * 功能特性：
 * - 显示完整目录路径
 * - 路径过长时自动折叠中间路径
 * - 折叠的路径可通过下拉菜单访问
 * - 返回上级目录快捷按钮
 * - 悬停时显示完整路径工具提示
 */
export function Breadcrumbs({
  breadcrumbs,
  rootName,
  maxVisible = 4,
  onNavigate,
  className,
}: BreadcrumbsProps) {
  const t = useTranslations('common');
  // 如果未提供 rootName，使用翻译文本
  const displayRootName = rootName || t('nav.files');

  // 构建完整的面包屑项列表（包含根目录）
  const allItems: BreadcrumbItem[] = [
    { id: null, name: displayRootName, path: '/' },
    ...breadcrumbs.map((item, index) => ({
      id: item.id,
      name: item.name,
      path: '/' + breadcrumbs.slice(0, index + 1).map(b => b.name).join('/'),
    })),
  ];

  // 计算需要折叠的项
  const needsCollapse = allItems.length > maxVisible;
  
  // 折叠逻辑：保留第一项（根目录）+ 省略号 + 最后两项
  const visibleItems: BreadcrumbItem[] = needsCollapse
    ? [
        allItems[0], // 根目录
        ...allItems.slice(-2), // 最后两项（父目录和当前目录）
      ]
    : allItems;

  // 被折叠的中间项（用于下拉菜单）
  const collapsedItems: BreadcrumbItem[] = needsCollapse
    ? allItems.slice(1, -2) // 除了第一项和最后两项
    : [];

  // 获取上级目录 ID
  const parentFolderId = allItems.length > 1 
    ? allItems[allItems.length - 2].id 
    : null;

  // 是否在根目录
  const isAtRoot = breadcrumbs.length === 0;

  // 构建完整路径字符串（用于工具提示）
  const fullPath = allItems.map(item => item.name).join(' / ');

  return (
    <TooltipProvider delayDuration={300}>
      <nav
        className={cn('flex items-center gap-1 text-sm', className)}
        aria-label={t('nav.files')}
      >
        {/* 返回上级目录按钮 */}
        <Tooltip>
          <TooltipTrigger asChild>
            <Button
              variant="ghost"
              size="icon"
              className="h-8 w-8 shrink-0"
              onClick={() => onNavigate(parentFolderId)}
              disabled={isAtRoot}
              aria-label={t('actions.goBack')}
            >
              <ChevronLeft className="h-4 w-4" />
            </Button>
          </TooltipTrigger>
          <TooltipContent side="bottom">
            <p>{isAtRoot ? t('nav.files') : t('actions.goBack')}</p>
          </TooltipContent>
        </Tooltip>

        {/* 面包屑路径 */}
        <div className="flex items-center gap-1 overflow-hidden">
          {visibleItems.map((item, index) => {
            const isFirst = index === 0;
            const isLast = index === visibleItems.length - 1;
            const showCollapsedMenu = needsCollapse && index === 0;

            return (
              <div key={item.id ?? 'root'} className="flex items-center gap-1">
                {/* 面包屑项 */}
                <Tooltip>
                  <TooltipTrigger asChild>
                    <button
                      onClick={() => onNavigate(item.id)}
                      className={cn(
                        'flex items-center gap-1 rounded-md px-2 py-1 transition-colors',
                        'hover:bg-accent hover:text-accent-foreground',
                        'max-w-[150px] truncate',
                        isLast
                          ? 'text-foreground font-medium'
                          : 'text-muted-foreground'
                      )}
                      aria-current={isLast ? 'page' : undefined}
                    >
                      {isFirst && <Home className="h-4 w-4 shrink-0" />}
                      <span className="truncate">{item.name}</span>
                    </button>
                  </TooltipTrigger>
                  <TooltipContent side="bottom">
                    <p>{item.path || item.name}</p>
                  </TooltipContent>
                </Tooltip>

                {/* 折叠的路径下拉菜单（在根目录后显示） */}
                {showCollapsedMenu && collapsedItems.length > 0 && (
                  <>
                    <ChevronRight className="h-4 w-4 text-muted-foreground shrink-0" />
                    <DropdownMenu>
                      <Tooltip>
                        <TooltipTrigger asChild>
                          <DropdownMenuTrigger asChild>
                            <button
                              className={cn(
                                'flex items-center justify-center rounded-md px-2 py-1 transition-colors',
                                'hover:bg-accent hover:text-accent-foreground',
                                'text-muted-foreground'
                              )}
                              aria-label={`${collapsedItems.length}`}
                            >
                              <MoreHorizontal className="h-4 w-4" />
                            </button>
                          </DropdownMenuTrigger>
                        </TooltipTrigger>
                        <TooltipContent side="bottom">
                          <p>{collapsedItems.length}</p>
                        </TooltipContent>
                      </Tooltip>
                      <DropdownMenuContent align="start" className="min-w-[200px]">
                        {collapsedItems.map((collapsedItem) => (
                          <DropdownMenuItem
                            key={collapsedItem.id}
                            onClick={() => onNavigate(collapsedItem.id)}
                            className="cursor-pointer"
                          >
                            <Folder className="h-4 w-4 mr-2 text-muted-foreground" />
                            <span className="truncate">{collapsedItem.name}</span>
                          </DropdownMenuItem>
                        ))}
                      </DropdownMenuContent>
                    </DropdownMenu>
                  </>
                )}

                {/* 分隔符 */}
                {!isLast && (
                  <ChevronRight className="h-4 w-4 text-muted-foreground shrink-0" />
                )}
              </div>
            );
          })}
        </div>

        {/* 完整路径工具提示（显示在整个面包屑上） */}
        {needsCollapse && (
          <Tooltip>
            <TooltipTrigger asChild>
              <span className="sr-only">{fullPath}</span>
            </TooltipTrigger>
            <TooltipContent side="bottom">
              <p className="max-w-[400px] break-all">{fullPath}</p>
            </TooltipContent>
          </Tooltip>
        )}
      </nav>
    </TooltipProvider>
  );
}
