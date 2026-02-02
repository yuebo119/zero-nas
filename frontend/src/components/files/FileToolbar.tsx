'use client';

import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import {
  Tooltip,
  TooltipContent,
  TooltipProvider,
  TooltipTrigger,
} from '@/components/ui/tooltip';
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu';
import { cn } from '@/lib/utils';
import {
  Upload,
  FolderPlus,
  LayoutGrid,
  LayoutList,
  Search,
  SortAsc,
  SortDesc,
  Settings,
  FolderSync,
  Trash,
  ChevronDown,
  Copy,
  Scissors,
  ClipboardPaste,
  Trash2,
  Download,
  Share2,
} from 'lucide-react';
import type { ViewMode, SortOption } from '@/types/file';

/**
 * 文件工具栏组件
 * 提供视图切换、排序、搜索、上传等功能
 */

interface FileToolbarProps {
  /** 当前视图模式 */
  viewMode: ViewMode;
  /** 当前排序选项 */
  sortOption: SortOption;
  /** 搜索关键词 */
  searchQuery: string;
  /** 选中的文件数量 */
  selectedCount: number;
  /** 是否正在同步 */
  isSyncing?: boolean;
  /** 是否有剪贴板内容 */
  hasClipboard?: boolean;
  /** 视图模式变更回调 */
  onViewModeChange: (mode: ViewMode) => void;
  /** 排序选项变更回调 */
  onSortChange: (option: SortOption) => void;
  /** 搜索关键词变更回调 */
  onSearchChange: (query: string) => void;
  /** 上传按钮点击回调 */
  onUpload: () => void;
  /** 新建文件夹按钮点击回调 */
  onNewFolder: () => void;
  /** 删除选中项回调 */
  onDeleteSelected: () => void;
  /** 下载选中项回调 */
  onDownloadSelected: () => void;
  /** 复制选中项回调 */
  onCopySelected?: () => void;
  /** 剪切选中项回调 */
  onCutSelected?: () => void;
  /** 粘贴回调 */
  onPaste?: () => void;
  /** 分享选中项回调 */
  onShareSelected?: () => void;
  /** 同步按钮点击回调 */
  onSync?: () => void;
  /** 设置按钮点击回调 */
  onSettings?: () => void;
  /** 打开回收站回调 */
  onOpenRecycleBin?: () => void;
  /** 自定义类名 */
  className?: string;
}

// 排序字段选项
const sortFields: { value: SortOption['field']; label: string }[] = [
  { value: 'name', label: '名称' },
  { value: 'size', label: '大小' },
  { value: 'updatedAt', label: '修改时间' },
  { value: 'createdAt', label: '创建时间' },
];

export function FileToolbar({
  viewMode,
  sortOption,
  searchQuery,
  selectedCount,
  isSyncing = false,
  hasClipboard = false,
  onViewModeChange,
  onSortChange,
  onSearchChange,
  onUpload,
  onNewFolder,
  onDeleteSelected,
  onDownloadSelected,
  onCopySelected,
  onCutSelected,
  onPaste,
  onShareSelected,
  onSync,
  onSettings,
  onOpenRecycleBin,
  className,
}: FileToolbarProps) {
  // 切换排序方向
  const toggleSortOrder = () => {
    onSortChange({
      ...sortOption,
      order: sortOption.order === 'asc' ? 'desc' : 'asc',
    });
  };

  // 切换排序字段
  const handleSortFieldChange = (field: SortOption['field']) => {
    if (field === sortOption.field) {
      toggleSortOrder();
    } else {
      onSortChange({ field, order: 'asc' });
    }
  };

  return (
    <TooltipProvider delayDuration={300}>
      <div
        className={cn(
          'flex flex-wrap items-center gap-2 rounded-lg border bg-card p-2',
          className
        )}
      >
        {/* 左侧：主要操作按钮 */}
        <div className="flex items-center gap-2">
          {/* 上传按钮 */}
          <Tooltip>
            <TooltipTrigger asChild>
              <Button size="sm" onClick={onUpload} className="gap-1.5">
                <Upload className="h-4 w-4" />
                <span className="hidden sm:inline">上传</span>
              </Button>
            </TooltipTrigger>
            <TooltipContent>
              <p>上传文件到当前目录</p>
            </TooltipContent>
          </Tooltip>

          {/* 新建文件夹 */}
          <Tooltip>
            <TooltipTrigger asChild>
              <Button variant="outline" size="sm" onClick={onNewFolder} className="gap-1.5">
                <FolderPlus className="h-4 w-4" />
                <span className="hidden sm:inline">新建文件夹</span>
              </Button>
            </TooltipTrigger>
            <TooltipContent>
              <p>在当前目录创建新文件夹</p>
            </TooltipContent>
          </Tooltip>

          {/* 回收站按钮 */}
          {onOpenRecycleBin && (
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="outline"
                  size="sm"
                  onClick={onOpenRecycleBin}
                  className="gap-1.5"
                  aria-label="回收站"
                >
                  <Trash className="h-4 w-4" />
                  <span className="hidden sm:inline">回收站</span>
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>打开系统回收站</p>
              </TooltipContent>
            </Tooltip>
          )}

          {/* 分隔线 */}
          <div className="h-6 w-px bg-border" />

          {/* 复制按钮 */}
          {onCopySelected && (
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="icon"
                  className="h-8 w-8"
                  onClick={onCopySelected}
                  disabled={selectedCount === 0}
                  aria-label="复制"
                >
                  <Copy className="h-4 w-4" />
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>复制选中项 (Ctrl+C)</p>
              </TooltipContent>
            </Tooltip>
          )}

          {/* 剪切按钮 */}
          {onCutSelected && (
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="icon"
                  className="h-8 w-8"
                  onClick={onCutSelected}
                  disabled={selectedCount === 0}
                  aria-label="剪切"
                >
                  <Scissors className="h-4 w-4" />
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>剪切选中项 (Ctrl+X)</p>
              </TooltipContent>
            </Tooltip>
          )}

          {/* 粘贴按钮 */}
          {onPaste && (
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="icon"
                  className="h-8 w-8"
                  onClick={onPaste}
                  disabled={!hasClipboard}
                  aria-label="粘贴"
                >
                  <ClipboardPaste className="h-4 w-4" />
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>粘贴 (Ctrl+V)</p>
              </TooltipContent>
            </Tooltip>
          )}

          {/* 删除按钮 */}
          <Tooltip>
            <TooltipTrigger asChild>
              <Button
                variant="ghost"
                size="icon"
                className="h-8 w-8 text-destructive hover:text-destructive"
                onClick={onDeleteSelected}
                disabled={selectedCount === 0}
                aria-label="删除"
              >
                <Trash2 className="h-4 w-4" />
              </Button>
            </TooltipTrigger>
            <TooltipContent>
              <p>删除选中项 (Delete)</p>
            </TooltipContent>
          </Tooltip>

          {/* 分隔线 */}
          <div className="h-6 w-px bg-border" />

          {/* 下载按钮 */}
          <Tooltip>
            <TooltipTrigger asChild>
              <Button
                variant="ghost"
                size="icon"
                className="h-8 w-8"
                onClick={onDownloadSelected}
                disabled={selectedCount === 0}
                aria-label="下载"
              >
                <Download className="h-4 w-4" />
              </Button>
            </TooltipTrigger>
            <TooltipContent>
              <p>{selectedCount > 1 ? '打包下载选中项 (ZIP)' : '下载选中项'}</p>
            </TooltipContent>
          </Tooltip>

          {/* 分享按钮 */}
          {onShareSelected && (
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  type="button"
                  variant="ghost"
                  size="icon"
                  className="h-8 w-8"
                  onClick={(e) => {
                    e.preventDefault();
                    e.stopPropagation();
                    onShareSelected();
                  }}
                  disabled={selectedCount === 0}
                  aria-label="分享"
                >
                  <Share2 className="h-4 w-4" />
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>分享选中项</p>
              </TooltipContent>
            </Tooltip>
          )}
        </div>

        {/* 中间弹性空间 */}
        <div className="flex-1" />

        {/* 右侧：搜索框、视图和排序 */}
        <div className="flex items-center gap-2">
          {/* 搜索框 */}
          <div className="w-[200px]">
            <form onSubmit={(e) => e.preventDefault()}>
              <div className="relative">
                <Search className="absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-muted-foreground" />
                <Input
                  type="text"
                  placeholder="搜索文件..."
                  value={searchQuery}
                  onChange={(e) => onSearchChange(e.target.value)}
                  onKeyDown={(e) => {
                    if (e.key === 'Enter') {
                      e.preventDefault();
                    }
                  }}
                  className="pl-9 h-8"
                />
              </div>
            </form>
          </div>

          {/* 分隔线 */}
          <div className="h-6 w-px bg-border" />

          {/* 排序下拉菜单 */}
          <DropdownMenu>
            <Tooltip>
              <TooltipTrigger asChild>
                <DropdownMenuTrigger asChild>
                  <Button variant="ghost" size="sm" className="gap-1.5">
                    {sortOption.order === 'asc' ? (
                      <SortAsc className="h-4 w-4" />
                    ) : (
                      <SortDesc className="h-4 w-4" />
                    )}
                    <span className="hidden sm:inline text-xs">
                      {sortFields.find((f) => f.value === sortOption.field)?.label}
                    </span>
                    <ChevronDown className="h-3 w-3" />
                  </Button>
                </DropdownMenuTrigger>
              </TooltipTrigger>
              <TooltipContent>
                <p>排序方式</p>
              </TooltipContent>
            </Tooltip>
            <DropdownMenuContent align="end">
              {sortFields.map((field) => (
                <DropdownMenuItem
                  key={field.value}
                  onClick={() => handleSortFieldChange(field.value)}
                  className={cn(sortOption.field === field.value && 'bg-accent')}
                >
                  {field.label}
                  {sortOption.field === field.value && (
                    <span className="ml-auto text-xs text-muted-foreground">
                      {sortOption.order === 'asc' ? '↑' : '↓'}
                    </span>
                  )}
                </DropdownMenuItem>
              ))}
            </DropdownMenuContent>
          </DropdownMenu>

          {/* 视图切换 */}
          <div className="flex items-center rounded-md border p-0.5">
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant={viewMode === 'list' ? 'secondary' : 'ghost'}
                  size="icon"
                  className="h-7 w-7"
                  onClick={() => onViewModeChange('list')}
                  aria-label="列表视图"
                >
                  <LayoutList className="h-4 w-4" />
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>列表视图</p>
              </TooltipContent>
            </Tooltip>
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant={viewMode === 'grid' ? 'secondary' : 'ghost'}
                  size="icon"
                  className="h-7 w-7"
                  onClick={() => onViewModeChange('grid')}
                  aria-label="网格视图"
                >
                  <LayoutGrid className="h-4 w-4" />
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>网格视图</p>
              </TooltipContent>
            </Tooltip>
          </div>

          {/* 同步按钮 */}
          {onSync && (
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="icon"
                  className="h-8 w-8"
                  onClick={onSync}
                  disabled={isSyncing}
                  aria-label="同步文件"
                >
                  <FolderSync
                    className={cn('h-4 w-4', isSyncing && 'animate-spin')}
                  />
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>同步物理文件与数据库</p>
              </TooltipContent>
            </Tooltip>
          )}

          {/* 设置按钮 */}
          {onSettings && (
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="icon"
                  className="h-8 w-8"
                  onClick={onSettings}
                  aria-label="设置"
                >
                  <Settings className="h-4 w-4" />
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>根目录设置</p>
              </TooltipContent>
            </Tooltip>
          )}
        </div>
      </div>
    </TooltipProvider>
  );
}
