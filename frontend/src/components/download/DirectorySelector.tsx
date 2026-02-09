'use client';

/**
 * 目录选择器组件
 * 用于选择下载保存目录
 */

import { useState, useEffect } from 'react';
import { useTranslations } from 'next-intl';
import { ChevronRight, Folder, FolderOpen, Home, Loader2 } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { ScrollArea } from '@/components/ui/scroll-area';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { api } from '@/lib/api';
import { cn } from '@/lib/utils';
import type { FileItem, Breadcrumb } from '@/types/file';

interface DirectorySelectorProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onSelect: (path: string) => void;
  currentPath?: string;
}

interface FolderListResponse {
  items: FileItem[];
  breadcrumbs: Breadcrumb[];
}

export function DirectorySelector({
  open,
  onOpenChange,
  onSelect,
  currentPath,
}: DirectorySelectorProps) {
  const t = useTranslations('download.directorySelector');
  const tc = useTranslations('common.actions');

  const [folders, setFolders] = useState<FileItem[]>([]);
  const [breadcrumbs, setBreadcrumbs] = useState<Breadcrumb[]>([]);
  const [isLoading, setIsLoading] = useState(false);
  const [selectedPath, setSelectedPath] = useState(currentPath || '/');

  // 加载文件夹列表
  const loadFolders = async (folderId: string | null) => {
    setIsLoading(true);
    try {
      const params: Record<string, string> = { type: 'folder' };
      if (folderId) params.folderId = folderId;
      
      const response = await api.get<{ data: FolderListResponse }>('/files', { params });
      const data = response.data.data;
      
      // 过滤只保留文件夹
      setFolders(data.items.filter(item => item.type === 'folder'));
      setBreadcrumbs(data.breadcrumbs);
      
      // 更新选中路径 - 根据面包屑构建路径
      if (data.breadcrumbs.length > 0) {
        const pathParts = data.breadcrumbs.map(b => b.name);
        setSelectedPath('/' + pathParts.join('/'));
      } else {
        setSelectedPath('/');
      }
    } catch (error) {
      console.error('加载文件夹失败:', error);
    } finally {
      setIsLoading(false);
    }
  };

  // 打开时加载根目录
  useEffect(() => {
    if (open) {
      loadFolders(null);
    }
  }, [open]);

  // 进入文件夹
  const enterFolder = (folder: FileItem) => {
    setSelectedPath(folder.path);
    loadFolders(folder.id);
  };

  // 返回上级
  const goToParent = (index: number) => {
    if (index < 0) {
      loadFolders(null);
    } else {
      const breadcrumb = breadcrumbs[index];
      loadFolders(breadcrumb.id);
    }
  };

  // 确认选择
  const handleConfirm = () => {
    onSelect(selectedPath);
    onOpenChange(false);
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-lg">
        <DialogHeader>
          <DialogTitle>{t('title')}</DialogTitle>
          <DialogDescription>
            {t('description')}
          </DialogDescription>
        </DialogHeader>

        {/* 面包屑导航 */}
        <div className="flex items-center gap-1 px-1 py-2 bg-muted/50 rounded-lg overflow-x-auto">
          <Button
            variant="ghost"
            size="sm"
            className="h-7 px-2 shrink-0"
            onClick={() => goToParent(-1)}
          >
            <Home className="h-4 w-4" />
          </Button>
          {breadcrumbs.map((crumb, index) => (
            <div key={crumb.id} className="flex items-center shrink-0">
              <ChevronRight className="h-4 w-4 text-muted-foreground" />
              <Button
                variant="ghost"
                size="sm"
                className="h-7 px-2"
                onClick={() => goToParent(index)}
              >
                {crumb.name}
              </Button>
            </div>
          ))}
        </div>

        {/* 当前选中路径 */}
        <div className="flex items-center gap-2 px-3 py-2 bg-primary/5 border border-primary/20 rounded-lg">
          <FolderOpen className="h-4 w-4 text-primary shrink-0" />
          <span className="text-sm font-medium truncate">{selectedPath || '/'}</span>
        </div>

        {/* 文件夹列表 */}
        <ScrollArea className="h-[300px] border rounded-lg">
          {isLoading ? (
            <div className="flex items-center justify-center h-full">
              <Loader2 className="h-6 w-6 animate-spin text-muted-foreground" />
            </div>
          ) : folders.length === 0 ? (
            <div className="flex flex-col items-center justify-center h-full text-muted-foreground">
              <Folder className="h-12 w-12 mb-2 opacity-50" />
              <p className="text-sm">{t('noSubfolders')}</p>
              <p className="text-xs mt-1">{t('selectCurrent')}</p>
            </div>
          ) : (
            <div className="p-2 space-y-1">
              {folders.map((folder) => (
                <button
                  key={folder.id}
                  className={cn(
                    'w-full flex items-center gap-3 px-3 py-2.5 rounded-lg text-left transition-colors',
                    'hover:bg-accent'
                  )}
                  onClick={() => enterFolder(folder)}
                >
                  <Folder className="h-5 w-5 text-yellow-500 shrink-0" />
                  <span className="flex-1 truncate">{folder.name}</span>
                  <ChevronRight className="h-4 w-4 text-muted-foreground shrink-0" />
                </button>
              ))}
            </div>
          )}
        </ScrollArea>

        <DialogFooter>
          <Button variant="outline" onClick={() => onOpenChange(false)}>
            {tc('cancel')}
          </Button>
          <Button onClick={handleConfirm}>
            {t('selectThis')}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
