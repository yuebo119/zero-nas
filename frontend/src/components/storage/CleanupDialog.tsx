'use client';

import { useState } from 'react';
import { useTranslations } from 'next-intl';
import { Trash2, AlertTriangle, CheckCircle, Loader2 } from 'lucide-react';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import { useCleanup, formatBytes } from '@/hooks/useStorage';
import type { CleanupRequest, CleanupResponse } from '@/types/storage';

interface CleanupDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  duplicateFileIds?: string[];
  tempFilePaths?: string[];
  estimatedSavings?: number;
}

/**
 * 清理确认对话框
 */
export function CleanupDialog({
  open,
  onOpenChange,
  duplicateFileIds = [],
  tempFilePaths = [],
  estimatedSavings = 0,
}: CleanupDialogProps) {
  const t = useTranslations('storage.cleanup');
  const tc = useTranslations('common.actions');

  const [cleanDuplicates, setCleanDuplicates] = useState(duplicateFileIds.length > 0);
  const [cleanTempFiles, setCleanTempFiles] = useState(tempFilePaths.length > 0);
  const [cleanCacheFiles, setCleanCacheFiles] = useState(false);
  const [result, setResult] = useState<CleanupResponse | null>(null);

  const cleanup = useCleanup();

  // 执行清理
  const handleCleanup = async () => {
    const request: CleanupRequest = {
      cleanDuplicates,
      cleanTempFiles,
      cleanCacheFiles,
      duplicateFileIds: cleanDuplicates ? duplicateFileIds : undefined,
      tempFilePaths: cleanTempFiles ? tempFilePaths : undefined,
    };

    try {
      const response = await cleanup.mutateAsync(request);
      setResult(response);
    } catch (error) {
      console.error('清理失败:', error);
    }
  };

  // 关闭对话框
  const handleClose = () => {
    setResult(null);
    onOpenChange(false);
  };

  // 是否选择了任何清理选项
  const hasSelectedOptions = cleanDuplicates || cleanTempFiles || cleanCacheFiles;

  // 获取清理详情类型标签
  const getDetailTypeLabel = (type: string) => {
    switch (type) {
      case 'duplicate':
        return t('duplicateFiles');
      case 'temp':
        return t('tempFiles');
      default:
        return t('cacheFiles');
    }
  };

  return (
    <Dialog open={open} onOpenChange={handleClose}>
      <DialogContent className="sm:max-w-[500px]">
        {result ? (
          // 清理结果
          <>
            <DialogHeader>
              <DialogTitle className="flex items-center gap-2">
                {result.success ? (
                  <CheckCircle className="h-5 w-5 text-green-500" />
                ) : (
                  <AlertTriangle className="h-5 w-5 text-yellow-500" />
                )}
                {t('completed')}
              </DialogTitle>
            </DialogHeader>
            <div className="py-4 space-y-4">
              <div className="grid grid-cols-2 gap-4">
                <div className="p-4 rounded-lg bg-muted">
                  <p className="text-sm text-muted-foreground">{t('cleanedFileCount')}</p>
                  <p className="text-2xl font-bold">{result.cleanedFileCount}</p>
                </div>
                <div className="p-4 rounded-lg bg-muted">
                  <p className="text-sm text-muted-foreground">{t('freedSpace')}</p>
                  <p className="text-2xl font-bold text-green-500">
                    {formatBytes(result.freedSpace)}
                  </p>
                </div>
              </div>

              {result.details.length > 0 && (
                <div className="space-y-2">
                  <p className="text-sm font-medium">{t('details')}</p>
                  {result.details.map((detail, index) => (
                    <div
                      key={index}
                      className="flex justify-between text-sm p-2 rounded bg-muted/50"
                    >
                      <span>{getDetailTypeLabel(detail.type)}</span>
                      <span>
                        {t('fileCount', { count: detail.fileCount })}，{formatBytes(detail.freedSpace)}
                      </span>
                    </div>
                  ))}
                </div>
              )}

              {result.errors && result.errors.length > 0 && (
                <div className="space-y-2">
                  <p className="text-sm font-medium text-destructive">{t('errors')}</p>
                  <div className="max-h-32 overflow-y-auto space-y-1">
                    {result.errors.map((error, index) => (
                      <p key={index} className="text-xs text-destructive">
                        {error}
                      </p>
                    ))}
                  </div>
                </div>
              )}
            </div>
            <DialogFooter>
              <Button onClick={handleClose}>{t('done')}</Button>
            </DialogFooter>
          </>
        ) : (
          // 清理确认
          <>
            <DialogHeader>
              <DialogTitle className="flex items-center gap-2">
                <Trash2 className="h-5 w-5" />
                {t('title')}
              </DialogTitle>
              <DialogDescription>
                {t('description')}
              </DialogDescription>
            </DialogHeader>
            <div className="py-4 space-y-4">
              {/* 清理选项 */}
              <div className="space-y-3">
                {duplicateFileIds.length > 0 && (
                  <label className="flex items-center gap-3 p-3 rounded-lg border cursor-pointer hover:bg-muted/50">
                    <Checkbox
                      checked={cleanDuplicates}
                      onCheckedChange={(checked) =>
                        setCleanDuplicates(checked as boolean)
                      }
                    />
                    <div className="flex-1">
                      <p className="font-medium">{t('duplicateFiles')}</p>
                      <p className="text-sm text-muted-foreground">
                        {t('fileCount', { count: duplicateFileIds.length })}
                      </p>
                    </div>
                  </label>
                )}

                {tempFilePaths.length > 0 && (
                  <label className="flex items-center gap-3 p-3 rounded-lg border cursor-pointer hover:bg-muted/50">
                    <Checkbox
                      checked={cleanTempFiles}
                      onCheckedChange={(checked) =>
                        setCleanTempFiles(checked as boolean)
                      }
                    />
                    <div className="flex-1">
                      <p className="font-medium">{t('tempFiles')}</p>
                      <p className="text-sm text-muted-foreground">
                        {t('fileCount', { count: tempFilePaths.length })}
                      </p>
                    </div>
                  </label>
                )}

                <label className="flex items-center gap-3 p-3 rounded-lg border cursor-pointer hover:bg-muted/50">
                  <Checkbox
                    checked={cleanCacheFiles}
                    onCheckedChange={(checked) =>
                      setCleanCacheFiles(checked as boolean)
                    }
                  />
                  <div className="flex-1">
                    <p className="font-medium">{t('cacheFiles')}</p>
                    <p className="text-sm text-muted-foreground">
                      {t('cacheDescription')}
                    </p>
                  </div>
                </label>
              </div>

              {/* 预估节省空间 */}
              {estimatedSavings > 0 && (
                <div className="p-4 rounded-lg bg-green-500/10 border border-green-500/20">
                  <p className="text-sm text-muted-foreground">{t('estimatedSavings')}</p>
                  <p className="text-xl font-bold text-green-500">
                    {formatBytes(estimatedSavings)}
                  </p>
                </div>
              )}

              {/* 警告 */}
              <div className="flex items-start gap-2 p-3 rounded-lg bg-yellow-500/10 border border-yellow-500/20">
                <AlertTriangle className="h-5 w-5 text-yellow-500 shrink-0 mt-0.5" />
                <p className="text-sm text-yellow-600 dark:text-yellow-400">
                  {t('warning')}
                </p>
              </div>
            </div>
            <DialogFooter>
              <Button variant="outline" onClick={handleClose}>
                {tc('cancel')}
              </Button>
              <Button
                variant="destructive"
                onClick={handleCleanup}
                disabled={!hasSelectedOptions || cleanup.isPending}
              >
                {cleanup.isPending ? (
                  <>
                    <Loader2 className="h-4 w-4 mr-2 animate-spin" />
                    {t('cleaning')}
                  </>
                ) : (
                  <>
                    <Trash2 className="h-4 w-4 mr-2" />
                    {t('startCleanup')}
                  </>
                )}
              </Button>
            </DialogFooter>
          </>
        )}
      </DialogContent>
    </Dialog>
  );
}
