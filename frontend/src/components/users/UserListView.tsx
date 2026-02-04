'use client';

import { AnimatePresence, motion } from 'framer-motion';
import { UserCardGrid } from './UserCardGrid';
import { UserTable } from './UserTable';
import { cn } from '@/lib/utils';
import type { UserListItem, UserViewMode } from '@/types/user';
import type { UserQuickAction } from './UserCard';

/**
 * 用户列表视图组件 Props
 */
interface UserListViewProps {
  /** 用户列表 */
  users: UserListItem[];
  /** 视图模式 */
  viewMode: UserViewMode;
  /** 已选中的用户 ID 集合 */
  selectedUserIds: Set<string>;
  /** 当前登录用户 ID */
  currentUserId: string;
  /** 选择用户回调 */
  onSelectUser: (userId: string, selected: boolean) => void;
  /** 全选回调 */
  onSelectAll: (selected: boolean) => void;
  /** 点击用户回调（打开详情面板） */
  onUserClick: (userId: string) => void;
  /** 快捷操作回调 */
  onQuickAction: (userId: string, action: UserQuickAction) => void;
  /** 自定义类名 */
  className?: string;
}

/**
 * 视图切换动画变体
 */
const viewVariants = {
  hidden: { opacity: 0, scale: 0.98 },
  visible: {
    opacity: 1,
    scale: 1,
    transition: { duration: 0.2, ease: 'easeOut' as const },
  },
  exit: {
    opacity: 0,
    scale: 0.98,
    transition: { duration: 0.15 },
  },
};

/**
 * 用户列表视图组件
 * 
 * 整合 UserCardGrid 和 UserTable，支持视图模式切换动画
 * 
 * Requirements: 1.2, 1.4, 1.5
 */
export function UserListView({
  users,
  viewMode,
  selectedUserIds,
  currentUserId,
  onSelectUser,
  onSelectAll,
  onUserClick,
  onQuickAction,
  className,
}: UserListViewProps) {
  return (
    <div className={cn('relative', className)}>
      <AnimatePresence mode="wait">
        {viewMode === 'card' ? (
          <motion.div
            key="card-view"
            variants={viewVariants}
            initial="hidden"
            animate="visible"
            exit="exit"
          >
            <UserCardGrid
              users={users}
              selectedUserIds={selectedUserIds}
              currentUserId={currentUserId}
              onSelectUser={onSelectUser}
              onUserClick={onUserClick}
              onQuickAction={onQuickAction}
            />
          </motion.div>
        ) : (
          <motion.div
            key="table-view"
            variants={viewVariants}
            initial="hidden"
            animate="visible"
            exit="exit"
          >
            <UserTable
              users={users}
              selectedUserIds={selectedUserIds}
              currentUserId={currentUserId}
              onSelectUser={onSelectUser}
              onSelectAll={onSelectAll}
              onUserClick={onUserClick}
              onQuickAction={onQuickAction}
            />
          </motion.div>
        )}
      </AnimatePresence>
    </div>
  );
}
