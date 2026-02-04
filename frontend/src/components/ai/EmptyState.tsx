'use client';

import { motion } from 'framer-motion';
import { 
  ImageOff, Users, Download, SearchX, 
  Upload, ArrowRight, HelpCircle, Sparkles
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import {
  Tooltip,
  TooltipContent,
  TooltipProvider,
  TooltipTrigger,
} from '@/components/ui/tooltip';
import { cn } from '@/lib/utils';

/**
 * 空状态类型
 * - no-photos: 无照片
 * - no-persons: 无识别的人物
 * - no-models: AI 模型未下载
 * - no-results: 搜索无结果
 */
export type EmptyStateType = 'no-photos' | 'no-persons' | 'no-models' | 'no-results';

/**
 * 空状态组件属性
 * 
 * @see 设计文档 - EmptyState 组件
 */
export interface EmptyStateProps {
  /** 空状态类型 */
  type: EmptyStateType;
  /** 自定义标题（可选，不提供则使用默认标题） */
  title?: string;
  /** 自定义描述（可选，不提供则使用默认描述） */
  description?: string;
  /** 操作按钮配置 */
  action?: {
    label: string;
    onClick: () => void;
  };
  /** 是否显示动画 */
  enableAnimation?: boolean;
  /** 自定义类名 */
  className?: string;
}

/**
 * 空状态配置
 */
interface EmptyStateConfig {
  icon: typeof ImageOff;
  title: string;
  description: string;
  tooltip: string;
  colorClass: string;
  bgClass: string;
  iconBgClass: string;
}

/**
 * 各类型空状态的默认配置
 */
const EMPTY_STATE_CONFIGS: Record<EmptyStateType, EmptyStateConfig> = {
  'no-photos': {
    icon: ImageOff,
    title: '还没有照片',
    description: '上传一些照片，让 AI 帮您智能整理',
    tooltip: '上传照片后，AI 将自动识别人脸、生成标签，并支持语义搜索',
    colorClass: 'text-blue-500',
    bgClass: 'bg-blue-500/5',
    iconBgClass: 'bg-blue-500/10',
  },
  'no-persons': {
    icon: Users,
    title: '还没有识别到人物',
    description: '上传包含人脸的照片，AI 将自动识别并分类',
    tooltip: 'AI 会自动检测照片中的人脸，并将同一个人的照片归类在一起',
    colorClass: 'text-purple-500',
    bgClass: 'bg-purple-500/5',
    iconBgClass: 'bg-purple-500/10',
  },
  'no-models': {
    icon: Download,
    title: 'AI 模型未下载',
    description: '下载 AI 模型以启用人脸识别和语义搜索功能',
    tooltip: '需要下载人脸检测模型（YOLO）和特征提取模型（FaceNet）才能使用 AI 功能',
    colorClass: 'text-amber-500',
    bgClass: 'bg-amber-500/5',
    iconBgClass: 'bg-amber-500/10',
  },
  'no-results': {
    icon: SearchX,
    title: '没有找到匹配的结果',
    description: '尝试使用不同的关键词或调整搜索条件',
    tooltip: '语义搜索支持自然语言描述，如"海边的照片"、"穿红色衣服的人"等',
    colorClass: 'text-slate-500',
    bgClass: 'bg-slate-500/5',
    iconBgClass: 'bg-slate-500/10',
  },
};

/**
 * 获取操作按钮图标
 */
function getActionIcon(type: EmptyStateType) {
  switch (type) {
    case 'no-photos':
      return Upload;
    case 'no-persons':
      return Sparkles;
    case 'no-models':
      return Download;
    case 'no-results':
      return ArrowRight;
    default:
      return ArrowRight;
  }
}

/**
 * 动画变体
 */
const containerVariants = {
  hidden: { opacity: 0, y: 20 },
  visible: {
    opacity: 1,
    y: 0,
    transition: { 
      type: 'spring' as const, 
      stiffness: 300, 
      damping: 24,
      staggerChildren: 0.1,
    },
  },
};

const itemVariants = {
  hidden: { opacity: 0, y: 10 },
  visible: { 
    opacity: 1, 
    y: 0,
    transition: { type: 'spring' as const, stiffness: 300, damping: 24 },
  },
};

const iconVariants = {
  hidden: { scale: 0.8, opacity: 0 },
  visible: { 
    scale: 1, 
    opacity: 1,
    transition: { type: 'spring' as const, stiffness: 400, damping: 20 },
  },
};

/**
 * 空状态组件
 * 
 * 提供友好的空状态展示和操作引导。
 * 
 * 功能特性：
 * - 多种空状态类型支持（无照片/无人物/无模型/无结果）
 * - 友好的插图和图标
 * - 操作提示和引导按钮
 * - 工具提示帮助用户理解功能
 * - 流畅的动画效果
 * 
 * @param props - 组件属性
 * @returns 空状态组件
 * 
 * @see 需求 6.2 - 无识别的人物时显示空状态插图和操作提示
 * @see 需求 6.3 - AI 模型未下载时显示模型下载引导
 * @see 需求 6.4 - 在关键操作位置提供工具提示
 */
export function EmptyState({
  type,
  title,
  description,
  action,
  enableAnimation = true,
  className,
}: EmptyStateProps) {
  // 获取配置
  const config = EMPTY_STATE_CONFIGS[type];
  const Icon = config.icon;
  const ActionIcon = getActionIcon(type);
  
  // 使用自定义标题/描述或默认值
  const displayTitle = title || config.title;
  const displayDescription = description || config.description;

  return (
    <TooltipProvider>
      <motion.div
        className={cn(
          'flex flex-col items-center justify-center py-12 px-6 text-center',
          config.bgClass,
          'rounded-xl border border-dashed',
          className
        )}
        variants={enableAnimation ? containerVariants : undefined}
        initial={enableAnimation ? 'hidden' : undefined}
        animate={enableAnimation ? 'visible' : undefined}
        data-testid={`empty-state-${type}`}
      >
        {/* 图标区域 */}
        <motion.div
          className={cn(
            'w-20 h-20 rounded-full flex items-center justify-center mb-6',
            config.iconBgClass
          )}
          variants={enableAnimation ? iconVariants : undefined}
          animate={enableAnimation ? {
            scale: [1, 1.05, 1],
          } : undefined}
          transition={enableAnimation ? {
            duration: 3,
            repeat: Infinity,
            ease: 'easeInOut',
          } : undefined}
        >
          <Icon className={cn('w-10 h-10', config.colorClass)} />
        </motion.div>

        {/* 标题区域 */}
        <motion.div
          className="flex items-center gap-2 mb-2"
          variants={enableAnimation ? itemVariants : undefined}
        >
          <h3 className="text-lg font-semibold text-foreground">
            {displayTitle}
          </h3>
          <Tooltip>
            <TooltipTrigger asChild>
              <button 
                className="text-muted-foreground hover:text-foreground transition-colors"
                aria-label="帮助信息"
              >
                <HelpCircle className="w-4 h-4" />
              </button>
            </TooltipTrigger>
            <TooltipContent side="top" className="max-w-xs">
              <p>{config.tooltip}</p>
            </TooltipContent>
          </Tooltip>
        </motion.div>

        {/* 描述区域 */}
        <motion.p
          className="text-sm text-muted-foreground max-w-md mb-6"
          variants={enableAnimation ? itemVariants : undefined}
        >
          {displayDescription}
        </motion.p>

        {/* 操作按钮 */}
        {action && (
          <motion.div
            variants={enableAnimation ? itemVariants : undefined}
          >
            <Button
              onClick={action.onClick}
              className="gap-2"
              size="lg"
            >
              <ActionIcon className="w-4 h-4" />
              {action.label}
            </Button>
          </motion.div>
        )}

        {/* 模型下载引导（仅在 no-models 类型时显示额外信息） */}
        {type === 'no-models' && (
          <motion.div
            className="mt-8 p-4 rounded-lg bg-background/50 border max-w-md"
            variants={enableAnimation ? itemVariants : undefined}
          >
            <h4 className="font-medium text-sm mb-3">AI 模型功能说明</h4>
            <div className="space-y-2 text-left">
              <ModelFeatureItem
                title="人脸检测模型 (YOLO)"
                description="检测照片中的人脸位置"
              />
              <ModelFeatureItem
                title="人脸识别模型 (FaceNet)"
                description="提取人脸特征，识别同一个人"
              />
              <ModelFeatureItem
                title="图像理解模型 (CLIP)"
                description="理解图像内容，支持语义搜索"
              />
            </div>
          </motion.div>
        )}
      </motion.div>
    </TooltipProvider>
  );
}

/**
 * 模型功能说明项
 */
interface ModelFeatureItemProps {
  title: string;
  description: string;
}

function ModelFeatureItem({ title, description }: ModelFeatureItemProps) {
  return (
    <div className="flex items-start gap-2 text-xs">
      <div className="w-1.5 h-1.5 rounded-full bg-primary mt-1.5 shrink-0" />
      <div>
        <span className="font-medium text-foreground">{title}</span>
        <span className="text-muted-foreground"> - {description}</span>
      </div>
    </div>
  );
}
