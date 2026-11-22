'use client';

import { useMemo, useEffect, useState } from 'react';
import { motion, AnimatePresence } from 'framer-motion';
import { 
  Brain, Users, Image, Clock, CheckCircle, AlertCircle, Loader2, 
  Cpu, Download, Play, RefreshCw, RotateCcw, Zap, Sparkles,
  UserPlus
} from 'lucide-react';
import { useTranslations } from 'next-intl';
import { Progress } from '@/components/ui/progress';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { calculateProgress } from '@/lib/ai-utils';
import { useReloadModels, useResetPhotosAIStatus, useProcessBatch } from '@/hooks/useAI';
import { toast } from 'sonner';
import { cn } from '@/lib/utils';
import type { AIProcessingStatus, ModelStatus, AIProcessingProgress } from '@/types/ai';

/**
 * AI 状态卡片组件属性
 * 
 * @see 设计文档 - AIStatusCard 组件增强
 */
export interface AIStatusCardProps {
  /** AI 处理状态 */
  status: AIProcessingStatus;
  /** 模型状态（可选） */
  modelStatus?: ModelStatus;
  /** 实时处理进度（来自 SignalR） */
  realtimeProgress?: AIProcessingProgress | null;
  /** 下载模型回调（可选） */
  onDownloadModels?: () => void;
  /** 开始处理回调（可选） */
  onStartProcessing?: () => void;
  /** 卡片变体 */
  variant?: 'default' | 'compact' | 'detailed';
  /** 是否显示动画 */
  enableAnimation?: boolean;
}

/**
 * 模型名称翻译键映射表
 * 将英文模型名称映射为翻译键
 * 支持 PascalCase 和 camelCase 两种键名格式
 */
const MODEL_NAME_KEY_MAP: Record<string, string> = {
  // PascalCase（后端 Dictionary 键名）
  FaceDetection: 'model.faceDetection',
  FaceRecognition: 'model.faceRecognition',
  ClipImage: 'model.clipImage',
  ClipText: 'model.clipText',
  SemanticSearch: 'search.aiSemanticSearch',
  // camelCase（兼容）
  faceDetection: 'model.faceDetection',
  faceRecognition: 'model.faceRecognition',
  clipImage: 'model.clipImage',
  clipText: 'model.clipText',
  semanticSearch: 'search.aiSemanticSearch',
};

/**
 * 统计项配置
 */
interface StatItem {
  key: keyof Pick<AIProcessingStatus, 'totalPhotos' | 'identifiedPersons' | 'detectedFaces' | 'pendingPhotos'>;
  labelKey: string;
  icon: typeof Image;
  colorClass: string;
  bgClass: string;
}

/**
 * 统计项配置列表（使用翻译键）
 */
const STAT_ITEMS: StatItem[] = [
  { key: 'totalPhotos', labelKey: 'statusCard.totalPhotos', icon: Image, colorClass: 'text-blue-500', bgClass: 'bg-blue-500/10' },
  { key: 'identifiedPersons', labelKey: 'statusCard.identifiedPersons', icon: Users, colorClass: 'text-green-500', bgClass: 'bg-green-500/10' },
  { key: 'detectedFaces', labelKey: 'statusCard.detectedFacesLabel', icon: CheckCircle, colorClass: 'text-purple-500', bgClass: 'bg-purple-500/10' },
  { key: 'pendingPhotos', labelKey: 'statusCard.pendingPhotos', icon: Clock, colorClass: 'text-orange-500', bgClass: 'bg-orange-500/10' },
];

/**
 * 处理状态动画变体
 */
const pulseVariants = {
  idle: { scale: 1, opacity: 1 },
  processing: {
    scale: [1, 1.05, 1],
    opacity: [1, 0.8, 1],
    transition: {
      duration: 2,
      repeat: Infinity,
      ease: 'easeInOut' as const,
    },
  },
};

/**
 * AI 处理状态卡片组件
 * 
 * 显示 AI 处理进度和模型状态信息，支持实时更新。
 * 
 * 功能特性：
 * - 处理进度显示：使用进度条和百分比显示处理进度
 * - 实时进度更新：通过 SignalR 接收实时处理进度
 * - 统计数据展示：显示总照片数、识别人物数、检测人脸数、待处理数
 * - 模型状态显示：显示各 AI 模型的加载状态
 * - 处理状态指示：显示当前是否正在处理，带动画效果
 * - 新人物通知：实时显示新识别的人物
 * 
 * @param props - 组件属性
 * @returns AI 状态卡片组件
 * 
 * @see 需求 3.1 - 显示处理进度百分比和进度条
 * @see 需求 3.2 - 显示当前处理状态（空闲/处理中）
 * @see 需求 3.3 - 显示各 AI 模型的加载状态
 * @see 需求 3.4 - 实时更新处理进度
 */
export function AIStatusCard({ 
  status, 
  modelStatus, 
  realtimeProgress,
  onDownloadModels,
  onStartProcessing,
  variant = 'default',
  enableAnimation = true,
}: AIStatusCardProps) {
  // 重新加载模型的 mutation
  const reloadModels = useReloadModels();
  // 重置照片 AI 状态的 mutation
  const resetPhotosAI = useResetPhotosAIStatus();
  // 批量处理照片的 mutation
  const processBatch = useProcessBatch();
  
  const t = useTranslations('ai');
  
  // 新人物通知状态
  const [newPersonNotification, setNewPersonNotification] = useState<string | null>(null);
  
  // 使用工具函数计算进度百分比
  const progressPercent = useMemo(() => {
    // 如果有实时进度，优先使用
    if (realtimeProgress && realtimeProgress.totalCount > 0) {
      return Math.round((realtimeProgress.processedCount / realtimeProgress.totalCount) * 100);
    }
    return Math.round(calculateProgress(status));
  }, [status, realtimeProgress]);

  // 当前处理状态（考虑实时进度）
  const isProcessing = useMemo(() => {
    return status.isProcessing || realtimeProgress?.status === 'processing';
  }, [status.isProcessing, realtimeProgress?.status]);

  // 缓存模型条目渲染
  const modelEntries = useMemo(() => {
    if (!modelStatus?.models) return [];
    return Object.entries(modelStatus.models);
  }, [modelStatus?.models]);

  // 检查模型文件是否都存在
  const hasAnyModelLoaded = modelEntries.some(([, loaded]) => loaded);
  const allModelsLoaded = modelEntries.length > 0 && modelEntries.every(([, loaded]) => loaded);
  
  // 监听新人物通知
  useEffect(() => {
    if (realtimeProgress?.newPersonIds && realtimeProgress.newPersonIds.length > 0) {
      setNewPersonNotification(t('statusCard.newPersons', { count: realtimeProgress.newPersonIds.length }));
      const timer = setTimeout(() => setNewPersonNotification(null), 3000);
      return () => clearTimeout(timer);
    }
  }, [realtimeProgress?.newPersonIds, t]);

  // 处理启动 AI
  const handleStartAI = async () => {
    try {
      const result = await reloadModels.mutateAsync();
      if (result.success) {
        toast.success(result.message);
      } else {
        toast.error(result.message || t('messages.startAIFailed'));
      }
    } catch (error) {
      console.error('启动 AI 失败:', error);
      toast.error(t('messages.startAIRetry'));
    }
  };

  // 处理重置照片 AI 状态并自动触发重新处理
  const handleResetPhotosAI = async () => {
    try {
      toast.info(t('messages.resetAIStatus'));
      const result = await resetPhotosAI.mutateAsync();
      
      if (result.success) {
        toast.success(result.message);
        // 重置成功后自动触发批量处理
        if (result.data?.resetCount && result.data.resetCount > 0) {
          toast.info(t('messages.startingAI'));
          // 延迟一下再触发处理，确保状态已更新
          setTimeout(async () => {
            try {
              if (onStartProcessing) {
                onStartProcessing();
              } else {
                await processBatch.mutateAsync(50);
              }
            } catch (processError) {
              console.error('[AIStatusCard] 自动处理失败:', processError);
              toast.error(t('messages.autoProcessFailed'));
            }
          }, 500);
        } else {
          toast.warning(t('messages.noPhotosToReset'));
        }
      } else {
        toast.error(result.message || t('messages.resetFailed'));
      }
    } catch (error) {
      console.error('[AIStatusCard] 重置异常:', error);
      toast.error(t('messages.resetRetry'));
    }
  };

  // 处理立即处理照片
  const handleProcessNow = async () => {
    if (onStartProcessing) {
      onStartProcessing();
      return;
    }
    
    try {
      const result = await processBatch.mutateAsync(50);
      if (result.success) {
        toast.success(t('messages.aiProcessStarted'));
      } else {
        toast.error(result.message || t('messages.processFailed'));
      }
    } catch (error) {
      console.error('处理失败:', error);
      toast.error(t('messages.processFailed'));
    }
  };

  // 紧凑模式渲染
  if (variant === 'compact') {
    return (
      <motion.div 
        className="rounded-lg border bg-card p-4"
        variants={enableAnimation ? pulseVariants : undefined}
        animate={isProcessing ? 'processing' : 'idle'}
      >
        <div className="flex items-center justify-between mb-3">
          <div className="flex items-center gap-2">
            {isProcessing ? (
              <Loader2 className="w-4 h-4 text-primary animate-spin" />
            ) : (
              <Brain className="w-4 h-4 text-primary" />
            )}
            <span className="text-sm font-medium">
              {isProcessing ? t('status.processing') : t('status.ready')}
            </span>
          </div>
          <span className="text-sm font-bold text-primary">{progressPercent}%</span>
        </div>
        <Progress value={progressPercent} className="h-1.5" />
        {realtimeProgress?.photoName && (
          <p className="text-xs text-muted-foreground mt-2 truncate">
            {t('statusCard.processingCurrent', { name: realtimeProgress.photoName })}
          </p>
        )}
      </motion.div>
    );
  }

  return (
    <motion.div 
      className="rounded-xl border bg-card p-6"
      initial={enableAnimation ? { opacity: 0, y: 20 } : undefined}
      animate={enableAnimation ? { opacity: 1, y: 0 } : undefined}
      transition={{ duration: 0.3 }}
    >
      {/* 标题区域 */}
      <div className="flex items-center justify-between mb-6">
        <div className="flex items-center gap-3">
          <motion.div 
            className={cn(
              'p-2 rounded-lg transition-colors',
              isProcessing ? 'bg-primary/20' : 'bg-primary/10'
            )}
            variants={enableAnimation ? pulseVariants : undefined}
            animate={isProcessing ? 'processing' : 'idle'}
          >
            {isProcessing ? (
              <Loader2 className="w-6 h-6 text-primary animate-spin" />
            ) : (
              <Brain className="w-6 h-6 text-primary" />
            )}
          </motion.div>
          <div>
            <h3 className="font-semibold flex items-center gap-2">
              {t('statusCard.title')}
              {isProcessing && (
                <Badge variant="secondary" className="text-xs animate-pulse">
                  <Sparkles className="w-3 h-3 mr-1" />
                  {t('status.processing')}
                </Badge>
              )}
            </h3>
            <p className="text-sm text-muted-foreground">
              {isProcessing ? (
                <span className="text-primary">
                  {realtimeProgress?.photoName 
                    ? t('statusCard.processingCurrent', { name: realtimeProgress.photoName })
                    : t('statusCard.processingGeneral')
                  }
                </span>
              ) : (
                t('status.idle')
              )}
            </p>
          </div>
        </div>
        
        {/* 新人物通知 */}
        <AnimatePresence>
          {newPersonNotification && (
            <motion.div
              initial={{ opacity: 0, x: 20 }}
              animate={{ opacity: 1, x: 0 }}
              exit={{ opacity: 0, x: 20 }}
              className="flex items-center gap-2 px-3 py-1.5 rounded-full bg-green-500/10 text-green-600 text-sm"
            >
              <UserPlus className="w-4 h-4" />
              {newPersonNotification}
            </motion.div>
          )}
        </AnimatePresence>
      </div>

      {/* 处理进度 */}
      <div className="mb-6">
        <div className="flex items-center justify-between mb-2">
          <span className="text-sm text-muted-foreground">{t('statusCard.processingProgress')}</span>
          <motion.span 
            className="text-sm font-medium"
            key={progressPercent}
            initial={enableAnimation ? { scale: 1.2 } : undefined}
            animate={enableAnimation ? { scale: 1 } : undefined}
          >
            {progressPercent}%
          </motion.span>
        </div>
        
        {/* 进度条 */}
        <div className="relative h-2 bg-muted rounded-full overflow-hidden">
          <motion.div
            className={cn(
              'absolute inset-y-0 left-0 rounded-full',
              isProcessing 
                ? 'bg-gradient-to-r from-primary via-primary/80 to-primary' 
                : 'bg-primary'
            )}
            initial={{ width: 0 }}
            animate={{ width: `${progressPercent}%` }}
            transition={{ duration: 0.5, ease: 'easeOut' }}
          />
          {isProcessing && (
            <motion.div
              className="absolute inset-0 bg-gradient-to-r from-transparent via-white/20 to-transparent"
              animate={{ x: ['-100%', '100%'] }}
              transition={{ duration: 1.5, repeat: Infinity, ease: 'linear' }}
            />
          )}
        </div>
        
        {/* 进度详情 */}
        <div className="flex items-center justify-between mt-2">
          <p className="text-xs text-muted-foreground">
            {t('statusCard.processedCount', { processed: realtimeProgress?.processedCount ?? status.processedPhotos, total: realtimeProgress?.totalCount ?? status.totalPhotos })}
          </p>
          {realtimeProgress?.detectedFaces !== undefined && realtimeProgress.detectedFaces > 0 && (
            <p className="text-xs text-green-600">
              {t('statusCard.detectedFaces', { count: realtimeProgress.detectedFaces })}
            </p>
          )}
        </div>
        
        {/* 操作按钮区域 - 统一管理 */}
        <div className="mt-3 space-y-2">
          {/* 状态提示 */}
          {status.pendingPhotos === 0 && status.processedPhotos > 0 && (
            <div className="flex items-center justify-center gap-2 text-green-600 text-sm">
              <CheckCircle className="w-4 h-4" />
              {t('statusCard.allProcessed')}
            </div>
          )}
          
          {status.totalPhotos > 0 && status.detectedFaces === 0 && status.identifiedPersons === 0 && status.processedPhotos > 0 && status.pendingPhotos === 0 && (
            <div className="flex items-center justify-center gap-2 text-yellow-600 text-sm">
              <AlertCircle className="w-4 h-4" />
              {t('statusCard.noFacesDetected')}
            </div>
          )}
          
          {/* 立即处理按钮 - 有待处理照片时显示 */}
          {status.pendingPhotos > 0 && hasAnyModelLoaded && (
            <Button
              size="sm"
              variant="default"
              className="w-full"
              onClick={handleProcessNow}
              disabled={processBatch.isPending || isProcessing}
            >
              {processBatch.isPending || isProcessing ? (
                <Loader2 className="w-4 h-4 mr-1 animate-spin" />
              ) : (
                <Zap className="w-4 h-4 mr-1" />
              )}
              {processBatch.isPending || isProcessing 
                ? t('status.processing') 
                : t('statusCard.processNow', { count: Math.min(status.pendingPhotos, 50) })
              }
            </Button>
          )}
          
          {/* 统一的重置按钮 - 有已处理照片时显示 */}
          {status.processedPhotos > 0 && hasAnyModelLoaded && (
            <Button
              size="sm"
              variant={status.pendingPhotos === 0 ? "outline" : "ghost"}
              className={cn(
                "w-full",
                status.pendingPhotos > 0 && "text-muted-foreground hover:text-foreground"
              )}
              onClick={handleResetPhotosAI}
              disabled={resetPhotosAI.isPending || isProcessing}
            >
              {resetPhotosAI.isPending ? (
                <Loader2 className="w-4 h-4 mr-1 animate-spin" />
              ) : (
                <RotateCcw className="w-4 h-4 mr-1" />
              )}
              {t('statusCard.resetAndReprocess')}
            </Button>
          )}
        </div>
      </div>

      {/* 统计数据 */}
      {variant === 'detailed' && (
        <div className="grid grid-cols-2 gap-4 mb-6">
          {STAT_ITEMS.map(({ key, labelKey, icon: Icon, colorClass, bgClass }) => (
            <motion.div 
              key={key}
              className="flex items-center gap-3 p-3 rounded-lg bg-muted/50"
              whileHover={enableAnimation ? { scale: 1.02 } : undefined}
              transition={{ type: 'spring', stiffness: 400, damping: 25 }}
            >
              <div className={cn('p-2 rounded-lg', bgClass)}>
                <Icon className={cn('w-5 h-5', colorClass)} />
              </div>
              <div>
                <motion.p 
                  className="text-xl font-bold"
                  key={status[key]}
                  initial={enableAnimation ? { scale: 1.1 } : undefined}
                  animate={enableAnimation ? { scale: 1 } : undefined}
                >
                  {status[key]}
                </motion.p>
                <p className="text-xs text-muted-foreground">{t(labelKey)}</p>
              </div>
            </motion.div>
          ))}
        </div>
      )}

      {/* 模型状态 */}
      {modelStatus && (
        <div className="pt-4 border-t">
          <div className="flex items-center gap-2 mb-3">
            <Cpu className="w-4 h-4 text-muted-foreground" />
            <h4 className="text-sm font-medium">{t('statusCard.modelStatus')}</h4>
            {allModelsLoaded && (
              <Badge variant="outline" className="text-xs text-green-600 border-green-200">
                {t('status.allReady')}
              </Badge>
            )}
          </div>
          
          {/* 模型状态列表 */}
          {allModelsLoaded ? (
            <>
              <div className="space-y-2">
                {modelEntries.map(([name]) => (
                  <div key={name} className="flex items-center justify-between py-1">
                    <span className="text-sm text-muted-foreground">
                      {MODEL_NAME_KEY_MAP[name] ? t(MODEL_NAME_KEY_MAP[name]) : name}
                    </span>
                    <span className="flex items-center text-xs text-green-500 bg-green-500/10 px-2 py-0.5 rounded-full">
                      <CheckCircle className="w-3 h-3 mr-1" />
                      {t('status.loaded')}
                    </span>
                  </div>
                ))}
              </div>
              
              <div className="mt-4 pt-3 border-t">
                <Button 
                  size="sm" 
                  variant="outline" 
                  className="w-full" 
                  onClick={handleStartAI}
                  disabled={reloadModels.isPending}
                >
                  {reloadModels.isPending ? (
                    <Loader2 className="w-4 h-4 mr-1 animate-spin" />
                  ) : (
                    <RefreshCw className="w-4 h-4 mr-1" />
                  )}
                  {t('statusCard.reloadModels')}
                </Button>
              </div>
            </>
          ) : hasAnyModelLoaded ? (
            <>
              <div className="space-y-2">
                {modelEntries.map(([name, loaded]) => (
                  <div key={name} className="flex items-center justify-between py-1">
                    <span className="text-sm text-muted-foreground">
                      {MODEL_NAME_KEY_MAP[name] ? t(MODEL_NAME_KEY_MAP[name]) : name}
                    </span>
                    {loaded ? (
                      <span className="flex items-center text-xs text-green-500 bg-green-500/10 px-2 py-0.5 rounded-full">
                        <CheckCircle className="w-3 h-3 mr-1" />
                        {t('status.loaded')}
                      </span>
                    ) : (
                      <span className="flex items-center text-xs text-muted-foreground bg-muted px-2 py-0.5 rounded-full">
                        <AlertCircle className="w-3 h-3 mr-1" />
                        {t('status.notLoaded')}
                      </span>
                    )}
                  </div>
                ))}
              </div>
              
              <div className="mt-4 pt-3 border-t space-y-2">
                <Button 
                  size="sm" 
                  variant="default" 
                  className="w-full" 
                  onClick={handleStartAI}
                  disabled={reloadModels.isPending}
                >
                  {reloadModels.isPending ? (
                    <Loader2 className="w-4 h-4 mr-1 animate-spin" />
                  ) : (
                    <Play className="w-4 h-4 mr-1" />
                  )}
                  {t('statusCard.startAI')}
                </Button>
                {onDownloadModels && (
                  <Button size="sm" variant="outline" className="w-full" onClick={onDownloadModels}>
                    <Download className="w-4 h-4 mr-1" />
                    {t('statusCard.downloadMissing')}
                  </Button>
                )}
              </div>
            </>
          ) : (
            <div className="text-center py-4 text-sm text-muted-foreground">
              <AlertCircle className="w-8 h-8 mx-auto mb-2 text-yellow-500" />
              <p>{t('statusCard.modelsNotLoaded')}</p>
              <p className="text-xs mt-1 mb-3">{t('statusCard.modelsNotLoadedDesc')}</p>
              {onDownloadModels && (
                <Button size="sm" onClick={onDownloadModels}>
                  <Download className="w-4 h-4 mr-1" />
                  {t('statusCard.downloadModels')}
                </Button>
              )}
            </div>
          )}
        </div>
      )}
    </motion.div>
  );
}
