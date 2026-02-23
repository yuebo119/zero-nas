'use client';

import { useCallback, useMemo, useRef } from 'react';
import { useTranslations } from 'next-intl';
import { useVirtualizer } from '@tanstack/react-virtual';
import { FileListItem } from './FileListItem';
import { FileGridItem } from './FileGridItem';
import { EmptyState } from './EmptyState';
import { Checkbox } from '@/components/ui/checkbox';
import { cn } from '@/lib/utils';
import {
  ArrowUpDown,
  ArrowUp,
  ArrowDown,
} from 'lucide-react';
import type { FileItem, ViewMode, SortOption } from '@/types/file';

/**
 * 文件列表组件
 * 支持列表视图和网格视图，处理文件选择和排序
 * 批量操作工具栏集成在表头中
 */

interface FileListProps {
  /** 文件列表 */
  files: FileItem[];
  /** 视图模式 */
  viewMode: ViewMode;
  /** 排序选项 */
  sortOption: SortOption;
  /** 选中的文件 ID 集合 */
  selectedIds: Set<string>;
  /** 搜索关键词 */
  searchQuery: string;
  /** 是否正在加载 */
  isLoading: boolean;
  /** 选择文件回调 */
  onSelect: (id: string, isMultiSelect: boolean) => void;
  /** 复选框变更回调 */
  onCheckboxChange?: (id: string, checked: boolean) => void;
  /** 全选/取消全选回调 */
  onToggleSelectAll?: () => void;
  /** 排序变更回调 */
  onSortChange?: (option: SortOption) => void;
  /** 打开文件/文件夹回调 */
  onOpen: (file: FileItem) => void;
  /** 右键菜单回调 */
  onContextMenu: (e: React.MouseEvent, file: FileItem) => void;
  /** 更多操作按钮点击回调 */
  onMoreClick: (e: React.MouseEvent, file: FileItem) => void;
  /** 上传按钮点击回调 */
  onUpload: () => void;
  /** 新建文件夹按钮点击回调 */
  onNewFolder: () => void;
  /** 清除搜索回调 */
  onClearSearch: () => void;
}

export function FileList({
  files,
  viewMode,
  sortOption,
  selectedIds,
  searchQuery,
  isLoading,
  onSelect,
  onCheckboxChange,
  onToggleSelectAll,
  onSortChange,
  onOpen,
  onContextMenu,
  onMoreClick,
  onUpload,
  onNewFolder,
  onClearSearch,
}: FileListProps) {
  const t = useTranslations('files');
  const tc = useTranslations('common');

  // 对文件进行排序
  const sortedFiles = useMemo(() => {
    const sorted = [...files];

    // 文件夹始终排在前面
    sorted.sort((a, b) => {
      // 首先按类型排序（文件夹在前）
      if (a.type !== b.type) {
        return a.type === 'folder' ? -1 : 1;
      }

      // 然后按指定字段排序
      let comparison = 0;
      switch (sortOption.field) {
        case 'name':
          comparison = a.name.localeCompare(b.name, 'zh-CN');
          break;
        case 'size':
          comparison = a.size - b.size;
          break;
        case 'updatedAt':
          comparison =
            new Date(a.updatedAt).getTime() - new Date(b.updatedAt).getTime();
          break;
        case 'createdAt':
          comparison =
            new Date(a.createdAt).getTime() - new Date(b.createdAt).getTime();
          break;
        default:
          comparison = 0;
      }

      return sortOption.order === 'asc' ? comparison : -comparison;
    });

    return sorted;
  }, [files, sortOption]);

  // 计算是否全选（只有全选和全不选两种状态）
  const isAllSelected = useMemo(() => {
    return files.length > 0 && selectedIds.size === files.length;
  }, [files.length, selectedIds.size]);

  // 是否有选中项
  const hasSelection = selectedIds.size > 0;

  // 处理点击事件
  const handleClick = useCallback(
    (e: React.MouseEvent, file: FileItem) => {
      // 检查是否按住了 Ctrl/Cmd 或 Shift 键
      const isMultiSelect = e.ctrlKey || e.metaKey || e.shiftKey;
      onSelect(file.id, isMultiSelect);
    },
    [onSelect]
  );

  // 处理双击事件
  const handleDoubleClick = useCallback(
    (file: FileItem) => {
      onOpen(file);
    },
    [onOpen]
  );

  // 处理右键菜单
  const handleContextMenu = useCallback(
    (e: React.MouseEvent, file: FileItem) => {
      e.preventDefault();
      // 如果右键点击的文件未被选中，先选中它
      if (!selectedIds.has(file.id)) {
        onSelect(file.id, false);
      }
      onContextMenu(e, file);
    },
    [selectedIds, onSelect, onContextMenu]
  );

  // 处理更多按钮点击
  const handleMoreClick = useCallback(
    (e: React.MouseEvent, file: FileItem) => {
      e.stopPropagation();
      // 如果点击的文件未被选中，先选中它
      if (!selectedIds.has(file.id)) {
        onSelect(file.id, false);
      }
      onMoreClick(e, file);
    },
    [selectedIds, onSelect, onMoreClick]
  );

  // 处理复选框变更
  const handleCheckboxChange = useCallback(
    (id: string, checked: boolean) => {
      if (onCheckboxChange) {
        onCheckboxChange(id, checked);
      } else {
        onSelect(id, true);
      }
    },
    [onCheckboxChange, onSelect]
  );

  // 处理表头排序点击
  const handleHeaderSort = useCallback(
    (field: SortOption['field']) => {
      if (!onSortChange) return;
      if (sortOption.field === field) {
        // 切换排序方向
        onSortChange({
          field,
          order: sortOption.order === 'asc' ? 'desc' : 'asc',
        });
      } else {
        // 切换排序字段
        onSortChange({ field, order: 'asc' });
      }
    },
    [sortOption, onSortChange]
  );

  // 渲染排序图标
  const renderSortIcon = useCallback(
    (field: SortOption['field']) => {
      if (sortOption.field !== field) {
        return <ArrowUpDown className="h-3 w-3 opacity-50" />;
      }
      return sortOption.order === 'asc' ? (
        <ArrowUp className="h-3 w-3" />
      ) : (
        <ArrowDown className="h-3 w-3" />
      );
    },
    [sortOption]
  );

  // 加载状态
  if (isLoading && files.length === 0) {
    return (
      <div className="flex items-center justify-center py-16">
        <div className="flex flex-col items-center gap-3">
          <div className="h-8 w-8 animate-spin rounded-full border-2 border-primary border-t-transparent" />
          <p className="text-sm text-muted-foreground">{tc('status.loading')}</p>
        </div>
      </div>
    );
  }

  // 空状态
  if (sortedFiles.length === 0) {
    return (
      <EmptyState
        type={searchQuery ? 'no-results' : 'empty'}
        searchQuery={searchQuery}
        onUpload={onUpload}
        onNewFolder={onNewFolder}
        onClearSearch={onClearSearch}
      />
    );
  }

  // 列表视图
  if (viewMode === 'list') {
    return (
      <div className="space-y-0">
        {/* 列表头部 */}
        <div className="hidden sm:flex items-center gap-4 px-4 py-2 text-xs font-medium text-muted-foreground border-b bg-muted/30 rounded-t-lg">
          {/* 全选复选框 */}
          <div className="flex-shrink-0 w-6">
            <Checkbox
              checked={isAllSelected}
              onCheckedChange={() => onToggleSelectAll?.()}
              aria-label={isAllSelected ? t('list.deselectAll') : t('list.selectAll')}
            />
          </div>
          <div className="flex-shrink-0 w-8" />
          
          {/* 选中数量或提示 */}
          <span className="text-sm min-w-[80px]">
            {hasSelection ? (
              <span className="text-foreground">{t('list.selectedCount', { count: selectedIds.size })}</span>
            ) : (
              <span className="text-muted-foreground">{t('list.selectFiles')}</span>
            )}
          </span>
          
          {/* 排序列 */}
          <button
            className="flex-1 flex items-center gap-1 hover:text-foreground transition-colors text-left"
            onClick={() => handleHeaderSort('name')}
          >
            {t('list.headerName')}
            {renderSortIcon('name')}
          </button>
          <button
            className="w-24 flex items-center justify-end gap-1 hover:text-foreground transition-colors"
            onClick={() => handleHeaderSort('size')}
          >
            {t('list.headerSize')}
            {renderSortIcon('size')}
          </button>
          <button
            className="hidden md:flex w-36 items-center justify-end gap-1 hover:text-foreground transition-colors"
            onClick={() => handleHeaderSort('updatedAt')}
          >
            {t('list.headerModified')}
            {renderSortIcon('updatedAt')}
          </button>
          <div className="w-8" />
        </div>

        {/* 文件列表（超过 100 项启用虚拟化） */}
        {sortedFiles.length > 100 ? (
          <VirtualizedFileList
            files={sortedFiles}
            selectedIds={selectedIds}
            onItemClick={handleClick}
            onItemDoubleClick={handleDoubleClick}
            onItemContextMenu={handleContextMenu}
            onItemMoreClick={handleMoreClick}
            onItemCheckboxChange={handleCheckboxChange}
          />
        ) : (
          sortedFiles.map((file) => (
            <FileListItem
              key={file.id}
              file={file}
              isSelected={selectedIds.has(file.id)}
              showCheckbox={true}
              onClick={(e) => handleClick(e, file)}
              onDoubleClick={() => handleDoubleClick(file)}
              onContextMenu={(e) => handleContextMenu(e, file)}
              onMoreClick={(e) => handleMoreClick(e, file)}
              onCheckboxChange={(checked) => handleCheckboxChange(file.id, checked)}
            />
          ))
        )}
      </div>
    );
  }

  // 网格视图
  return (
    <div className="space-y-4">
      {/* 网格视图的操作栏 */}
      <div className="flex items-center gap-3 px-2 py-2 text-xs bg-muted/30 rounded-lg border">
        <Checkbox
          checked={isAllSelected}
          onCheckedChange={() => onToggleSelectAll?.()}
          aria-label={isAllSelected ? t('list.deselectAll') : t('list.selectAll')}
        />
        <span className="text-muted-foreground min-w-[80px]">
          {hasSelection ? t('list.selectedCount', { count: selectedIds.size }) : t('list.selectFiles')}
        </span>
      </div>

      {/* 网格内容 */}
      <div
        className={cn(
          'grid gap-4',
          'grid-cols-2 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-5 xl:grid-cols-6'
        )}
      >
        {sortedFiles.map((file) => (
          <FileGridItem
            key={file.id}
            file={file}
            isSelected={selectedIds.has(file.id)}
            showCheckbox={true}
            onClick={(e) => handleClick(e, file)}
            onDoubleClick={() => handleDoubleClick(file)}
            onContextMenu={(e) => handleContextMenu(e, file)}
            onMoreClick={(e) => handleMoreClick(e, file)}
            onCheckboxChange={(checked) => handleCheckboxChange(file.id, checked)}
          />
        ))}
      </div>
    </div>
  );
}

// ---- 虚拟化文件列表（>100 项时启用） ----

const ITEM_HEIGHT = 52; // FileListItem py-3 + border ≈ 52px
const OVERSCAN = 5;

interface VirtualizedFileListProps {
  files: FileItem[];
  selectedIds: Set<string>;
  onItemClick: (e: React.MouseEvent, file: FileItem) => void;
  onItemDoubleClick: (file: FileItem) => void;
  onItemContextMenu: (e: React.MouseEvent, file: FileItem) => void;
  onItemMoreClick: (e: React.MouseEvent, file: FileItem) => void;
  onItemCheckboxChange: (id: string, checked: boolean) => void;
}

function VirtualizedFileList({
  files,
  selectedIds,
  onItemClick,
  onItemDoubleClick,
  onItemContextMenu,
  onItemMoreClick,
  onItemCheckboxChange,
}: VirtualizedFileListProps) {
  const parentRef = useRef<HTMLDivElement>(null);

  const virtualizer = useVirtualizer({
    count: files.length,
    getScrollElement: () => parentRef.current,
    estimateSize: () => ITEM_HEIGHT,
    overscan: OVERSCAN,
  });

  return (
    <div
      ref={parentRef}
      className="max-h-[calc(100vh-280px)] overflow-auto"
    >
      <div
        style={{
          height: `${virtualizer.getTotalSize()}px`,
          width: '100%',
          position: 'relative',
        }}
      >
        {virtualizer.getVirtualItems().map((virtualRow) => {
          const file = files[virtualRow.index];
          return (
            <div
              key={file.id}
              style={{
                position: 'absolute',
                top: 0,
                left: 0,
                width: '100%',
                height: `${virtualRow.size}px`,
                transform: `translateY(${virtualRow.start}px)`,
              }}
            >
              <FileListItem
                file={file}
                isSelected={selectedIds.has(file.id)}
                showCheckbox={true}
                onClick={(e) => onItemClick(e, file)}
                onDoubleClick={() => onItemDoubleClick(file)}
                onContextMenu={(e) => onItemContextMenu(e, file)}
                onMoreClick={(e) => onItemMoreClick(e, file)}
                onCheckboxChange={(checked) => onItemCheckboxChange(file.id, checked)}
              />
            </div>
          );
        })}
      </div>
    </div>
  );
}
