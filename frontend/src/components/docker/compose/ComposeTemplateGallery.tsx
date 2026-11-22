'use client';

// Compose 模板库画廊组件
// 以卡片网格布局展示预置的 Compose 应用模板，支持分类筛选和一键部署
// Requirements: 6.1, 6.2, 6.5

import { useState, useMemo, useCallback } from 'react';
import { useTranslations } from 'next-intl';
import { motion, AnimatePresence } from 'framer-motion';
import {
  Database,
  Globe,
  Wrench,
  LayoutGrid,
  Rocket,
  Layers,
  Loader2,
  AlertCircle,
  Server,
  Container,
  type LucideIcon,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import {
  Card,
  CardContent,
  CardDescription,
  CardFooter,
  CardHeader,
  CardTitle,
} from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { Pagination } from '@/components/common';
import { cn } from '@/lib/utils';
import { useComposeTemplates } from '@/hooks/useComposeTemplates';
import type { ComposeTemplate, TemplateCategory } from '@/types/compose';

// ============================================
// 常量定义
// ============================================

/** 模板分类定义，包含标签、图标和样式 */
const TEMPLATE_CATEGORIES: ReadonlyArray<{
  /** 分类值，与后端 TemplateCategory 对应 */
  value: TemplateCategory;
  /** 分类显示标签 */
  label: string;
  /** 分类图标 */
  icon: LucideIcon;
  /** Badge 样式类名 */
  badgeClassName: string;
}> = [
  {
    value: '数据库',
    label: '数据库',
    icon: Database,
    badgeClassName: 'bg-blue-500/15 text-blue-700 dark:text-blue-400 border-blue-500/20',
  },
  {
    value: 'Web 服务器',
    label: 'Web 服务器',
    icon: Globe,
    badgeClassName: 'bg-green-500/15 text-green-700 dark:text-green-400 border-green-500/20',
  },
  {
    value: '开发工具',
    label: '开发工具',
    icon: Wrench,
    badgeClassName: 'bg-orange-500/15 text-orange-700 dark:text-orange-400 border-orange-500/20',
  },
  {
    value: '应用平台',
    label: '应用平台',
    icon: LayoutGrid,
    badgeClassName: 'bg-purple-500/15 text-purple-700 dark:text-purple-400 border-purple-500/20',
  },
] as const;

/** 图标名称到 Lucide 图标组件的映射表 */
const ICON_MAP: Record<string, LucideIcon> = {
  database: Database,
  globe: Globe,
  server: Server,
  wrench: Wrench,
  container: Container,
  layers: Layers,
  'layout-grid': LayoutGrid,
  rocket: Rocket,
};

/** 卡片入场动画配置 */
const CARD_ANIMATION = {
  initial: { opacity: 0, y: 12 },
  animate: { opacity: 1, y: 0 },
  exit: { opacity: 0, y: -8, scale: 0.95 },
  transition: { duration: 0.25, ease: 'easeOut' },
} as const;

/** 筛选栏按钮动画配置 */
const _FILTER_ANIMATION = {
  initial: { opacity: 0, scale: 0.9 },
  animate: { opacity: 1, scale: 1 },
  transition: { duration: 0.15 },
} as const;

// ============================================
// 辅助函数
// ============================================

/**
 * 根据模板 icon 字段获取对应的 Lucide 图标组件
 * 如果找不到匹配的图标，返回默认的 Container 图标
 */
function getTemplateIcon(iconName: string): LucideIcon {
  const normalizedName = iconName.toLowerCase().trim();
  return ICON_MAP[normalizedName] ?? Container;
}

/**
 * 根据分类名称获取分类配置
 * 如果找不到匹配的分类，返回 undefined
 */
function getCategoryConfig(category: string) {
  return TEMPLATE_CATEGORIES.find((c) => c.value === category);
}

// ============================================
// 组件接口
// ============================================

/** ComposeTemplateGallery 组件属性 */
export interface ComposeTemplateGalleryProps {
  /** 点击模板卡片"部署"按钮时的回调 */
  onDeploy?: (template: ComposeTemplate) => void;
}

// ============================================
// 子组件：分类筛选栏
// ============================================

interface CategoryFilterBarProps {
  /** 当前选中的分类，null 表示"全部" */
  selectedCategory: TemplateCategory | null;
  /** 分类选择变更回调 */
  onCategoryChange: (category: TemplateCategory | null) => void;
}

/** 分类筛选栏 */
function CategoryFilterBar({ selectedCategory, onCategoryChange }: CategoryFilterBarProps) {
  return (
    <div className="flex flex-wrap items-center gap-2">
      {/* "全部"按钮 */}
      <Button
        variant={selectedCategory === null ? 'default' : 'outline'}
        size="sm"
        onClick={() => onCategoryChange(null)}
        className="transition-all"
      >
        <Layers className="h-4 w-4 mr-1.5" />
        全部
      </Button>

      {/* 各分类按钮 */}
      {TEMPLATE_CATEGORIES.map((category) => {
        const Icon = category.icon;
        const isActive = selectedCategory === category.value;
        return (
          <Button
            key={category.value}
            variant={isActive ? 'default' : 'outline'}
            size="sm"
            onClick={() => onCategoryChange(category.value)}
            className="transition-all"
          >
            <Icon className="h-4 w-4 mr-1.5" />
            {category.label}
          </Button>
        );
      })}
    </div>
  );
}

// ============================================
// 子组件：模板卡片
// ============================================

interface TemplateCardProps {
  /** 模板数据 */
  template: ComposeTemplate;
  /** 部署按钮点击回调 */
  onDeploy: (template: ComposeTemplate) => void;
  /** 动画延迟索引（用于交错入场动画） */
  index: number;
}

/** 单个模板卡片 */
function TemplateCard({ template, onDeploy, index }: TemplateCardProps) {
  const Icon = getTemplateIcon(template.icon);
  const categoryConfig = getCategoryConfig(template.category);

  return (
    <motion.div
      {...CARD_ANIMATION}
      transition={{ ...CARD_ANIMATION.transition, delay: index * 0.05 }}
      layout
    >
      <Card className="group h-full flex flex-col hover:shadow-md transition-shadow duration-200">
        <CardHeader className="pb-3">
          <div className="flex items-start justify-between gap-3">
            {/* 模板图标 */}
            <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-lg bg-primary/10 text-primary">
              <Icon className="h-5 w-5" />
            </div>
            {/* 分类标签 */}
            {categoryConfig && (
              <Badge
                variant="outline"
                className={cn('text-xs shrink-0', categoryConfig.badgeClassName)}
              >
                {categoryConfig.label}
              </Badge>
            )}
          </div>
          <CardTitle className="text-base mt-3">{template.name}</CardTitle>
          <CardDescription className="line-clamp-2 text-sm">
            {template.description}
          </CardDescription>
        </CardHeader>

        <CardContent className="flex-1 pb-3">
          {/* 参数数量提示 */}
          {template.parameters.length > 0 && (
            <p className="text-xs text-muted-foreground">
              {template.parameters.length} 个可配置参数
            </p>
          )}
        </CardContent>

        <CardFooter className="pt-0">
          <Button
            className="w-full"
            size="sm"
            onClick={() => onDeploy(template)}
          >
            <Rocket className="h-4 w-4 mr-1.5" />
            部署
          </Button>
        </CardFooter>
      </Card>
    </motion.div>
  );
}

// ============================================
// 子组件：加载骨架屏
// ============================================

/** 模板卡片加载骨架屏 */
function TemplateGallerySkeleton() {
  return (
    <div className="space-y-6">
      {/* 筛选栏骨架 */}
      <div className="flex items-center gap-2">
        {[1, 2, 3, 4, 5].map((i) => (
          <Skeleton key={i} className="h-9 w-24 rounded-md" />
        ))}
      </div>
      {/* 卡片网格骨架 */}
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 gap-4">
        {[1, 2, 3, 4, 5, 6, 7, 8].map((i) => (
          <Card key={i} className="h-full">
            <CardHeader className="pb-3">
              <div className="flex items-start justify-between">
                <Skeleton className="h-10 w-10 rounded-lg" />
                <Skeleton className="h-5 w-16 rounded-full" />
              </div>
              <Skeleton className="h-5 w-32 mt-3" />
              <Skeleton className="h-4 w-full mt-1" />
              <Skeleton className="h-4 w-3/4" />
            </CardHeader>
            <CardContent className="pb-3">
              <Skeleton className="h-3 w-24" />
            </CardContent>
            <CardFooter className="pt-0">
              <Skeleton className="h-9 w-full rounded-md" />
            </CardFooter>
          </Card>
        ))}
      </div>
    </div>
  );
}

// ============================================
// 子组件：空状态
// ============================================

/** 无模板时的空状态提示 */
function EmptyState() {
  const t = useTranslations('docker');

  return (
    <motion.div
      initial={{ opacity: 0, y: 10 }}
      animate={{ opacity: 1, y: 0 }}
      transition={{ duration: 0.3 }}
      className="flex flex-col items-center justify-center py-16 text-center"
    >
      <div className="rounded-full bg-muted p-4 mb-4">
        <Layers className="h-8 w-8 text-muted-foreground" />
      </div>
      <h3 className="text-lg font-medium mb-2">{t('composeGallery.empty')}</h3>
      <p className="text-sm text-muted-foreground max-w-md">
        {t('composeGallery.emptyHint')}
      </p>
    </motion.div>
  );
}

/** 错误状态 */
function ErrorState({ message }: { message: string }) {
  const t = useTranslations('docker');

  return (
    <div className="flex flex-col items-center justify-center py-12 text-center">
      <AlertCircle className="h-8 w-8 text-destructive mb-3" />
      <h3 className="text-lg font-medium mb-1">{t('composeGallery.loadFailed')}</h3>
      <p className="text-sm text-muted-foreground">{message}</p>
    </div>
  );
}

// ============================================
// 主组件：ComposeTemplateGallery
// ============================================

/**
 * Compose 模板库画廊组件
 *
 * 功能：
 * - 以卡片网格布局展示预置的 Compose 应用模板
 * - 每个卡片显示模板图标、名称、描述和分类标签
 * - 顶部分类筛选栏（全部、数据库、Web 服务器、开发工具、应用平台）
 * - 点击分类按钮过滤显示对应分类的模板
 * - 每个卡片有"部署"按钮，点击触发 onDeploy 回调
 * - 加载状态骨架屏和空状态处理
 *
 * Requirements: 6.1, 6.2, 6.5
 */
export function ComposeTemplateGallery({ onDeploy }: ComposeTemplateGalleryProps) {
  const t = useTranslations('docker');
  // ---- 状态管理 ----
  const [selectedCategory, setSelectedCategory] = useState<TemplateCategory | null>(null);
  const [page, setPage] = useState(1);

  // ---- 数据获取 ----
  // 使用 useComposeTemplates hook 获取模板列表，传入分类参数进行服务端筛选
  const {
    data: templatesData,
    isLoading,
    isError,
    error,
  } = useComposeTemplates(selectedCategory ?? undefined, page);

  const templates = templatesData?.items ?? [];

  // ---- 分类切换回调 ----
  const handleCategoryChange = useCallback((category: TemplateCategory | null) => {
    setSelectedCategory(category);
    setPage(1);
  }, []);

  // ---- 部署回调 ----
  const handleDeploy = useCallback(
    (template: ComposeTemplate) => {
      onDeploy?.(template);
    },
    [onDeploy],
  );

  // ---- 渲染 ----

  // 加载状态
  if (isLoading) {
    return <TemplateGallerySkeleton />;
  }

  // 错误状态
  if (isError) {
    return (
      <div className="space-y-6">
        <CategoryFilterBar
          selectedCategory={selectedCategory}
          onCategoryChange={handleCategoryChange}
        />
        <ErrorState
          message={error instanceof Error ? error.message : t('composeGallery.loadError')}
        />
      </div>
    );
  }

  const hasTemplates = templates && templates.length > 0;

  return (
    <div className="space-y-6">
      {/* 分类筛选栏 */}
      <CategoryFilterBar
        selectedCategory={selectedCategory}
        onCategoryChange={handleCategoryChange}
      />

      {/* 模板卡片网格 / 空状态 */}
      {!hasTemplates ? (
        <EmptyState />
      ) : (
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 gap-4">
          <AnimatePresence mode="popLayout">
            {templates.map((template, index) => (
              <TemplateCard
                key={template.id}
                template={template}
                onDeploy={handleDeploy}
                index={index}
              />
            ))}
          </AnimatePresence>
        </div>
      )}

      {/* 分页 */}
      {templatesData && templatesData.pagination.totalPages > 1 && (
        <Pagination
          page={templatesData.pagination.page}
          totalPages={templatesData.pagination.totalPages}
          total={templatesData.pagination.total}
          onPageChange={setPage}
        />
      )}
    </div>
  );
}
