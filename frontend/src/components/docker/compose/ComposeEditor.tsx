'use client';

// ComposeEditor 组件
// 基于 CodeMirror 6 的 Docker Compose YAML 编辑器
// 支持语法高亮、行号显示、实时验证反馈、暗色/亮色主题跟随、Ctrl+S 保存
// Requirements: 1.2, 2.5
//
// 注意：CodeMirror 模块在此 'use client' 组件中静态导入。
// 编辑器实例的创建在 useEffect 中进行，确保只在客户端执行。
// 如果在 SSR 环境中遇到问题，可使用 next/dynamic 包装此组件：
//   const ComposeEditor = dynamic(() => import('./ComposeEditor'), { ssr: false });

import {
  useState,
  useEffect,
  useRef,
  useCallback,
  useMemo,
  memo,
} from 'react';
import { useTranslations } from 'next-intl';
import { motion, AnimatePresence } from 'framer-motion';
import {
  Save,
  CheckCircle2,
  XCircle,
  Loader2,
  AlertTriangle,
  FileWarning,
  Container,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import {
  Tooltip,
  TooltipContent,
  TooltipProvider,
  TooltipTrigger,
} from '@/components/ui/tooltip';
import { toast } from 'sonner';
import { cn } from '@/lib/utils';
import { useComposeStore } from '@/stores/useComposeStore';
import { useThemeStore } from '@/stores/themeStore';
import { useUpdateComposeProject, useValidateComposeFile } from '@/hooks/useCompose';
import type {
  ComposeValidationResult,
  ComposeValidationError,
  ComposeServicePreview,
} from '@/types/compose';

// ============================================
// CodeMirror 核心模块
// 在 'use client' 组件中静态导入，编辑器实例在 useEffect 中创建
// ============================================

import { EditorView, keymap, lineNumbers, highlightActiveLine, highlightActiveLineGutter } from '@codemirror/view';
import { EditorState, Compartment } from '@codemirror/state';
import { yaml } from '@codemirror/lang-yaml';
import { oneDark } from '@codemirror/theme-one-dark';
import {
  syntaxHighlighting,
  defaultHighlightStyle,
  bracketMatching,
  foldGutter,
  foldKeymap,
  indentOnInput,
} from '@codemirror/language';
import {
  defaultKeymap,
  history,
  historyKeymap,
  indentWithTab,
} from '@codemirror/commands';
import {
  highlightSelectionMatches,
  searchKeymap,
} from '@codemirror/search';
import { closeBrackets, closeBracketsKeymap } from '@codemirror/autocomplete';

// ============================================
// 常量定义
// ============================================

/** 验证防抖延迟（毫秒） */
const VALIDATION_DEBOUNCE_MS = 500;

/** 动画配置 */
const FADE_ANIMATION = {
  initial: { opacity: 0, y: 4 },
  animate: { opacity: 1, y: 0 },
  exit: { opacity: 0, y: -4 },
  transition: { duration: 0.2 },
} as const;

// ============================================
// CodeMirror 亮色主题定义
// ============================================

/** 自定义亮色主题（与项目 UI 风格一致） */
const lightTheme = EditorView.theme({
  '&': {
    backgroundColor: 'hsl(var(--background))',
    color: 'hsl(var(--foreground))',
  },
  '.cm-content': {
    caretColor: 'hsl(var(--foreground))',
    fontFamily: 'ui-monospace, SFMono-Regular, "SF Mono", Menlo, Consolas, "Liberation Mono", monospace',
    fontSize: '13px',
    lineHeight: '1.6',
  },
  '.cm-cursor, .cm-dropCursor': {
    borderLeftColor: 'hsl(var(--foreground))',
  },
  '.cm-selectionBackground, .cm-content ::selection': {
    backgroundColor: 'hsl(var(--accent))',
  },
  '.cm-activeLine': {
    backgroundColor: 'hsl(var(--muted) / 0.5)',
  },
  '.cm-activeLineGutter': {
    backgroundColor: 'hsl(var(--muted) / 0.5)',
  },
  '.cm-gutters': {
    backgroundColor: 'hsl(var(--muted) / 0.3)',
    color: 'hsl(var(--muted-foreground))',
    borderRight: '1px solid hsl(var(--border))',
  },
  '.cm-lineNumbers .cm-gutterElement': {
    padding: '0 8px 0 16px',
    minWidth: '40px',
  },
  '.cm-foldGutter .cm-gutterElement': {
    padding: '0 4px',
  },
  '&.cm-focused .cm-selectionBackground, ::selection': {
    backgroundColor: 'hsl(var(--accent))',
  },
  '&.cm-focused': {
    outline: 'none',
  },
}, { dark: false });

// ============================================
// 子组件：验证状态指示器
// ============================================

interface ValidationStatusProps {
  /** 是否正在验证 */
  isValidating: boolean;
  /** 验证结果 */
  validationResult: ComposeValidationResult | null;
}

/** 验证状态指示器（编辑器工具栏右侧） */
const ValidationStatus = memo(function ValidationStatus({
  isValidating,
  validationResult,
}: ValidationStatusProps) {
  const t = useTranslations('docker');
  if (isValidating) {
    return (
      <div className="flex items-center gap-1.5 text-muted-foreground">
        <Loader2 className="h-3.5 w-3.5 animate-spin" />
        <span className="text-xs">{t('composeEditor.validating')}</span>
      </div>
    );
  }

  if (!validationResult) {
    return null;
  }

  if (validationResult.isValid) {
    return (
      <div className="flex items-center gap-1.5 text-green-600 dark:text-green-400">
        <CheckCircle2 className="h-3.5 w-3.5" />
        <span className="text-xs">{t('composeEditor.valid')}</span>
      </div>
    );
  }

  return (
    <div className="flex items-center gap-1.5 text-destructive">
      <XCircle className="h-3.5 w-3.5" />
      <span className="text-xs">
        {validationResult.errors.length} 个错误
      </span>
    </div>
  );
});

// ============================================
// 子组件：验证错误列表
// ============================================

interface ValidationErrorListProps {
  /** 验证错误列表 */
  errors: ComposeValidationError[];
  /** 点击错误跳转到对应行 */
  onErrorClick?: (line: number) => void;
}

/** 验证错误列表面板 */
const ValidationErrorList = memo(function ValidationErrorList({
  errors,
  onErrorClick,
}: ValidationErrorListProps) {
  if (errors.length === 0) return null;

  return (
    <motion.div {...FADE_ANIMATION} className="border-t border-destructive/20">
      <div className="flex items-center gap-2 px-4 py-2 bg-destructive/5">
        <FileWarning className="h-4 w-4 text-destructive shrink-0" />
        <span className="text-sm font-medium text-destructive">
          验证错误 ({errors.length})
        </span>
      </div>
      <div className="max-h-[160px] overflow-y-auto">
        {errors.map((error, index) => (
          <button
            key={`${error.line}-${index}`}
            type="button"
            className={cn(
              'w-full flex items-start gap-3 px-4 py-2 text-left',
              'hover:bg-destructive/5 transition-colors',
              'border-b border-border/50 last:border-b-0',
            )}
            onClick={() => onErrorClick?.(error.line)}
          >
            <Badge
              variant="outline"
              className="shrink-0 text-xs font-mono text-destructive border-destructive/30 mt-0.5"
            >
              行 {error.line}
            </Badge>
            <span className="text-sm text-muted-foreground leading-relaxed">
              {error.message}
            </span>
          </button>
        ))}
      </div>
    </motion.div>
  );
});

// ============================================
// 子组件：服务预览摘要
// ============================================

interface ServicePreviewSummaryProps {
  /** 服务预览列表 */
  services: ComposeServicePreview[];
}

/** 验证通过后的服务预览摘要 */
const ServicePreviewSummary = memo(function ServicePreviewSummary({
  services,
}: ServicePreviewSummaryProps) {
  const t = useTranslations('docker');

  if (services.length === 0) return null;

  return (
    <motion.div {...FADE_ANIMATION} className="border-t border-green-500/20">
      <div className="flex items-center gap-2 px-4 py-2 bg-green-500/5">
        <CheckCircle2 className="h-4 w-4 text-green-600 dark:text-green-400 shrink-0" />
        <span className="text-sm font-medium text-green-700 dark:text-green-400">
          {t('composeEditor.valid')} · {services.length} 个服务
        </span>
      </div>
      <div className="px-4 py-2 flex flex-wrap gap-2">
        {services.map((service) => (
          <TooltipProvider key={service.name} delayDuration={200}>
            <Tooltip>
              <TooltipTrigger asChild>
                <div className="flex items-center gap-1.5 px-2.5 py-1 rounded-md bg-muted/50 border border-border/50">
                  <Container className="h-3 w-3 text-muted-foreground" />
                  <span className="text-xs font-medium">{service.name}</span>
                  {service.image && (
                    <span className="text-xs text-muted-foreground">
                      ({service.image})
                    </span>
                  )}
                </div>
              </TooltipTrigger>
              <TooltipContent side="bottom" className="max-w-xs">
                <div className="space-y-1 text-xs">
                  <div><span className="font-medium">{t('composeEditor.image')}:</span> {service.image || '未指定'}</div>
                  {service.ports.length > 0 && (
                    <div><span className="font-medium">{t('composeEditor.ports')}:</span> {service.ports.join(', ')}</div>
                  )}
                  {service.volumes.length > 0 && (
                    <div><span className="font-medium">{t('composeEditor.volumes')}:</span> {service.volumes.join(', ')}</div>
                  )}
                  {service.dependsOn.length > 0 && (
                    <div><span className="font-medium">{t('composeEditor.dependsOn')}:</span> {service.dependsOn.join(', ')}</div>
                  )}
                </div>
              </TooltipContent>
            </Tooltip>
          </TooltipProvider>
        ))}
      </div>
    </motion.div>
  );
});

// ============================================
// 主组件 Props 接口
// ============================================

export interface ComposeEditorProps {
  /** 项目 ID（用于保存和验证） */
  projectId?: string;
  /** 初始内容（可选，不传则从 store 读取） */
  initialContent?: string;
  /** 是否只读模式 */
  readOnly?: boolean;
  /** 编辑器最小高度（CSS 值），默认 '300px' */
  minHeight?: string;
  /** 编辑器最大高度（CSS 值），默认 '600px' */
  maxHeight?: string;
  /** 内容变化回调（可选，用于外部控制） */
  onChange?: (content: string) => void;
  /** t('composeEditor.saveSuccess')回调 */
  onSaveSuccess?: () => void;
  /** 自定义类名 */
  className?: string;
}

// ============================================
// 主组件：ComposeEditor
// ============================================

/**
 * Docker Compose YAML 编辑器组件
 *
 * 功能：
 * - 基于 CodeMirror 6 的 YAML 语法高亮编辑器
 * - 行号显示、代码折叠、括号匹配
 * - 暗色/亮色主题自动跟随系统设置
 * - 编辑器内容变化时 debounce 500ms 调用验证 API
 * - 验证结果实时显示（通过/错误列表/服务预览）
 * - 与 Zustand store 集成（editorContent / hasUnsavedChanges）
 * - Ctrl+S / Cmd+S 快捷键保存
 * - 保存按钮 + 未保存修改提示
 *
 * Requirements: 1.2, 2.5
 */
export function ComposeEditor({
  projectId,
  initialContent,
  readOnly = false,
  minHeight = '300px',
  maxHeight = '600px',
  onChange,
  onSaveSuccess,
  className,
}: ComposeEditorProps) {
  const t = useTranslations('docker');
  // ---- Store 状态 ----
  const editorContent = useComposeStore((s) => s.editorContent);
  const setEditorContent = useComposeStore((s) => s.setEditorContent);
  const hasUnsavedChanges = useComposeStore((s) => s.hasUnsavedChanges);
  const markAsSaved = useComposeStore((s) => s.markAsSaved);
  const resolvedColorMode = useThemeStore((s) => s.resolvedColorMode);

  // ---- 本地状态 ----
  const [validationResult, setValidationResult] = useState<ComposeValidationResult | null>(null);
  const [isValidating, setIsValidating] = useState(false);
  const [isSaving, setIsSaving] = useState(false);

  // ---- Refs ----
  const editorContainerRef = useRef<HTMLDivElement>(null);
  const editorViewRef = useRef<EditorView | null>(null);
  const themeCompartmentRef = useRef<Compartment>(new Compartment());
  const readOnlyCompartmentRef = useRef<Compartment>(new Compartment());
  const validationTimerRef = useRef<ReturnType<typeof setTimeout> | null>(null);
  /** 标记是否由程序内部更新（避免循环更新） */
  const isInternalUpdateRef = useRef(false);

  // ---- Mutations ----
  const updateProjectMutation = useUpdateComposeProject();
  const validateMutation = useValidateComposeFile();

  // ---- 获取当前主题扩展 ----
  const getThemeExtension = useCallback((isDark: boolean) => {
    return isDark ? oneDark : lightTheme;
  }, []);

  // ---- 验证逻辑（debounce） ----
  const triggerValidation = useCallback(() => {
    // 清除之前的定时器
    if (validationTimerRef.current) {
      clearTimeout(validationTimerRef.current);
    }

    // 没有项目 ID 时无法调用验证 API
    if (!projectId) return;

    validationTimerRef.current = setTimeout(async () => {
      setIsValidating(true);
      try {
        const result = await validateMutation.mutateAsync(projectId);
        setValidationResult(result);
      } catch {
        // 验证 API 调用失败时不显示错误（可能是网络问题）
        // 保留上一次的验证结果
      } finally {
        setIsValidating(false);
      }
    }, VALIDATION_DEBOUNCE_MS);
  }, [projectId, validateMutation]);

  // ---- 保存逻辑 ----
  const handleSave = useCallback(async () => {
    if (!projectId || isSaving || !hasUnsavedChanges) return;

    setIsSaving(true);
    try {
      await updateProjectMutation.mutateAsync({
        id: projectId,
        request: { composeContent: editorContent },
      });
      markAsSaved();
      toast.success(t('composeEditor.saveSuccess'), {
        description: t('composeEditor.savedDesc'),
      });
      onSaveSuccess?.();

      // 保存后触发验证
      triggerValidation();
    } catch (err) {
      toast.error(t('composeEditor.saveFailed'), {
        description: err instanceof Error ? err.message : t('composeEditor.saveFailedDesc'),
      });
    } finally {
      setIsSaving(false);
    }
  }, [
    projectId,
    isSaving,
    hasUnsavedChanges,
    editorContent,
    updateProjectMutation,
    markAsSaved,
    onSaveSuccess,
    triggerValidation,
    t,
  ]);

  // ---- 点击错误跳转到对应行 ----
  const handleErrorClick = useCallback((line: number) => {
    const view = editorViewRef.current;
    if (!view) return;

    // 确保行号在有效范围内
    const lineCount = view.state.doc.lines;
    const targetLine = Math.min(Math.max(1, line), lineCount);
    const lineInfo = view.state.doc.line(targetLine);

    // 滚动到目标行并选中
    view.dispatch({
      selection: { anchor: lineInfo.from },
      scrollIntoView: true,
    });
    view.focus();
  }, []);

  // ---- 初始化 CodeMirror 编辑器 ----
  useEffect(() => {
    if (!editorContainerRef.current) return;

    // 如果编辑器已存在，不重复创建
    if (editorViewRef.current) return;

    const isDark = resolvedColorMode === 'dark';
    const themeCompartment = themeCompartmentRef.current;
    const readOnlyCompartment = readOnlyCompartmentRef.current;

    // 确定初始内容：优先使用 initialContent，其次使用 store 中的 editorContent
    const content = initialContent ?? editorContent;

    const state = EditorState.create({
      doc: content,
      extensions: [
        // 行号
        lineNumbers(),
        // 活动行高亮
        highlightActiveLine(),
        highlightActiveLineGutter(),
        // 代码折叠
        foldGutter(),
        // 历史记录（撤销/重做）
        history(),
        // 括号匹配
        bracketMatching(),
        // 自动关闭括号
        closeBrackets(),
        // 缩进输入
        indentOnInput(),
        // 语法高亮
        syntaxHighlighting(defaultHighlightStyle, { fallback: true }),
        // 选中文本高亮
        highlightSelectionMatches(),
        // YAML 语言支持
        yaml(),
        // 主题（通过 Compartment 支持动态切换）
        themeCompartment.of(getThemeExtension(isDark)),
        // 只读模式（通过 Compartment 支持动态切换）
        readOnlyCompartment.of(EditorState.readOnly.of(readOnly)),
        // 快捷键
        keymap.of([
          ...defaultKeymap,
          ...historyKeymap,
          ...foldKeymap,
          ...searchKeymap,
          ...closeBracketsKeymap,
          indentWithTab,
        ]),
        // Tab 大小设置为 2（YAML 标准缩进）
        EditorState.tabSize.of(2),
        // 内容变化监听
        EditorView.updateListener.of((update) => {
          if (update.docChanged && !isInternalUpdateRef.current) {
            const newContent = update.state.doc.toString();
            setEditorContent(newContent);
            onChange?.(newContent);
          }
        }),
        // 编辑器样式：高度自适应
        EditorView.theme({
          '&': {
            minHeight,
            maxHeight,
          },
          '.cm-scroller': {
            overflow: 'auto',
            minHeight,
            maxHeight,
          },
        }),
      ],
    });

    const view = new EditorView({
      state,
      parent: editorContainerRef.current,
    });

    editorViewRef.current = view;

    // 清理函数
    return () => {
      view.destroy();
      editorViewRef.current = null;
    };
    // 仅在挂载时初始化一次
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // ---- 主题切换响应 ----
  useEffect(() => {
    const view = editorViewRef.current;
    if (!view) return;

    const isDark = resolvedColorMode === 'dark';
    view.dispatch({
      effects: themeCompartmentRef.current.reconfigure(getThemeExtension(isDark)),
    });
  }, [resolvedColorMode, getThemeExtension]);

  // ---- 只读模式切换响应 ----
  useEffect(() => {
    const view = editorViewRef.current;
    if (!view) return;

    view.dispatch({
      effects: readOnlyCompartmentRef.current.reconfigure(
        EditorState.readOnly.of(readOnly),
      ),
    });
  }, [readOnly]);

  // ---- 外部内容同步（当 store 中的 editorContent 被外部更新时） ----
  useEffect(() => {
    const view = editorViewRef.current;
    if (!view) return;

    const currentContent = view.state.doc.toString();
    if (currentContent !== editorContent) {
      isInternalUpdateRef.current = true;
      view.dispatch({
        changes: {
          from: 0,
          to: currentContent.length,
          insert: editorContent,
        },
      });
      isInternalUpdateRef.current = false;
    }
  }, [editorContent]);

  // ---- Ctrl+S / Cmd+S 快捷键绑定 ----
  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if ((e.ctrlKey || e.metaKey) && e.key === 's') {
        e.preventDefault();
        handleSave();
      }
    };

    document.addEventListener('keydown', handleKeyDown);
    return () => document.removeEventListener('keydown', handleKeyDown);
  }, [handleSave]);

  // ---- 初始验证（挂载时触发一次） ----
  useEffect(() => {
    if (projectId) {
      triggerValidation();
    }
    // 仅在挂载时和 projectId 变化时触发
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [projectId]);

  // ---- 清理验证定时器 ----
  useEffect(() => {
    return () => {
      if (validationTimerRef.current) {
        clearTimeout(validationTimerRef.current);
      }
    };
  }, []);

  // ---- 计算验证面板内容 ----
  const validationErrors = useMemo(
    () => validationResult?.errors ?? [],
    [validationResult],
  );

  const servicePreviews = useMemo(
    () => validationResult?.servicePreviews ?? [],
    [validationResult],
  );

  const showErrors = !isValidating && validationErrors.length > 0;
  const showPreviews = !isValidating && validationResult?.isValid && servicePreviews.length > 0;

  // ---- 渲染 ----
  return (
    <div className={cn('flex flex-col rounded-lg border overflow-hidden', className)}>
      {/* 工具栏 */}
      <div className="flex items-center justify-between px-4 py-2 bg-muted/30 border-b">
        <div className="flex items-center gap-3">
          <span className="text-sm font-medium text-muted-foreground">
            docker-compose.yml
          </span>
          <AnimatePresence mode="wait">
            {hasUnsavedChanges && (
              <motion.div
                initial={{ opacity: 0, scale: 0.9 }}
                animate={{ opacity: 1, scale: 1 }}
                exit={{ opacity: 0, scale: 0.9 }}
                transition={{ duration: 0.15 }}
              >
                <Badge
                  variant="outline"
                  className="text-xs text-yellow-600 dark:text-yellow-400 border-yellow-500/30 bg-yellow-500/5"
                >
                  <AlertTriangle className="h-3 w-3 mr-1" />
                  未保存
                </Badge>
              </motion.div>
            )}
          </AnimatePresence>
        </div>

        <div className="flex items-center gap-3">
          {/* 验证状态指示器 */}
          <ValidationStatus
            isValidating={isValidating}
            validationResult={validationResult}
          />

          {/* 保存按钮 */}
          {projectId && !readOnly && (
            <TooltipProvider delayDuration={300}>
              <Tooltip>
                <TooltipTrigger asChild>
                  <Button
                    variant="ghost"
                    size="sm"
                    className="h-7 px-2.5 gap-1.5"
                    onClick={handleSave}
                    disabled={isSaving || !hasUnsavedChanges}
                  >
                    {isSaving ? (
                      <Loader2 className="h-3.5 w-3.5 animate-spin" />
                    ) : (
                      <Save className="h-3.5 w-3.5" />
                    )}
                    <span className="text-xs">{t('composeEditor.save')}</span>
                  </Button>
                </TooltipTrigger>
                <TooltipContent>
                  {hasUnsavedChanges
                    ? t('composeEditor.saveChanges')
                    : t('composeEditor.noChanges')}
                </TooltipContent>
              </Tooltip>
            </TooltipProvider>
          )}
        </div>
      </div>

      {/* CodeMirror 编辑器容器 */}
      <div
        ref={editorContainerRef}
        className="flex-1 overflow-hidden"
        data-testid="compose-editor-container"
      />

      {/* 验证结果面板 */}
      <AnimatePresence mode="wait">
        {showErrors && (
          <ValidationErrorList
            key="errors"
            errors={validationErrors}
            onErrorClick={handleErrorClick}
          />
        )}
        {showPreviews && (
          <ServicePreviewSummary
            key="previews"
            services={servicePreviews}
          />
        )}
      </AnimatePresence>
    </div>
  );
}
