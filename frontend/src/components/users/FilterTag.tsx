'use client';

import { useTranslations } from 'next-intl';
import { X } from 'lucide-react';
import { Badge } from '@/components/ui/badge';
import { cn } from '@/lib/utils';
import type { FilterCondition } from '@/types/user';

/**
 * 筛选标签组件 Props
 */
interface FilterTagProps {
  /** 筛选条件 */
  filter: FilterCondition;
  /** 移除回调 */
  onRemove: () => void;
  /** 自定义类名 */
  className?: string;
}

/**
 * 筛选标签组件
 * 
 * 显示当前激活的筛选条件，支持单独移除
 * 
 * Requirements: 7.5
 */
export function FilterTag({ filter, onRemove, className }: FilterTagProps) {
  const t = useTranslations('users');
  // 根据筛选类型获取样式变体
  const getVariant = () => {
    switch (filter.type) {
      case 'search':
        return 'secondary';
      case 'role':
        return 'outline';
      case 'status':
        return 'outline';
      default:
        return 'secondary';
    }
  };

  return (
    <Badge
      variant={getVariant()}
      className={cn(
        'flex items-center gap-1 pr-1 transition-all hover:bg-muted/80',
        className
      )}
    >
      <span className="text-xs">{filter.label}</span>
      <button
        type="button"
        onClick={onRemove}
        className="ml-1 rounded-full p-0.5 hover:bg-muted-foreground/20 transition-colors"
        aria-label={t('filter.removeFilter', { label: filter.label })}
      >
        <X className="h-3 w-3" />
      </button>
    </Badge>
  );
}

/**
 * 筛选标签列表组件 Props
 */
interface FilterTagListProps {
  /** 筛选条件列表 */
  filters: FilterCondition[];
  /** 移除单个筛选条件回调 */
  onRemove: (filter: FilterCondition) => void;
  /** 清除所有筛选条件回调 */
  onClearAll?: () => void;
  /** 自定义类名 */
  className?: string;
}

/**
 * 筛选标签列表组件
 * 
 * 展示所有激活的筛选条件标签
 */
export function FilterTagList({ filters, onRemove, onClearAll, className }: FilterTagListProps) {
  const t = useTranslations('users');
  if (filters.length === 0) {
    return null;
  }

  return (
    <div className={cn('flex flex-wrap items-center gap-2', className)}>
      {filters.map((filter, index) => (
        <FilterTag
          key={`${filter.type}-${filter.value}-${index}`}
          filter={filter}
          onRemove={() => onRemove(filter)}
        />
      ))}
      {onClearAll && filters.length > 1 && (
        <button
          type="button"
          onClick={onClearAll}
          className="text-xs text-muted-foreground hover:text-foreground transition-colors"
        >
          {t('filter.clearAll')}
        </button>
      )}
    </div>
  );
}
