'use client';

import { useTranslations } from 'next-intl';
import { UserPlus } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { StatsCards } from './StatsCards';
import { cn } from '@/lib/utils';
import type { UserStats } from '@/types/user';

/**
 * 页面头部组件 Props
 */
interface PageHeaderProps {
  /** 统计数据 */
  stats: UserStats | null;
  /** 统计数据加载中 */
  statsLoading?: boolean;
  /** 创建用户回调 */
  onCreateUser: () => void;
  /** 自定义类名 */
  className?: string;
}

/**
 * 页面头部组件
 */
export function PageHeader({
  stats,
  statsLoading,
  onCreateUser,
  className,
}: PageHeaderProps) {
  const t = useTranslations('users');

  return (
    <div className={cn('space-y-6', className)}>
      {/* 标题和操作 */}
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-bold">{t('title')}</h1>
          <p className="text-sm text-muted-foreground mt-1">
            {t('description')}
          </p>
        </div>
        <Button onClick={onCreateUser}>
          <UserPlus className="mr-2 h-4 w-4" />
          {t('actions.createUser')}
        </Button>
      </div>

      {/* 统计卡片 */}
      <StatsCards stats={stats} isLoading={statsLoading} />
    </div>
  );
}
