'use client';

/**
 * AI 模型下载对话框
 * 支持每个模型单独下载，显示独立进度
 */

import { useEffect } from 'react';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Progress } from '@/components/ui/progress';
import { Alert, AlertDescription } from '@/components/ui/alert';
import {
  Brain,
  Download,
  CheckCircle2,
  AlertCircle,
  Loader2,
  FolderOpen,
  RotateCcw,
} from 'lucide-react';
import { useModelStatus, useDownloadSingleModel, useDownloadModels, useAllModelsDownloadProgress, useResetDownloadProgress } from '@/hooks/useAI';
import { useTranslations } from 'next-intl';
import { toast } from 'sonner';

interface ModelDownloadDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
}

/**
 * 模型信息配置（使用翻译键）
 * key: 用于 API 调用的键名（camelCase）
 * statusKey: 后端返回的状态键名（PascalCase）
 */
const MODEL_INFO = [
  { key: 'faceDetection', statusKey: 'FaceDetection', labelKey: 'model.faceDetection', descKey: 'model.faceDetectionDesc' },
  { key: 'faceRecognition', statusKey: 'FaceRecognition', labelKey: 'model.faceRecognition', descKey: 'model.faceRecognitionDesc' },
  { key: 'clipImage', statusKey: 'ClipImage', labelKey: 'model.clipImage', descKey: 'model.clipImageDesc' },
  { key: 'clipText', statusKey: 'ClipText', labelKey: 'model.clipText', descKey: 'model.clipTextDesc' },
];

export function ModelDownloadDialog({ open, onOpenChange }: ModelDownloadDialogProps) {
  const t = useTranslations('ai');
  const { data: modelStatus, refetch: refetchStatus } = useModelStatus();
  const downloadSingleModel = useDownloadSingleModel();
  const downloadAllModels = useDownloadModels();
  const resetDownload = useResetDownloadProgress();
  
  // 获取所有模型下载进度
  const { data: allProgress, refetch: refetchProgress } = useAllModelsDownloadProgress(open);

  // 打开对话框时刷新进度
  useEffect(() => {
    if (open) {
      refetchProgress();
    }
  }, [open, refetchProgress]);

  // 监听下载完成，刷新模型状态
  useEffect(() => {
    if (allProgress) {
      const anyCompleted = Object.values(allProgress).some(p => !p.isDownloading && p.progress === 100);
      if (anyCompleted) {
        refetchStatus();
      }
    }
  }, [allProgress, refetchStatus]);

  // 下载单个模型
  const handleDownloadModel = async (modelKey: string) => {
    try {
      await downloadSingleModel.mutateAsync(modelKey);
      refetchProgress();
    } catch (error) {
      console.error('下载失败:', error);
      toast.error(t('messages.downloadFailed'));
    }
  };

  // 一键下载全部缺失模型
  const handleDownloadAll = async () => {
    try {
      const result = await downloadAllModels.mutateAsync();
      if (result?.message) toast.success(result.message);
      refetchProgress();
    } catch (error) {
      console.error('批量下载失败:', error);
      toast.error(t('messages.downloadFailed'));
    }
  };

  // 重置下载状态
  const handleReset = async () => {
    try {
      await resetDownload.mutateAsync();
      toast.success(t('messages.downloadResetSuccess'));
      refetchProgress();
    } catch (error) {
      console.error('重置失败:', error);
      toast.error(t('messages.downloadResetFailed'));
    }
  };

  // 计算已加载的模型数量
  // 注意：后端返回的 Dictionary 键名是 PascalCase
  const loadedCount = modelStatus?.models
    ? MODEL_INFO.filter(m => {
        const models = modelStatus.models as Record<string, boolean>;
        // 同时检查 PascalCase 和 camelCase
        return models[m.statusKey] || models[m.key];
      }).length
    : 0;
  const totalCount = MODEL_INFO.length;
  const allLoaded = loadedCount === totalCount;

  // 检查是否有任何模型正在下载
  const anyDownloading = allProgress 
    ? Object.values(allProgress).some(p => p.isDownloading)
    : false;

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-[550px] max-h-[85vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <Brain className="h-5 w-5 text-primary" />
            {t('model.dialogTitle')}
          </DialogTitle>
          <DialogDescription>
            {t('model.dialogDesc')}
          </DialogDescription>
        </DialogHeader>

        <div className="space-y-4 py-4">
          {/* 模型路径 */}
          {modelStatus?.modelsPath && (
            <div className="flex items-center gap-2 p-3 rounded-lg bg-muted text-sm">
              <FolderOpen className="h-4 w-4 text-muted-foreground flex-shrink-0" />
              <span className="text-muted-foreground">{t('model.modelDir')}</span>
              <span className="truncate">{modelStatus.modelsPath}</span>
            </div>
          )}

          {/* 模型列表 - 每个模型单独显示状态和下载按钮 */}
          <div className="space-y-3">
            <h4 className="text-sm font-medium">{t('model.modelStatusTitle')}</h4>
            {MODEL_INFO.map((model) => {
              // 检查模型是否已加载（同时检查 PascalCase 和 camelCase）
              const models = modelStatus?.models as Record<string, boolean> | undefined;
              const isLoaded = models?.[model.statusKey] || models?.[model.key];
              const progress = allProgress?.[model.key];
              const isDownloading = progress?.isDownloading ?? false;
              const downloadProgress = progress?.progress ?? 0;
              const hasError = progress?.hasError ?? false;

              return (
                <div key={model.key} className="p-3 rounded-lg bg-muted/50 space-y-2">
                  {/* 模型信息和状态 */}
                  <div className="flex items-center justify-between">
                    <div>
                      <p className="text-sm font-medium">{t(model.labelKey)}</p>
                      <p className="text-xs text-muted-foreground">{t(model.descKey)}</p>
                    </div>
                    <div className="flex items-center gap-2">
                      {isLoaded ? (
                        <span className="flex items-center text-xs text-green-500 bg-green-500/10 px-2 py-1 rounded-full">
                          <CheckCircle2 className="w-3 h-3 mr-1" />
                          {t('status.loaded')}
                        </span>
                      ) : isDownloading ? (
                        <span className="flex items-center text-xs text-blue-500 bg-blue-500/10 px-2 py-1 rounded-full">
                          <Loader2 className="w-3 h-3 mr-1 animate-spin" />
                          {t('status.downloading')}
                        </span>
                      ) : hasError ? (
                        <span className="flex items-center text-xs text-red-500 bg-red-500/10 px-2 py-1 rounded-full">
                          <AlertCircle className="w-3 h-3 mr-1" />
                          {t('status.failed')}
                        </span>
                      ) : (
                        <Button
                          size="sm"
                          variant="outline"
                          onClick={() => handleDownloadModel(model.key)}
                          disabled={downloadSingleModel.isPending}
                          className="h-7 text-xs"
                        >
                          <Download className="w-3 h-3 mr-1" />
                          {t('model.download')}
                        </Button>
                      )}
                    </div>
                  </div>

                  {/* 下载进度 */}
                  {(isDownloading || (progress && downloadProgress > 0 && downloadProgress < 100)) && (
                    <div className="space-y-1">
                      <div className="flex items-center justify-between text-xs">
                        <span className="text-muted-foreground">{progress?.message}</span>
                        <span className="text-primary font-mono">{downloadProgress}%</span>
                      </div>
                      <Progress value={downloadProgress} className="h-1.5" />
                      {progress?.downloadUrl && (
                        <div className="flex items-center gap-1 text-xs">
                          <span className={`px-1 py-0.5 rounded ${
                            progress.currentSourceIndex === 1 
                              ? 'bg-blue-500/10 text-blue-500' 
                              : 'bg-orange-500/10 text-orange-500'
                          }`}>
                            {progress.currentSourceIndex === 1 ? t('model.primarySource') : t('model.alternateSource')}
                          </span>
                          <a 
                            href={progress.downloadUrl} 
                            target="_blank" 
                            rel="noopener noreferrer"
                            className="text-primary hover:underline truncate max-w-[300px]"
                          >
                            {progress.downloadUrl}
                          </a>
                        </div>
                      )}
                    </div>
                  )}

                  {/* 错误信息 */}
                  {hasError && progress?.error && (
                    <div className="text-xs text-red-500 bg-red-500/10 p-2 rounded">
                      {progress.message}: {progress.error}
                    </div>
                  )}
                </div>
              );
            })}
          </div>

          {/* 下载完成提示 */}
          {allLoaded && (
            <Alert className="border-green-500 bg-green-50 dark:bg-green-950">
              <CheckCircle2 className="h-4 w-4 text-green-500" />
              <AlertDescription className="text-green-700 dark:text-green-300">
                {t('messages.allModelsLoaded')}
              </AlertDescription>
            </Alert>
          )}

          {/* 下载说明 */}
          {!allLoaded && !anyDownloading && (
            <Alert>
              <AlertCircle className="h-4 w-4" />
              <AlertDescription>
                {t('messages.downloadHint')}
              </AlertDescription>
            </Alert>
          )}
        </div>

        <DialogFooter className="flex-col sm:flex-row gap-2">
          {allLoaded ? (
            <Button onClick={() => onOpenChange(false)}>
              {t('actions.startUse')}
            </Button>
          ) : (
            <>
              <Button
                variant="outline"
                onClick={handleReset}
                disabled={resetDownload.isPending}
                className="sm:mr-auto"
              >
                {resetDownload.isPending ? (
                  <Loader2 className="mr-2 h-4 w-4 animate-spin" />
                ) : (
                  <RotateCcw className="mr-2 h-4 w-4" />
                )}
                {t('actions.resetStatus')}
              </Button>
              <Button
                onClick={handleDownloadAll}
                disabled={downloadAllModels.isPending || anyDownloading}
              >
                {downloadAllModels.isPending ? (
                  <Loader2 className="mr-2 h-4 w-4 animate-spin" />
                ) : (
                  <Download className="mr-2 h-4 w-4" />
                )}
                {t('actions.downloadAll')}
              </Button>
              <Button variant="outline" onClick={() => onOpenChange(false)}>
                {t('actions.laterOn')}
              </Button>
            </>
          )}
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
