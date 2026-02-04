'use client';

import { motion, AnimatePresence } from 'framer-motion';
import { UserCard, type UserQuickAction } from './UserCard';
import { cn } from '@/lib/utils';
import type { UserListItem } from '@/types/user';

/**
 * 用户卡片网格组件 Props
 */
interface UserCardGridProps {
  /** 用户列表 */
  users: UserListItem[];
  /** 已选中的用户 ID 集合 */
  selectedUserIds: Set<string>;
  /** 当前登录用户 ID */
  currentUserId: string;
  /** 选择用户回调 */
  onSelectUser: (userId: string, selected: boolean) => void;
  /** 点击用户回调（打开详情面板） */
  onUserClick: (userId: string) => void;
  /** 快捷操作回调 */
  onQuickAction: (userId: string, action: UserQuickAction) => void;
  /** 自定义类名 */
  className?: string;
}

/**
 * 列表容器动画变体
 */
const containerVariants = {
  hidden: { opacity: 0 },
  visible: {
    opacity: 1,
    transition: {
      staggerChildren: 0.05,
      delayChildren: 0.1,
    },
  },
};

/**
 * 用户卡片网格组件
 * 
 * 支持响应式网格布局和列表动画（stagger effect）
 * 
 * Requirements: 1.4, 10.2
 */
export function UserCardGrid({
  users,
  selectedUserIds,
  currentUserId,
  onSelectUser,
  onUserClick,
  onQuickAction,
  className,
}: UserCardGridProps) {
  return (
    <motion.div
      variants={containerVariants}
      initial="hidden"
      animate="visible"
      className={cn(
        'grid gap-4',
        'grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 2xl:grid-cols-5',
        className
      )}
    >
      <AnimatePresence mode="popLayout">
        {users.map((user) => (
          <UserCard
            key={user.id}
            user={user}
            isSelected={selectedUserIds.has(user.id)}
            isCurrentUser={user.id === currentUserId}
            onSelect={(selected) => onSelectUser(user.id, selected)}
            onClick={() => onUserClick(user.id)}
            onQuickAction={(action) => onQuickAction(user.id, action)}
          />
        ))}
      </AnimatePresence>
    </motion.div>
  );
}
