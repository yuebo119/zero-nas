'use client';

/**
 * ComposeTemplateDeployDialog 组件
 *
 * 模板部署对话框，用于从 Compose 模板一键部署应用。
 * 包含三个功能区域：
 * 1. 参数配置表单 - 根据模板参数定义动态生成表单字段
 * 2. Compose 文件预览 - 实时替换占位符并预览生成的 Compose 文件
 * 3. 一键部署 - 调用 useDeployFromTemplate 执行部署
 *
 * 支持 4 种参数类型：text、password、number、port
 * 使用 Tabs 组织参数配置和文件预览两个面板
 *
 * Requirements: 6.3, 6.4
 */

import { useState, useCallback, useMemo, useEffect } from 'react';
import { motion, AnimatePresence } from 'framer-motion';
import {
  Rocket,
  Eye,
  EyeOff,
  Settings2,
  FileCode2,
  Loader2,
  AlertCircle,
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
import { Label } from '@/components/ui/label';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { Badge } from '@/components/ui/badge';
import { toast } from 'sonner';
import { cn } from '@/lib/utils';
import { useDeployFromTemplate } from '@/hooks/useComposeTemplates';
import type { ComposeTemplate, TemplateParameter } from '@/types/compose';

// ============================================
// 类型定义
// ============================================

/** 组件 Props */
export interface ComposeTemplateDeployDialogProps {
  /** 要部署的模板，null 时对话框关闭 */
  template: ComposeTemplate | null;
  /** 关闭对话框回调 */
  onClose: () => void;
  /** 部署成功回调 */
  onSuccess?: () => void;
}

/** 表单验证错误映射 */
interface FormErrors {
  [key: string]: string | undefined;
}

// ============================================
// 常量定义
// ============================================

/** 端口号有效范围 */
const PORT_MIN = 0;
const PORT_MAX = 65535;

/** 占位符正则表达式：匹配 ${PARAM_NAME} 格式 */
const PLACEHOLDER_REGEX = /\$\{([^}]+)\}/g;

/** 淡入动画配置 */
const FADE_IN = {
  initial: { opacity: 0, y: 6 },
  animate: { opacity: 1, y: 0 },
  exit: { opacity: 0, y: -6 },
  transition: { duration: 0.2, ease: 'easeOut' },
} as const;

// ============================================
// 辅助函数
// ============================================

/**
 * 将模板 composeContent 中的占位符替换为用户输入的参数值
 * 占位符格式：${PARAM_NAME}
 *
 * @param content - 模板 Compose 文件内容
 * @param parameters - 模板参数定义列表
 * @param values - 用户输入的参数值映射
 * @returns 替换后的 Compose 文件内容
 */
export function replaceTemplatePlaceholders(
  content: string,
  parameters: TemplateParameter[],
  values: Record<string, string>,
): string {
  return content.replace(PLACEHOLDER_REGEX, (match, paramName: string) => {
    // 优先使用用户输入的值，其次使用参数默认值，最后保留原始占位符
    if (paramName in values && values[paramName] !== '') {
      return values[paramName];
    }
    const param = parameters.find((p) => p.name === paramName);
    if (param && param.defaultValue) {
      return param.defaultValue;
    }
    return match;
  });
}

/**
 * 验证项目名称
 * @param name - 项目名称
 * @returns 错误信息，无错误返回 undefined
 */
function validateProjectName(name: string): string | undefined {
  if (!name.trim()) {
    return '项目名称不能为空';
  }
  return undefined;
}

/**
 * 验证端口号
 * @param value - 端口值字符串
 * @returns 错误信息，无错误返回 undefined
 */
function validatePort(value: string): string | undefined {
  if (!value.trim()) {
    return undefined; // 空值不强制验证（使用默认值）
  }
  const num = Number(value);
  if (isNaN(num) || !Number.isInteger(num)) {
    return '请输入有效的整数';
  }
  if (num < PORT_MIN || num > PORT_MAX) {
    return `端口范围必须在 ${PORT_MIN}-${PORT_MAX} 之间`;
  }
  return undefined;
}

/**
 * 验证数字类型参数
 * @param value - 数字值字符串
 * @returns 错误信息，无错误返回 undefined
 */
function validateNumber(value: string): string | undefined {
  if (!value.trim()) {
    return undefined;
  }
  const num = Number(value);
  if (isNaN(num)) {
    return '请输入有效的数字';
  }
  return undefined;
}

// ============================================
// 子组件：参数表单字段
// ============================================

interface ParameterFieldProps {
  /** 参数定义 */
  parameter: TemplateParameter;
  /** 当前值 */
  value: string;
  /** 值变更回调 */
  onChange: (name: string, value: string) => void;
  /** 验证错误信息 */
  error?: string;
}

/** 单个参数表单字段 */
function ParameterField({ parameter, value, onChange, error }: ParameterFieldProps) {
  // 密码字段的显示/隐藏状态
  const [showPassword, setShowPassword] = useState(false);

  /** 获取输入框类型 */
  const inputType = useMemo(() => {
    switch (parameter.type) {
      case 'password':
        return showPassword ? 'text' : 'password';
      case 'number':
      case 'port':
        return 'number';
      default:
        return 'text';
    }
  }, [parameter.type, showPassword]);

  /** 获取输入框的额外属性 */
  const inputProps = useMemo(() => {
    if (parameter.type === 'port') {
      return { min: PORT_MIN, max: PORT_MAX, step: 1 };
    }
    if (parameter.type === 'number') {
      return { step: 1 };
    }
    return {};
  }, [parameter.type]);

  return (
    <div className="space-y-2">
      {/* 标签和类型标识 */}
      <div className="flex items-center justify-between">
        <Label htmlFor={`param-${parameter.name}`} className="text-sm font-medium">
          {parameter.label}
        </Label>
        <Badge variant="outline" className="text-[10px] px-1.5 py-0 h-5">
          {parameter.type}
        </Badge>
      </div>

      {/* 描述 */}
      {parameter.description && (
        <p className="text-xs text-muted-foreground">{parameter.description}</p>
      )}

      {/* 输入框 */}
      <div className="relative">
        <Input
          id={`param-${parameter.name}`}
          type={inputType}
          value={value}
          onChange={(e) => onChange(parameter.name, e.target.value)}
          placeholder={parameter.defaultValue || `请输入${parameter.label}`}
          className={cn(
            parameter.type === 'password' && 'pr-10',
            error && 'border-destructive focus-visible:ring-destructive',
          )}
          {...inputProps}
        />

        {/* 密码显示/隐藏切换按钮 */}
        {parameter.type === 'password' && (
          <Button
            type="button"
            variant="ghost"
            size="sm"
            className="absolute right-0 top-0 h-full px-3 hover:bg-transparent"
            onClick={() => setShowPassword(!showPassword)}
            tabIndex={-1}
          >
            {showPassword ? (
              <EyeOff className="h-4 w-4 text-muted-foreground" />
            ) : (
              <Eye className="h-4 w-4 text-muted-foreground" />
            )}
          </Button>
        )}
      </div>

      {/* 错误信息 */}
      {error && (
        <motion.p
          initial={{ opacity: 0, height: 0 }}
          animate={{ opacity: 1, height: 'auto' }}
          className="text-xs text-destructive flex items-center gap-1"
        >
          <AlertCircle className="h-3 w-3 shrink-0" />
          {error}
        </motion.p>
      )}
    </div>
  );
}

// ============================================
// 子组件：Compose 文件预览
// ============================================

interface ComposePreviewProps {
  /** 预览内容 */
  content: string;
}

/** Compose 文件预览面板 */
function ComposePreview({ content }: ComposePreviewProps) {
  return (
    <div className="relative rounded-lg border bg-muted/30 overflow-hidden">
      {/* 文件类型标识 */}
      <div className="flex items-center justify-between px-3 py-2 border-b bg-muted/50">
        <div className="flex items-center gap-2">
          <FileCode2 className="h-3.5 w-3.5 text-muted-foreground" />
          <span className="text-xs font-medium text-muted-foreground">
            docker-compose.yml
          </span>
        </div>
        <Badge variant="outline" className="text-[10px] px-1.5 py-0 h-5">
          预览
        </Badge>
      </div>

      {/* 预览内容 */}
      <pre className="p-4 text-xs font-mono leading-relaxed overflow-auto max-h-[320px] whitespace-pre-wrap break-all">
        <code>{content}</code>
      </pre>
    </div>
  );
}

// ============================================
// 主组件：ComposeTemplateDeployDialog
// ============================================

/**
 * Compose 模板部署对话框
 *
 * 功能：
 * - 根据模板参数定义动态生成配置表单
 * - 支持 4 种参数类型：text、password、number、port
 * - 实时预览生成的 Compose 文件（参数变化时自动更新）
 * - 表单验证：项目名称必填，端口范围 0-65535
 * - 一键部署：调用 useDeployFromTemplate mutation
 * - 部署成功后调用 onSuccess 回调并关闭对话框
 * - 部署失败显示错误提示
 *
 * Requirements: 6.3, 6.4
 */
export function ComposeTemplateDeployDialog({
  template,
  onClose,
  onSuccess,
}: ComposeTemplateDeployDialogProps) {
  // ---- 状态管理 ----

  /** 项目名称 */
  const [projectName, setProjectName] = useState('');

  /** 参数值映射（参数名 -> 用户输入值） */
  const [paramValues, setParamValues] = useState<Record<string, string>>({});

  /** 表单验证错误 */
  const [errors, setErrors] = useState<FormErrors>({});

  /** 当前激活的 Tab */
  const [activeTab, setActiveTab] = useState('params');

  // ---- API Hook ----
  const deployMutation = useDeployFromTemplate();

  // ---- 对话框打开/关闭控制 ----
  const isOpen = template !== null;

  // ---- 初始化参数默认值 ----
  useEffect(() => {
    if (template) {
      // 使用模板名称作为默认项目名称
      setProjectName(template.name.toLowerCase().replace(/\s+/g, '-'));

      // 初始化参数默认值
      const defaults: Record<string, string> = {};
      template.parameters.forEach((param) => {
        defaults[param.name] = param.defaultValue || '';
      });
      setParamValues(defaults);

      // 清除错误和重置 Tab
      setErrors({});
      setActiveTab('params');
    }
  }, [template]);

  // ---- 参数值变更处理 ----
  const handleParamChange = useCallback(
    (name: string, value: string) => {
      setParamValues((prev) => ({ ...prev, [name]: value }));

      // 实时清除该字段的错误
      if (errors[name]) {
        setErrors((prev) => {
          const next = { ...prev };
          delete next[name];
          return next;
        });
      }
    },
    [errors],
  );

  // ---- 项目名称变更处理 ----
  const handleProjectNameChange = useCallback(
    (value: string) => {
      setProjectName(value);

      // 实时清除项目名称错误
      if (errors.projectName) {
        setErrors((prev) => {
          const next = { ...prev };
          delete next.projectName;
          return next;
        });
      }
    },
    [errors],
  );

  // ---- 表单验证 ----
  const validateForm = useCallback((): boolean => {
    if (!template) return false;

    const newErrors: FormErrors = {};

    // 验证项目名称
    const nameError = validateProjectName(projectName);
    if (nameError) {
      newErrors.projectName = nameError;
    }

    // 验证各参数
    template.parameters.forEach((param) => {
      const value = paramValues[param.name] || '';

      if (param.type === 'port') {
        const portError = validatePort(value);
        if (portError) {
          newErrors[param.name] = portError;
        }
      } else if (param.type === 'number') {
        const numError = validateNumber(value);
        if (numError) {
          newErrors[param.name] = numError;
        }
      }
    });

    setErrors(newErrors);
    return Object.keys(newErrors).length === 0;
  }, [template, projectName, paramValues]);

  // ---- 部署处理 ----
  const handleDeploy = useCallback(async () => {
    if (!template) return;

    // 执行表单验证
    if (!validateForm()) {
      // 如果有错误，切换到参数配置 Tab
      setActiveTab('params');
      return;
    }

    try {
      await deployMutation.mutateAsync({
        templateId: template.id,
        request: {
          projectName: projectName.trim(),
          parameters: paramValues,
        },
      });

      // 部署成功
      toast.success(`模板 "${template.name}" 部署成功`, {
        description: `项目 "${projectName.trim()}" 已创建`,
      });

      onSuccess?.();
      onClose();
    } catch (error) {
      // 部署失败
      const message =
        error instanceof Error ? error.message : '部署请求失败，请检查网络连接';
      toast.error('部署失败', { description: message });
    }
  }, [template, validateForm, deployMutation, projectName, paramValues, onSuccess, onClose]);

  // ---- 预览内容计算 ----
  const previewContent = useMemo(() => {
    if (!template) return '';
    return replaceTemplatePlaceholders(
      template.composeContent,
      template.parameters,
      paramValues,
    );
  }, [template, paramValues]);

  // ---- 对话框关闭处理 ----
  const handleOpenChange = useCallback(
    (open: boolean) => {
      if (!open) {
        // 部署中不允许关闭
        if (deployMutation.isPending) return;
        onClose();
      }
    },
    [deployMutation.isPending, onClose],
  );

  // ---- 渲染 ----

  return (
    <Dialog open={isOpen} onOpenChange={handleOpenChange}>
      <DialogContent
        className="sm:max-w-[600px] max-h-[85vh] flex flex-col"
        onPointerDownOutside={(e) => {
          // 部署中阻止点击遮罩关闭
          if (deployMutation.isPending) {
            e.preventDefault();
          }
        }}
        onEscapeKeyDown={(e) => {
          // 部署中阻止 ESC 关闭
          if (deployMutation.isPending) {
            e.preventDefault();
          }
        }}
      >
        {/* 对话框头部 */}
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <Rocket className="h-5 w-5 text-primary" />
            从模板部署
          </DialogTitle>
          <DialogDescription>
            {template
              ? `配置 "${template.name}" 模板参数，预览生成的 Compose 文件后一键部署。`
              : '选择模板并配置参数进行部署。'}
          </DialogDescription>
        </DialogHeader>

        {/* 对话框内容 */}
        {template && (
          <div className="flex-1 overflow-hidden">
            <Tabs value={activeTab} onValueChange={setActiveTab} className="h-full">
              {/* Tab 切换栏 */}
              <TabsList className="w-full">
                <TabsTrigger value="params" className="flex-1 gap-1.5">
                  <Settings2 className="h-3.5 w-3.5" />
                  参数配置
                </TabsTrigger>
                <TabsTrigger value="preview" className="flex-1 gap-1.5">
                  <FileCode2 className="h-3.5 w-3.5" />
                  文件预览
                </TabsTrigger>
              </TabsList>

              {/* 参数配置面板 */}
              <TabsContent value="params" className="mt-4 overflow-y-auto max-h-[400px] pr-1">
                <AnimatePresence mode="wait">
                  <motion.div {...FADE_IN} key="params-content" className="space-y-5">
                    {/* 项目名称（必填） */}
                    <div className="space-y-2">
                      <div className="flex items-center justify-between">
                        <Label htmlFor="project-name" className="text-sm font-medium">
                          项目名称 <span className="text-destructive">*</span>
                        </Label>
                      </div>
                      <p className="text-xs text-muted-foreground">
                        部署后的 Compose 项目名称
                      </p>
                      <Input
                        id="project-name"
                        value={projectName}
                        onChange={(e) => handleProjectNameChange(e.target.value)}
                        placeholder="请输入项目名称"
                        className={cn(
                          errors.projectName && 'border-destructive focus-visible:ring-destructive',
                        )}
                      />
                      {errors.projectName && (
                        <motion.p
                          initial={{ opacity: 0, height: 0 }}
                          animate={{ opacity: 1, height: 'auto' }}
                          className="text-xs text-destructive flex items-center gap-1"
                        >
                          <AlertCircle className="h-3 w-3 shrink-0" />
                          {errors.projectName}
                        </motion.p>
                      )}
                    </div>

                    {/* 分隔线 */}
                    {template.parameters.length > 0 && (
                      <div className="border-t pt-4">
                        <h4 className="text-sm font-medium text-muted-foreground mb-4">
                          模板参数
                          <Badge variant="secondary" className="ml-2 text-xs">
                            {template.parameters.length} 个
                          </Badge>
                        </h4>

                        {/* 动态参数字段 */}
                        <div className="space-y-4">
                          {template.parameters.map((param) => (
                            <ParameterField
                              key={param.name}
                              parameter={param}
                              value={paramValues[param.name] || ''}
                              onChange={handleParamChange}
                              error={errors[param.name]}
                            />
                          ))}
                        </div>
                      </div>
                    )}
                  </motion.div>
                </AnimatePresence>
              </TabsContent>

              {/* 文件预览面板 */}
              <TabsContent value="preview" className="mt-4 overflow-y-auto max-h-[400px]">
                <AnimatePresence mode="wait">
                  <motion.div {...FADE_IN} key="preview-content">
                    <ComposePreview content={previewContent} />
                  </motion.div>
                </AnimatePresence>
              </TabsContent>
            </Tabs>
          </div>
        )}

        {/* 对话框底部按钮 */}
        <DialogFooter>
          <Button
            variant="outline"
            onClick={onClose}
            disabled={deployMutation.isPending}
          >
            取消
          </Button>
          <Button
            onClick={handleDeploy}
            disabled={deployMutation.isPending}
            className="gap-1.5"
          >
            {deployMutation.isPending ? (
              <span className="flex items-center gap-1.5">
                <Loader2 className="h-4 w-4 animate-spin" />
                部署中...
              </span>
            ) : (
              <span className="flex items-center gap-1.5">
                <Rocket className="h-4 w-4" />
                一键部署
              </span>
            )}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
