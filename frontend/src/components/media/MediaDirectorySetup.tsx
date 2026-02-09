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
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import {
  FolderOpen,
  CheckCircle2,
  XCircle,
  Loader2,
  AlertTriangle,
  Plus,
  Trash2,
  Image,
  Film,
  FolderHeart,
  Search,
} from 'lucide-react';
import {
  useMediaDirectories,
  useAddMediaDirectory,
  useDeleteMediaDirectory,
  useValidateMediaDirectoryPath,
  type MediaDirectory,
} from '@/hooks/useMedia';
import { cn } from '@/lib/utils';
import { DirectoryPicker } from '@/components/common';

/**
 * 媒体目录配置对话框组件属性
 */
interface MediaDirectorySetupProps {
  /** 是否打开对话框 */
  isOpen: boolean;
  /** 是否为首次配置（向导模式） */
  isWizard?: boolean;
  /** 保存成功回调 */
  onSave?: () => void;
  /** 关闭对话框回调 */
  onClose: () => void;
}

/**
 * 验证状态类型
 */
type ValidationStatus = 'idle' | 'validating' | 'valid' | 'invalid';

/**
 * 媒体目录配置对话框组件
 * 用于配置媒体中心的扫描目录
 */
export function MediaDirectorySetup({
  isOpen,
  isWizard = false,
  onSave,
  onClose,
}: MediaDirectorySetupProps) {
  const t = useTranslations('media.setup');
  const tc = useTranslations('common.actions');

  // 新目录输入状态
  const [newPath, setNewPath] = useState('');
  const [newType, setNewType] = useState<'photos' | 'videos' | 'all'>('all');
  // 验证状态
  const [validationStatus, setValidationStatus] = useState<ValidationStatus>('idle');
  // 验证错误消息
  const [validationError, setValidationError] = useState<string | null>(null);
  // 是否显示添加表单
  const [showAddForm, setShowAddForm] = useState(false);
  // 目录选择器状态
  const [showDirectoryPicker, setShowDirectoryPicker] = useState(false);

  // 获取媒体目录列表
  const { data: directoriesData, isLoading: isLoadingDirectories } = useMediaDirectories();
  // 添加媒体目录 mutation
  const addDirectory = useAddMediaDirectory();
  // 删除媒体目录 mutation
  const deleteDirectory = useDeleteMediaDirectory();
  // 验证路径 mutation
  const validatePath = useValidateMediaDirectoryPath();

  const directories = directoriesData?.directories || [];
  const isConfigured = directoriesData?.isConfigured || false;

  // 目录类型选项（使用翻译）
  const DIRECTORY_TYPE_OPTIONS = [
    { value: 'all', label: t('typeAll'), icon: FolderHeart, description: t('typeAllDesc') },
    { value: 'photos', label: t('typePhotos'), icon: Image, description: t('typePhotosDesc') },
    { value: 'videos', label: t('typeVideos'), icon: Film, description: t('typeVideosDesc') },
  ] as const;

  // 当对话框打开时，重置状态
  useEffect(() => {
    if (isOpen) {
      setNewPath('');
      setNewType('all');
      setValidationStatus('idle');
      setValidationError(null);
      // 如果是向导模式且没有配置目录，自动显示添加表单
      setShowAddForm(isWizard && !isConfigured);
    }
  }, [isOpen, isWizard, isConfigured]);

  // 验证路径
  const handleValidate = useCallback(async () => {
    if (!newPath.trim()) {
      setValidationStatus('invalid');
      setValidationError(t('validationEmptyPath'));
      return false;
    }

    setValidationStatus('validating');
    setValidationError(null);

    try {
      const result = await validatePath.mutateAsync(newPath.trim());
      
      if (result.isValid && result.isAccessible) {
        setValidationStatus('valid');
        setValidationError(null);
        return true;
      } else {
        setValidationStatus('invalid');
        setValidationError(result.errorMessage || t('validationInvalid'));
        return false;
      }
    } catch {
      setValidationStatus('invalid');
      setValidationError(t('validationFailed'));
      return false;
    }
  }, [newPath, validatePath, t]);

  // 添加目录
  const handleAddDirectory = useCallback(async () => {
    // 先验证
    if (validationStatus !== 'valid') {
      const isValid = await handleValidate();
      if (!isValid) return;
    }

    try {
      await addDirectory.mutateAsync({
        path: newPath.trim(),
        type: newType,
      });
      
      // 重置表单
      setNewPath('');
      setNewType('all');
      setValidationStatus('idle');
      setValidationError(null);
      setShowAddForm(false);
    } catch (error: unknown) {
      const errorMessage = error instanceof Error ? error.message : t('addFailed');
      setValidationError(errorMessage);
    }
  }, [validationStatus, handleValidate, addDirectory, newPath, newType, t]);

  // 删除目录
  const handleDeleteDirectory = useCallback(async (id: string) => {
    try {
      await deleteDirectory.mutateAsync(id);
    } catch {
      // 错误处理由 mutation 的 onError 处理
    }
  }, [deleteDirectory]);

  // 完成配置
  const handleComplete = useCallback(() => {
    onSave?.();
    onClose();
  }, [onSave, onClose]);

  // 路径输入变化时重置验证状态
  const handlePathChange = (value: string) => {
    setNewPath(value);
    setValidationStatus('idle');
    setValidationError(null);
  };

  // 处理目录选择
  const handleDirectorySelect = (path: string) => {
    setNewPath(path);
    setValidationStatus('idle');
    setValidationError(null);
    // 自动验证选择的路径
    handleValidate();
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

  // 获取目录类型图标
  const getTypeIcon = (type: string) => {
    switch (type) {
      case 'photos':
        return <Image className="h-4 w-4 text-blue-500" />;
      case 'videos':
        return <Film className="h-4 w-4 text-purple-500" />;
      default:
        return <FolderHeart className="h-4 w-4 text-orange-500" />;
    }
  };

  // 获取目录类型标签
  const getTypeLabel = (type: string) => {
    switch (type) {
      case 'photos':
        return t('typePhotos');
      case 'videos':
        return t('typeVideos');
      default:
        return t('typeAll');
    }
  };

  return (
    <Dialog open={isOpen} onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="sm:max-w-[600px] max-h-[80vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <FolderOpen className="h-5 w-5" />
            {isWizard ? t('title') : t('manageTitle')}
          </DialogTitle>
          <DialogDescription>
            {isWizard ? t('description') : t('manageDescription')}
          </DialogDescription>
        </DialogHeader>

        <div className="space-y-4 py-4">
          {/* 已配置的目录列表 */}
          {isLoadingDirectories ? (
            <div className="flex items-center justify-center py-8">
              <Loader2 className="h-6 w-6 animate-spin text-muted-foreground" />
            </div>
          ) : directories.length > 0 ? (
            <div className="space-y-2">
              <Label>{t('configuredDirs')}</Label>
              <div className="space-y-2 rounded-lg border p-2">
                {directories.map((dir) => (
                  <DirectoryItem
                    key={dir.id}
                    directory={dir}
                    onDelete={() => handleDeleteDirectory(dir.id)}
                    isDeleting={deleteDirectory.isPending}
                    getTypeIcon={getTypeIcon}
                    getTypeLabel={getTypeLabel}
                  />
                ))}
              </div>
            </div>
          ) : (
            <Alert>
              <AlertTriangle className="h-4 w-4" />
              <AlertDescription>
                {t('noDirsAlert')}
              </AlertDescription>
            </Alert>
          )}

          {/* 添加新目录表单 */}
          {showAddForm ? (
            <div className="space-y-4 rounded-lg border p-4 bg-muted/30">
              <div className="flex items-center justify-between">
                <Label className="text-base font-medium">{t('addNewDir')}</Label>
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={() => {
                    setShowAddForm(false);
                    setNewPath('');
                    setValidationStatus('idle');
                    setValidationError(null);
                  }}
                >
                  {tc('cancel')}
                </Button>
              </div>

              {/* 路径输入 */}
              <div className="space-y-2">
                <Label htmlFor="media-path">{t('dirPath')}</Label>
                <div className="flex gap-2">
                  <div className="relative flex-1">
                    <Input
                      id="media-path"
                      placeholder={t('dirPathPlaceholder')}
                      value={newPath}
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
                    onClick={() => setShowDirectoryPicker(true)}
                    type="button"
                  >
                    <Search className="h-4 w-4 mr-1" />
                    {t('browse')}
                  </Button>
                  <Button
                    variant="outline"
                    onClick={handleValidate}
                    disabled={!newPath.trim() || validatePath.isPending}
                  >
                    {validatePath.isPending ? (
                      <Loader2 className="h-4 w-4 animate-spin" />
                    ) : (
                      t('validate')
                    )}
                  </Button>
                </div>
              </div>

              {/* 目录类型选择 */}
              <div className="space-y-2">
                <Label htmlFor="media-type">{t('mediaType')}</Label>
                <Select value={newType} onValueChange={(v) => setNewType(v as typeof newType)}>
                  <SelectTrigger id="media-type">
                    <SelectValue />
                  </SelectTrigger>
                  <SelectContent>
                    {DIRECTORY_TYPE_OPTIONS.map((option) => (
                      <SelectItem key={option.value} value={option.value}>
                        <div className="flex items-center gap-2">
                          <option.icon className="h-4 w-4" />
                          <span>{option.label}</span>
                          <span className="text-xs text-muted-foreground">
                            ({option.description})
                          </span>
                        </div>
                      </SelectItem>
                    ))}
                  </SelectContent>
                </Select>
              </div>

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

              {/* 添加按钮 */}
              <Button
                className="w-full"
                onClick={handleAddDirectory}
                disabled={addDirectory.isPending || (validationStatus !== 'valid' && validationStatus !== 'idle')}
              >
                {addDirectory.isPending ? (
                  <>
                    <Loader2 className="mr-2 h-4 w-4 animate-spin" />
                    {t('adding')}
                  </>
                ) : validationStatus === 'idle' ? (
                  <>
                    <Plus className="mr-2 h-4 w-4" />
                    {t('validateAndAdd')}
                  </>
                ) : (
                  <>
                    <Plus className="mr-2 h-4 w-4" />
                    {t('addDirectory')}
                  </>
                )}
              </Button>
            </div>
          ) : (
            <Button
              variant="outline"
              className="w-full"
              onClick={() => setShowAddForm(true)}
            >
              <Plus className="mr-2 h-4 w-4" />
              {t('addMediaDir')}
            </Button>
          )}

          {/* 首次配置提示 */}
          {isWizard && directories.length === 0 && (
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
              {tc('close')}
            </Button>
          )}
          {isWizard && (
            <Button
              onClick={handleComplete}
              disabled={directories.length === 0}
            >
              {directories.length === 0 ? t('pleaseAddDir') : t('completeSetup')}
            </Button>
          )}
        </DialogFooter>

        {/* 目录选择器 */}
        <DirectoryPicker
          open={showDirectoryPicker}
          onOpenChange={setShowDirectoryPicker}
          onSelect={handleDirectorySelect}
          initialPath={newPath}
          title={t('selectMediaDir')}
          description={t('selectMediaDirDesc')}
        />
      </DialogContent>
    </Dialog>
  );
}

/**
 * 目录项组件
 */
interface DirectoryItemProps {
  directory: MediaDirectory;
  onDelete: () => void;
  isDeleting: boolean;
  getTypeIcon: (type: string) => React.ReactNode;
  getTypeLabel: (type: string) => string;
}

function DirectoryItem({
  directory,
  onDelete,
  isDeleting,
  getTypeIcon,
  getTypeLabel,
}: DirectoryItemProps) {
  const t = useTranslations('media.setup');

  return (
    <div className="flex items-center justify-between p-3 rounded-md bg-background hover:bg-muted/50 transition-colors">
      <div className="flex items-center gap-3 min-w-0 flex-1">
        {getTypeIcon(directory.type)}
        <div className="min-w-0 flex-1">
          <p className="text-sm font-medium truncate" title={directory.path}>
            {directory.path}
          </p>
          <div className="flex items-center gap-2 text-xs text-muted-foreground">
            <span>{getTypeLabel(directory.type)}</span>
            {directory.lastScannedAt && (
              <>
                <span>•</span>
                <span>
                  {t('lastScanned', { date: new Date(directory.lastScannedAt).toLocaleDateString() })}
                </span>
              </>
            )}
          </div>
        </div>
      </div>
      <Button
        variant="ghost"
        size="icon"
        className="h-8 w-8 text-muted-foreground hover:text-destructive"
        onClick={onDelete}
        disabled={isDeleting}
      >
        {isDeleting ? (
          <Loader2 className="h-4 w-4 animate-spin" />
        ) : (
          <Trash2 className="h-4 w-4" />
        )}
      </Button>
    </div>
  );
}
