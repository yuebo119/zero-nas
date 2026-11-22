'use client';

import { useMemo } from 'react';
import { useTranslations } from 'next-intl';
import { Check, Minus } from 'lucide-react';
import { useRoleDefaults } from '@/hooks/usePermissions';
import { ALL_PERMISSIONS } from '@/lib/permissions';
import { FeaturePermission, type UserRole } from '@/types/user';

interface RolePermissionSummaryProps {
  /** 当前选中的角色 */
  role: UserRole;
  /** 自定义类名 */
  className?: string;
}

/**
 * 角色权限清单
 * 以服务端角色定义（/permissions/roles/{role}）为准展示该角色拥有的功能权限，
 * 避免前端各自维护一份角色权限表而与后端漂移
 */
export function RolePermissionSummary({ role, className }: RolePermissionSummaryProps) {
  const t = useTranslations('users.rolePermission');
  const { data: roleDefinition, isLoading } = useRoleDefaults(role);

  const granted = useMemo(() => {
    // 服务端返回的是权限名称字符串，前端枚举是数值，按名称比对
    const names = new Set(roleDefinition?.permissionList ?? []);
    return ALL_PERMISSIONS.map((perm) => ({
      ...perm,
      granted: names.has(FeaturePermission[perm.id]),
    }));
  }, [roleDefinition]);

  if (isLoading) {
    return (
      <div className={className}>
        <div className="h-20 animate-pulse rounded-md bg-muted" />
      </div>
    );
  }

  return (
    <div className={className}>
      <div className="flex items-center justify-between">
        <p className="text-sm font-medium">{roleDefinition?.displayName ?? role}</p>
        <p className="text-xs text-muted-foreground">
          {t('count', { granted: granted.filter((p) => p.granted).length, total: granted.length })}
        </p>
      </div>
      {roleDefinition?.description && (
        <p className="mt-0.5 text-xs text-muted-foreground">{roleDefinition.description}</p>
      )}
      <ul className="mt-2 grid gap-1 sm:grid-cols-2">
        {granted.map((perm) => (
          <li key={perm.id} className="flex items-center gap-1.5 text-xs">
            {perm.granted ? (
              <Check className="h-3.5 w-3.5 shrink-0 text-green-600" />
            ) : (
              <Minus className="h-3.5 w-3.5 shrink-0 text-muted-foreground/50" />
            )}
            <span className={perm.granted ? undefined : 'text-muted-foreground/70'}>
              {perm.name}
            </span>
          </li>
        ))}
      </ul>
    </div>
  );
}
