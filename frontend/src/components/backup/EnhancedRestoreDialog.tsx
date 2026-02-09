'use client';

/**
 * 增强版恢复对话框组件
 * 
 * 提供更强大的恢复功能，支持：
 * - 文件树预览和选择性恢复
 * - 冲突解决选项（覆盖/跳过/重命名）
 * - 自定义目标路径
 * - 详细的文件级别进度显示
 * 
 * Feature: backup-restore-enhancement
 * 需求: 6.4, 6.5, 6.6
 * **Validates: Requirements 6.4, 6.5, 6.6**
 */

import { useState, useEffect, useMemo, useCallback } from 'react';
import { motion, AnimatePresence } from 'framer-motion';
import {
  Loader2,
  CheckCircle,
  XCircle,
  FolderOpen,
  AlertTriangle,
  FileText,
  HardDrive,
  RefreshCw,
  SkipForward,
  FileEdit,
  ChevronRight,
} from 'lucide-react';
import { useTranslations } from 'next-intl';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Progress } from '@/components/ui/progress';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import {
  Tooltip,
  TooltipContent,
  TooltipTrigger,
} from '@/components/ui/tooltip';
import { cn } from '@/lib/utils';
import { formatStorageSize } from '@/lib/utils';
import { FileTreePreview, calculateSelectedSize, collectAllFilePaths } from './FileTreePreview';
import { useVersionFiles, useRestoreBackup, useRestoreProgress, useCancelRestore } from '@/hooks/useBackup';
import type { BackupFileTree, ConflictResolution } from '@/types/backup';

/**
 * EnhancedRestoreDialog 组件 Props
 */
export interface EnhancedRestoreDialogProps {
  /** 对话框是否打开 */
  open: boolean;
  /** 打开状态变化回调 */
  onOpenChange: (open: boolean) => void;
  /** 备份 ID */
  backupId: string;
  /** 版本 ID（可选） */
  versionId?: string;
}

/**
 * 冲突解决选项配置（使用翻译键）
 */
const conflictResolutionOptions: {
  value: ConflictResolution;
  labelKey: string;
  descriptionKey: string;
  icon: React.ReactNode;
}[] = [
  {
    value: 'overwrite',
    labelKey: 'enhancedRestore.overwrite',
    descriptionKey: 'enhancedRestore.overwriteDesc',
    icon: <RefreshCw className="h-4 w-4" />,
  },
  {
    value: 'skip',
    labelKey: 'enhancedRestore.skip',
    descriptionKey: 'enhancedRestore.skipDesc',
    icon: <SkipForward className="h-4 w-4" />,
  },
  {
    value: 'rename',
    labelKey: 'enhancedRestore.rename',
    descriptionKey: 'enhancedRestore.renameDesc',
    icon: <FileEdit className="h-4 w-4" />,
  },
];

/**
 * 步骤指示器组件
 */
interface StepIndicatorProps {
  currentStep: number;
  steps: string[];
}

function StepIndicator({ currentStep, steps }: StepIndicatorProps) {
  return (
    <div className="flex items-center justify-center gap-2 mb-6">
      {steps.map((step, index) => (
        <div key={step} className="flex items-center">
          <div
            className={cn(
              'flex items-center justify-center w-8 h-8 rounded-full text-sm font-medium transition-colors',
              index < currentStep
                ? 'bg-primary text-primary-foreground'
                : index === currentStep
                ? 'bg-primary/20 text-primary border-2 border-primary'
                : 'bg-muted text-muted-foreground'
            )}
          >
            {index < currentStep ? (
              <CheckCircle className="h-4 w-4" />
            ) : (
              index + 1
            )}
          </div>
          <span
            className={cn(
              'ml-2 text-sm',
              index === currentStep ? 'font-medium' : 'text-muted-foreground'
            )}
          >
            {step}
          </span>
          {index < steps.length - 1 && (
            <ChevronRight className="h-4 w-4 mx-2 text-muted-foreground" />
          )}
        </div>
      ))}
    </div>
  );
}

/**
 * 恢复进度详情组件
 */
interface RestoreProgressDetailProps {
  progress: {
    status: string;
    totalFiles: number;
    processedFiles: number;
    totalSize: number;
    processedSize: number;
    progress: number;
    currentFile: string | null;
    errorMessage: string | null;
  };
  onCancel: () => void;
}

function RestoreProgressDetail({ progress, onCancel }: RestoreProgressDetailProps) {
  const t = useTranslations('backup');
  const isRunning = progress.status === 'Running';
  const isCompleted = progress.status === 'Completed';
  const isFailed = progress.status === 'Failed';
  const isCancelled = progress.status === 'Cancelled';

  return (
    <div className="space-y-6">
      {/* 状态图标和标题 */}
      <div className="text-center">
        {isRunning && (
          <motion.div
            initial={{ scale: 0.8, opacity: 0 }}
            animate={{ scale: 1, opacity: 1 }}
            className="inline-flex items-center justify-center w-16 h-16 rounded-full bg-primary/10 mb-4"
          >
            <Loader2 className="h-8 w-8 text-primary animate-spin" />
          </motion.div>
        )}
        {isCompleted && (
          <motion.div
            initial={{ scale: 0.8, opacity: 0 }}
            animate={{ scale: 1, opacity: 1 }}
            className="inline-flex items-center justify-center w-16 h-16 rounded-full bg-green-100 dark:bg-green-900/30 mb-4"
          >
            <CheckCircle className="h-8 w-8 text-green-600" />
          </motion.div>
        )}
        {isFailed && (
          <motion.div
            initial={{ scale: 0.8, opacity: 0 }}
            animate={{ scale: 1, opacity: 1 }}
            className="inline-flex items-center justify-center w-16 h-16 rounded-full bg-red-100 dark:bg-red-900/30 mb-4"
          >
            <XCircle className="h-8 w-8 text-red-600" />
          </motion.div>
        )}
        {isCancelled && (
          <motion.div
            initial={{ scale: 0.8, opacity: 0 }}
            animate={{ scale: 1, opacity: 1 }}
            className="inline-flex items-center justify-center w-16 h-16 rounded-full bg-yellow-100 dark:bg-yellow-900/30 mb-4"
          >
            <AlertTriangle className="h-8 w-8 text-yellow-600" />
          </motion.div>
        )}
        
        <h3 className="text-lg font-medium">
          {isRunning && t('enhancedRestore.restoring')}
          {isCompleted && t('enhancedRestore.restoreCompleted')}
          {isFailed && t('enhancedRestore.restoreFailed')}
          {isCancelled && t('enhancedRestore.restoreCancelled')}
        </h3>
      </div>

      {/* 进度条 */}
      {isRunning && (
        <div className="space-y-2">
          <div className="flex justify-between text-sm">
            <span>{t('enhancedRestore.restoreProgress')}</span>
            <span className="font-medium">{progress.progress.toFixed(1)}%</span>
          </div>
          <Progress value={progress.progress} className="h-2" />
        </div>
      )}

      {/* 详细信息 */}
      <div className="grid grid-cols-2 gap-4 p-4 bg-muted/50 rounded-lg">
        <div className="flex items-center gap-2">
          <FileText className="h-4 w-4 text-muted-foreground" />
          <div>
            <p className="text-xs text-muted-foreground">{t('enhancedRestore.fileProgress')}</p>
            <p className="font-medium">
              {progress.processedFiles} / {progress.totalFiles}
            </p>
          </div>
        </div>
        <div className="flex items-center gap-2">
          <HardDrive className="h-4 w-4 text-muted-foreground" />
          <div>
            <p className="text-xs text-muted-foreground">{t('enhancedRestore.dataProgress')}</p>
            <p className="font-medium">
              {formatStorageSize(progress.processedSize)} / {formatStorageSize(progress.totalSize)}
            </p>
          </div>
        </div>
      </div>

      {/* 当前文件 */}
      {isRunning && progress.currentFile && (
        <div className="p-3 bg-muted/30 rounded-lg">
          <p className="text-xs text-muted-foreground mb-1">{t('progress.currentFile')}</p>
          <p className="text-sm font-mono truncate">{progress.currentFile}</p>
        </div>
      )}

      {/* 错误信息 */}
      {isFailed && progress.errorMessage && (
        <div className="p-4 bg-red-50 dark:bg-red-900/20 border border-red-200 dark:border-red-800 rounded-lg">
          <p className="text-sm text-red-700 dark:text-red-400">
            {progress.errorMessage}
          </p>
        </div>
      )}

      {/* 取消按钮 */}
      {isRunning && (
        <div className="flex justify-center">
          <Button variant="outline" onClick={onCancel}>
            {t('enhancedRestore.cancelRestore')}
          </Button>
        </div>
      )}
    </div>
  );
}

/**
 * 增强版恢复对话框组件
 * 
 * 提供完整的恢复功能，包括文件选择、冲突解决和进度显示。
 */
export function EnhancedRestoreDialog({
  open,
  onOpenChange,
  backupId,
  versionId,
}: EnhancedRestoreDialogProps) {
  // 当前步骤：0=选择文件, 1=配置选项, 2=恢复进度
  const [currentStep, setCurrentStep] = useState(0);
  
  // 选中的文件路径
  const [selectedPaths, setSelectedPaths] = useState<string[]>([]);
  
  // 目标路径
  const [targetPath, setTargetPath] = useState('');
  
  // 冲突解决策略
  const [conflictResolution, setConflictResolution] = useState<ConflictResolution>('overwrite');
  
  // 恢复任务 ID
  const [taskId, setTaskId] = useState<string | null>(null);
  
  // 翻译函数
  const t = useTranslations('backup');
  
  // 获取文件树数据
  const { data: fileTree, isLoading: isLoadingFileTree } = useVersionFiles(versionId || backupId);
  
  // 恢复相关 hooks
  const restoreBackup = useRestoreBackup();
  const cancelRestore = useCancelRestore();
  const { data: progress } = useRestoreProgress(taskId ?? '', !!taskId);
  
  // 步骤名称
  const steps = [t('enhancedRestore.stepSelectFiles'), t('enhancedRestore.stepConfigOptions'), t('enhancedRestore.stepProgress')];
  
  // 构建路径到节点的映射
  const pathToNodeMap = useMemo(() => {
    if (!fileTree) return new Map<string, BackupFileTree>();
    
    const map = new Map<string, BackupFileTree>();
    const buildMap = (node: BackupFileTree) => {
      map.set(node.path, node);
      node.children?.forEach(buildMap);
    };
    buildMap(fileTree);
    return map;
  }, [fileTree]);
  
  // 计算选中文件的总大小
  const selectedSize = useMemo(() => {
    return calculateSelectedSize(new Set(selectedPaths), pathToNodeMap);
  }, [selectedPaths, pathToNodeMap]);
  
  // 计算选中的文件数量
  const selectedFileCount = useMemo(() => {
    let count = 0;
    for (const path of selectedPaths) {
      const node = pathToNodeMap.get(path);
      if (node && node.type === 'file') {
        count++;
      }
    }
    return count;
  }, [selectedPaths, pathToNodeMap]);
  
  // 重置状态
  useEffect(() => {
    if (!open) {
      setCurrentStep(0);
      setSelectedPaths([]);
      setTargetPath('');
      setConflictResolution('overwrite');
      setTaskId(null);
    }
  }, [open]);
  
  // 文件树加载完成后默认全选
  useEffect(() => {
    if (fileTree && selectedPaths.length === 0) {
      const allPaths = collectAllFilePaths(fileTree);
      setSelectedPaths(allPaths);
    }
  }, [fileTree, selectedPaths.length]);
  
  // 处理下一步
  const handleNext = useCallback(() => {
    if (currentStep < 2) {
      setCurrentStep(currentStep + 1);
    }
  }, [currentStep]);
  
  // 处理上一步
  const handleBack = useCallback(() => {
    if (currentStep > 0) {
      setCurrentStep(currentStep - 1);
    }
  }, [currentStep]);
  
  // 开始恢复
  const handleStartRestore = useCallback(async () => {
    try {
      const result = await restoreBackup.mutateAsync({
        backupId,
        targetPath: targetPath || undefined,
        overwriteExisting: conflictResolution === 'overwrite',
        selectedFiles: selectedPaths,
      });
      
      setTaskId(result.taskId);
      setCurrentStep(2);
    } catch (error) {
      console.error('恢复失败:', error);
    }
  }, [backupId, targetPath, conflictResolution, selectedPaths, restoreBackup]);
  
  // 取消恢复
  const handleCancelRestore = useCallback(() => {
    if (taskId) {
      cancelRestore.mutate(taskId);
    }
  }, [taskId, cancelRestore]);
  
  // 判断是否可以进入下一步
  const canProceed = useMemo(() => {
    if (currentStep === 0) {
      return selectedPaths.length > 0;
    }
    return true;
  }, [currentStep, selectedPaths]);
  
  // 恢复状态
  const _isRestoring = taskId && progress?.status === 'Running';
  const isCompleted = progress?.status === 'Completed';
  const isFailed = progress?.status === 'Failed';
  const isCancelled = progress?.status === 'Cancelled';
  const isFinished = isCompleted || isFailed || isCancelled;
  
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-3xl max-h-[90vh] overflow-hidden flex flex-col">
        <DialogHeader>
          <DialogTitle>{t('enhancedRestore.title')}</DialogTitle>
          <DialogDescription>
            {t('enhancedRestore.description')}
          </DialogDescription>
        </DialogHeader>
        
        {/* 步骤指示器 */}
        <StepIndicator currentStep={currentStep} steps={steps} />
        
        {/* 步骤内容 */}
        <div className="flex-1 overflow-hidden">
          <AnimatePresence mode="wait">
            {/* 步骤 1：选择文件 */}
            {currentStep === 0 && (
              <motion.div
                key="step-0"
                initial={{ opacity: 0, x: -20 }}
                animate={{ opacity: 1, x: 0 }}
                exit={{ opacity: 0, x: 20 }}
                className="h-full"
              >
                {isLoadingFileTree ? (
                  <div className="flex items-center justify-center h-64">
                    <Loader2 className="h-8 w-8 animate-spin text-muted-foreground" />
                    <span className="ml-3 text-muted-foreground">{t('enhancedRestore.loadingFiles')}</span>
                  </div>
                ) : fileTree ? (
                  <FileTreePreview
                    fileTree={fileTree}
                    selectedPaths={selectedPaths}
                    onSelectionChange={setSelectedPaths}
                  />
                ) : (
                  <div className="flex items-center justify-center h-64 text-muted-foreground">
                    {t('enhancedRestore.loadFailed')}
                  </div>
                )}
              </motion.div>
            )}
            
            {/* 步骤 2：配置选项 */}
            {currentStep === 1 && (
              <motion.div
                key="step-1"
                initial={{ opacity: 0, x: -20 }}
                animate={{ opacity: 1, x: 0 }}
                exit={{ opacity: 0, x: 20 }}
                className="space-y-6"
              >
                {/* 恢复摘要 */}
                <div className="p-4 bg-muted/50 rounded-lg">
                  <h4 className="font-medium mb-3">{t('enhancedRestore.restoreSummary')}</h4>
                  <div className="grid grid-cols-2 gap-4 text-sm">
                    <div className="flex items-center gap-2">
                      <FileText className="h-4 w-4 text-muted-foreground" />
                      <span>{t('enhancedRestore.selectedFiles', { count: selectedFileCount })}</span>
                    </div>
                    <div className="flex items-center gap-2">
                      <HardDrive className="h-4 w-4 text-muted-foreground" />
                      <span>{t('enhancedRestore.totalSize', { size: formatStorageSize(selectedSize) })}</span>
                    </div>
                  </div>
                </div>
                
                {/* 目标路径 */}
                <div className="space-y-2">
                  <Label htmlFor="targetPath">{t('enhancedRestore.targetPath')}</Label>
                  <div className="flex gap-2">
                    <Input
                      id="targetPath"
                      placeholder={t('enhancedRestore.targetPathPlaceholder')}
                      value={targetPath}
                      onChange={(e) => setTargetPath(e.target.value)}
                    />
                    <Tooltip>
                      <TooltipTrigger asChild>
                        <Button variant="outline" size="icon">
                          <FolderOpen className="h-4 w-4" />
                        </Button>
                      </TooltipTrigger>
                      <TooltipContent>{t('enhancedRestore.selectTargetFolder')}</TooltipContent>
                    </Tooltip>
                  </div>
                  <p className="text-xs text-muted-foreground">
                    {t('enhancedRestore.targetPathHint')}
                  </p>
                </div>
                
                {/* 冲突解决策略 */}
                <div className="space-y-3">
                  <Label>{t('enhancedRestore.conflictResolution')}</Label>
                  <div className="grid gap-3">
                    {conflictResolutionOptions.map((option) => (
                      <div
                        key={option.value}
                        className={cn(
                          'flex items-start gap-3 p-3 rounded-lg border cursor-pointer transition-colors',
                          conflictResolution === option.value
                            ? 'border-primary bg-primary/5'
                            : 'border-border hover:border-primary/50'
                        )}
                        onClick={() => setConflictResolution(option.value)}
                      >
                        <div
                          className={cn(
                            'flex items-center justify-center w-8 h-8 rounded-full',
                            conflictResolution === option.value
                              ? 'bg-primary text-primary-foreground'
                              : 'bg-muted text-muted-foreground'
                          )}
                        >
                          {option.icon}
                        </div>
                        <div className="flex-1">
                          <p className="font-medium">{t(option.labelKey)}</p>
                          <p className="text-sm text-muted-foreground">
                            {t(option.descriptionKey)}
                          </p>
                        </div>
                        {conflictResolution === option.value && (
                          <CheckCircle className="h-5 w-5 text-primary" />
                        )}
                      </div>
                    ))}
                  </div>
                </div>
                
                {/* 警告提示 */}
                {conflictResolution === 'overwrite' && (
                  <div className="flex items-start gap-2 p-3 bg-yellow-50 dark:bg-yellow-900/20 border border-yellow-200 dark:border-yellow-800 rounded-lg">
                    <AlertTriangle className="h-5 w-5 text-yellow-600 flex-shrink-0 mt-0.5" />
                    <div className="text-sm text-yellow-700 dark:text-yellow-400">
                      <p className="font-medium">{t('enhancedRestore.overwriteWarning')}</p>
                      <p>{t('enhancedRestore.overwriteWarningDesc')}</p>
                    </div>
                  </div>
                )}
              </motion.div>
            )}
            
            {/* 步骤 3：恢复进度 */}
            {currentStep === 2 && progress && (
              <motion.div
                key="step-2"
                initial={{ opacity: 0, x: -20 }}
                animate={{ opacity: 1, x: 0 }}
                exit={{ opacity: 0, x: 20 }}
              >
                <RestoreProgressDetail
                  progress={progress}
                  onCancel={handleCancelRestore}
                />
              </motion.div>
            )}
          </AnimatePresence>
        </div>
        
        {/* 底部按钮 */}
        <DialogFooter className="mt-4">
          {currentStep === 0 && (
            <>
              <Button
                variant="outline"
                onClick={() => onOpenChange(false)}
              >
                {t('actions.cancel')}
              </Button>
              <Button
                onClick={handleNext}
                disabled={!canProceed}
              >
                {t('enhancedRestore.nextStep')}
                <ChevronRight className="h-4 w-4 ml-1" />
              </Button>
            </>
          )}
          
          {currentStep === 1 && (
            <>
              <Button
                variant="outline"
                onClick={handleBack}
              >
                {t('enhancedRestore.prevStep')}
              </Button>
              <Button
                onClick={handleStartRestore}
                disabled={restoreBackup.isPending}
              >
                {restoreBackup.isPending ? (
                  <>
                    <Loader2 className="h-4 w-4 mr-2 animate-spin" />
                    {t('enhancedRestore.starting')}
                  </>
                ) : (
                  t('enhancedRestore.startRestore')
                )}
              </Button>
            </>
          )}
          
          {currentStep === 2 && isFinished && (
            <Button onClick={() => onOpenChange(false)}>
              {t('actions.close')}
            </Button>
          )}
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

export default EnhancedRestoreDialog;
