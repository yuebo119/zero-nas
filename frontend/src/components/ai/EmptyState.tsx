'use client';

import { motion } from 'framer-motion';
import { 
  ImageOff, Users, Download, SearchX, 
  Upload, ArrowRight, HelpCircle, Sparkles
} from 'lucide-react';
import { useTranslations } from 'next-intl';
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
interface _EmptyStateConfig {
  icon: typeof ImageOff;
  title: string;
  description: string;
  tooltip: string;
  colorClass: string;
  bgClass: string;
  iconBgClass: string;
}

/**
 * 各类型空状态的默认配置（使用翻译键）
 */
const EMPTY_STATE_CONFIGS: Record<EmptyStateType, {
  icon: typeof ImageOff;
  titleKey: string;
  descKey: string;
  tooltipKey: string;
  colorClass: string;
  bgClass: string;
  iconBgClass: string;
}> = {
  'no-photos': {
    icon: ImageOff,
    titleKey: 'empty.noPhotosTitle',
    descKey: 'empty.noPhotosDesc',
    tooltipKey: 'empty.noPhotosTooltip',
    colorClass: 'text-blue-500',
    bgClass: 'bg-blue-500/5',
    iconBgClass: 'bg-blue-500/10',
  },
  'no-persons': {
    icon: Users,
    titleKey: 'empty.noPersonsTitle',
    descKey: 'empty.noPersonsDesc',
    tooltipKey: 'empty.noPersonsTooltip',
    colorClass: 'text-purple-500',
    bgClass: 'bg-purple-500/5',
    iconBgClass: 'bg-purple-500/10',
  },
  'no-models': {
    icon: Download,
    titleKey: 'empty.noModelsTitle',
    descKey: 'empty.noModelsDesc',
    tooltipKey: 'empty.noModelsTooltip',
    colorClass: 'text-amber-500',
    bgClass: 'bg-amber-500/5',
    iconBgClass: 'bg-amber-500/10',
  },
  'no-results': {
    icon: SearchX,
    titleKey: 'empty.noResultsTitle',
    descKey: 'empty.noResultsDesc',
    tooltipKey: 'empty.noResultsTooltip',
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
  const t = useTranslations('ai');

  // 获取配置
  const config = EMPTY_STATE_CONFIGS[type];
  const Icon = config.icon;
  const ActionIcon = getActionIcon(type);
  
  // 使用自定义标题/描述或默认值
  const displayTitle = title || t(config.titleKey);
  const displayDescription = description || t(config.descKey);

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
                aria-label={t('empty.helpInfo')}
              >
                <HelpCircle className="w-4 h-4" />
              </button>
            </TooltipTrigger>
            <TooltipContent side="top" className="max-w-xs">
              <p>{t(config.tooltipKey)}</p>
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
            <h4 className="font-medium text-sm mb-3">{t('model.modelFeatures')}</h4>
            <div className="space-y-2 text-left">
              <ModelFeatureItem
                title={t('model.faceDetectionModel')}
                description={t('model.faceDetectionModelDesc')}
              />
              <ModelFeatureItem
                title={t('model.faceRecognitionModel')}
                description={t('model.faceRecognitionModelDesc')}
              />
              <ModelFeatureItem
                title={t('model.clipModel')}
                description={t('model.clipModelDesc')}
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
