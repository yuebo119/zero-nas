'use client';

import { memo, useCallback } from 'react';
import { useTranslations, useLocale } from 'next-intl';
import { FileIcon } from './FileIcon';
import { Checkbox } from '@/components/ui/checkbox';
import { cn } from '@/lib/utils';
import { formatFileSize, formatRelativeTime } from '@/lib/utils';
import { Share2, MoreHorizontal } from 'lucide-react';
import type { FileItem } from '@/types/file';

/**
 * 文件列表项组件（列表视图）
 * 显示文件的详细信息，支持选中和右键菜单
 */

interface FileListItemProps {
  /** 文件数据 */
  file: FileItem;
  /** 是否选中 */
  isSelected: boolean;
  /** 是否显示复选框 */
  showCheckbox?: boolean;
  /** 点击回调 */
  onClick: (e: React.MouseEvent) => void;
  /** 双击回调 */
  onDoubleClick: () => void;
  /** 右键菜单回调 */
  onContextMenu: (e: React.MouseEvent) => void;
  /** 更多操作按钮点击回调 */
  onMoreClick: (e: React.MouseEvent) => void;
  /** 复选框变更回调 */
  onCheckboxChange?: (checked: boolean) => void;
}

export const FileListItem = memo(function FileListItem({
  file,
  isSelected,
  showCheckbox = false,
  onClick,
  onDoubleClick,
  onContextMenu,
  onMoreClick,
  onCheckboxChange,
}: FileListItemProps) {
  const t = useTranslations('files');
  const locale = useLocale();

  // 处理复选框点击
  const handleCheckboxClick = useCallback((e: React.MouseEvent) => {
    e.stopPropagation();
  }, []);

  const handleCheckboxChange = useCallback((checked: boolean | 'indeterminate') => {
    if (onCheckboxChange && typeof checked === 'boolean') {
      onCheckboxChange(checked);
    }
  }, [onCheckboxChange]);

  return (
    <div
      className={cn(
        'group flex items-center gap-4 rounded-lg border px-4 py-3 transition-colors cursor-pointer',
        'hover:bg-accent/50',
        isSelected && 'bg-accent border-primary'
      )}
      onClick={onClick}
      onDoubleClick={onDoubleClick}
      onContextMenu={onContextMenu}
      role="button"
      tabIndex={0}
      aria-selected={isSelected}
    >
      {/* 复选框 */}
      {showCheckbox && (
        <div className="flex-shrink-0" onClick={handleCheckboxClick}>
          <Checkbox
            checked={isSelected}
            onCheckedChange={handleCheckboxChange}
            aria-label={t('listItem.select', { name: file.name })}
          />
        </div>
      )}

      {/* 文件图标 */}
      <div className="flex-shrink-0">
        <FileIcon type={file.type} name={file.name} size="lg" />
      </div>

      {/* 文件名 */}
      <div className="flex-1 min-w-0">
        <div className="flex items-center gap-2">
          <span className="font-medium truncate">{file.name}</span>
          {file.isShared && (
            <Share2 className="h-3.5 w-3.5 text-muted-foreground flex-shrink-0" />
          )}
        </div>
        {file.type === 'file' && file.extension && (
          <span className="text-xs text-muted-foreground uppercase">
            {file.extension}
          </span>
        )}
      </div>

      {/* 文件大小 */}
      <div className="hidden sm:block w-24 text-sm text-muted-foreground text-right">
        {file.type === 'file' ? formatFileSize(file.size) : '--'}
      </div>

      {/* 修改时间 */}
      <div className="hidden md:block w-32 text-sm text-muted-foreground text-right">
        {formatRelativeTime(file.updatedAt, locale)}
      </div>

      {/* 更多操作按钮 */}
      <button
        className={cn(
          'flex-shrink-0 p-1.5 rounded-md transition-colors',
          'opacity-0 group-hover:opacity-100',
          'hover:bg-accent'
        )}
        onClick={onMoreClick}
        aria-label={t('listItem.moreActions')}
      >
        <MoreHorizontal className="h-4 w-4" />
      </button>
    </div>
  );
});
