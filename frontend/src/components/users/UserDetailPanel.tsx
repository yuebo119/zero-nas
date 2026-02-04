'use client';

import { motion, AnimatePresence } from 'framer-motion';
import { X, Edit, Key, Lock, Unlock, Trash2 } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { ScrollArea } from '@/components/ui/scroll-area';
import { Separator } from '@/components/ui/separator';
import { cn } from '@/lib/utils';
import { UserProfileHeader } from './UserProfileHeader';
import { StorageUsageChart } from './StorageUsageChart';
import { ActivityTimeline } from './ActivityTimeline';
import type { UserListItem, ActivityLogItem } from '@/types/user';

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
  onDelete,
  activities = [],
  activitiesLoading = false,
  hasMoreActivities = false,
  onLoadMoreActivities,
  className,
}: UserDetailPanelProps) {
  // 处理键盘事件（ESC 关闭）
  const handleKeyDown = (e: React.KeyboardEvent) => {
    if (e.key === 'Escape') {
      onClose();
    }
  };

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
              <h2 className="text-lg font-semibold">用户详情</h2>
              <Button variant="ghost" size="icon" onClick={onClose}>
                <X className="h-5 w-5" />
              </Button>
            </div>

            {/* 内容区域 */}
            <ScrollArea className="flex-1">
              <div className="p-4 space-y-6">
                {/* 用户头部信息 */}
                <UserProfileHeader user={user} isCurrentUser={isCurrentUser} />

                <Separator />

                {/* 存储使用图表 */}
                <div>
                  <h3 className="text-sm font-medium mb-3">存储使用</h3>
                  <StorageUsageChart
                    used={user.storageUsed}
                    quota={user.storageQuota}
                    percent={user.storageUsagePercent}
                  />
                </div>

                <Separator />

                {/* 活动时间线 */}
                <div>
                  <h3 className="text-sm font-medium mb-3">最近活动</h3>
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
                  编辑
                </Button>
                <Button
                  variant="outline"
                  className="flex-1"
                  onClick={onResetPassword}
                >
                  <Key className="mr-2 h-4 w-4" />
                  重置密码
                </Button>
              </div>
              {!isCurrentUser && (
                <div className="flex gap-2">
                  <Button
                    variant="outline"
                    className="flex-1"
                    onClick={onToggleStatus}
                  >
                    {user.isActive ? (
                      <>
                        <Lock className="mr-2 h-4 w-4" />
                        禁用
                      </>
                    ) : (
                      <>
                        <Unlock className="mr-2 h-4 w-4" />
                        启用
                      </>
                    )}
                  </Button>
                  <Button
                    variant="destructive"
                    className="flex-1"
                    onClick={onDelete}
                  >
                    <Trash2 className="mr-2 h-4 w-4" />
                    删除
                  </Button>
                </div>
              )}
            </div>
          </motion.div>
        </>
      )}
    </AnimatePresence>
  );
}
