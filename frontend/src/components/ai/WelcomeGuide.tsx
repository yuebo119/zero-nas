'use client';

import { motion } from 'framer-motion';
import { 
  Sparkles, Upload, Download, Play, Users, Search, Tag, 
  ArrowRight, CheckCircle, Brain
} from 'lucide-react';
import { useTranslations } from 'next-intl';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';

/**
 * 欢迎引导组件属性
 * 
 * @see 设计文档 - WelcomeGuide 组件
 */
export interface WelcomeGuideProps {
  /** 是否有照片 */
  hasPhotos: boolean;
  /** 是否有模型 */
  hasModels: boolean;
  /** 是否有人物 */
  hasPersons: boolean;
  /** 上传照片回调 */
  onUploadPhotos?: () => void;
  /** 下载模型回调 */
  onDownloadModels?: () => void;
  /** 开始处理回调 */
  onStartProcessing?: () => void;
  /** 是否显示动画 */
  enableAnimation?: boolean;
  /** 变体 */
  variant?: 'default' | 'compact';
}

/**
 * 功能介绍卡片配置
 */
interface _FeatureCard {
  icon: typeof Sparkles;
  title: string;
  description: string;
  colorClass: string;
  bgClass: string;
}

/**
 * 功能介绍卡片列表（使用翻译键）
 */
const FEATURE_CARD_KEYS = [
  {
    icon: Users,
    titleKey: 'welcome.faceRecognition',
    descKey: 'welcome.faceRecognitionDesc',
    colorClass: 'text-blue-500',
    bgClass: 'bg-blue-500/10',
  },
  {
    icon: Search,
    titleKey: 'welcome.semanticSearch',
    descKey: 'welcome.semanticSearchDesc',
    colorClass: 'text-purple-500',
    bgClass: 'bg-purple-500/10',
  },
  {
    icon: Tag,
    titleKey: 'welcome.autoTags',
    descKey: 'welcome.autoTagsDesc',
    colorClass: 'text-green-500',
    bgClass: 'bg-green-500/10',
  },
];

/**
 * 步骤配置
 */
interface Step {
  id: string;
  title: string;
  description: string;
  icon: typeof Upload;
  action?: {
    label: string;
    onClick?: () => void;
  };
  completed: boolean;
}

/**
 * 动画变体
 */
const containerVariants = {
  hidden: { opacity: 0 },
  visible: {
    opacity: 1,
    transition: { staggerChildren: 0.1 },
  },
};

const itemVariants = {
  hidden: { opacity: 0, y: 20 },
  visible: { 
    opacity: 1, 
    y: 0,
    transition: { type: 'spring' as const, stiffness: 300, damping: 24 },
  },
};

/**
 * 欢迎引导组件
 * 
 * 为新用户提供功能介绍和操作引导。
 * 
 * 功能特性：
 * - 功能介绍卡片：展示 AI 相册的核心功能
 * - 操作引导步骤：引导用户完成初始设置
 * - 进度指示：显示当前完成状态
 * - 动画效果：流畅的入场动画
 * 
 * @param props - 组件属性
 * @returns 欢迎引导组件
 * 
 * @see 需求 2.2 - 为新用户提供功能介绍
 * @see 需求 6.1 - 操作引导
 */
export function WelcomeGuide({
  hasPhotos,
  hasModels,
  hasPersons,
  onUploadPhotos,
  onDownloadModels,
  onStartProcessing,
  enableAnimation = true,
  variant = 'default',
}: WelcomeGuideProps) {
  const t = useTranslations('ai');

  // 构建步骤列表
  const steps: Step[] = [
    {
      id: 'upload',
      title: t('welcome.uploadPhotos'),
      description: t('welcome.uploadPhotosDesc'),
      icon: Upload,
      action: onUploadPhotos ? { label: t('welcome.uploadPhotos'), onClick: onUploadPhotos } : undefined,
      completed: hasPhotos,
    },
    {
      id: 'models',
      title: t('welcome.downloadModels'),
      description: t('welcome.downloadModelsDesc'),
      icon: Download,
      action: onDownloadModels ? { label: t('welcome.downloadModels'), onClick: onDownloadModels } : undefined,
      completed: hasModels,
    },
    {
      id: 'process',
      title: t('welcome.startProcessing'),
      description: t('welcome.startProcessingDesc'),
      icon: Play,
      action: onStartProcessing ? { label: t('welcome.startProcessing'), onClick: onStartProcessing } : undefined,
      completed: hasPersons,
    },
  ];

  // 计算完成进度
  const completedSteps = steps.filter(s => s.completed).length;
  const progress = Math.round((completedSteps / steps.length) * 100);

  // 紧凑模式
  if (variant === 'compact') {
    return (
      <div className="p-4 rounded-lg border bg-card">
        <div className="flex items-center gap-3 mb-3">
          <div className="p-2 rounded-lg bg-primary/10">
            <Sparkles className="w-5 h-5 text-primary" />
          </div>
          <div>
            <h3 className="font-medium">{t('welcome.startUseCompact')}</h3>
            <p className="text-xs text-muted-foreground">{t('welcome.completeSteps')}</p>
          </div>
        </div>
        <div className="space-y-2">
          {steps.map((step) => (
            <div 
              key={step.id}
              className={cn(
                'flex items-center gap-2 text-sm',
                step.completed ? 'text-green-600' : 'text-muted-foreground'
              )}
            >
              {step.completed ? (
                <CheckCircle className="w-4 h-4" />
              ) : (
                <step.icon className="w-4 h-4" />
              )}
              <span>{step.title}</span>
            </div>
          ))}
        </div>
      </div>
    );
  }

  return (
    <motion.div
      className="space-y-8"
      variants={enableAnimation ? containerVariants : undefined}
      initial={enableAnimation ? 'hidden' : undefined}
      animate={enableAnimation ? 'visible' : undefined}
    >
      {/* 标题区域 */}
      <motion.div 
        className="text-center"
        variants={enableAnimation ? itemVariants : undefined}
      >
        <motion.div 
          className="w-20 h-20 rounded-full bg-gradient-to-br from-primary/20 to-primary/5 flex items-center justify-center mx-auto mb-4"
          animate={enableAnimation ? { 
            scale: [1, 1.05, 1],
            rotate: [0, 5, -5, 0],
          } : undefined}
          transition={{ duration: 4, repeat: Infinity, ease: 'easeInOut' }}
        >
          <Brain className="w-10 h-10 text-primary" />
        </motion.div>
        <h2 className="text-2xl font-bold mb-2">{t('welcome.title')}</h2>
        <p className="text-muted-foreground max-w-md mx-auto">
          {t('welcome.description')}
        </p>
      </motion.div>

      {/* 功能介绍卡片 */}
      <motion.div 
        className="grid grid-cols-1 md:grid-cols-3 gap-4"
        variants={enableAnimation ? itemVariants : undefined}
      >
        {FEATURE_CARD_KEYS.map((card, index) => (
          <motion.div
            key={card.titleKey}
            className="p-6 rounded-xl border bg-card hover:shadow-md transition-shadow"
            whileHover={enableAnimation ? { y: -4 } : undefined}
            initial={enableAnimation ? { opacity: 0, y: 20 } : undefined}
            animate={enableAnimation ? { opacity: 1, y: 0 } : undefined}
            transition={{ delay: index * 0.1 }}
          >
            <div className={cn('p-3 rounded-lg w-fit mb-4', card.bgClass)}>
              <card.icon className={cn('w-6 h-6', card.colorClass)} />
            </div>
            <h3 className="font-semibold mb-2">{t(card.titleKey)}</h3>
            <p className="text-sm text-muted-foreground">{t(card.descKey)}</p>
          </motion.div>
        ))}
      </motion.div>

      {/* 开始步骤 */}
      <motion.div 
        className="p-6 rounded-xl border bg-card"
        variants={enableAnimation ? itemVariants : undefined}
      >
        <div className="flex items-center justify-between mb-6">
          <div>
            <h3 className="font-semibold">{t('welcome.getStarted')}</h3>
            <p className="text-sm text-muted-foreground">{t('welcome.getStartedDesc')}</p>
          </div>
          <div className="text-right">
            <span className="text-2xl font-bold text-primary">{progress}%</span>
            <p className="text-xs text-muted-foreground">{t('welcome.progress')}</p>
          </div>
        </div>

        {/* 进度条 */}
        <div className="h-2 bg-muted rounded-full mb-6 overflow-hidden">
          <motion.div
            className="h-full bg-primary rounded-full"
            initial={{ width: 0 }}
            animate={{ width: `${progress}%` }}
            transition={{ duration: 0.5, ease: 'easeOut' }}
          />
        </div>

        {/* 步骤列表 */}
        <div className="space-y-4">
          {steps.map((step, index) => (
            <motion.div
              key={step.id}
              className={cn(
                'flex items-center gap-4 p-4 rounded-lg transition-colors',
                step.completed ? 'bg-green-500/5' : 'bg-muted/50'
              )}
              initial={enableAnimation ? { opacity: 0, x: -20 } : undefined}
              animate={enableAnimation ? { opacity: 1, x: 0 } : undefined}
              transition={{ delay: index * 0.1 }}
            >
              {/* 步骤图标 */}
              <div className={cn(
                'w-10 h-10 rounded-full flex items-center justify-center',
                step.completed ? 'bg-green-500/10' : 'bg-primary/10'
              )}>
                {step.completed ? (
                  <CheckCircle className="w-5 h-5 text-green-500" />
                ) : (
                  <step.icon className="w-5 h-5 text-primary" />
                )}
              </div>

              {/* 步骤内容 */}
              <div className="flex-1">
                <h4 className={cn(
                  'font-medium',
                  step.completed && 'text-green-600'
                )}>
                  {step.title}
                </h4>
                <p className="text-sm text-muted-foreground">{step.description}</p>
              </div>

              {/* 操作按钮 */}
              {step.action && !step.completed && (
                <Button
                  size="sm"
                  onClick={step.action.onClick}
                >
                  {step.action.label}
                  <ArrowRight className="w-4 h-4 ml-1" />
                </Button>
              )}

              {/* 完成标记 */}
              {step.completed && (
                <span className="text-sm text-green-600 font-medium">{t('welcome.completed')}</span>
              )}
            </motion.div>
          ))}
        </div>
      </motion.div>
    </motion.div>
  );
}
