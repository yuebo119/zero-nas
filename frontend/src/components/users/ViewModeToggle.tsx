'use client';

import { useTranslations } from 'next-intl';
import { LayoutGrid, List } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';
import type { UserViewMode } from '@/types/user';

/**
 * 视图模式切换组件 Props
 */
interface ViewModeToggleProps {
  /** 当前视图模式 */
  viewMode: UserViewMode;
  /** 视图模式变更回调 */
  onViewModeChange: (mode: UserViewMode) => void;
  /** 自定义类名 */
  className?: string;
}

/**
 * 视图模式切换组件
 * 
 * 支持卡片/表格视图切换，带动画效果
 * 
 * Requirements: 1.2
 */
export function ViewModeToggle({
  viewMode,
  onViewModeChange,
  className,
}: ViewModeToggleProps) {
  const t = useTranslations('users');
  return (
    <div
      className={cn(
        'flex items-center rounded-lg border bg-muted/50 p-1',
        className
      )}
    >
      <Button
        variant="ghost"
        size="sm"
        onClick={() => onViewModeChange('card')}
        className={cn(
          'h-8 px-3 transition-all duration-200',
          viewMode === 'card'
            ? 'bg-background shadow-sm'
            : 'hover:bg-transparent'
        )}
        aria-label={t('viewMode.card')}
        aria-pressed={viewMode === 'card'}
      >
        <LayoutGrid className="h-4 w-4" />
      </Button>
      <Button
        variant="ghost"
        size="sm"
        onClick={() => onViewModeChange('table')}
        className={cn(
          'h-8 px-3 transition-all duration-200',
          viewMode === 'table'
            ? 'bg-background shadow-sm'
            : 'hover:bg-transparent'
        )}
        aria-label={t('viewMode.table')}
        aria-pressed={viewMode === 'table'}
      >
        <List className="h-4 w-4" />
      </Button>
    </div>
  );
}
