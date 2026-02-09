'use client';

import { useState, useEffect, useCallback } from 'react';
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
import { Label } from '@/components/ui/label';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { ScrollArea } from '@/components/ui/scroll-area';
import {
  FolderOpen,
  CheckCircle2,
  XCircle,
  Loader2,
  AlertTriangle,
  ChevronRight,
  ChevronUp,
  HardDrive,
  Folder,
  FolderX,
} from 'lucide-react';
import { useValidatePath, useSetRootDirectory, useBrowseDirectory } from '@/hooks/useSettings';
import { cn } from '@/lib/utils';
import type { DirectoryItem } from '@/types/settings';

/**
 * 根目录配置对话框组件属性
 */
interface RootDirectorySetupProps {
  /** 是否打开对话框 */
  isOpen: boolean;
  /** 当前配置的路径 */
  currentPath?: string | null;
  /** 是否为首次配置（向导模式） */
  isWizard?: boolean;
  /** 保存成功回调 */
  onSave?: (path: string) => void;
  /** 关闭对话框回调 */
  onClose: () => void;
}

/**
 * 验证状态类型
 */
type ValidationStatus = 'idle' | 'validating' | 'valid' | 'invalid';

/**
 * 根目录配置对话框组件
 * 用于配置文件管理的根目录路径
 */
export function RootDirectorySetup({
  isOpen,
  currentPath,
  isWizard = false,
  onSave,
  onClose,
}: RootDirectorySetupProps) {
  const t = useTranslations('files.rootSetup');
  const tc = useTranslations('common');

  // 路径输入状态
  const [path, setPath] = useState(currentPath || '');
  // 验证状态
  const [validationStatus, setValidationStatus] = useState<ValidationStatus>('idle');
  // 验证错误消息
  const [validationError, setValidationError] = useState<string | null>(null);
  // 是否显示目录浏览器
  const [showBrowser, setShowBrowser] = useState(false);
  // 当前浏览的目录
  const [browseCurrentPath, setBrowseCurrentPath] = useState<string>('');
  // 目录列表
  const [directories, setDirectories] = useState<DirectoryItem[]>([]);
  // 父目录路径
  const [parentPath, setParentPath] = useState<string | null>(null);
  // 是否为根级别
  const [isRoot, setIsRoot] = useState(true);

  // 验证路径 mutation
  const validatePath = useValidatePath();
  // 设置根目录 mutation
  const setRootDirectory = useSetRootDirectory();
  // 浏览目录 mutation
  const browseDirectory = useBrowseDirectory();

  // 当对话框打开时，重置状态
  useEffect(() => {
    if (isOpen) {
      setPath(currentPath || '');
      setValidationStatus('idle');
      setValidationError(null);
      setShowBrowser(false);
    }
  }, [isOpen, currentPath]);

  // 加载目录列表
  const loadDirectories = useCallback(async (targetPath?: string) => {
    try {
      const result = await browseDirectory.mutateAsync({ path: targetPath });
      setDirectories(result.directories);
      setBrowseCurrentPath(result.currentPath);
      setParentPath(result.parentPath);
      setIsRoot(result.isRoot);
    } catch (error) {
      console.error(t('loadDirFailed'), error);
    }
  }, [browseDirectory, t]);

  // 打开目录浏览器
  const handleOpenBrowser = useCallback(() => {
    setShowBrowser(true);
    loadDirectories();
  }, [loadDirectories]);

  // 进入子目录
  const handleEnterDirectory = useCallback((dir: DirectoryItem) => {
    if (dir.isAccessible) {
      loadDirectories(dir.path);
    }
  }, [loadDirectories]);

  // 返回上级目录
  const handleGoUp = useCallback(() => {
    if (parentPath) {
      loadDirectories(parentPath);
    } else {
      loadDirectories();
    }
  }, [parentPath, loadDirectories]);

  // 选择当前目录
  const handleSelectDirectory = useCallback(() => {
    if (browseCurrentPath) {
      setPath(browseCurrentPath);
      setShowBrowser(false);
      setValidationStatus('idle');
      setValidationError(null);
    }
  }, [browseCurrentPath]);

  // 验证路径
  const handleValidate = useCallback(async () => {
    if (!path.trim()) {
      setValidationStatus('invalid');
      setValidationError(t('pathRequired'));
      return;
    }

    setValidationStatus('validating');
    setValidationError(null);

    try {
      const result = await validatePath.mutateAsync({ path: path.trim() });
      
      if (result.isValid && result.isAccessible) {
        setValidationStatus('valid');
        setValidationError(null);
      } else {
        setValidationStatus('invalid');
        setValidationError(result.errorMessage || t('pathInvalid'));
      }
    } catch {
      setValidationStatus('invalid');
      setValidationError(t('validationFailed'));
    }
  }, [path, validatePath, t]);

  // 保存配置
  const handleSave = useCallback(async () => {
    if (validationStatus !== 'valid') {
      // 先验证
      await handleValidate();
      return;
    }

    try {
      const result = await setRootDirectory.mutateAsync({ path: path.trim() });
      onSave?.(result.path || path.trim());
      onClose();
    } catch {
      setValidationError(t('saveFailed'));
    }
  }, [validationStatus, path, setRootDirectory, onSave, onClose, handleValidate, t]);

  // 路径输入变化时重置验证状态
  const handlePathChange = (value: string) => {
    setPath(value);
    setValidationStatus('idle');
    setValidationError(null);
  };

  // 获取验证状态图标
  const getValidationIcon = () => {
    switch (validationStatus) {
      case 'validating':
        return <Loader2 className="h-4 w-4 animate-spin text-muted-foreground" />;
      case 'valid':
        return <CheckCircle2 className="h-4 w-4 text-green-500" />;
      case 'invalid':
        return <XCircle className="h-4 w-4 text-destructive" />;
      default:
        return null;
    }
  };

  return (
    <Dialog open={isOpen} onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="sm:max-w-[600px]">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <FolderOpen className="h-5 w-5" />
            {isWizard ? t('configTitle') : t('editTitle')}
          </DialogTitle>
          <DialogDescription>
            {isWizard ? t('wizardDescription') : t('editDescription')}
          </DialogDescription>
        </DialogHeader>

        <div className="space-y-4 py-4">
          {/* 路径输入 */}
          <div className="space-y-2">
            <Label htmlFor="root-path">{t('pathLabel')}</Label>
            <div className="flex gap-2">
              <div className="relative flex-1">
                <Input
                  id="root-path"
                  placeholder={t('pathPlaceholder')}
                  value={path}
                  onChange={(e) => handlePathChange(e.target.value)}
                  className={cn(
                    'pr-8',
                    validationStatus === 'valid' && 'border-green-500 focus-visible:ring-green-500',
                    validationStatus === 'invalid' && 'border-destructive focus-visible:ring-destructive'
                  )}
                />
                <div className="absolute right-2 top-1/2 -translate-y-1/2">
                  {getValidationIcon()}
                </div>
              </div>
              <Button
                variant="outline"
                onClick={handleOpenBrowser}
                title={t('browse')}
              >
                <FolderOpen className="h-4 w-4" />
              </Button>
              <Button
                variant="outline"
                onClick={handleValidate}
                disabled={!path.trim() || validatePath.isPending}
              >
                {validatePath.isPending ? (
                  <Loader2 className="h-4 w-4 animate-spin" />
                ) : (
                  t('validate')
                )}
              </Button>
            </div>
            <p className="text-xs text-muted-foreground">
              {t('pathHint')}
            </p>
          </div>

          {/* 目录浏览器 */}
          {showBrowser && (
            <div className="border rounded-lg p-3 space-y-3">
              <div className="flex items-center justify-between">
                <div className="flex items-center gap-2 text-sm font-medium">
                  <HardDrive className="h-4 w-4" />
                  <span className="truncate max-w-[300px]">
                    {isRoot ? t('selectDrive') : browseCurrentPath || t('rootDir')}
                  </span>
                </div>
                <div className="flex gap-1">
                  {!isRoot && (
                    <Button
                      variant="ghost"
                      size="sm"
                      onClick={handleGoUp}
                      disabled={browseDirectory.isPending}
                    >
                      <ChevronUp className="h-4 w-4 mr-1" />
                      {t('goUp')}
                    </Button>
                  )}
                  {!isRoot && browseCurrentPath && (
                    <Button
                      variant="default"
                      size="sm"
                      onClick={handleSelectDirectory}
                    >
                      {t('selectThisDir')}
                    </Button>
                  )}
                </div>
              </div>

              <ScrollArea className="h-[200px] border rounded">
                {browseDirectory.isPending ? (
                  <div className="flex items-center justify-center h-full">
                    <Loader2 className="h-6 w-6 animate-spin text-muted-foreground" />
                  </div>
                ) : directories.length === 0 ? (
                  <div className="flex flex-col items-center justify-center h-full text-muted-foreground">
                    <FolderX className="h-8 w-8 mb-2" />
                    <span className="text-sm">{t('emptyDir')}</span>
                  </div>
                ) : (
                  <div className="p-1">
                    {directories.map((dir) => (
                      <button
                        key={dir.path}
                        className={cn(
                          'w-full flex items-center gap-2 px-3 py-2 rounded text-sm text-left',
                          'hover:bg-accent transition-colors',
                          !dir.isAccessible && 'opacity-50 cursor-not-allowed'
                        )}
                        onClick={() => handleEnterDirectory(dir)}
                        disabled={!dir.isAccessible}
                      >
                        <Folder className={cn(
                          'h-4 w-4 flex-shrink-0',
                          dir.isAccessible ? 'text-blue-500' : 'text-muted-foreground'
                        )} />
                        <span className="truncate flex-1">{dir.name}</span>
                        {dir.isAccessible && (
                          <ChevronRight className="h-4 w-4 text-muted-foreground flex-shrink-0" />
                        )}
                      </button>
                    ))}
                  </div>
                )}
              </ScrollArea>
            </div>
          )}

          {/* 验证结果提示 */}
          {validationStatus === 'valid' && (
            <Alert className="border-green-500 bg-green-50 dark:bg-green-950">
              <CheckCircle2 className="h-4 w-4 text-green-500" />
              <AlertDescription className="text-green-700 dark:text-green-300">
                {t('validationSuccess')}
              </AlertDescription>
            </Alert>
          )}

          {validationError && (
            <Alert variant="destructive">
              <AlertTriangle className="h-4 w-4" />
              <AlertDescription>{validationError}</AlertDescription>
            </Alert>
          )}

          {/* 首次配置提示 */}
          {isWizard && (
            <Alert>
              <AlertTriangle className="h-4 w-4" />
              <AlertDescription>
                {t('wizardHint')}
              </AlertDescription>
            </Alert>
          )}
        </div>

        <DialogFooter>
          {!isWizard && (
            <Button variant="outline" onClick={onClose}>
              {tc('actions.cancel')}
            </Button>
          )}
          <Button
            onClick={handleSave}
            disabled={setRootDirectory.isPending || (validationStatus !== 'valid' && validationStatus !== 'idle')}
          >
            {setRootDirectory.isPending ? (
              <>
                <Loader2 className="mr-2 h-4 w-4 animate-spin" />
                {t('saving')}
              </>
            ) : validationStatus === 'idle' ? (
              t('validateAndSave')
            ) : (
              t('saveConfig')
            )}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
