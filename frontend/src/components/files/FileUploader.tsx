'use client';

import { useCallback, useRef, useState } from 'react';
import { Upload, FolderUp } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';

/**
 * 文件上传组件属性
 */
interface FileUploaderProps {
  /** 目标文件夹 ID */
  targetFolderId?: string | null;
  /** 上传回调 */
  onUpload: (files: File[], targetFolderId: string | null) => void;
  /** 是否禁用 */
  disabled?: boolean;
  /** 接受的文件类型 */
  accept?: string;
  /** 是否允许多选 */
  multiple?: boolean;
  /** 最大文件大小（字节） */
  maxSize?: number;
  /** 自定义类名 */
  className?: string;
}

/**
 * 文件上传组件
 * 支持拖拽上传、点击上传、文件夹上传
 */
export function FileUploader({
  targetFolderId = null,
  onUpload,
  disabled = false,
  accept,
  multiple = true,
  maxSize,
  className,
}: FileUploaderProps) {
  const [isDragging, setIsDragging] = useState(false);
  const [_dragCounter, setDragCounter] = useState(0);
  const fileInputRef = useRef<HTMLInputElement>(null);
  const folderInputRef = useRef<HTMLInputElement>(null);

  /**
   * 验证文件
   */
  const validateFiles = useCallback((files: File[]): File[] => {
    return files.filter(file => {
      // 检查文件大小
      if (maxSize && file.size > maxSize) {
        console.warn(`文件 ${file.name} 超过大小限制`);
        return false;
      }
      return true;
    });
  }, [maxSize]);

  /**
   * 处理文件选择
   */
  const handleFiles = useCallback((files: FileList | File[]) => {
    const fileArray = Array.from(files);
    const validFiles = validateFiles(fileArray);
    
    if (validFiles.length > 0) {
      onUpload(validFiles, targetFolderId);
    }
  }, [validateFiles, onUpload, targetFolderId]);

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
    <div
      className={cn(
        'relative rounded-lg border-2 border-dashed transition-colors',
        isDragging
          ? 'border-primary bg-primary/5'
          : 'border-muted-foreground/25 hover:border-muted-foreground/50',
        disabled && 'opacity-50 cursor-not-allowed',
        className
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
        // @ts-expect-error webkitdirectory 是非标准属性
        webkitdirectory=""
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
            {isDragging ? '释放以上传文件' : '拖拽文件到此处上传'}
          </p>
          <p className="text-xs text-muted-foreground mt-1">
            或点击下方按钮选择文件
          </p>
        </div>

        <div className="flex gap-2">
          <Button
            variant="outline"
            size="sm"
            onClick={handleClickUpload}
            disabled={disabled}
          >
            <Upload className="h-4 w-4 mr-2" />
            选择文件
          </Button>
          <Button
            variant="outline"
            size="sm"
            onClick={handleClickUploadFolder}
            disabled={disabled}
          >
            <FolderUp className="h-4 w-4 mr-2" />
            选择文件夹
          </Button>
        </div>

        {maxSize && (
          <p className="text-xs text-muted-foreground">
            单个文件最大 {formatFileSize(maxSize)}
          </p>
        )}
      </div>

      {/* 拖拽遮罩 */}
      {isDragging && (
        <div className="absolute inset-0 flex items-center justify-center bg-primary/5 rounded-lg">
          <div className="text-center">
            <Upload className="h-12 w-12 text-primary mx-auto mb-2" />
            <p className="text-sm font-medium text-primary">释放以上传</p>
          </div>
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
