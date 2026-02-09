'use client';

import { useTranslations } from 'next-intl';
import { motion } from 'framer-motion';
import { Users, UserPlus, Search } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';

/**
 * 空状态类型
 */
type EmptyStateType = 'no-users' | 'no-results';

/**
 * 空状态组件 Props
 */
interface EmptyStateProps {
  /** 空状态类型 */
  type: EmptyStateType;
  /** 创建用户回调 */
  onCreateUser?: () => void;
  /** 清除筛选回调 */
  onClearFilters?: () => void;
  /** 自定义类名 */
  className?: string;
}

/**
 * 动画变体
 */
const containerVariants = {
  hidden: { opacity: 0, y: 20 },
  visible: {
    opacity: 1,
    y: 0,
    transition: { duration: 0.4, ease: 'easeOut' as const },
  },
};

const iconVariants = {
  hidden: { scale: 0.8, opacity: 0 },
  visible: {
    scale: 1,
    opacity: 1,
    transition: { delay: 0.2, duration: 0.3 },
  },
};

/**
 * 空状态组件
 * 
 * 显示友好插图和创建用户引导
 * 
 * Requirements: 1.6
 */
export function EmptyState({
  type,
  onCreateUser,
  onClearFilters,
  className,
}: EmptyStateProps) {
  const t = useTranslations('users');
  const isNoUsers = type === 'no-users';

  return (
    <motion.div
      variants={containerVariants}
      initial="hidden"
      animate="visible"
      className={cn(
        'flex flex-col items-center justify-center py-16 px-4',
        className
      )}
    >
      {/* 图标 */}
      <motion.div
        variants={iconVariants}
        className={cn(
          'w-20 h-20 rounded-full flex items-center justify-center mb-6',
          'bg-muted/50'
        )}
      >
        {isNoUsers ? (
          <Users className="w-10 h-10 text-muted-foreground" />
        ) : (
          <Search className="w-10 h-10 text-muted-foreground" />
        )}
      </motion.div>

      {/* 标题 */}
      <h3 className="text-lg font-semibold text-foreground mb-2">
        {isNoUsers ? t('empty.noUsers') : t('empty.noResults')}
      </h3>

      {/* 描述 */}
      <p className="text-sm text-muted-foreground text-center max-w-sm mb-6">
        {isNoUsers
          ? t('empty.noUsersDesc')
          : t('empty.noResultsDesc')}
      </p>

      {/* 操作按钮 */}
      {isNoUsers ? (
        onCreateUser && (
          <Button onClick={onCreateUser}>
            <UserPlus className="mr-2 h-4 w-4" />
            {t('actions.createUser')}
          </Button>
        )
      ) : (
        onClearFilters && (
          <Button variant="outline" onClick={onClearFilters}>
            {t('empty.clearFilters')}
          </Button>
        )
      )}
    </motion.div>
  );
}
