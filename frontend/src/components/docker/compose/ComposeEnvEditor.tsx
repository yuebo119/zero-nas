'use client';

// ComposeEnvEditor 组件
// 环境变量键值对编辑器，支持添加、编辑、删除环境变量
// 敏感变量掩码显示（点击可切换显示/隐藏）
// 支持 .env 文件导入/导出
// Requirements: 5.1, 5.3, 5.4, 5.5, 5.6

import { useState, useCallback, useRef, useMemo, useEffect, memo } from 'react';
import { useTranslations } from 'next-intl';
import { motion, AnimatePresence } from 'framer-motion';
import {
  Plus,
  Trash2,
  Eye,
  EyeOff,
  Upload,
  Download,
  Save,
  Loader2,
  KeyRound,
  AlertCircle,
  AlertTriangle,
  ShieldAlert,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Badge } from '@/components/ui/badge';
import { Switch } from '@/components/ui/switch';
import { Skeleton } from '@/components/ui/skeleton';
import { Label } from '@/components/ui/label';
import {
  Tooltip,
  TooltipContent,
  TooltipProvider,
  TooltipTrigger,
} from '@/components/ui/tooltip';
import {
  AlertDialog,
  AlertDialogAction,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from '@/components/ui/alert-dialog';
import { toast } from 'sonner';
import { cn } from '@/lib/utils';
import {
  useComposeEnvironment,
  useUpdateComposeEnvironment,
  useImportComposeEnvironment,
} from '@/hooks/useCompose';
import { api } from '@/lib/api';
import type { ComposeEnvVar } from '@/types/compose';

// ============================================
// 常量定义
// ============================================

/** 敏感变量掩码显示文本 */
const SENSITIVE_MASK = '••••••••';

/** 敏感变量关键词列表（不区分大小写匹配） */
const SENSITIVE_KEYWORDS = ['PASSWORD', 'SECRET', 'KEY', 'TOKEN'] as const;

/** Compose API 基础路径 */
const COMPOSE_API = '/docker/compose';

/** 行动画配置 */
const ROW_ANIMATION = {
  initial: { opacity: 0, height: 0, y: -8 },
  animate: { opacity: 1, height: 'auto', y: 0 },
  exit: { opacity: 0, height: 0, y: -8 },
  transition: { duration: 0.2, ease: 'easeOut' },
} as const;

/** 淡入动画配置 */
const FADE_IN = {
  initial: { opacity: 0, y: 6 },
  animate: { opacity: 1, y: 0 },
  transition: { duration: 0.2 },
} as const;

// ============================================
// 内部编辑状态类型
// ============================================

/** 编辑中的环境变量（带唯一 ID 用于列表渲染和动画） */
interface EditableEnvVar {
  /** 唯一标识（用于 React key 和动画追踪） */
  id: string;
  /** 变量名 */
  key: string;
  /** 变量值 */
  value: string;
  /** 是否为敏感变量 */
  isSensitive: boolean;
}

// ============================================
// 辅助函数
// ============================================

/** 生成唯一 ID */
function generateId(): string {
  return `env-${Date.now()}-${Math.random().toString(36).substring(2, 9)}`;
}

/**
 * 检测变量名是否包含敏感关键词
 * 变量名包含 PASSWORD、SECRET、KEY、TOKEN（不区分大小写）时自动标记为敏感
 *
 * @param key - 变量名
 * @returns 是否为敏感变量
 */
function isSensitiveKey(key: string): boolean {
  const upperKey = key.toUpperCase();
  return SENSITIVE_KEYWORDS.some((keyword) => upperKey.includes(keyword));
}

/**
 * 将 ComposeEnvVar 数组转换为可编辑的内部状态
 */
function toEditableVars(envVars: ComposeEnvVar[]): EditableEnvVar[] {
  return envVars.map((v) => ({
    id: generateId(),
    key: v.key,
    value: v.value,
    isSensitive: v.isSensitive,
  }));
}

/**
 * 将可编辑状态转换回 ComposeEnvVar 数组（过滤空键名行）
 */
function toEnvVars(editableVars: EditableEnvVar[]): ComposeEnvVar[] {
  return editableVars
    .filter((v) => v.key.trim() !== '')
    .map((v) => ({
      key: v.key.trim(),
      value: v.value,
      isSensitive: v.isSensitive,
    }));
}

/**
 * 比较两个环境变量列表是否语义相同
 */
function areEnvVarsEqual(
  a: ComposeEnvVar[],
  b: ComposeEnvVar[],
): boolean {
  if (a.length !== b.length) return false;
  return a.every(
    (va, i) =>
      va.key === b[i].key &&
      va.value === b[i].value &&
      va.isSensitive === b[i].isSensitive,
  );
}

// ============================================
// 子组件：加载骨架屏
// ============================================

/** 环境变量编辑器加载中的骨架屏 */
const EnvEditorSkeleton = memo(function EnvEditorSkeleton() {
  return (
    <div className="space-y-3">
      {/* 工具栏骨架 */}
      <div className="flex items-center justify-between">
        <Skeleton className="h-5 w-32" />
        <div className="flex gap-2">
          <Skeleton className="h-9 w-24" />
          <Skeleton className="h-9 w-24" />
          <Skeleton className="h-9 w-20" />
        </div>
      </div>
      {/* 表头骨架 */}
      <div className="flex items-center gap-3 px-3 py-2">
        <Skeleton className="h-4 w-48" />
        <Skeleton className="h-4 w-64" />
        <Skeleton className="h-4 w-16" />
        <Skeleton className="h-4 w-8" />
      </div>
      {/* 行骨架 */}
      {[1, 2, 3, 4].map((i) => (
        <div key={i} className="flex items-center gap-3 px-3">
          <Skeleton className="h-9 w-48" />
          <Skeleton className="h-9 w-64 flex-1" />
          <Skeleton className="h-5 w-9" />
          <Skeleton className="h-8 w-8" />
        </div>
      ))}
    </div>
  );
});

// ============================================
// 子组件：空状态
// ============================================

interface EmptyStateProps {
  /** 是否只读模式 */
  readOnly: boolean;
  /** 添加变量回调 */
  onAdd: () => void;
}

/** 无环境变量时的空状态提示 */
const EmptyState = memo(function EmptyState({ readOnly, onAdd }: EmptyStateProps) {
  const t = useTranslations('docker');

  return (
    <motion.div
      {...FADE_IN}
      className="flex flex-col items-center justify-center py-12 text-center"
    >
      <div className="rounded-full bg-muted p-4 mb-4">
        <KeyRound className="h-8 w-8 text-muted-foreground" />
      </div>
      <h3 className="text-sm font-medium mb-1">{t('composeEnv.empty')}</h3>
      <p className="text-xs text-muted-foreground max-w-sm mb-4">
        {t('composeEnv.emptyHint')}
      </p>
      {!readOnly && (
        <div className="flex gap-2">
          <Button variant="outline" size="sm" onClick={onAdd} className="gap-1.5">
            <Plus className="h-3.5 w-3.5" />
            添加变量
          </Button>
        </div>
      )}
    </motion.div>
  );
});

// ============================================
// 子组件：环境变量行
// ============================================

interface EnvVarRowProps {
  /** 环境变量数据 */
  envVar: EditableEnvVar;
  /** 是否只读模式 */
  readOnly: boolean;
  /** 敏感变量值是否已显示 */
  isRevealed: boolean;
  /** 变量名输入框 ref（用于新增行自动聚焦） */
  keyInputRef?: React.RefObject<HTMLInputElement | null>;
  /** 更新变量名回调 */
  onKeyChange: (id: string, newKey: string) => void;
  /** 更新变量值回调 */
  onValueChange: (id: string, newValue: string) => void;
  /** 切换敏感标记回调 */
  onSensitiveToggle: (id: string) => void;
  /** 切换值显示/隐藏回调 */
  onToggleReveal: (id: string) => void;
  /** {t('composeEnv.deleteVar')}回调 */
  onDelete: (id: string, key: string) => void;
}

/** 单个环境变量编辑行 */
const EnvVarRow = memo(function EnvVarRow({
  envVar,
  readOnly,
  isRevealed,
  keyInputRef,
  onKeyChange,
  onValueChange,
  onSensitiveToggle,
  onToggleReveal,
  onDelete,
}: EnvVarRowProps) {
  const t = useTranslations('docker');
  /** 获取显示的变量值 */
  const displayValue = useMemo(() => {
    if (envVar.isSensitive && !isRevealed) {
      return SENSITIVE_MASK;
    }
    return envVar.value;
  }, [envVar.isSensitive, envVar.value, isRevealed]);

  /** 值输入框的 type 属性 */
  const valueInputType = useMemo(() => {
    if (envVar.isSensitive && !isRevealed) return 'password';
    return 'text';
  }, [envVar.isSensitive, isRevealed]);

  return (
    <motion.div
      layout
      initial={ROW_ANIMATION.initial}
      animate={ROW_ANIMATION.animate}
      exit={ROW_ANIMATION.exit}
      transition={ROW_ANIMATION.transition}
      className="group"
    >
      <div className="flex items-center gap-3 px-3 py-1.5 rounded-md hover:bg-muted/30 transition-colors">
        {/* 变量名输入框 */}
        <div className="w-[220px] shrink-0">
          <Input
            ref={keyInputRef}
            value={envVar.key}
            onChange={(e) => onKeyChange(envVar.id, e.target.value)}
            placeholder="变量名"
            disabled={readOnly}
            className="h-9 font-mono text-sm"
            spellCheck={false}
            autoComplete="off"
          />
        </div>

        {/* 变量值输入框 */}
        <div className="flex-1 min-w-0 relative">
          <Input
            value={readOnly ? displayValue : envVar.value}
            onChange={(e) => onValueChange(envVar.id, e.target.value)}
            type={readOnly ? 'text' : valueInputType}
            placeholder="变量值"
            disabled={readOnly}
            className={cn(
              'h-9 font-mono text-sm pr-9',
              envVar.isSensitive && !isRevealed && readOnly && 'tracking-wider',
            )}
            spellCheck={false}
            autoComplete="off"
          />
          {/* 敏感变量显示/隐藏切换按钮 */}
          {envVar.isSensitive && (
            <TooltipProvider delayDuration={300}>
              <Tooltip>
                <TooltipTrigger asChild>
                  <Button
                    variant="ghost"
                    size="icon"
                    className="absolute right-1 top-1/2 -translate-y-1/2 h-7 w-7"
                    onClick={() => onToggleReveal(envVar.id)}
                    type="button"
                  >
                    {isRevealed ? (
                      <EyeOff className="h-3.5 w-3.5 text-muted-foreground" />
                    ) : (
                      <Eye className="h-3.5 w-3.5 text-muted-foreground" />
                    )}
                  </Button>
                </TooltipTrigger>
                <TooltipContent>
                  {isRevealed ? '隐藏值' : '显示值'}
                </TooltipContent>
              </Tooltip>
            </TooltipProvider>
          )}
        </div>

        {/* 敏感标记开关 */}
        <div className="flex items-center gap-2 shrink-0 w-[80px]">
          <TooltipProvider delayDuration={300}>
            <Tooltip>
              <TooltipTrigger asChild>
                <div className="flex items-center gap-1.5">
                  <Switch
                    checked={envVar.isSensitive}
                    onCheckedChange={() => onSensitiveToggle(envVar.id)}
                    disabled={readOnly}
                    className="scale-90"
                  />
                  {envVar.isSensitive && (
                    <ShieldAlert className="h-3.5 w-3.5 text-yellow-500 shrink-0" />
                  )}
                </div>
              </TooltipTrigger>
              <TooltipContent>
                {envVar.isSensitive ? '敏感变量（值将被掩码显示）' : '标记为敏感变量'}
              </TooltipContent>
            </Tooltip>
          </TooltipProvider>
        </div>

        {/* 删除按钮 */}
        {!readOnly && (
          <TooltipProvider delayDuration={300}>
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="icon"
                  className="h-8 w-8 shrink-0 text-muted-foreground hover:text-destructive opacity-0 group-hover:opacity-100 transition-opacity"
                  onClick={() => onDelete(envVar.id, envVar.key)}
                  type="button"
                >
                  <Trash2 className="h-3.5 w-3.5" />
                </Button>
              </TooltipTrigger>
              <TooltipContent>{t('composeEnv.deleteVar')}</TooltipContent>
            </Tooltip>
          </TooltipProvider>
        )}
      </div>
    </motion.div>
  );
});

// ============================================
// 主组件 Props 接口
// ============================================

export interface ComposeEnvEditorProps {
  /** 项目 ID */
  projectId: string;
  /** 项目名称（用于导出文件命名） */
  projectName?: string;
  /** 是否只读模式 */
  readOnly?: boolean;
  /** 自定义类名 */
  className?: string;
}

// ============================================
// 主组件：ComposeEnvEditor
// ============================================

/**
 * Compose 环境变量编辑器
 *
 * 功能：
 * - 键值对编辑器（添加、编辑、删除环境变量）
 * - 敏感变量掩码显示（点击可切换显示/隐藏）
 * - 变量名包含 PASSWORD/SECRET/KEY/TOKEN 时自动标记为敏感
 * - 支持 .env 文件导入（文件选择器）
 * - 支持 .env 文件导出（浏览器下载）
 * - 保存功能（调用 API 更新环境变量）
 * - 未保存修改提示
 * - Framer Motion 行添加/删除动画
 *
 * Requirements: 5.1, 5.3, 5.4, 5.5, 5.6
 */
export function ComposeEnvEditor({
  projectId,
  projectName,
  readOnly = false,
  className,
}: ComposeEnvEditorProps) {
  const t = useTranslations('docker');
  // ---- 数据获取 ----
  const {
    data: serverEnvVars,
    isLoading,
    isError,
  } = useComposeEnvironment(projectId);

  // ---- Mutations ----
  const updateMutation = useUpdateComposeEnvironment();
  const importMutation = useImportComposeEnvironment();

  // ---- 本地编辑状态 ----
  const [editableVars, setEditableVars] = useState<EditableEnvVar[]>([]);
  /** 已初始化标记（防止服务端数据覆盖本地编辑） */
  const [isInitialized, setIsInitialized] = useState(false);
  /** 敏感变量值显示/隐藏状态集合 */
  const [revealedIds, setRevealedIds] = useState<Set<string>>(new Set());
  /** 删除确认对话框状态 */
  const [deleteTarget, setDeleteTarget] = useState<{
    id: string;
    key: string;
  } | null>(null);
  /** 导出中状态 */
  const [isExporting, setIsExporting] = useState(false);

  // ---- Refs ----
  /** 文件选择器 ref */
  const fileInputRef = useRef<HTMLInputElement>(null);
  /** 最新添加行的变量名输入框 ref（用于自动聚焦） */
  const newRowKeyInputRef = useRef<HTMLInputElement>(null);
  /** 最新添加行的 ID（用于判断哪一行需要聚焦） */
  const latestAddedIdRef = useRef<string | null>(null);

  // ---- 服务端数据同步到本地编辑状态 ----
  useEffect(() => {
    if (serverEnvVars && !isInitialized) {
      setEditableVars(toEditableVars(serverEnvVars));
      setIsInitialized(true);
    }
  }, [serverEnvVars, isInitialized]);

  // 当 projectId 变化时重置初始化标记
  useEffect(() => {
    setIsInitialized(false);
    setRevealedIds(new Set());
    setDeleteTarget(null);
  }, [projectId]);

  // ---- 计算是否有未保存的修改 ----
  const hasUnsavedChanges = useMemo(() => {
    if (!serverEnvVars || !isInitialized) return false;
    const currentVars = toEnvVars(editableVars);
    return !areEnvVarsEqual(currentVars, serverEnvVars);
  }, [editableVars, serverEnvVars, isInitialized]);

  // ---- 变量数量统计 ----
  const varCount = useMemo(() => {
    const total = editableVars.filter((v) => v.key.trim() !== '').length;
    const sensitive = editableVars.filter(
      (v) => v.key.trim() !== '' && v.isSensitive,
    ).length;
    return { total, sensitive };
  }, [editableVars]);

  // ---- 操作回调 ----

  /** 添加新的环境变量行 */
  const handleAdd = useCallback(() => {
    const newId = generateId();
    latestAddedIdRef.current = newId;
    setEditableVars((prev) => [
      ...prev,
      { id: newId, key: '', value: '', isSensitive: false },
    ]);
    // 延迟聚焦，等待 DOM 更新
    requestAnimationFrame(() => {
      newRowKeyInputRef.current?.focus();
    });
  }, []);

  /** 更新变量名（同时自动检测敏感关键词） */
  const handleKeyChange = useCallback((id: string, newKey: string) => {
    setEditableVars((prev) =>
      prev.map((v) => {
        if (v.id !== id) return v;
        // 自动检测敏感关键词并更新 isSensitive 标记
        const autoSensitive = isSensitiveKey(newKey);
        return {
          ...v,
          key: newKey,
          // 如果变量名包含敏感关键词，自动标记为敏感
          // 如果用户之前手动标记了敏感，保持不变
          isSensitive: autoSensitive || v.isSensitive,
        };
      }),
    );
  }, []);

  /** 更新变量值 */
  const handleValueChange = useCallback((id: string, newValue: string) => {
    setEditableVars((prev) =>
      prev.map((v) => (v.id === id ? { ...v, value: newValue } : v)),
    );
  }, []);

  /** 切换敏感标记 */
  const handleSensitiveToggle = useCallback((id: string) => {
    setEditableVars((prev) =>
      prev.map((v) =>
        v.id === id ? { ...v, isSensitive: !v.isSensitive } : v,
      ),
    );
  }, []);

  /** 切换敏感变量值的显示/隐藏 */
  const handleToggleReveal = useCallback((id: string) => {
    setRevealedIds((prev) => {
      const next = new Set(prev);
      if (next.has(id)) {
        next.delete(id);
      } else {
        next.add(id);
      }
      return next;
    });
  }, []);

  /** 请求{t('composeEnv.deleteVar')}（打开确认对话框） */
  const handleDeleteRequest = useCallback((id: string, key: string) => {
    // 如果变量名为空（新增但未填写），直接删除无需确认
    if (!key.trim()) {
      setEditableVars((prev) => prev.filter((v) => v.id !== id));
      return;
    }
    setDeleteTarget({ id, key });
  }, []);

  /** 确认{t('composeEnv.deleteVar')} */
  const handleDeleteConfirm = useCallback(() => {
    if (!deleteTarget) return;
    setEditableVars((prev) => prev.filter((v) => v.id !== deleteTarget.id));
    setRevealedIds((prev) => {
      const next = new Set(prev);
      next.delete(deleteTarget.id);
      return next;
    });
    setDeleteTarget(null);
    toast.success('已删除环境变量', {
      description: `变量 "${deleteTarget.key}" 已从列表中移除（需保存后生效）`,
    });
  }, [deleteTarget]);

  /** 取消删除 */
  const handleDeleteCancel = useCallback(() => {
    setDeleteTarget(null);
  }, []);

  /** 保存环境变量到服务端 */
  const handleSave = useCallback(async () => {
    const variables = toEnvVars(editableVars);

    // 检查是否有重复的变量名
    const keySet = new Set<string>();
    const duplicates: string[] = [];
    for (const v of variables) {
      if (keySet.has(v.key)) {
        duplicates.push(v.key);
      }
      keySet.add(v.key);
    }
    if (duplicates.length > 0) {
      toast.error('存在重复的变量名', {
        description: `以下变量名重复：${duplicates.join(', ')}`,
      });
      return;
    }

    try {
      await updateMutation.mutateAsync({
        projectId,
        variables,
      });
      // 保存成功后重新同步服务端数据
      setIsInitialized(false);
      toast.success('保存成功', {
        description: `已保存 ${variables.length} 个环境变量`,
      });
    } catch (err) {
      toast.error('保存失败', {
        description:
          err instanceof Error ? err.message : '更新环境变量时发生错误',
      });
    }
  }, [editableVars, projectId, updateMutation]);

  /** 导入 .env 文件 */
  const handleImport = useCallback(() => {
    fileInputRef.current?.click();
  }, []);

  /** 处理文件选择 */
  const handleFileSelected = useCallback(
    async (event: React.ChangeEvent<HTMLInputElement>) => {
      const file = event.target.files?.[0];
      if (!file) return;

      try {
        const content = await file.text();
        await importMutation.mutateAsync({
          projectId,
          envFileContent: content,
        });
        // 导入成功后重新同步服务端数据
        setIsInitialized(false);
        toast.success('导入成功', {
          description: `已从 "${file.name}" 导入环境变量`,
        });
      } catch (err) {
        toast.error('导入失败', {
          description:
            err instanceof Error ? err.message : '导入 .env 文件时发生错误',
        });
      }

      // 重置文件选择器（允许重复选择同一文件）
      if (fileInputRef.current) {
        fileInputRef.current.value = '';
      }
    },
    [projectId, importMutation],
  );

  /** 导出 .env 文件 */
  const handleExport = useCallback(async () => {
    setIsExporting(true);
    try {
      const { data: envContent } = await api.get<string>(
        `${COMPOSE_API}/projects/${projectId}/env/export`,
      );
      // 创建 Blob 并触发浏览器下载
      const blob = new Blob([envContent], { type: 'text/plain;charset=utf-8' });
      const url = URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = url;
      link.download = `${projectName || projectId}.env`;
      document.body.appendChild(link);
      link.click();
      document.body.removeChild(link);
      URL.revokeObjectURL(url);

      toast.success('导出成功', {
        description: `环境变量已导出为 "${projectName || projectId}.env"`,
      });
    } catch (err) {
      toast.error('导出失败', {
        description:
          err instanceof Error ? err.message : '导出环境变量时发生错误',
      });
    } finally {
      setIsExporting(false);
    }
  }, [projectId, projectName]);

  // ---- 渲染：加载状态 ----
  if (isLoading) {
    return (
      <div className={cn('space-y-4', className)}>
        <EnvEditorSkeleton />
      </div>
    );
  }

  // ---- 渲染：错误状态 ----
  if (isError) {
    return (
      <div className={cn('flex items-center gap-2 p-6 text-destructive', className)}>
        <AlertCircle className="h-4 w-4 shrink-0" />
        <span className="text-sm">{t('composeEnv.loadFailed')}</span>
      </div>
    );
  }

  // ---- 渲染：主体 ----
  return (
    <div className={cn('space-y-4', className)}>
      {/* 隐藏的文件选择器 */}
      <input
        ref={fileInputRef}
        type="file"
        accept=".env,.txt"
        className="hidden"
        onChange={handleFileSelected}
      />

      {/* 工具栏 */}
      <div className="flex items-center justify-between gap-4">
        {/* 左侧：统计信息 */}
        <div className="flex items-center gap-3 text-sm text-muted-foreground">
          <span>
            共 <span className="font-medium text-foreground">{varCount.total}</span> 个变量
          </span>
          {varCount.sensitive > 0 && (
            <Badge
              variant="outline"
              className="text-xs text-yellow-600 dark:text-yellow-400 border-yellow-500/30 gap-1"
            >
              <ShieldAlert className="h-3 w-3" />
              {varCount.sensitive} 个敏感
            </Badge>
          )}
          {hasUnsavedChanges && (
            <Badge
              variant="outline"
              className="text-xs text-orange-600 dark:text-orange-400 border-orange-500/30 gap-1"
            >
              <AlertTriangle className="h-3 w-3" />
              未保存
            </Badge>
          )}
        </div>

        {/* 右侧：操作按钮 */}
        <div className="flex items-center gap-2">
          {/* 导入按钮 */}
          {!readOnly && (
            <TooltipProvider delayDuration={300}>
              <Tooltip>
                <TooltipTrigger asChild>
                  <Button
                    variant="outline"
                    size="sm"
                    onClick={handleImport}
                    disabled={importMutation.isPending}
                    className="gap-1.5"
                  >
                    {importMutation.isPending ? (
                      <Loader2 className="h-3.5 w-3.5 animate-spin" />
                    ) : (
                      <Upload className="h-3.5 w-3.5" />
                    )}
                    导入 .env
                  </Button>
                </TooltipTrigger>
                <TooltipContent>{t('composeEnv.importEnv')}</TooltipContent>
              </Tooltip>
            </TooltipProvider>
          )}

          {/* 导出按钮 */}
          <TooltipProvider delayDuration={300}>
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="outline"
                  size="sm"
                  onClick={handleExport}
                  disabled={isExporting || varCount.total === 0}
                  className="gap-1.5"
                >
                  {isExporting ? (
                    <Loader2 className="h-3.5 w-3.5 animate-spin" />
                  ) : (
                    <Download className="h-3.5 w-3.5" />
                  )}
                  导出 .env
                </Button>
              </TooltipTrigger>
              <TooltipContent>{t('composeEnv.exportEnv')}</TooltipContent>
            </Tooltip>
          </TooltipProvider>

          {/* 保存按钮 */}
          {!readOnly && (
            <TooltipProvider delayDuration={300}>
              <Tooltip>
                <TooltipTrigger asChild>
                  <Button
                    variant="default"
                    size="sm"
                    onClick={handleSave}
                    disabled={updateMutation.isPending || !hasUnsavedChanges}
                    className="gap-1.5"
                  >
                    {updateMutation.isPending ? (
                      <Loader2 className="h-3.5 w-3.5 animate-spin" />
                    ) : (
                      <Save className="h-3.5 w-3.5" />
                    )}
                    保存
                  </Button>
                </TooltipTrigger>
                <TooltipContent>
                  {hasUnsavedChanges
                    ? '保存环境变量修改'
                    : '没有需要保存的修改'}
                </TooltipContent>
              </Tooltip>
            </TooltipProvider>
          )}
        </div>
      </div>

      {/* 环境变量列表 */}
      {editableVars.length === 0 ? (
        <EmptyState readOnly={readOnly} onAdd={handleAdd} />
      ) : (
        <motion.div {...FADE_IN}>
          <div className="rounded-lg border">
            {/* 表头 */}
            <div className="flex items-center gap-3 px-3 py-2.5 border-b bg-muted/30">
              <div className="w-[220px] shrink-0">
                <Label className="text-xs font-medium text-muted-foreground uppercase tracking-wider">
                  变量名
                </Label>
              </div>
              <div className="flex-1 min-w-0">
                <Label className="text-xs font-medium text-muted-foreground uppercase tracking-wider">
                  变量值
                </Label>
              </div>
              <div className="w-[80px] shrink-0">
                <Label className="text-xs font-medium text-muted-foreground uppercase tracking-wider">
                  敏感
                </Label>
              </div>
              {!readOnly && <div className="w-8 shrink-0" />}
            </div>

            {/* 变量行列表（带动画） */}
            <div className="divide-y divide-border/50">
              <AnimatePresence initial={false}>
                {editableVars.map((envVar) => (
                  <EnvVarRow
                    key={envVar.id}
                    envVar={envVar}
                    readOnly={readOnly}
                    isRevealed={revealedIds.has(envVar.id)}
                    keyInputRef={
                      envVar.id === latestAddedIdRef.current
                        ? newRowKeyInputRef
                        : undefined
                    }
                    onKeyChange={handleKeyChange}
                    onValueChange={handleValueChange}
                    onSensitiveToggle={handleSensitiveToggle}
                    onToggleReveal={handleToggleReveal}
                    onDelete={handleDeleteRequest}
                  />
                ))}
              </AnimatePresence>
            </div>

            {/* 添加变量按钮（列表底部） */}
            {!readOnly && (
              <div className="px-3 py-3">
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={handleAdd}
                  className="gap-1.5 text-muted-foreground hover:text-foreground w-full justify-center border border-dashed border-border/60 hover:border-border"
                >
                  <Plus className="h-3.5 w-3.5" />
                  添加变量
                </Button>
              </div>
            )}
          </div>

          {/* 底部提示信息 */}
          <div className="flex items-center gap-4 text-xs text-muted-foreground px-1 pt-1">
            <span className="flex items-center gap-1">
              <ShieldAlert className="h-3 w-3 text-yellow-500" />
              变量名包含 PASSWORD、SECRET、KEY、TOKEN 时自动标记为敏感
            </span>
            {hasUnsavedChanges && (
              <span className="flex items-center gap-1 text-orange-500">
                <AlertTriangle className="h-3 w-3" />
                有未保存的修改，请点击保存按钮
              </span>
            )}
          </div>
        </motion.div>
      )}

      {/* 删除确认对话框 */}
      <AlertDialog
        open={deleteTarget !== null}
        onOpenChange={(open) => {
          if (!open) handleDeleteCancel();
        }}
      >
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>{t('composeEnv.confirmDelete')}</AlertDialogTitle>
            <AlertDialogDescription>
              确定要删除环境变量{' '}
              <span className="font-mono font-medium text-foreground">
                {deleteTarget?.key}
              </span>{' '}
              吗？此操作需要保存后才会生效。
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel onClick={handleDeleteCancel}>
              取消
            </AlertDialogCancel>
            <AlertDialogAction
              onClick={handleDeleteConfirm}
              className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
            >
              删除
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </div>
  );
}
