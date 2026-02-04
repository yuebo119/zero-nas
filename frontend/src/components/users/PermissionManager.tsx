'use client';

import { Check, Shield, User as UserIcon } from 'lucide-react';
import { Badge } from '@/components/ui/badge';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { cn } from '@/lib/utils';
import {
  getPermissionsByCategory,
  CATEGORY_LABELS,
  type PermissionInfo,
} from '@/lib/permissions';
import type { UserRole } from '@/types/user';

/**
 * 权限管理组件 Props
 */
interface PermissionManagerProps {
  /** 当前角色 */
  role: UserRole;
  /** 角色变更回调 */
  onRoleChange?: (role: UserRole) => void;
  /** 是否只读 */
  readonly?: boolean;
  /** 自定义类名 */
  className?: string;
}

/**
 * 角色选项
 */
const ROLE_OPTIONS: Array<{
  value: UserRole;
  label: string;
  description: string;
  icon: React.ReactNode;
}> = [
  {
    value: 'admin',
    label: '管理员',
    description: '拥有系统所有权限',
    icon: <Shield className="h-5 w-5" />,
  },
  {
    value: 'user',
    label: '普通用户',
    description: '仅拥有文件管理权限',
    icon: <UserIcon className="h-5 w-5" />,
  },
];

/**
 * 权限管理组件
 * 
 * 可视化展示角色选项和对应的权限列表
 * 
 * Requirements: 4.1, 4.2, 4.5
 */
export function PermissionManager({
  role,
  onRoleChange,
  readonly = false,
  className,
}: PermissionManagerProps) {
  const permissionsByCategory = getPermissionsByCategory(role);

  return (
    <div className={cn('space-y-4', className)}>
      {/* 角色选择 */}
      {!readonly && onRoleChange && (
        <div className="space-y-2">
          <h4 className="text-sm font-medium">选择角色</h4>
          <div className="grid grid-cols-2 gap-3">
            {ROLE_OPTIONS.map((option) => (
              <button
                key={option.value}
                type="button"
                onClick={() => onRoleChange(option.value)}
                className={cn(
                  'flex items-start gap-3 p-3 rounded-lg border text-left transition-all',
                  role === option.value
                    ? 'border-primary bg-primary/5 ring-2 ring-primary/20'
                    : 'border-input hover:border-primary/50 hover:bg-muted/50'
                )}
              >
                <div
                  className={cn(
                    'p-2 rounded-full',
                    role === option.value
                      ? 'bg-primary text-primary-foreground'
                      : 'bg-muted text-muted-foreground'
                  )}
                >
                  {option.icon}
                </div>
                <div>
                  <div className="font-medium text-sm">{option.label}</div>
                  <div className="text-xs text-muted-foreground">
                    {option.description}
                  </div>
                </div>
              </button>
            ))}
          </div>
        </div>
      )}

      {/* 权限列表 */}
      <div className="space-y-3">
        <h4 className="text-sm font-medium">权限列表</h4>
        {Object.entries(permissionsByCategory).map(([category, permissions]) => (
          <Card key={category} className="overflow-hidden">
            <CardHeader className="py-2 px-3 bg-muted/50">
              <CardTitle className="text-xs font-medium">
                {CATEGORY_LABELS[category] || category}
              </CardTitle>
            </CardHeader>
            <CardContent className="p-0">
              <div className="divide-y">
                {permissions.map((permission: PermissionInfo) => (
                  <div
                    key={permission.id}
                    className="flex items-center justify-between px-3 py-2"
                  >
                    <div>
                      <div className="text-sm font-medium">{permission.name}</div>
                      <div className="text-xs text-muted-foreground">
                        {permission.description}
                      </div>
                    </div>
                    <Badge variant="secondary" className="text-xs">
                      <Check className="mr-1 h-3 w-3" />
                      已授权
                    </Badge>
                  </div>
                ))}
              </div>
            </CardContent>
          </Card>
        ))}
      </div>
    </div>
  );
}
