'use client';

import { useCallback, useRef, useState } from 'react';
import { Upload, FolderUp } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';
import { formatFileSize } from '@/lib/utils';
import { useUploadManager } from '@/hooks/useUploadManager';

/**
 * 文件上传组件属性
 */
interface FileUploaderProps {
  /** 目标文件夹 ID */
  targetFolderId?: string | null;
  /** 是否接受文件夹上传 */
  acceptFolders?: boolean;
  /** 接受的文件类型（MIME 类型） */
  accept?: string;
  /** 是否允许多文件上传 */
  multiple?: boolean;
  /** 最大文件大小（字节） */
  maxFileSize?: number;
  /** 上传成功回调（预留接口） */
  _onUploadSuccess?: (fileId: string, fileName: string) => void;
  /** 上传失败回调 */
  onUploadError?: (fileName: string, error: string) => void;
  /** 自定义类名 */
  className?: string;
  /** 子元素（用于自定义触发器） */
  children?: React.ReactNode;
  /** 是否显示拖拽区域 */
  showDropZone?: boolean;
}

/**
 * 文件上传组件
 * 
 * 支持以下功能：
 * - 点击选择文件
 * - 拖拽上传文件
 * - 文件夹上传
 * - 分片上传（大文件）
 * - 上传进度显示
 * - 上传队列管理
 */
export function FileUploader({
  targetFolderId = null,
  acceptFolders = true,
  accept,
  multiple = true,
  maxFileSize = 100 * 1024 * 1024, // 默认 100MB
  onUploadError,
  className,
  children,
  showDropZone = true,
}: FileUploaderProps) {
  // 文件输入引用
  const fileInputRef = useRef<HTMLInputElement>(null);
  const folderInputRef = useRef<HTMLInputElement>(null);
  
  // 拖拽状态
  const [isDragging, setIsDragging] = useState(false);
  const _dragCounter = useRef(0);

  // 使用上传管理器
  const { upload } = useUploadManager();

  /**
   * 验证文件
   * @param file - 文件对象
   * @returns 验证结果
   */
  const validateFile = useCallback((file: File): { valid: boolean; error?: string } => {
    // 检查文件大小
    if (file.size > maxFileSize) {
      return {
        valid: false,
        error: `文件大小超过限制（最大 ${formatFileSize(maxFileSize)}）`,
      };
    }

    // 检查文件类型
    if (accept) {
      const acceptedTypes = accept.split(',').map((t) => t.trim());
      const fileType = file.type;
      const fileExtension = `.${file.name.split('.').pop()?.toLowerCase()}`;

      const isAccepted = acceptedTypes.some((type) => {
        if (type.startsWith('.')) {
          // 扩展名匹配
          return fileExtension === type.toLowerCase();
        }
        if (type.endsWith('/*')) {
          // MIME 类型通配符匹配
          const baseType = type.slice(0, -2);
          return fileType.startsWith(baseType);
        }
        // 精确 MIME 类型匹配
        return fileType === type;
      });

      if (!isAccepted) {
        return {
          valid: false,
          error: '不支持的文件类型',
        };
      }
    }

    return { valid: true };
  }, [accept, maxFileSize]);

  /**
   * 处理文件选择
   * @param files - 文件列表
   */
  const handleFiles = useCallback((files: FileList | File[]) => {
    const fileArray = Array.from(files);
    const validFiles: File[] = [];

    // 验证所有文件
    for (const file of fileArray) {
      const validation = validateFile(file);
      if (validation.valid) {
        validFiles.push(file);
      } else {
        onUploadError?.(file.name, validation.error || '文件验证失败');
      }
    }

    if (validFiles.length === 0) return;

    // 使用上传管理器上传文件
    upload(validFiles, targetFolderId);
  }, [validateFile, upload, targetFolderId, onUploadError]);

  /**
   * 处理文件输入变更
   */
  const handleInputChange = useCallback((e: React.ChangeEvent<HTMLInputElement>) => {
    const files = e.target.files;
    if (files && files.length > 0) {
      handleFiles(files);
    }
    // 重置输入，允许重复选择同一文件
    e.target.value = '';
  }, [handleFiles]);

  /**
   * 点击上传按钮
   */
  const handleUploadClick = useCallback(() => {
    fileInputRef.current?.click();
  }, []);

  /**
   * 点击文件夹上传按钮
   */
  const handleFolderClick = useCallback(() => {
    folderInputRef.current?.click();
  }, []);

  /**
   * 处理拖拽进入
   */
  const handleDragEnter = useCallback((e: React.DragEvent) => {
    e.preventDefault();
    e.stopPropagation();
    _dragCounter.current += 1;
    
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
    _dragCounter.current -= 1;
    if (_dragCounter.current === 0) {
      setIsDragging(false);
    }
  }, []);

  /**
   * 处理拖拽悬停
   */
  const handleDragOver = useCallback((e: React.DragEvent) => {
    e.preventDefault();
    e.stopPropagation();
  }, []);

  /**
   * 处理文件放置
   */
  const handleDrop = useCallback(async (e: React.DragEvent) => {
    e.preventDefault();
    e.stopPropagation();
    setIsDragging(false);
    _dragCounter.current = 0;

    const items = e.dataTransfer.items;
    const files: File[] = [];

    // 处理拖拽的项目
    if (items) {
      const entries: FileSystemEntry[] = [];
      
      // 收集所有 entries
      for (let i = 0; i < items.length; i++) {
        const item = items[i];
        if (item.kind === 'file') {
          const entry = item.webkitGetAsEntry?.();
          if (entry) {
            entries.push(entry);
          } else {
            // 回退到普通文件
            const file = item.getAsFile();
            if (file) {
              files.push(file);
            }
          }
        }
      }

      // 递归读取目录
      const readEntry = async (entry: FileSystemEntry, path: string = ''): Promise<File[]> => {
        const result: File[] = [];

        if (entry.isFile) {
          const fileEntry = entry as FileSystemFileEntry;
          const file = await new Promise<File>((resolve, reject) => {
            fileEntry.file(resolve, reject);
          });
          // 保留相对路径
          if (path) {
            Object.defineProperty(file, 'webkitRelativePath', {
              value: path + file.name,
              writable: false,
            });
          }
          result.push(file);
        } else if (entry.isDirectory && acceptFolders) {
          const dirEntry = entry as FileSystemDirectoryEntry;
          const reader = dirEntry.createReader();
          
          const readEntries = (): Promise<FileSystemEntry[]> => {
            return new Promise((resolve, reject) => {
              reader.readEntries(resolve, reject);
            });
          };

          // 读取所有条目（可能需要多次调用）
          let allEntries: FileSystemEntry[] = [];
          let batch: FileSystemEntry[];
          do {
            batch = await readEntries();
            allEntries = allEntries.concat(batch);
          } while (batch.length > 0);

          // 递归处理子条目
          for (const subEntry of allEntries) {
            const subFiles = await readEntry(subEntry, path + entry.name + '/');
            result.push(...subFiles);
          }
        }

        return result;
      };

      // 处理所有 entries
      for (const entry of entries) {
        try {
          const entryFiles = await readEntry(entry);
          files.push(...entryFiles);
        } catch (error) {
          console.error('读取文件失败:', error);
        }
      }
    } else {
      // 回退到 files
      const droppedFiles = e.dataTransfer.files;
      for (let i = 0; i < droppedFiles.length; i++) {
        files.push(droppedFiles[i]);
      }
    }

    if (files.length > 0) {
      handleFiles(files);
    }
  }, [acceptFolders, handleFiles]);

  // 如果有自定义子元素，使用子元素作为触发器
  if (children) {
    return (
      <>
        <div onClick={handleUploadClick} className={className}>
          {children}
        </div>
        <input
          ref={fileInputRef}
          type="file"
          accept={accept}
          multiple={multiple}
          onChange={handleInputChange}
          className="hidden"
        />
      </>
    );
  }

  return (
    <div className={cn('relative', className)}>
      {/* 隐藏的文件输入 */}
      <input
        ref={fileInputRef}
        type="file"
        accept={accept}
        multiple={multiple}
        onChange={handleInputChange}
        className="hidden"
      />

      {/* 隐藏的文件夹输入 */}
      {acceptFolders && (
        <input
          ref={folderInputRef}
          type="file"
          // @ts-expect-error webkitdirectory 是非标准属性
          webkitdirectory=""
          directory=""
          multiple
          onChange={handleInputChange}
          className="hidden"
        />
      )}

      {/* 拖拽区域 */}
      {showDropZone && (
        <div
          className={cn(
            'relative flex flex-col items-center justify-center gap-4 rounded-lg border-2 border-dashed p-8 transition-colors',
            isDragging
              ? 'border-primary bg-primary/5'
              : 'border-muted-foreground/25 hover:border-muted-foreground/50',
          )}
          onDragEnter={handleDragEnter}
          onDragLeave={handleDragLeave}
          onDragOver={handleDragOver}
          onDrop={handleDrop}
        >
          {/* 拖拽覆盖层 */}
          {isDragging && (
            <div className="absolute inset-0 flex items-center justify-center rounded-lg bg-primary/10">
              <div className="flex flex-col items-center gap-2 text-primary">
                <Upload className="h-12 w-12" />
                <span className="text-lg font-medium">释放以上传文件</span>
              </div>
            </div>
          )}

          {/* 上传图标 */}
          <div className="flex h-16 w-16 items-center justify-center rounded-full bg-muted">
            <Upload className="h-8 w-8 text-muted-foreground" />
          </div>

          {/* 提示文字 */}
          <div className="text-center">
            <p className="text-sm font-medium">
              拖拽文件到此处上传
            </p>
            <p className="text-xs text-muted-foreground mt-1">
              或点击下方按钮选择文件
            </p>
            <p className="text-xs text-muted-foreground mt-1">
              单个文件最大 {formatFileSize(maxFileSize)}
            </p>
          </div>

          {/* 操作按钮 */}
          <div className="flex gap-2">
            <Button onClick={handleUploadClick} className="gap-2">
              <Upload className="h-4 w-4" />
              选择文件
            </Button>
            {acceptFolders && (
              <Button variant="outline" onClick={handleFolderClick} className="gap-2">
                <FolderUp className="h-4 w-4" />
                选择文件夹
              </Button>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
