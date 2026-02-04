'use client';

import { useState } from 'react';
import { motion } from 'framer-motion';
import {
  MoreHorizontal,
  Edit,
  Key,
  Lock,
  Unlock,
  Trash2,
  User as UserIcon,
  Shield,
} from 'lucide-react';
import { Card, CardContent } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import { Progress } from '@/components/ui/progress';
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu';
import { cn, formatStorageSize } from '@/lib/utils';
import type { UserListItem } from '@/types/user';

/**
 * 用户快捷操作类型
 */
export type UserQuickAction = 'edit' | 'resetPassword' | 'toggleStatus' | 'delete';

/**
 * 用户卡片组件 Props
 */
interface UserCardProps {
  /** 用户数据 */
  user: UserListItem;
  /** 是否选中 */
  isSelected: boolean;
  /** 是否为当前登录用户 */
  isCurrentUser: boolean;
  /** 选择状态变更回调 */
  onSelect: (selected: boolean) => void;
  /** 点击卡片回调（打开详情面板） */
  onClick: () => void;
  /** 快捷操作回调 */
  onQuickAction: (action: UserQuickAction) => void;
  /** 自定义类名 */
  className?: string;
}

/**
 * 卡片动画变体
 */
const cardVariants = {
  hidden: { opacity: 0, y: 20, scale: 0.95 },
  visible: {
    opacity: 1,
    y: 0,
    scale: 1,
    transition: { duration: 0.3, ease: 'easeOut' as const },
  },
  exit: {
    opacity: 0,
    scale: 0.95,
    transition: { duration: 0.2 },
  },
  hover: {
    y: -4,
    boxShadow: '0 12px 24px rgba(0, 0, 0, 0.15)',
    transition: { duration: 0.2 },
  },
};

/**
 * 用户卡片组件
 * 
 * 显示头像、用户名、邮箱、角色标签、状态指示器、存储进度
 * 支持选择、悬停效果、快捷操作
 * 适配三种主题风格
 * 
 * Requirements: 1.4, 1.7, 9.1, 9.2, 9.3
 */
export function UserCard({
  user,
  isSelected,
  isCurrentUser,
  onSelect,
  onClick,
  onQuickAction,
  className,
}: UserCardProps) {
  const [_isHovered, setIsHovered] = useState(false);

  // 获取用户头像显示
  const getAvatarContent = () => {
    if (user.avatar) {
      return (
        <img
          src={user.avatar}
          alt={user.username}
          className="w-full h-full object-cover"
        />
      );
    }
    // 默认头像：显示用户名首字母
    const initial = user.username.charAt(0).toUpperCase();
    return (
      <span className="text-lg font-semibold text-muted-foreground">
        {initial}
      </span>
    );
  };

  // 获取角色标签样式
  const getRoleBadgeVariant = () => {
    return user.role === 'admin' ? 'default' : 'secondary';
  };

  // 获取角色显示文本
  const getRoleLabel = () => {
    return user.role === 'admin' ? '管理员' : '普通用户';
  };

  // 处理卡片点击
  const handleCardClick = (e: React.MouseEvent) => {
    // 如果点击的是复选框或操作菜单，不触发卡片点击
    if ((e.target as HTMLElement).closest('[data-no-card-click]')) {
      return;
    }
    onClick();
  };

  // 处理复选框变更
  const handleCheckboxChange = (checked: boolean) => {
    onSelect(checked);
  };

  return (
    <motion.div
      variants={cardVariants}
      initial="hidden"
      animate="visible"
      exit="exit"
      whileHover="hover"
      onHoverStart={() => setIsHovered(true)}
      onHoverEnd={() => setIsHovered(false)}
      layout
    >
      <Card
        className={cn(
          'relative cursor-pointer transition-all duration-200',
          'hover:border-primary/50',
          isSelected && 'border-primary ring-2 ring-primary/20',
          className
        )}
        onClick={handleCardClick}
      >
        <CardContent className="p-4">
          {/* 顶部：复选框和操作菜单 */}
          <div className="flex items-start justify-between mb-3">
            <div data-no-card-click>
              <Checkbox
                checked={isSelected}
                onCheckedChange={handleCheckboxChange}
                aria-label={`选择用户 ${user.username}`}
              />
            </div>
            <div data-no-card-click>
              <DropdownMenu>
                <DropdownMenuTrigger asChild>
                  <Button
                    variant="ghost"
                    size="icon"
                    className="h-8 w-8"
                    aria-label="更多操作"
                  >
                    <MoreHorizontal className="h-4 w-4" />
                  </Button>
                </DropdownMenuTrigger>
                <DropdownMenuContent align="end">
                  <DropdownMenuItem onClick={() => onQuickAction('edit')}>
                    <Edit className="mr-2 h-4 w-4" />
                    编辑
                  </DropdownMenuItem>
                  <DropdownMenuItem onClick={() => onQuickAction('resetPassword')}>
                    <Key className="mr-2 h-4 w-4" />
                    重置密码
                  </DropdownMenuItem>
                  <DropdownMenuSeparator />
                  {!isCurrentUser && (
                    <>
                      <DropdownMenuItem onClick={() => onQuickAction('toggleStatus')}>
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
                      </DropdownMenuItem>
                      <DropdownMenuItem
                        onClick={() => onQuickAction('delete')}
                        className="text-destructive focus:text-destructive"
                      >
                        <Trash2 className="mr-2 h-4 w-4" />
                        删除
                      </DropdownMenuItem>
                    </>
                  )}
                </DropdownMenuContent>
              </DropdownMenu>
            </div>
          </div>

          {/* 用户头像和基本信息 */}
          <div className="flex flex-col items-center text-center">
            {/* 头像 */}
            <div
              className={cn(
                'w-16 h-16 rounded-full flex items-center justify-center overflow-hidden',
                'bg-muted border-2',
                user.isActive ? 'border-green-500/50' : 'border-muted-foreground/30'
              )}
            >
              {getAvatarContent()}
            </div>

            {/* 用户名 */}
            <div className="mt-3 flex items-center gap-1.5">
              <h3 className="font-semibold text-sm truncate max-w-[150px]">
                {user.username}
              </h3>
              {isCurrentUser && (
                <Badge variant="outline" className="text-[10px] px-1 py-0">
                  我
                </Badge>
              )}
            </div>

            {/* 邮箱 */}
            <p className="text-xs text-muted-foreground truncate max-w-[180px] mt-0.5">
              {user.email}
            </p>

            {/* 角色和状态标签 */}
            <div className="flex items-center gap-2 mt-2">
              <Badge variant={getRoleBadgeVariant()} className="text-xs">
                {user.role === 'admin' ? (
                  <Shield className="mr-1 h-3 w-3" />
                ) : (
                  <UserIcon className="mr-1 h-3 w-3" />
                )}
                {getRoleLabel()}
              </Badge>
              <Badge
                variant={user.isActive ? 'default' : 'secondary'}
                className={cn(
                  'text-xs',
                  user.isActive
                    ? 'bg-green-500/10 text-green-600 hover:bg-green-500/20'
                    : 'bg-muted text-muted-foreground'
                )}
              >
                {user.isActive ? '激活' : '禁用'}
              </Badge>
            </div>
          </div>

          {/* 存储使用进度 */}
          <div className="mt-4 space-y-1.5">
            <div className="flex items-center justify-between text-xs">
              <span className="text-muted-foreground">存储使用</span>
              <span className="font-medium">
                {formatStorageSize(user.storageUsed)} / {formatStorageSize(user.storageQuota)}
              </span>
            </div>
            <Progress
              value={user.storageUsagePercent}
              className={cn(
                'h-1.5',
                user.storageUsagePercent > 90 && '[&>div]:bg-destructive',
                user.storageUsagePercent > 75 && user.storageUsagePercent <= 90 && '[&>div]:bg-yellow-500'
              )}
            />
            <p className="text-[10px] text-muted-foreground text-right">
              {user.storageUsagePercent.toFixed(1)}%
            </p>
          </div>

          {/* 最后登录时间 */}
          {user.lastLoginAt && (
            <p className="text-[10px] text-muted-foreground text-center mt-3">
              最后登录: {new Date(user.lastLoginAt).toLocaleDateString('zh-CN')}
            </p>
          )}
        </CardContent>
      </Card>
    </motion.div>
  );
}
