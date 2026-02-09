'use client';

/**
 * 目录选择器组件
 * 用于浏览和选择服务器上的目录
 */

import { useState, useCallback, useEffect } from 'react';
import { useTranslations } from 'next-intl';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { ScrollArea } from '@/components/ui/scroll-area';
import { cn } from '@/lib/utils';
import {
  Folder,
  FolderOpen,
  ChevronRight,
  ChevronUp,
  HardDrive,
  Loader2,
  AlertCircle,
  Home,
  Lock,
} from 'lucide-react';
import { api } from '@/lib/api';

/**
 * 目录项接口
 */
interface DirectoryItem {
  name: string;
  path: string;
  isAccessible: boolean;
}

/**
 * 浏览目录响应接口
 */
interface BrowseDirectoryResponse {
  currentPath: string;
  parentPath: string | null;
  directories: DirectoryItem[];
  isRoot: boolean;
}

/**
 * 目录选择器属性
 */
interface DirectoryPickerProps {
  /** 是否打开 */
  open: boolean;
  /** 关闭回调 */
  onOpenChange: (open: boolean) => void;
  /** 选择目录回调 */
  onSelect: (path: string) => void;
  /** 初始路径 */
  initialPath?: string;
  /** 对话框标题（可选，默认使用翻译） */
  title?: string;
  /** 对话框描述（可选，默认使用翻译） */
  description?: string;
}

/**
 * 目录选择器组件
 */
export function DirectoryPicker({
  open,
  onOpenChange,
  onSelect,
  initialPath = '',
  title,
  description,
}: DirectoryPickerProps) {
  const t = useTranslations('common.directoryPicker');
  const tActions = useTranslations('common.actions');

  const [currentPath, setCurrentPath] = useState(initialPath);
  const [directories, setDirectories] = useState<DirectoryItem[]>([]);
  const [parentPath, setParentPath] = useState<string | null>(null);
  const [isRoot, setIsRoot] = useState(true);
  const [isLoading, setIsLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [manualPath, setManualPath] = useState('');

  // 浏览目录
  const browseDirectory = useCallback(async (path: string) => {
    setIsLoading(true);
    setError(null);

    try {
      const response = await api.post<{ data: BrowseDirectoryResponse }>(
        '/settings/browse-directory',
        { path }
      );
      const data = response.data.data;

      setCurrentPath(data.currentPath);
      setDirectories(data.directories);
      setParentPath(data.parentPath);
      setIsRoot(data.isRoot);
      setManualPath(data.currentPath);
    } catch (err) {
      console.error('浏览目录失败:', err);
      setError(t('cannotAccess'));
    } finally {
      setIsLoading(false);
    }
  }, [t]);

  // 初始化加载
  useEffect(() => {
    if (open) {
      browseDirectory(initialPath);
    }
  }, [open, initialPath, browseDirectory]);

  // 进入子目录
  const handleEnterDirectory = useCallback((path: string) => {
    browseDirectory(path);
  }, [browseDirectory]);

  // 返回上级目录
  const handleGoUp = useCallback(() => {
    if (parentPath !== null) {
      browseDirectory(parentPath);
    } else {
      browseDirectory('');
    }
  }, [parentPath, browseDirectory]);

  // 返回根目录
  const handleGoRoot = useCallback(() => {
    browseDirectory('');
  }, [browseDirectory]);

  // 手动输入路径
  const handleManualPathSubmit = useCallback(() => {
    if (manualPath.trim()) {
      browseDirectory(manualPath.trim());
    }
  }, [manualPath, browseDirectory]);

  // 确认选择
  const handleConfirm = useCallback(() => {
    if (currentPath) {
      onSelect(currentPath);
      onOpenChange(false);
    }
  }, [currentPath, onSelect, onOpenChange]);

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-[600px] max-h-[80vh]">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <FolderOpen className="h-5 w-5" />
            {title || t('title')}
          </DialogTitle>
          <DialogDescription>{description || t('description')}</DialogDescription>
        </DialogHeader>

        <div className="space-y-4 py-4">
          {/* 路径输入框 */}
          <div className="flex gap-2">
            <Input
              placeholder={t('inputPlaceholder')}
              value={manualPath}
              onChange={(e) => setManualPath(e.target.value)}
              onKeyDown={(e) => e.key === 'Enter' && handleManualPathSubmit()}
              className="flex-1"
            />
            <Button
              variant="outline"
              size="icon"
              onClick={handleManualPathSubmit}
              disabled={isLoading || !manualPath.trim()}
            >
              <ChevronRight className="h-4 w-4" />
            </Button>
          </div>

          {/* 导航栏 */}
          <div className="flex items-center gap-2 text-sm">
            <Button
              variant="ghost"
              size="sm"
              onClick={handleGoRoot}
              disabled={isLoading || isRoot}
              className="h-8 px-2"
            >
              <Home className="h-4 w-4 mr-1" />
              {t('rootDirectory')}
            </Button>
            {!isRoot && (
              <>
                <ChevronRight className="h-4 w-4 text-muted-foreground" />
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={handleGoUp}
                  disabled={isLoading}
                  className="h-8 px-2"
                >
                  <ChevronUp className="h-4 w-4 mr-1" />
                  {t('parentDirectory')}
                </Button>
              </>
            )}
          </div>

          {/* 当前路径显示 */}
          {currentPath && (
            <div className="flex items-center gap-2 px-3 py-2 bg-muted rounded-md text-sm">
              <Folder className="h-4 w-4 text-primary flex-shrink-0" />
              <span className="truncate font-mono">{currentPath}</span>
            </div>
          )}

          {/* 目录列表 */}
          <ScrollArea className="h-[300px] rounded-md border">
            {isLoading ? (
              <div className="flex items-center justify-center h-full">
                <Loader2 className="h-6 w-6 animate-spin text-muted-foreground" />
              </div>
            ) : error ? (
              <div className="flex flex-col items-center justify-center h-full gap-2 text-muted-foreground">
                <AlertCircle className="h-8 w-8" />
                <p>{error}</p>
                <Button variant="outline" size="sm" onClick={() => browseDirectory('')}>
                  {t('backToRoot')}
                </Button>
              </div>
            ) : directories.length === 0 ? (
              <div className="flex flex-col items-center justify-center h-full gap-2 text-muted-foreground">
                <Folder className="h-8 w-8" />
                <p>{t('emptyDirectory')}</p>
              </div>
            ) : (
              <div className="p-2 space-y-1">
                {directories.map((dir) => (
                  <button
                    key={dir.path}
                    onClick={() => dir.isAccessible && handleEnterDirectory(dir.path)}
                    disabled={!dir.isAccessible}
                    className={cn(
                      'w-full flex items-center gap-3 px-3 py-2 rounded-md text-left transition-colors',
                      dir.isAccessible
                        ? 'hover:bg-accent cursor-pointer'
                        : 'opacity-50 cursor-not-allowed'
                    )}
                  >
                    {isRoot ? (
                      <HardDrive className="h-5 w-5 text-blue-500 flex-shrink-0" />
                    ) : (
                      <Folder className="h-5 w-5 text-yellow-500 flex-shrink-0" />
                    )}
                    <span className="flex-1 truncate">{dir.name}</span>
                    {!dir.isAccessible && (
                      <Lock className="h-4 w-4 text-muted-foreground flex-shrink-0" />
                    )}
                    {dir.isAccessible && (
                      <ChevronRight className="h-4 w-4 text-muted-foreground flex-shrink-0" />
                    )}
                  </button>
                ))}
              </div>
            )}
          </ScrollArea>
        </div>

        <DialogFooter>
          <Button variant="outline" onClick={() => onOpenChange(false)}>
            {tActions('cancel')}
          </Button>
          <Button onClick={handleConfirm} disabled={!currentPath || isRoot}>
            {t('selectDirectory')}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
