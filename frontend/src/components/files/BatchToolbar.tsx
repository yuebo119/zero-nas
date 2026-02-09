'use client';

/**
 * 批量操作工具栏组件
 * 当选中多个文件时显示，提供批量操作功能
 */

import { useTranslations } from 'next-intl';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import {
  Tooltip,
  TooltipContent,
  TooltipProvider,
  TooltipTrigger,
} from '@/components/ui/tooltip';
import {
  Download,
  Trash2,
  Copy,
  Scissors,
  Share2,
  X,
  FolderInput,
} from 'lucide-react';
import { cn } from '@/lib/utils';

interface BatchToolbarProps {
  /** 选中的文件数量 */
  selectedCount: number;
  /** 总文件数量 */
  totalCount: number;
  /** 是否全选 */
  isAllSelected: boolean;
  /** 是否有剪贴板内容 */
  hasClipboard: boolean;
  /** 剪贴板操作类型 */
  clipboardOperation: 'copy' | 'cut' | null;
  /** 是否正在执行操作 */
  isLoading: boolean;
  /** 全选/取消全选回调 */
  onToggleSelectAll: () => void;
  /** 清除选择回调 */
  onClearSelection: () => void;
  /** 批量下载回调 */
  onBatchDownload: () => void;
  /** 批量删除回调 */
  onBatchDelete: () => void;
  /** 批量复制回调 */
  onBatchCopy: () => void;
  /** 批量剪切回调 */
  onBatchCut: () => void;
  /** 批量分享回调 */
  onBatchShare: () => void;
  /** 粘贴回调 */
  onPaste: () => void;
  /** 自定义类名 */
  className?: string;
}

export function BatchToolbar({
  selectedCount,
  totalCount,
  isAllSelected,
  hasClipboard,
  clipboardOperation,
  isLoading,
  onToggleSelectAll,
  onClearSelection,
  onBatchDownload,
  onBatchDelete,
  onBatchCopy,
  onBatchCut,
  onBatchShare,
  onPaste,
  className,
}: BatchToolbarProps) {
  const t = useTranslations('files.batch');

  // 如果没有选中任何文件，不显示工具栏
  if (selectedCount === 0 && !hasClipboard) {
    return null;
  }

  return (
    <TooltipProvider delayDuration={300}>
      <div
        className={cn(
          'flex items-center gap-3 rounded-lg border bg-primary/5 border-primary/20 p-2',
          'animate-in slide-in-from-top-2 duration-200',
          className
        )}
      >
        {/* 全选复选框 */}
        <div className="flex items-center gap-2">
          <Checkbox
            id="select-all"
            checked={isAllSelected}
            onCheckedChange={onToggleSelectAll}
            aria-label={isAllSelected ? t('deselectAll') : t('selectAll')}
          />
          <label
            htmlFor="select-all"
            className="text-sm font-medium cursor-pointer select-none"
          >
            {isAllSelected ? t('deselectAll') : t('selectAll')}
          </label>
        </div>

        {/* 分隔线 */}
        <div className="h-6 w-px bg-border" />

        {/* 选中数量 */}
        <span className="text-sm text-muted-foreground">
          {t('selectedCount', { selected: selectedCount, total: totalCount })}
        </span>

        {/* 分隔线 */}
        {selectedCount > 0 && <div className="h-6 w-px bg-border" />}

        {/* 批量操作按钮 */}
        {selectedCount > 0 && (
          <div className="flex items-center gap-1">
            {/* 批量下载 */}
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={onBatchDownload}
                  disabled={isLoading}
                  className="gap-1.5"
                >
                  <Download className="h-4 w-4" />
                  <span className="hidden sm:inline">{t('download')}</span>
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>{t('downloadTooltip')}</p>
              </TooltipContent>
            </Tooltip>

            {/* 批量复制 */}
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={onBatchCopy}
                  disabled={isLoading}
                  className="gap-1.5"
                >
                  <Copy className="h-4 w-4" />
                  <span className="hidden sm:inline">{t('copy')}</span>
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>{t('copyTooltip')}</p>
              </TooltipContent>
            </Tooltip>

            {/* 批量剪切 */}
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={onBatchCut}
                  disabled={isLoading}
                  className="gap-1.5"
                >
                  <Scissors className="h-4 w-4" />
                  <span className="hidden sm:inline">{t('cut')}</span>
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>{t('cutTooltip')}</p>
              </TooltipContent>
            </Tooltip>

            {/* 批量分享 */}
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={onBatchShare}
                  disabled={isLoading || selectedCount > 1}
                  className="gap-1.5"
                >
                  <Share2 className="h-4 w-4" />
                  <span className="hidden sm:inline">{t('share')}</span>
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>{selectedCount > 1 ? t('shareBatchUnsupported') : t('shareTooltip')}</p>
              </TooltipContent>
            </Tooltip>

            {/* 批量删除 */}
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={onBatchDelete}
                  disabled={isLoading}
                  className="gap-1.5 text-destructive hover:text-destructive hover:bg-destructive/10"
                >
                  <Trash2 className="h-4 w-4" />
                  <span className="hidden sm:inline">{t('delete')}</span>
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>{t('deleteTooltip')}</p>
              </TooltipContent>
            </Tooltip>
          </div>
        )}

        {/* 粘贴按钮（当有剪贴板内容时显示） */}
        {hasClipboard && (
          <>
            <div className="h-6 w-px bg-border" />
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="outline"
                  size="sm"
                  onClick={onPaste}
                  disabled={isLoading}
                  className="gap-1.5"
                >
                  <FolderInput className="h-4 w-4" />
                  <span className="hidden sm:inline">
                    {clipboardOperation === 'cut' ? t('pasteCut') : t('paste')}
                  </span>
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>{clipboardOperation === 'cut' ? t('pasteTooltipCut') : t('pasteTooltipCopy')}</p>
              </TooltipContent>
            </Tooltip>
          </>
        )}

        {/* 清除选择按钮 */}
        {selectedCount > 0 && (
          <>
            <div className="flex-1" />
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={onClearSelection}
                  className="gap-1.5"
                >
                  <X className="h-4 w-4" />
                  <span className="hidden sm:inline">{t('cancel')}</span>
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>{t('cancelTooltip')}</p>
              </TooltipContent>
            </Tooltip>
          </>
        )}
      </div>
    </TooltipProvider>
  );
}
