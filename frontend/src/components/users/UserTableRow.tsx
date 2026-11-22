'use client';

import { useTranslations } from 'next-intl';
import { motion } from 'framer-motion';
import {
  MoreHorizontal,
  Edit,
  Key,
  Lock,
  Unlock,
  Trash2,
  RefreshCw,
  User as UserIcon,
  Shield,
} from 'lucide-react';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import { Progress } from '@/components/ui/progress';
import { TableCell } from '@/components/ui/table';
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu';
import { cn, formatStorageSize } from '@/lib/utils';
import type { UserListItem } from '@/types/user';
import type { UserQuickAction } from './UserCard';

/**
 * 用户表格行组件 Props
 */
interface UserTableRowProps {
  /** 用户数据 */
  user: UserListItem;
  /** 是否选中 */
  isSelected: boolean;
  /** 是否为当前登录用户 */
  isCurrentUser: boolean;
  /** 选择状态变更回调 */
  onSelect: (selected: boolean) => void;
  /** 点击行回调（打开详情面板） */
  onClick: () => void;
  /** 快捷操作回调 */
  onQuickAction: (action: UserQuickAction) => void;
}

/**
 * 行动画变体
 */
const rowVariants = {
  hidden: { opacity: 0, x: -20 },
  visible: {
    opacity: 1,
    x: 0,
    transition: { duration: 0.2 },
  },
  exit: {
    opacity: 0,
    x: 20,
    transition: { duration: 0.15 },
  },
};

/**
 * 用户表格行组件
 * 
 * 显示完整用户信息列，支持选择和操作菜单
 * 
 * Requirements: 1.5
 */
export function UserTableRow({
  user,
  isSelected,
  isCurrentUser,
  onSelect,
  onClick,
  onQuickAction,
}: UserTableRowProps) {
  const t = useTranslations('users');
  const tc = useTranslations('common');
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
    const initial = user.username.charAt(0).toUpperCase();
    return (
      <span className="text-sm font-semibold text-muted-foreground">
        {initial}
      </span>
    );
  };

  // 处理行点击
  const handleRowClick = (e: React.MouseEvent) => {
    if ((e.target as HTMLElement).closest('[data-no-row-click]')) {
      return;
    }
    onClick();
  };

  return (
    <motion.tr
      variants={rowVariants}
      initial="hidden"
      animate="visible"
      exit="exit"
      layout
      className={cn(
        'cursor-pointer transition-colors hover:bg-muted/50',
        isSelected && 'bg-primary/5'
      )}
      onClick={handleRowClick}
    >
      {/* 复选框 */}
      <TableCell className="w-[50px]" data-no-row-click>
        <Checkbox
          checked={isSelected}
          onCheckedChange={onSelect}
          aria-label={t('table.selectUser', { username: user.username })}
        />
      </TableCell>

      {/* 用户信息 */}
      <TableCell>
        <div className="flex items-center gap-3">
          <div
            className={cn(
              'w-9 h-9 rounded-full flex items-center justify-center overflow-hidden',
              'bg-muted border',
              user.isActive ? 'border-green-500/50' : 'border-muted-foreground/30'
            )}
          >
            {getAvatarContent()}
          </div>
          <div>
            <div className="flex items-center gap-1.5">
              <span className="font-medium text-sm">{user.username}</span>
              {isCurrentUser && (
                <Badge variant="outline" className="text-[10px] px-1 py-0">
                  {t('table.me')}
                </Badge>
              )}
            </div>
            <span className="text-xs text-muted-foreground">{user.email}</span>
          </div>
        </div>
      </TableCell>

      {/* 角色 */}
      <TableCell>
        <Badge
          variant={user.role === 'admin' ? 'default' : 'secondary'}
          className="text-xs"
        >
          {user.role === 'admin' ? (
            <Shield className="mr-1 h-3 w-3" />
          ) : (
            <UserIcon className="mr-1 h-3 w-3" />
          )}
          {user.role === 'admin' ? t('filter.admin') : t('filter.user')}
        </Badge>
      </TableCell>

      {/* 状态 */}
      <TableCell>
        <Badge
          variant={user.isActive ? 'default' : 'secondary'}
          className={cn(
            'text-xs',
            user.isActive
              ? 'bg-green-500/10 text-green-600 hover:bg-green-500/20'
              : 'bg-muted text-muted-foreground'
          )}
        >
          {user.isActive ? t('status.active') : t('status.disabled')}
        </Badge>
      </TableCell>

      {/* 存储使用 */}
      <TableCell>
        <div className="space-y-1 min-w-[120px]">
          <div className="flex items-center justify-between text-xs">
            <span>{formatStorageSize(user.storageUsed)}</span>
            <span className="text-muted-foreground">
              / {formatStorageSize(user.storageQuota)}
            </span>
          </div>
          <Progress
            value={user.storageUsagePercent}
            className={cn(
              'h-1',
              user.storageUsagePercent > 90 && '[&>div]:bg-destructive',
              user.storageUsagePercent > 75 && user.storageUsagePercent <= 90 && '[&>div]:bg-yellow-500'
            )}
          />
        </div>
      </TableCell>

      {/* 最后登录 */}
      <TableCell className="text-xs text-muted-foreground">
        {user.lastLoginAt
          ? new Date(user.lastLoginAt).toLocaleDateString()
          : '-'}
      </TableCell>

      {/* 操作 */}
      <TableCell data-no-row-click>
        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <Button variant="ghost" size="icon" className="h-8 w-8">
              <MoreHorizontal className="h-4 w-4" />
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end">
            <DropdownMenuItem onClick={() => onQuickAction('edit')}>
              <Edit className="mr-2 h-4 w-4" />
              {tc('actions.edit')}
            </DropdownMenuItem>
            <DropdownMenuItem onClick={() => onQuickAction('resetPassword')}>
              <Key className="mr-2 h-4 w-4" />
              {t('actions.resetPassword')}
            </DropdownMenuItem>
            {!isCurrentUser && (
              <>
                <DropdownMenuSeparator />
                <DropdownMenuItem onClick={() => onQuickAction('unlock')}>
                  <Unlock className="mr-2 h-4 w-4" />
                  {t('actions.unlock')}
                </DropdownMenuItem>
                <DropdownMenuItem onClick={() => onQuickAction('recalculate')}>
                  <RefreshCw className="mr-2 h-4 w-4" />
                  {t('actions.recalculate')}
                </DropdownMenuItem>
                <DropdownMenuItem onClick={() => onQuickAction('toggleStatus')}>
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
                </DropdownMenuItem>
                <DropdownMenuItem
                  onClick={() => onQuickAction('delete')}
                  className="text-destructive focus:text-destructive"
                >
                  <Trash2 className="mr-2 h-4 w-4" />
                  {tc('actions.delete')}
                </DropdownMenuItem>
              </>
            )}
          </DropdownMenuContent>
        </DropdownMenu>
      </TableCell>
    </motion.tr>
  );
}
