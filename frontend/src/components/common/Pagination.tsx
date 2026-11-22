'use client';

import { useTranslations } from 'next-intl';
import { ChevronLeft, ChevronRight } from 'lucide-react';
import { Button } from '@/components/ui/button';

/**
 * 通用分页控件
 * 前后翻页按钮 + 可点击页码，超过 7 页时折叠首尾为省略号。
 * 全站列表页统一使用本组件，文案走 common 命名空间。
 */

/** 页码项，'ellipsis' 表示折叠的省略号占位 */
export type PageItem = number | 'ellipsis';

/** 最多同时展示的页码按钮数（含首尾） */
const MAX_VISIBLE_PAGES = 7;

/**
 * 计算要展示的页码序列：总页数少时全展示，多时保留首尾和当前页邻域
 */
export function getPageItems(current: number, totalPages: number): PageItem[] {
  if (totalPages <= MAX_VISIBLE_PAGES) {
    return Array.from({ length: totalPages }, (_, i) => i + 1);
  }
  if (current <= 4) {
    return [1, 2, 3, 4, 5, 'ellipsis', totalPages];
  }
  if (current >= totalPages - 3) {
    return [1, 'ellipsis', totalPages - 4, totalPages - 3, totalPages - 2, totalPages - 1, totalPages];
  }
  return [1, 'ellipsis', current - 1, current, current + 1, 'ellipsis', totalPages];
}

interface PaginationProps {
  /** 当前页码 */
  page: number;
  /** 总页数 */
  totalPages: number;
  /** 总条目数 */
  total: number;
  /** 是否正在请求（请求中禁用翻页，防止连点竞态） */
  isFetching?: boolean;
  /** 页码变更回调 */
  onPageChange: (page: number) => void;
}

export function Pagination({
  page,
  totalPages,
  total,
  isFetching = false,
  onPageChange,
}: PaginationProps) {
  const t = useTranslations('common');

  return (
    <div className="flex items-center justify-between gap-4 border-t pt-3 mt-3">
      <span className="text-sm text-muted-foreground">
        {t('pagination.total', { count: total })}
      </span>
      <div className="flex items-center gap-1">
        <Button
          variant="outline"
          size="sm"
          className="px-2"
          disabled={page === 1 || isFetching}
          onClick={() => onPageChange(page - 1)}
          aria-label={t('pagination.previousPage')}
        >
          <ChevronLeft className="h-4 w-4" />
        </Button>

        {getPageItems(page, totalPages).map((item, index) =>
          item === 'ellipsis' ? (
            <span
              key={`ellipsis-${index}`}
              className="px-1 text-sm text-muted-foreground"
              aria-hidden
            >
              …
            </span>
          ) : (
            <Button
              key={item}
              variant={item === page ? 'default' : 'outline'}
              size="sm"
              className="min-w-8 px-2"
              disabled={isFetching}
              aria-current={item === page ? 'page' : undefined}
              aria-label={t('pagination.goToPage', { page: item })}
              onClick={() => onPageChange(item)}
            >
              {item}
            </Button>
          )
        )}

        <Button
          variant="outline"
          size="sm"
          className="px-2"
          disabled={page === totalPages || isFetching}
          onClick={() => onPageChange(page + 1)}
          aria-label={t('pagination.nextPage')}
        >
          <ChevronRight className="h-4 w-4" />
        </Button>
      </div>
    </div>
  );
}
