'use client';

import { useCallback } from 'react';
import { useTranslations } from 'next-intl';
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { FileUploader } from './FileUploader';
import { useUploadManager } from '@/hooks/useUploadManager';

/**
 * 上传对话框属性
 */
interface UploadDialogProps {
  /** 是否打开 */
  isOpen: boolean;
  /** 目标文件夹 ID */
  targetFolderId?: string | null;
  /** 关闭回调 */
  onClose: () => void;
}

/**
 * 上传对话框组件
 * 提供文件上传界面
 */
export function UploadDialog({
  isOpen,
  targetFolderId = null,
  onClose,
}: UploadDialogProps) {
  const t = useTranslations('files');
  const { upload } = useUploadManager();

  /**
   * 处理上传
   */
  const handleUpload = useCallback((files: File[]) => {
    upload(files, targetFolderId);
    onClose();
  }, [upload, targetFolderId, onClose]);

  return (
    <Dialog open={isOpen} onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="sm:max-w-lg">
        <DialogHeader>
          <DialogTitle>{t('upload.title')}</DialogTitle>
        </DialogHeader>
        
        <FileUploader
          targetFolderId={targetFolderId}
          onUpload={handleUpload}
          maxSize={10 * 1024 * 1024 * 1024} // 10GB
          className="min-h-[200px]"
        />
      </DialogContent>
    </Dialog>
  );
}
