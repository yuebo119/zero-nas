'use client';

import { useMemo } from 'react';
import { useTranslations } from 'next-intl';
import { motion, AnimatePresence } from 'framer-motion';
import { X, Edit, Key, Lock, Unlock, Trash2, RefreshCw } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { ScrollArea } from '@/components/ui/scroll-area';
import { Separator } from '@/components/ui/separator';
import { cn } from '@/lib/utils';
import { UserProfileHeader } from './UserProfileHeader';
import { StorageUsageChart } from './StorageUsageChart';
import { ActivityTimeline } from './ActivityTimeline';
import { QuotaInfoCard } from './QuotaInfoCard';
import { StorageTrendChart } from './StorageTrendChart';
import { RoleBadge } from './RoleSelector';
import type { UserListItem, ActivityLogItem, UserQuota } from '@/types/user';
import { DefaultRoleQuotas } from '@/types/user';

/**
 * 用户详情面板组件 Props
 */
interface UserDetailPanelProps {
  /** 用户数据 */
  user: UserListItem | null;
  /** 是否打开 */
  isOpen: boolean;
  /** 是否为当前登录用户 */
  isCurrentUser: boolean;
  /** 关闭回调 */
  onClose: () => void;
  /** 编辑回调 */
  onEdit: () => void;
  /** 重置密码回调 */
  onResetPassword: () => void;
  /** 切换状态回调 */
  onToggleStatus: () => void;
  /** 解锁账号回调 */
  onUnlock: () => void;
  /** 重算存储回调 */
  onRecalculate: () => void;
  /** 删除回调 */
  onDelete: () => void;
  /** 活动记录 */
  activities?: ActivityLogItem[];
  /** 活动记录加载中 */
  activitiesLoading?: boolean;
  /** 是否有更多活动记录 */
  hasMoreActivities?: boolean;
  /** 加载更多活动记录回调 */
  onLoadMoreActivities?: () => void;
  /** 自定义类名 */
  className?: string;
}

/**
 * 滑入动画变体
 */
const slideInVariants = {
  hidden: { x: '100%', opacity: 0 },
  visible: {
    x: 0,
    opacity: 1,
    transition: { type: 'spring' as const, damping: 25, stiffness: 300 },
  },
  exit: {
    x: '100%',
    opacity: 0,
    transition: { duration: 0.2 },
  },
};

/**
 * 遮罩动画变体
 */
const overlayVariants = {
  hidden: { opacity: 0 },
  visible: { opacity: 1, transition: { duration: 0.2 } },
  exit: { opacity: 0, transition: { duration: 0.2 } },
};

/**
 * 用户详情面板组件
 * 
 * 侧边抽屉组件，使用 Framer Motion 实现滑动动画
 * 包含用户头像、基本信息、存储图表、活动时间线、操作按钮
 * 
 * Requirements: 2.1, 2.2, 2.6
 */
export function UserDetailPanel({
  user,
  isOpen,
  isCurrentUser,
  onClose,
  onEdit,
  onResetPassword,
  onToggleStatus,
  onUnlock,
  onRecalculate,
  onDelete,
  activities = [],
  activitiesLoading = false,
  hasMoreActivities = false,
  onLoadMoreActivities,
  className,
}: UserDetailPanelProps) {
  const t = useTranslations('users');
  const tc = useTranslations('common');
  // 处理键盘事件（ESC 关闭）
  const handleKeyDown = (e: React.KeyboardEvent) => {
    if (e.key === 'Escape') {
      onClose();
    }
  };

  // 构建用户配额信息
  const userQuota: UserQuota | null = useMemo(() => {
    if (!user) return null;
    const roleDefaults = DefaultRoleQuotas[user.role];
    const isUnlimited = user.storageQuota < 0;
    return {
      userId: user.id,
      storageLimit: user.storageQuota,
      storageUsed: user.storageUsed,
      storageAvailable: isUnlimited ? -1 : Math.max(0, user.storageQuota - user.storageUsed),
      usagePercent: user.storageUsagePercent,
      singleFileLimit: roleDefaults.singleFileLimit,
      fileCountLimit: roleDefaults.fileCountLimit,
      unlimitedStorage: isUnlimited,
      lastCalculatedAt: null,
    };
  }, [user]);

  return (
    <AnimatePresence>
      {isOpen && user && (
        <>
          {/* 遮罩层 */}
          <motion.div
            variants={overlayVariants}
            initial="hidden"
            animate="visible"
            exit="exit"
            className="fixed inset-0 bg-black/50 z-40"
            onClick={onClose}
          />

          {/* 面板 */}
          <motion.div
            variants={slideInVariants}
            initial="hidden"
            animate="visible"
            exit="exit"
            className={cn(
              'fixed right-0 top-0 h-full w-full max-w-md bg-background shadow-xl z-50',
              'flex flex-col',
              className
            )}
            onKeyDown={handleKeyDown}
            tabIndex={-1}
          >
            {/* 头部 */}
            <div className="flex items-center justify-between p-4 border-b">
              <h2 className="text-lg font-semibold">{t('detail.title')}</h2>
              <Button variant="ghost" size="icon" onClick={onClose}>
                <X className="h-5 w-5" />
              </Button>
            </div>

            {/* 内容区域 */}
            <ScrollArea className="flex-1">
              <div className="p-4 space-y-6">
                {/* 用户头部信息 */}
                <UserProfileHeader user={user} isCurrentUser={isCurrentUser} />

                {/* 角色信息 */}
                <div className="flex items-center justify-between">
                  <span className="text-sm text-muted-foreground">{t('detail.userRole')}</span>
                  <RoleBadge role={user.role} showIcon />
                </div>

                <Separator />

                {/* 配额信息卡片 */}
                {userQuota && (
                  <QuotaInfoCard quota={userQuota} showDetails />
                )}

                <Separator />

                {/* 存储使用趋势图表（管理员视角：展示该用户的趋势） */}
                <StorageTrendChart
                  days={30}
                  userId={isCurrentUser ? undefined : user.id}
                  storageLimit={user.storageQuota > 0 ? user.storageQuota : undefined}
                  showCard={false}
                  height={150}
                />

                <Separator />

                {/* 活动时间线 */}
                <div>
                  <h3 className="text-sm font-medium mb-3">{t('detail.recentActivity')}</h3>
                  <ActivityTimeline
                    activities={activities}
                    isLoading={activitiesLoading}
                    hasMore={hasMoreActivities}
                    onLoadMore={onLoadMoreActivities}
                  />
                </div>
              </div>
            </ScrollArea>

            {/* 操作按钮 */}
            <div className="p-4 border-t space-y-2">
              <div className="flex gap-2">
                <Button
                  variant="outline"
                  className="flex-1"
                  onClick={onEdit}
                >
                  <Edit className="mr-2 h-4 w-4" />
                  {tc('actions.edit')}
                </Button>
                <Button
                  variant="outline"
                  className="flex-1"
                  onClick={onResetPassword}
                >
                  <Key className="mr-2 h-4 w-4" />
                  {t('actions.resetPassword')}
                </Button>
              </div>
              {!isCurrentUser && (
                <>
                  <div className="flex gap-2">
                    <Button
                      variant="outline"
                      className="flex-1"
                      onClick={onUnlock}
                    >
                      <Unlock className="mr-2 h-4 w-4" />
                      {t('actions.unlock')}
                    </Button>
                    <Button
                      variant="outline"
                      className="flex-1"
                      onClick={onRecalculate}
                    >
                      <RefreshCw className="mr-2 h-4 w-4" />
                      {t('actions.recalculate')}
                    </Button>
                  </div>
                  <div className="flex gap-2">
                    <Button
                      variant="outline"
                      className="flex-1"
                      onClick={onToggleStatus}
                    >
                      {user.isActive ? (
                        <>
                          <Lock className="mr-2 h-4 w-4" />
                          {tc('actions.disable')}
                        </>
                      ) : (
                        <>
                          <Unlock className="mr-2 h-4 w-4" />
                          {tc('actions.enable')}
                        </>
                      )}
                    </Button>
                    <Button
                      variant="destructive"
                      className="flex-1"
                      onClick={onDelete}
                    >
                      <Trash2 className="mr-2 h-4 w-4" />
                      {tc('actions.delete')}
                    </Button>
                  </div>
                </>
              )}
            </div>
          </motion.div>
        </>
      )}
    </AnimatePresence>
  );
}
