'use client';

import { useTranslations } from 'next-intl';
import { User as UserIcon, Shield, Calendar, Clock } from 'lucide-react';
import { Badge } from '@/components/ui/badge';
import { cn } from '@/lib/utils';
import type { UserListItem } from '@/types/user';

/**
 * 用户头部组件 Props
 */
interface UserProfileHeaderProps {
  /** 用户数据 */
  user: UserListItem;
  /** 是否为当前登录用户 */
  isCurrentUser?: boolean;
  /** 自定义类名 */
  className?: string;
}

/**
 * 用户头部组件
 * 
 * 显示大头像、用户名、角色标签、状态
 * 
 * Requirements: 2.2, 2.3
 */
export function UserProfileHeader({
  user,
  isCurrentUser = false,
  className,
}: UserProfileHeaderProps) {
  const t = useTranslations('users');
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
      <span className="text-3xl font-semibold text-muted-foreground">
        {initial}
      </span>
    );
  };

  // 格式化日期
  const formatDate = (dateString: string) => {
    return new Date(dateString).toLocaleDateString(undefined, {
      year: 'numeric',
      month: 'long',
      day: 'numeric',
    });
  };

  return (
    <div className={cn('flex flex-col items-center text-center', className)}>
      {/* 大头像 */}
      <div
        className={cn(
          'w-24 h-24 rounded-full flex items-center justify-center overflow-hidden',
          'bg-muted border-4',
          user.isActive ? 'border-green-500/50' : 'border-muted-foreground/30'
        )}
      >
        {getAvatarContent()}
      </div>

      {/* 用户名 */}
      <div className="mt-4 flex items-center gap-2">
        <h3 className="text-xl font-semibold">{user.username}</h3>
        {isCurrentUser && (
          <Badge variant="outline" className="text-xs">
            {t('profile.me')}
          </Badge>
        )}
      </div>

      {/* 邮箱 */}
      <p className="text-sm text-muted-foreground mt-1">{user.email}</p>

      {/* 角色和状态标签 */}
      <div className="flex items-center gap-2 mt-3">
        <Badge
          variant={user.role === 'admin' ? 'default' : 'secondary'}
          className="text-xs"
        >
          {user.role === 'admin' ? (
            <Shield className="mr-1 h-3 w-3" />
          ) : (
            <UserIcon className="mr-1 h-3 w-3" />
          )}
          {user.role === 'admin' ? t('profile.admin') : t('profile.user')}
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
          {user.isActive ? t('profile.active') : t('profile.disabled')}
        </Badge>
      </div>

      {/* 时间信息 */}
      <div className="mt-4 space-y-1 text-xs text-muted-foreground">
        <div className="flex items-center justify-center gap-1">
          <Calendar className="h-3 w-3" />
          <span>{t('profile.createdAt', { date: formatDate(user.createdAt) })}</span>
        </div>
        {user.lastLoginAt && (
          <div className="flex items-center justify-center gap-1">
            <Clock className="h-3 w-3" />
            <span>{t('profile.lastLogin', { date: formatDate(user.lastLoginAt) })}</span>
          </div>
        )}
      </div>
    </div>
  );
}
