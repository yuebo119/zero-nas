'use client';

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
 * 
 * 包含标题、统计卡片、创建用户按钮
 * 
 * Requirements: 1.1
 */
export function PageHeader({
  stats,
  statsLoading,
  onCreateUser,
  className,
}: PageHeaderProps) {
  return (
    <div className={cn('space-y-6', className)}>
      {/* 标题和操作 */}
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-bold">用户管理</h1>
          <p className="text-sm text-muted-foreground mt-1">
            管理系统用户、角色和权限
          </p>
        </div>
        <Button onClick={onCreateUser}>
          <UserPlus className="mr-2 h-4 w-4" />
          创建用户
        </Button>
      </div>

      {/* 统计卡片 */}
      <StatsCards stats={stats} isLoading={statsLoading} />
    </div>
  );
}
