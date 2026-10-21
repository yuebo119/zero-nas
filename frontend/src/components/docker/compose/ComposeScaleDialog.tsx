'use client';

/**
 * ComposeScaleDialog 组件
 *
 * 扩缩容对话框，用于调整 Compose 项目中某个服务的副本数量。
 * 提供数字输入框和滑块两种方式设置目标副本数量（范围 0-10），
 * 显示当前值 → 目标值的变化指示，确认后调用扩缩容 API。
 *
 * Requirements: 7.1, 7.3
 */

import { useState, useEffect, useCallback, useMemo } from 'react';
import { useTranslations } from 'next-intl';
import { motion, AnimatePresence } from 'framer-motion';
import {
  Scaling,
  ArrowRight,
  Loader2,
  AlertCircle,
  CheckCircle2,
  Minus,
  Plus,
} from 'lucide-react';
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogDescription,
  DialogFooter,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Slider } from '@/components/ui/slider';
import { Label } from '@/components/ui/label';
import { Badge } from '@/components/ui/badge';
import { cn } from '@/lib/utils';
import { useScaleComposeService } from '@/hooks/useCompose';
import { toast } from 'sonner';

// ============================================
// 常量定义
// ============================================

/** 副本数量最小值 */
const MIN_REPLICAS = 0;

/** 副本数量最大值 */
const MAX_REPLICAS = 10;

/** 淡入动画配置 */
const FADE_IN = {
  initial: { opacity: 0, y: 8 },
  animate: { opacity: 1, y: 0 },
  exit: { opacity: 0, y: -8 },
  transition: { duration: 0.2, ease: 'easeOut' },
} as const;

// ============================================
// 类型定义
// ============================================

/** 组件 Props */
export interface ComposeScaleDialogProps {
  /** 项目 ID */
  projectId: string;
  /** 服务名称 */
  serviceName: string;
  /** 当前副本数量 */
  currentReplicas: number;
  /** 对话框是否打开 */
  open: boolean;
  /** 对话框打开/关闭回调 */
  onOpenChange: (open: boolean) => void;
}

// ============================================
// 辅助函数
// ============================================

/**
 * 验证副本数量是否在有效范围内
 * @param value - 待验证的副本数量
 * @returns 验证错误信息，null 表示验证通过
 */
function validateReplicas(value: number, t: ReturnType<typeof useTranslations>): string | null {
  if (!Number.isInteger(value)) {
    return t('composeScale.mustInteger');
  }
  if (value < MIN_REPLICAS) {
    return t('composeScale.minError', { min: MIN_REPLICAS });
  }
  if (value > MAX_REPLICAS) {
    return t('composeScale.maxError', { max: MAX_REPLICAS });
  }
  return null;
}

/**
 * 获取扩缩容操作的描述文本
 * @param current - 当前副本数量
 * @param target - 目标副本数量
 * @returns 操作描述文本
 */
function getScaleDescription(current: number, target: number, t: ReturnType<typeof useTranslations>): string {
  if (target > current) {
    return t('composeScale.scaleUp', { count: target - current });
  }
  if (target < current) {
    return t('composeScale.scaleDown', { count: current - target });
  }
  return t('composeScale.unchanged');
}

// ============================================
// 子组件：副本数量变化指示器
// ============================================

interface ReplicaChangeIndicatorProps {
  /** 当前副本数量 */
  current: number;
  /** 目标副本数量 */
  target: number;
}

/** 显示当前值 → 目标值的变化指示 */
function ReplicaChangeIndicator({ current, target }: ReplicaChangeIndicatorProps) {
  const t = useTranslations('docker');
  const isIncrease = target > current;
  const isDecrease = target < current;
  const isUnchanged = target === current;

  return (
    <motion.div
      {...FADE_IN}
      className="flex items-center justify-center gap-3 p-4 rounded-lg bg-muted/50 border"
    >
      {/* 当前值 */}
      <div className="flex flex-col items-center gap-1">
        <span className="text-xs text-muted-foreground">{t('composeScale.current')}</span>
        <span className="text-2xl font-bold tabular-nums">{current}</span>
      </div>

      {/* 箭头指示器 */}
      <div className="flex flex-col items-center gap-1">
        <ArrowRight
          className={cn(
            'h-5 w-5 transition-colors',
            isIncrease && 'text-green-500',
            isDecrease && 'text-orange-500',
            isUnchanged && 'text-muted-foreground',
          )}
        />
      </div>

      {/* 目标值 */}
      <div className="flex flex-col items-center gap-1">
        <span className="text-xs text-muted-foreground">{t('composeScale.target')}</span>
        <motion.span
          key={target}
          initial={{ scale: 0.8, opacity: 0 }}
          animate={{ scale: 1, opacity: 1 }}
          transition={{ type: 'spring', stiffness: 300, damping: 20 }}
          className={cn(
            'text-2xl font-bold tabular-nums',
            isIncrease && 'text-green-500',
            isDecrease && 'text-orange-500',
            isUnchanged && 'text-muted-foreground',
          )}
        >
          {target}
        </motion.span>
      </div>

      {/* 变化描述 */}
      {!isUnchanged && (
        <motion.div
          initial={{ opacity: 0, x: -8 }}
          animate={{ opacity: 1, x: 0 }}
          className="ml-2"
        >
          <Badge
            variant="outline"
            className={cn(
              'text-xs',
              isIncrease && 'border-green-500/30 text-green-600 bg-green-500/5',
              isDecrease && 'border-orange-500/30 text-orange-600 bg-orange-500/5',
            )}
          >
            {isIncrease ? `+${target - current}` : `${target - current}`}
          </Badge>
        </motion.div>
      )}
    </motion.div>
  );
}

// ============================================
// 主组件：ComposeScaleDialog
// ============================================

/**
 * Compose 扩缩容对话框
 *
 * 功能：
 * - 显示当前服务名称和当前副本数量
 * - 提供数字输入框和滑块两种方式设置目标副本数量
 * - 输入验证：必须为整数，范围 0-10，超出范围时显示错误提示
 * - 显示当前值 → 目标值的变化指示
 * - 目标值与当前值相同时禁用确认按钮
 * - 确认后调用 useScaleComposeService mutation
 * - 操作成功/失败显示 toast 通知
 * - 操作过程中显示 loading 状态
 *
 * Requirements: 7.1, 7.3
 */
export function ComposeScaleDialog({
  projectId,
  serviceName,
  currentReplicas,
  open,
  onOpenChange,
}: ComposeScaleDialogProps) {
  const t = useTranslations('docker');
  // ---- 状态管理 ----

  /** 目标副本数量 */
  const [targetReplicas, setTargetReplicas] = useState<number>(currentReplicas);

  /** 输入框的原始文本值（用于处理空输入等边界情况） */
  const [inputValue, setInputValue] = useState<string>(String(currentReplicas));

  /** 输入验证错误信息 */
  const [validationError, setValidationError] = useState<string | null>(null);

  // ---- API Hook ----
  const scaleMutation = useScaleComposeService();

  // ---- 对话框打开时重置状态 ----
  useEffect(() => {
    if (open) {
      setTargetReplicas(currentReplicas);
      setInputValue(String(currentReplicas));
      setValidationError(null);
    }
  }, [open, currentReplicas]);

  // ---- 计算派生状态 ----

  /** 目标值是否与当前值相同 */
  const isUnchanged = targetReplicas === currentReplicas;

  /** 是否可以提交（无验证错误、值已变化、未在提交中） */
  const canSubmit = useMemo(() => {
    return !validationError && !isUnchanged && !scaleMutation.isPending;
  }, [validationError, isUnchanged, scaleMutation.isPending]);

  /** 操作描述文本 */
  const scaleDescription = useMemo(() => {
    return getScaleDescription(currentReplicas, targetReplicas, t);
  }, [currentReplicas, targetReplicas, t]);

  // ---- 事件处理 ----

  /**
   * 处理数字输入框变更
   * 解析输入值并进行验证
   */
  const handleInputChange = useCallback(
    (e: React.ChangeEvent<HTMLInputElement>) => {
      const raw = e.target.value;
      setInputValue(raw);

      // 空输入时不更新目标值，仅显示错误
      if (raw.trim() === '') {
        setValidationError(t('composeScale.placeholder'));
        return;
      }

      const parsed = Number(raw);

      // 非数字输入
      if (isNaN(parsed)) {
        setValidationError(t('composeScale.invalidNumber'));
        return;
      }

      // 验证范围和整数
      const error = validateReplicas(parsed, t);
      setValidationError(error);

      // 仅在验证通过时更新目标值
      if (!error) {
        setTargetReplicas(parsed);
      }
    },
    [t],
  );

  /**
   * 处理滑块变更
   * 滑块值始终在有效范围内，无需额外验证
   */
  const handleSliderChange = useCallback((values: number[]) => {
    const value = values[0];
    setTargetReplicas(value);
    setInputValue(String(value));
    setValidationError(null);
  }, []);

  /**
   * 递减按钮：副本数量减 1
   */
  const handleDecrement = useCallback(() => {
    setTargetReplicas((prev) => {
      const next = Math.max(MIN_REPLICAS, prev - 1);
      setInputValue(String(next));
      setValidationError(null);
      return next;
    });
  }, []);

  /**
   * 递增按钮：副本数量加 1
   */
  const handleIncrement = useCallback(() => {
    setTargetReplicas((prev) => {
      const next = Math.min(MAX_REPLICAS, prev + 1);
      setInputValue(String(next));
      setValidationError(null);
      return next;
    });
  }, []);

  /**
   * 确认扩缩容操作
   */
  const handleConfirm = useCallback(async () => {
    if (!canSubmit) return;

    try {
      const result = await scaleMutation.mutateAsync({
        projectId,
        serviceName,
        replicas: targetReplicas,
      });

      if (result.success) {
        toast.success('扩缩容成功', {
          description: `服务 "${serviceName}" 已调整为 ${targetReplicas} 个副本`,
        });
        onOpenChange(false);
      } else {
        toast.error('扩缩容失败', {
          description: result.message || '操作未成功，请稍后重试',
        });
      }
    } catch (error) {
      toast.error('扩缩容失败', {
        description:
          error instanceof Error
            ? error.message
            : '请求失败，请检查网络连接',
      });
    }
  }, [canSubmit, scaleMutation, projectId, serviceName, targetReplicas, onOpenChange]);

  // ---- 渲染 ----

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-[440px]">
        {/* 对话框头部 */}
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <Scaling className="h-5 w-5 text-primary" />
            扩缩容服务
          </DialogTitle>
          <DialogDescription>
            调整服务 <span className="font-medium text-foreground">&ldquo;{serviceName}&rdquo;</span> 的副本数量
          </DialogDescription>
        </DialogHeader>

        {/* 对话框内容 */}
        <div className="space-y-5 py-2">
          {/* 当前值 → 目标值 变化指示器 */}
          <ReplicaChangeIndicator
            current={currentReplicas}
            target={targetReplicas}
          />

          {/* 副本数量输入区域 */}
          <div className="space-y-3">
            <Label htmlFor="replicas-input" className="text-sm font-medium">
              目标副本数量
            </Label>

            {/* 数字输入框 + 递增/递减按钮 */}
            <div className="flex items-center gap-2">
              {/* 递减按钮 */}
              <Button
                type="button"
                variant="outline"
                size="icon"
                className="h-10 w-10 shrink-0"
                onClick={handleDecrement}
                disabled={targetReplicas <= MIN_REPLICAS || scaleMutation.isPending}
                aria-label="减少副本数量"
              >
                <Minus className="h-4 w-4" />
              </Button>

              {/* 数字输入框 */}
              <Input
                id="replicas-input"
                type="number"
                value={inputValue}
                onChange={handleInputChange}
                min={MIN_REPLICAS}
                max={MAX_REPLICAS}
                step={1}
                disabled={scaleMutation.isPending}
                className={cn(
                  'text-center text-lg font-semibold tabular-nums [appearance:textfield] [&::-webkit-outer-spin-button]:appearance-none [&::-webkit-inner-spin-button]:appearance-none',
                  validationError && 'border-destructive focus-visible:ring-destructive',
                )}
                aria-invalid={!!validationError}
                aria-describedby={validationError ? 'replicas-error' : undefined}
              />

              {/* 递增按钮 */}
              <Button
                type="button"
                variant="outline"
                size="icon"
                className="h-10 w-10 shrink-0"
                onClick={handleIncrement}
                disabled={targetReplicas >= MAX_REPLICAS || scaleMutation.isPending}
                aria-label="增加副本数量"
              >
                <Plus className="h-4 w-4" />
              </Button>
            </div>

            {/* 验证错误提示 */}
            <AnimatePresence mode="wait">
              {validationError && (
                <motion.div
                  id="replicas-error"
                  role="alert"
                  initial={{ opacity: 0, height: 0 }}
                  animate={{ opacity: 1, height: 'auto' }}
                  exit={{ opacity: 0, height: 0 }}
                  transition={{ duration: 0.15 }}
                  className="flex items-center gap-1.5 text-sm text-destructive"
                >
                  <AlertCircle className="h-3.5 w-3.5 shrink-0" />
                  <span>{validationError}</span>
                </motion.div>
              )}
            </AnimatePresence>

            {/* 滑块选择器 */}
            <div className="space-y-2 pt-1">
              <Slider
                value={[targetReplicas]}
                onValueChange={handleSliderChange}
                min={MIN_REPLICAS}
                max={MAX_REPLICAS}
                step={1}
                disabled={scaleMutation.isPending}
                aria-label="副本数量滑块"
              />
              {/* 滑块刻度标签 */}
              <div className="flex items-center justify-between px-0.5">
                <span className="text-[10px] text-muted-foreground">{MIN_REPLICAS}</span>
                <span className="text-[10px] text-muted-foreground">{MAX_REPLICAS}</span>
              </div>
            </div>
          </div>

          {/* 操作描述 */}
          <AnimatePresence mode="wait">
            {!isUnchanged && !validationError && (
              <motion.div
                {...FADE_IN}
                className="flex items-center gap-2 p-3 rounded-lg bg-muted/50 text-sm"
              >
                <CheckCircle2 className="h-4 w-4 text-primary shrink-0" />
                <span className="text-muted-foreground">{scaleDescription}</span>
              </motion.div>
            )}
          </AnimatePresence>
        </div>

        {/* 对话框底部按钮 */}
        <DialogFooter>
          <Button
            variant="outline"
            onClick={() => onOpenChange(false)}
            disabled={scaleMutation.isPending}
          >
            取消
          </Button>
          <Button
            onClick={handleConfirm}
            disabled={!canSubmit}
            className="gap-1.5"
          >
            {scaleMutation.isPending ? (
              <>
                <Loader2 className="h-4 w-4 animate-spin" />
                执行中...
              </>
            ) : (
              <>
                <Scaling className="h-4 w-4" />
                确认扩缩容
              </>
            )}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
