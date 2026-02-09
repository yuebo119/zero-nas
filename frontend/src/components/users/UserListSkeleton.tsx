'use client';

import { useTranslations } from 'next-intl';
import { Card, CardContent } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { cn } from '@/lib/utils';
import type { UserViewMode } from '@/types/user';

/**
 * 用户列表骨架屏组件 Props
 */
interface UserListSkeletonProps {
  /** 视图模式 */
  viewMode: UserViewMode;
  /** 骨架屏数量 */
  count?: number;
  /** 自定义类名 */
  className?: string;
}

/**
 * 用户卡片骨架屏
 */
function UserCardSkeleton() {
  return (
    <Card>
      <CardContent className="p-4">
        {/* 顶部：复选框和操作菜单 */}
        <div className="flex items-start justify-between mb-3">
          <Skeleton className="h-4 w-4 rounded" />
          <Skeleton className="h-8 w-8 rounded" />
        </div>

        {/* 用户头像和基本信息 */}
        <div className="flex flex-col items-center text-center">
          {/* 头像 */}
          <Skeleton className="w-16 h-16 rounded-full" />

          {/* 用户名 */}
          <Skeleton className="h-4 w-24 mt-3" />

          {/* 邮箱 */}
          <Skeleton className="h-3 w-32 mt-1.5" />

          {/* 角色和状态标签 */}
          <div className="flex items-center gap-2 mt-2">
            <Skeleton className="h-5 w-16 rounded-full" />
            <Skeleton className="h-5 w-12 rounded-full" />
          </div>
        </div>

        {/* 存储使用进度 */}
        <div className="mt-4 space-y-1.5">
          <div className="flex items-center justify-between">
            <Skeleton className="h-3 w-16" />
            <Skeleton className="h-3 w-24" />
          </div>
          <Skeleton className="h-1.5 w-full" />
          <Skeleton className="h-2 w-8 ml-auto" />
        </div>

        {/* 最后登录时间 */}
        <Skeleton className="h-2 w-28 mx-auto mt-3" />
      </CardContent>
    </Card>
  );
}

/**
 * 用户表格行骨架屏
 */
function UserTableRowSkeleton() {
  return (
    <TableRow>
      {/* 复选框 */}
      <TableCell className="w-[50px]">
        <Skeleton className="h-4 w-4 rounded" />
      </TableCell>

      {/* 用户信息 */}
      <TableCell>
        <div className="flex items-center gap-3">
          <Skeleton className="w-9 h-9 rounded-full" />
          <div>
            <Skeleton className="h-4 w-24 mb-1" />
            <Skeleton className="h-3 w-32" />
          </div>
        </div>
      </TableCell>

      {/* 角色 */}
      <TableCell>
        <Skeleton className="h-5 w-16 rounded-full" />
      </TableCell>

      {/* 状态 */}
      <TableCell>
        <Skeleton className="h-5 w-12 rounded-full" />
      </TableCell>

      {/* 存储使用 */}
      <TableCell>
        <div className="space-y-1 min-w-[120px]">
          <div className="flex items-center justify-between">
            <Skeleton className="h-3 w-12" />
            <Skeleton className="h-3 w-16" />
          </div>
          <Skeleton className="h-1 w-full" />
        </div>
      </TableCell>

      {/* 最后登录 */}
      <TableCell>
        <Skeleton className="h-3 w-20" />
      </TableCell>

      {/* 操作 */}
      <TableCell>
        <Skeleton className="h-8 w-8 rounded" />
      </TableCell>
    </TableRow>
  );
}

/**
 * 用户列表骨架屏组件
 * 
 * 支持卡片和表格两种骨架屏样式
 * 
 * Requirements: 1.3
 */
export function UserListSkeleton({
  viewMode,
  count = 8,
  className,
}: UserListSkeletonProps) {
  const t = useTranslations('users');
  if (viewMode === 'card') {
    return (
      <div
        className={cn(
          'grid gap-4',
          'grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 2xl:grid-cols-5',
          className
        )}
      >
        {Array.from({ length: count }).map((_, index) => (
          <UserCardSkeleton key={index} />
        ))}
      </div>
    );
  }

  return (
    <div className={cn('rounded-md border', className)}>
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead>
              <Skeleton className="h-4 w-4 rounded" />
            </TableHead>
            <TableHead>{t('table.user')}</TableHead>
            <TableHead>{t('table.role')}</TableHead>
            <TableHead>{t('table.statusCol')}</TableHead>
            <TableHead>{t('table.storageUsage')}</TableHead>
            <TableHead>{t('table.lastLogin')}</TableHead>
            <TableHead className="w-[80px]">{t('table.operations')}</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {Array.from({ length: count }).map((_, index) => (
            <UserTableRowSkeleton key={index} />
          ))}
        </TableBody>
      </Table>
    </div>
  );
}
