'use client';

import { useCallback, useRef, useState } from 'react';
import { useTranslations } from 'next-intl';
import { Upload, FolderUp, AlertTriangle } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Progress } from '@/components/ui/progress';
import { cn } from '@/lib/utils';
import { useQuota, formatStorageSize } from '@/hooks/useQuota';
import { QUOTA_WARNING_THRESHOLD } from '@/stores/quotaStore';

/**
 * 文件上传组件属性
 */
interface FileUploaderProps {
  /** 目标文件夹 ID */
  targetFolderId?: string | null;
  /** 上传回调，返回上传结果 */
  onUpload: (files: File[], targetFolderId: string | null) => { 
    success: boolean; 
    error?: string;
    failedFiles?: Array<{ name: string; error: string }>;
  } | void;
  /** 是否禁用 */
  disabled?: boolean;
  /** 接受的文件类型 */
  accept?: string;
  /** 是否允许多选 */
  multiple?: boolean;
  /** 最大文件大小（字节），如果不设置则使用配额中的单文件限制 */
  maxSize?: number;
  /** 是否显示配额信息 */
  showQuotaInfo?: boolean;
  /** 自定义类名 */
  className?: string;
}

/**
 * 文件上传组件
 * 支持拖拽上传、点击上传、文件夹上传
 * 集成配额信息显示和警告提示
 */
export function FileUploader({
  targetFolderId = null,
  onUpload,
  disabled = false,
  accept,
  multiple = true,
  maxSize,
  showQuotaInfo = true,
  className,
}: FileUploaderProps) {
  const t = useTranslations('files');
  const [isDragging, setIsDragging] = useState(false);
  const [_dragCounter, setDragCounter] = useState(0);
  const [uploadError, setUploadError] = useState<string | null>(null);
  const fileInputRef = useRef<HTMLInputElement>(null);
  const folderInputRef = useRef<HTMLInputElement>(null);

  // 获取配额信息
  const { 
    quota: _quota, 
    singleFileLimit, 
    isNearLimit, 
    isAtLimit, 
    isUnlimited,
    storageAvailable,
    usagePercent,
  } = useQuota();

  // 实际使用的最大文件大小限制
  const effectiveMaxSize = maxSize ?? (singleFileLimit > 0 ? singleFileLimit : undefined);

  /**
   * 验证文件
   */
  const validateFiles = useCallback((files: File[]): File[] => {
    return files.filter(file => {
      // 检查文件大小
      if (effectiveMaxSize && file.size > effectiveMaxSize) {
        console.warn(`File ${file.name} exceeds size limit`);
        return false;
      }
      return true;
    });
  }, [effectiveMaxSize]);

  /**
   * 处理文件选择
   */
  const handleFiles = useCallback((files: FileList | File[]) => {
    setUploadError(null);
    
    const fileArray = Array.from(files);
    const validFiles = validateFiles(fileArray);
    
    if (validFiles.length > 0) {
      const result = onUpload(validFiles, targetFolderId);
      
      // 处理上传结果
      if (result && !result.success) {
        setUploadError(result.error || t('upload.uploadFailed'));
      }
    } else if (fileArray.length > 0) {
      setUploadError(t('upload.fileTooLarge', { size: formatFileSize(effectiveMaxSize || 0) }));
    }
  }, [validateFiles, onUpload, targetFolderId, effectiveMaxSize, t]);

  /**
   * 处理拖拽进入
   */
  const handleDragEnter = useCallback((e: React.DragEvent) => {
    e.preventDefault();
    e.stopPropagation();
    setDragCounter(prev => prev + 1);
    
    if (e.dataTransfer.items && e.dataTransfer.items.length > 0) {
      setIsDragging(true);
    }
  }, []);

  /**
   * 处理拖拽离开
   */
  const handleDragLeave = useCallback((e: React.DragEvent) => {
    e.preventDefault();
    e.stopPropagation();
    setDragCounter(prev => {
      const newCounter = prev - 1;
      if (newCounter === 0) {
        setIsDragging(false);
      }
      return newCounter;
    });
  }, []);

  /**
   * 处理拖拽悬停
   */
  const handleDragOver = useCallback((e: React.DragEvent) => {
    e.preventDefault();
    e.stopPropagation();
  }, []);

  /**
   * 处理拖拽放下
   */
  const handleDrop = useCallback((e: React.DragEvent) => {
    e.preventDefault();
    e.stopPropagation();
    setIsDragging(false);
    setDragCounter(0);

    if (disabled) return;

    const { files } = e.dataTransfer;
    if (files && files.length > 0) {
      handleFiles(files);
    }
  }, [disabled, handleFiles]);

  /**
   * 处理文件输入变化
   */
  const handleFileInputChange = useCallback((e: React.ChangeEvent<HTMLInputElement>) => {
    const { files } = e.target;
    if (files && files.length > 0) {
      handleFiles(files);
    }
    // 重置 input，允许重复选择同一文件
    e.target.value = '';
  }, [handleFiles]);

  /**
   * 点击上传文件
   */
  const handleClickUpload = useCallback(() => {
    fileInputRef.current?.click();
  }, []);

  /**
   * 点击上传文件夹
   */
  const handleClickUploadFolder = useCallback(() => {
    folderInputRef.current?.click();
  }, []);

  return (
    <div className={cn('space-y-3', className)}>
      {/* 配额警告 */}
      {showQuotaInfo && isAtLimit && (
        <Alert variant="destructive">
          <AlertTriangle className="h-4 w-4" />
          <AlertDescription>
            {t('upload.quotaFull')}
          </AlertDescription>
        </Alert>
      )}
      
      {showQuotaInfo && isNearLimit && !isAtLimit && (
        <Alert>
          <AlertTriangle className="h-4 w-4" />
          <AlertDescription>
            {t('upload.quotaNearLimit', { percent: usagePercent.toFixed(1) })}
          </AlertDescription>
        </Alert>
      )}

      {/* 上传错误提示 */}
      {uploadError && (
        <Alert variant="destructive">
          <AlertTriangle className="h-4 w-4" />
          <AlertDescription>{uploadError}</AlertDescription>
        </Alert>
      )}

      {/* 上传区域 */}
      <div
        className={cn(
          'relative rounded-lg border-2 border-dashed transition-colors',
          isDragging
            ? 'border-primary bg-primary/5'
            : 'border-muted-foreground/25 hover:border-muted-foreground/50',
          (disabled || isAtLimit) && 'opacity-50 cursor-not-allowed',
        )}
        onDragEnter={handleDragEnter}
        onDragLeave={handleDragLeave}
        onDragOver={handleDragOver}
        onDrop={handleDrop}
      >
      {/* 隐藏的文件输入 */}
      <input
        ref={fileInputRef}
        type="file"
        className="hidden"
        accept={accept}
        multiple={multiple}
        onChange={handleFileInputChange}
        disabled={disabled}
      />
      
      {/* 隐藏的文件夹输入 */}
      <input
        ref={folderInputRef}
        type="file"
        className="hidden"
        webkitdirectory=""
        // @ts-expect-error directory 是非标准属性（旧版 WebKit 兼容）
        directory=""
        multiple
        onChange={handleFileInputChange}
        disabled={disabled}
      />

      {/* 上传区域内容 */}
      <div className="flex flex-col items-center justify-center gap-4 p-8">
        <div className={cn(
          'rounded-full p-4 transition-colors',
          isDragging ? 'bg-primary/10' : 'bg-muted'
        )}>
          <Upload className={cn(
            'h-8 w-8 transition-colors',
            isDragging ? 'text-primary' : 'text-muted-foreground'
          )} />
        </div>

        <div className="text-center">
          <p className="text-sm font-medium">
            {isDragging ? t('upload.releaseToUpload') : t('upload.dragDrop')}
          </p>
          <p className="text-xs text-muted-foreground mt-1">
            {t('upload.orClickBelow')}
          </p>
        </div>

        <div className="flex gap-2">
          <Button
            variant="outline"
            size="sm"
            onClick={handleClickUpload}
            disabled={disabled || isAtLimit}
          >
            <Upload className="h-4 w-4 mr-2" />
            {t('upload.selectFiles')}
          </Button>
          <Button
            variant="outline"
            size="sm"
            onClick={handleClickUploadFolder}
            disabled={disabled || isAtLimit}
          >
            <FolderUp className="h-4 w-4 mr-2" />
            {t('upload.selectFolder')}
          </Button>
        </div>

        {effectiveMaxSize && (
          <p className="text-xs text-muted-foreground">
            {t('upload.maxFileSize', { size: formatFileSize(effectiveMaxSize) })}
          </p>
        )}
      </div>

      {/* 拖拽遮罩 */}
      {isDragging && (
        <div className="absolute inset-0 flex items-center justify-center bg-primary/5 rounded-lg">
          <div className="text-center">
            <Upload className="h-12 w-12 text-primary mx-auto mb-2" />
            <p className="text-sm font-medium text-primary">{t('upload.releaseToUploadShort')}</p>
          </div>
        </div>
      )}
    </div>

      {/* 配额信息 */}
      {showQuotaInfo && !isUnlimited && (
        <div className="space-y-1.5">
          <div className="flex items-center justify-between text-xs text-muted-foreground">
            <span>{t('upload.availableSpace')}</span>
            <span>{formatStorageSize(storageAvailable)}</span>
          </div>
          <Progress
            value={usagePercent}
            className={cn(
              'h-1.5',
              usagePercent >= 95 && '[&>div]:bg-destructive',
              usagePercent >= QUOTA_WARNING_THRESHOLD && usagePercent < 95 && '[&>div]:bg-yellow-500'
            )}
          />
        </div>
      )}
    </div>
  );
}

/**
 * 格式化文件大小
 */
function formatFileSize(bytes: number): string {
  if (bytes === 0) return '0 B';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return parseFloat((bytes / Math.pow(k, i)).toFixed(2)) + ' ' + sizes[i];
}
