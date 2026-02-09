'use client';

import { memo, useCallback } from 'react';
import { useTranslations } from 'next-intl';
import { FileIcon } from './FileIcon';
import { Checkbox } from '@/components/ui/checkbox';
import { cn } from '@/lib/utils';
import { formatFileSize } from '@/lib/utils';
import { Share2, MoreHorizontal, Check } from 'lucide-react';
import type { FileItem } from '@/types/file';

/**
 * 文件网格项组件（网格视图）
 * 以卡片形式显示文件，支持缩略图预览
 */

interface FileGridItemProps {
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

export const FileGridItem = memo(function FileGridItem({
  file,
  isSelected,
  showCheckbox = false,
  onClick,
  onDoubleClick,
  onContextMenu,
  onMoreClick,
  onCheckboxChange,
}: FileGridItemProps) {
  const t = useTranslations('files');

  // 判断是否为图片文件
  const isImage =
    file.type === 'file' &&
    file.mimeType?.startsWith('image/') &&
    file.thumbnailUrl;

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
        'group relative flex flex-col rounded-lg border p-3 transition-colors cursor-pointer',
        'hover:bg-accent/50',
        isSelected && 'bg-accent border-primary ring-2 ring-primary/20'
      )}
      onClick={onClick}
      onDoubleClick={onDoubleClick}
      onContextMenu={onContextMenu}
      role="button"
      tabIndex={0}
      aria-selected={isSelected}
    >
      {/* 复选框或选中指示器 */}
      {showCheckbox ? (
        <div 
          className="absolute top-2 left-2 z-10"
          onClick={handleCheckboxClick}
        >
          <Checkbox
            checked={isSelected}
            onCheckedChange={handleCheckboxChange}
            aria-label={t('listItem.select', { name: file.name })}
            className="bg-background/80 backdrop-blur-sm"
          />
        </div>
      ) : isSelected && (
        <div className="absolute top-2 left-2 z-10 flex h-5 w-5 items-center justify-center rounded-full bg-primary text-primary-foreground">
          <Check className="h-3 w-3" />
        </div>
      )}

      {/* 更多操作按钮 */}
      <button
        className={cn(
          'absolute top-2 right-2 z-10 p-1 rounded-md transition-all',
          'opacity-0 group-hover:opacity-100',
          'bg-background/80 hover:bg-accent backdrop-blur-sm'
        )}
        onClick={onMoreClick}
        aria-label={t('listItem.moreActions')}
      >
        <MoreHorizontal className="h-4 w-4" />
      </button>

      {/* 文件预览区域 */}
      <div className="relative aspect-square mb-3 rounded-md bg-muted/50 flex items-center justify-center overflow-hidden">
        {isImage ? (
          <img
            src={file.thumbnailUrl}
            alt={file.name}
            className="h-full w-full object-cover"
            loading="lazy"
          />
        ) : (
          <FileIcon type={file.type} name={file.name} size="xl" />
        )}
      </div>

      {/* 文件信息 */}
      <div className="flex-1 min-w-0">
        <div className="flex items-center gap-1.5">
          <span className="font-medium text-sm truncate flex-1">
            {file.name}
          </span>
          {file.isShared && (
            <Share2 className="h-3 w-3 text-muted-foreground flex-shrink-0" />
          )}
        </div>
        <p className="text-xs text-muted-foreground mt-0.5">
          {file.type === 'file' ? formatFileSize(file.size) : t('grid.folder')}
        </p>
      </div>
    </div>
  );
});
