'use client';

/**
 * 角色选择组件
 * 支持 Admin、Power、User、Guest 四种角色选择
 * 显示角色描述和默认配额信息
 * 
 * Requirements: 8.5
 */

import { useMemo } from 'react';
import { useTranslations } from 'next-intl';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { Badge } from '@/components/ui/badge';
import { cn } from '@/lib/utils';
import {
  UserRole,
  UserRoleDisplayName,
  UserRoleDescription,
  DefaultRoleQuotas,
} from '@/types/user';
import { formatStorageSize } from '@/hooks/useQuota';
import { Shield, Crown, User, UserMinus } from 'lucide-react';

interface RoleSelectorProps {
  /** 当前选中的角色 */
  value: UserRole;
  /** 角色变更回调 */
  onChange: (role: UserRole) => void;
  /** 是否禁用 */
  disabled?: boolean;
  /** 是否显示配额信息 */
  showQuotaInfo?: boolean;
  /** 自定义类名 */
  className?: string;
  /** 排除的角色（不显示） */
  excludeRoles?: UserRole[];
}

/**
 * 角色图标映射
 */
const RoleIcon: Record<UserRole, React.ComponentType<{ className?: string }>> = {
  admin: Crown,
  power: Shield,
  user: User,
  guest: UserMinus,
};

/**
 * 角色颜色映射
 */
const RoleColor: Record<UserRole, string> = {
  admin: 'text-red-500',
  power: 'text-orange-500',
  user: 'text-blue-500',
  guest: 'text-gray-500',
};

/**
 * 角色徽章颜色映射
 */
const RoleBadgeVariant: Record<UserRole, 'destructive' | 'default' | 'secondary' | 'outline'> = {
  admin: 'destructive',
  power: 'default',
  user: 'secondary',
  guest: 'outline',
};

/**
 * 角色选择组件
 */
export function RoleSelector({
  value,
  onChange,
  disabled = false,
  showQuotaInfo = true,
  className,
  excludeRoles = [],
}: RoleSelectorProps) {
  const t = useTranslations('users');
  // 可选角色列表
  const availableRoles = useMemo(() => {
    const allRoles: UserRole[] = ['admin', 'power', 'user', 'guest'];
    return allRoles.filter((role) => !excludeRoles.includes(role));
  }, [excludeRoles]);

  // 当前角色信息
  const currentRoleInfo = useMemo(() => {
    const quota = DefaultRoleQuotas[value];
    return {
      displayName: t(`role.${value}`),
      description: t(`role.${value}Desc`),
      storageLimit: quota.unlimitedStorage ? t('quota.unlimited') : formatStorageSize(quota.storageLimit),
      singleFileLimit: quota.singleFileLimit < 0 ? t('quota.unlimited') : formatStorageSize(quota.singleFileLimit),
    };
  }, [value, t]);

  const Icon = RoleIcon[value];

  return (
    <div className={cn('space-y-2', className)}>
      <Select
        value={value}
        onValueChange={(v) => onChange(v as UserRole)}
        disabled={disabled}
      >
        <SelectTrigger className="w-full">
          <SelectValue>
            <div className="flex items-center gap-2">
              <Icon className={cn('h-4 w-4', RoleColor[value])} />
              <span>{currentRoleInfo.displayName}</span>
            </div>
          </SelectValue>
        </SelectTrigger>
        <SelectContent>
          {availableRoles.map((role) => {
            const RoleIconComponent = RoleIcon[role];
            const quota = DefaultRoleQuotas[role];
            const storageText = quota.unlimitedStorage
              ? t('role.unlimitedStorage')
              : formatStorageSize(quota.storageLimit);

            return (
              <SelectItem key={role} value={role}>
                <div className="flex items-center gap-3 py-1">
                  <RoleIconComponent className={cn('h-4 w-4', RoleColor[role])} />
                  <div className="flex-1">
                    <div className="flex items-center gap-2">
                      <span className="font-medium">{t(`role.${role}`)}</span>
                      <Badge variant={RoleBadgeVariant[role]} className="text-xs">
                        {storageText}
                      </Badge>
                    </div>
                    <p className="text-xs text-muted-foreground mt-0.5">
                      {t(`role.${role}Desc`)}
                    </p>
                  </div>
                </div>
              </SelectItem>
            );
          })}
        </SelectContent>
      </Select>

      {/* 配额信息提示 */}
      {showQuotaInfo && (
        <div className="text-xs text-muted-foreground bg-muted/50 rounded-md p-2 space-y-1">
          <div className="flex justify-between">
            <span>{t('quota.defaultStorageQuota')}</span>
            <span className="font-medium">{currentRoleInfo.storageLimit}</span>
          </div>
          <div className="flex justify-between">
            <span>{t('quota.defaultSingleFileLimit')}</span>
            <span className="font-medium">{currentRoleInfo.singleFileLimit}</span>
          </div>
        </div>
      )}
    </div>
  );
}

/**
 * 角色徽章组件
 * 用于在列表中显示用户角色
 */
export function RoleBadge({
  role,
  showIcon = true,
  className,
}: {
  role: UserRole;
  showIcon?: boolean;
  className?: string;
}) {
  const t = useTranslations('users');
  const Icon = RoleIcon[role];

  return (
    <Badge variant={RoleBadgeVariant[role]} className={cn('gap-1', className)}>
      {showIcon && <Icon className="h-3 w-3" />}
      {t(`role.${role}`)}
    </Badge>
  );
}

/**
 * 角色标签组件
 * 用于显示角色名称和颜色
 */
export function RoleLabel({
  role,
  showIcon = true,
  className,
}: {
  role: UserRole;
  showIcon?: boolean;
  className?: string;
}) {
  const t = useTranslations('users');
  const Icon = RoleIcon[role];

  return (
    <span className={cn('inline-flex items-center gap-1', RoleColor[role], className)}>
      {showIcon && <Icon className="h-4 w-4" />}
      {t(`role.${role}`)}
    </span>
  );
}

export default RoleSelector;
