'use client';

import { Button } from '@/components/ui/button';
import { FolderOpen, Upload, FolderPlus, Search } from 'lucide-react';

/**
 * 空状态组件
 * 当文件夹为空或搜索无结果时显示
 */

interface EmptyStateProps {
  /** 空状态类型 */
  type: 'empty' | 'no-results';
  /** 搜索关键词（搜索无结果时使用） */
  searchQuery?: string;
  /** 上传按钮点击回调 */
  onUpload?: () => void;
  /** 新建文件夹按钮点击回调 */
  onNewFolder?: () => void;
  /** 清除搜索回调 */
  onClearSearch?: () => void;
}

export function EmptyState({
  type,
  searchQuery,
  onUpload,
  onNewFolder,
  onClearSearch,
}: EmptyStateProps) {
  if (type === 'no-results') {
    return (
      <div className="flex flex-col items-center justify-center py-16 px-4">
        <div className="flex h-16 w-16 items-center justify-center rounded-full bg-muted mb-4">
          <Search className="h-8 w-8 text-muted-foreground" />
        </div>
        <h3 className="text-lg font-medium mb-2">未找到结果</h3>
        <p className="text-muted-foreground text-center mb-6 max-w-sm">
          没有找到与 &quot;{searchQuery}&quot; 相关的文件或文件夹
        </p>
        {onClearSearch && (
          <Button variant="outline" onClick={onClearSearch}>
            清除搜索
          </Button>
        )}
      </div>
    );
  }

  return (
    <div className="flex flex-col items-center justify-center py-16 px-4">
      <div className="flex h-16 w-16 items-center justify-center rounded-full bg-muted mb-4">
        <FolderOpen className="h-8 w-8 text-muted-foreground" />
      </div>
      <h3 className="text-lg font-medium mb-2">文件夹为空</h3>
      <p className="text-muted-foreground text-center mb-6 max-w-sm">
        这个文件夹还没有任何文件，上传文件或创建新文件夹开始使用吧
      </p>
      <div className="flex items-center gap-3">
        {onUpload && (
          <Button onClick={onUpload} className="gap-2">
            <Upload className="h-4 w-4" />
            上传文件
          </Button>
        )}
        {onNewFolder && (
          <Button variant="outline" onClick={onNewFolder} className="gap-2">
            <FolderPlus className="h-4 w-4" />
            新建文件夹
          </Button>
        )}
      </div>
    </div>
  );
}
