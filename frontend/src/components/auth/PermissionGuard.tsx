'use client';

/**
 * 权限路由守卫组件
 * 基于权限的路由保护，无权限时重定向到权限拒绝页面
 * 
 * Requirements: 8.4
 */

import { useEffect, useMemo, ReactNode } from 'react';
import { useRouter } from '@/i18n/navigation';
import { usePermissionStore } from '@/stores/permissionStore';
import { useAuthStore } from '@/stores/authStore';
import { FeaturePermission, UserRole } from '@/types/user';
import { Loader2 } from 'lucide-react';

/**
 * 权限守卫 Props
 */
interface PermissionGuardProps {
  /** 子组件 */
  children: ReactNode;
  /** 需要的功能权限（满足任一即可） */
  permissions?: FeaturePermission[];
  /** 需要的所有功能权限（必须全部满足） */
  allPermissions?: FeaturePermission[];
  /** 需要的角色（满足任一即可） */
  roles?: UserRole[];
  /** 需要的最低角色级别 */
  minRole?: UserRole;
  /** 无权限时的重定向路径，默认为 /access-denied */
  redirectTo?: string;
  /** 无权限时显示的内容（替代重定向） */
  fallback?: ReactNode;
  /** 是否在加载时显示加载状态 */
  showLoading?: boolean;
  /** 自定义加载组件 */
  loadingComponent?: ReactNode;
}

/**
 * 角色级别映射（数值越小级别越高）
 */
const ROLE_LEVEL: Record<UserRole, number> = {
  admin: 0,
  power: 1,
  user: 2,
  guest: 3,
};

/**
 * 权限路由守卫组件
 * 
 * 使用示例：
 * ```tsx
 * // 需要任一权限
 * <PermissionGuard permissions={[FeaturePermission.UserView, FeaturePermission.UserEdit]}>
 *   <UserManagement />
 * </PermissionGuard>
 * 
 * // 需要所有权限
 * <PermissionGuard allPermissions={[FeaturePermission.UserView, FeaturePermission.UserEdit]}>
 *   <UserManagement />
 * </PermissionGuard>
 * 
 * // 需要特定角色
 * <PermissionGuard roles={['admin', 'power']}>
 *   <AdminPanel />
 * </PermissionGuard>
 * 
 * // 需要最低角色级别
 * <PermissionGuard minRole="power">
 *   <PowerUserFeature />
 * </PermissionGuard>
 * 
 * // 使用 fallback 替代重定向
 * <PermissionGuard permissions={[FeaturePermission.UserView]} fallback={<NoAccess />}>
 *   <UserManagement />
 * </PermissionGuard>
 * ```
 */
export function PermissionGuard({
  children,
  permissions,
  allPermissions,
  roles,
  minRole,
  redirectTo = '/access-denied',
  fallback,
  showLoading = true,
  loadingComponent,
}: PermissionGuardProps) {
  const router = useRouter();
  const { user, isAuthenticated, isLoading: authLoading } = useAuthStore();
  const {
    hasAnyPermission,
    hasAllPermissions,
    isLoading: permissionLoading,
  } = usePermissionStore();

  // 检查是否有权限
  const hasAccess = useMemo(() => {
    // 未登录时无权限
    if (!isAuthenticated || !user) {
      return false;
    }

    // 管理员拥有所有权限
    if (user.role === 'admin') {
      return true;
    }

    // 检查角色
    if (roles && roles.length > 0) {
      if (!roles.includes(user.role)) {
        return false;
      }
    }

    // 检查最低角色级别
    if (minRole) {
      const userLevel = ROLE_LEVEL[user.role];
      const requiredLevel = ROLE_LEVEL[minRole];
      if (userLevel > requiredLevel) {
        return false;
      }
    }

    // 检查任一权限
    if (permissions && permissions.length > 0) {
      if (!hasAnyPermission(permissions)) {
        return false;
      }
    }

    // 检查所有权限
    if (allPermissions && allPermissions.length > 0) {
      if (!hasAllPermissions(allPermissions)) {
        return false;
      }
    }

    return true;
  }, [
    isAuthenticated,
    user,
    roles,
    minRole,
    permissions,
    allPermissions,
    hasAnyPermission,
    hasAllPermissions,
  ]);

  // 加载中
  const isLoading = authLoading || permissionLoading;

  // 无权限时重定向
  useEffect(() => {
    if (!isLoading && !hasAccess && !fallback) {
      router.replace(redirectTo);
    }
  }, [isLoading, hasAccess, fallback, redirectTo, router]);

  // 加载状态
  if (isLoading && showLoading) {
    if (loadingComponent) {
      return <>{loadingComponent}</>;
    }
    return (
      <div className="flex items-center justify-center min-h-[200px]">
        <Loader2 className="h-8 w-8 animate-spin text-muted-foreground" />
      </div>
    );
  }

  // 无权限
  if (!hasAccess) {
    if (fallback) {
      return <>{fallback}</>;
    }
    // 等待重定向
    return null;
  }

  // 有权限，渲染子组件
  return <>{children}</>;
}

/**
 * 权限检查 Hook
 * 用于在组件内部检查权限
 */
export function usePermissionGuard(options: {
  permissions?: FeaturePermission[];
  allPermissions?: FeaturePermission[];
  roles?: UserRole[];
  minRole?: UserRole;
}) {
  const { user, isAuthenticated } = useAuthStore();
  const { hasAnyPermission, hasAllPermissions } = usePermissionStore();

  return useMemo(() => {
    // 未登录时无权限
    if (!isAuthenticated || !user) {
      return { hasAccess: false, reason: 'not_authenticated' };
    }

    // 管理员拥有所有权限
    if (user.role === 'admin') {
      return { hasAccess: true, reason: 'admin' };
    }

    // 检查角色
    if (options.roles && options.roles.length > 0) {
      if (!options.roles.includes(user.role)) {
        return { hasAccess: false, reason: 'role_mismatch' };
      }
    }

    // 检查最低角色级别
    if (options.minRole) {
      const userLevel = ROLE_LEVEL[user.role];
      const requiredLevel = ROLE_LEVEL[options.minRole];
      if (userLevel > requiredLevel) {
        return { hasAccess: false, reason: 'insufficient_role_level' };
      }
    }

    // 检查任一权限
    if (options.permissions && options.permissions.length > 0) {
      if (!hasAnyPermission(options.permissions)) {
        return { hasAccess: false, reason: 'missing_permission' };
      }
    }

    // 检查所有权限
    if (options.allPermissions && options.allPermissions.length > 0) {
      if (!hasAllPermissions(options.allPermissions)) {
        return { hasAccess: false, reason: 'missing_all_permissions' };
      }
    }

    return { hasAccess: true, reason: 'granted' };
  }, [
    isAuthenticated,
    user,
    options.roles,
    options.minRole,
    options.permissions,
    options.allPermissions,
    hasAnyPermission,
    hasAllPermissions,
  ]);
}

/**
 * 仅管理员可访问的守卫
 */
export function AdminGuard({
  children,
  fallback,
  redirectTo = '/access-denied',
}: {
  children: ReactNode;
  fallback?: ReactNode;
  redirectTo?: string;
}) {
  return (
    <PermissionGuard roles={['admin']} fallback={fallback} redirectTo={redirectTo}>
      {children}
    </PermissionGuard>
  );
}

/**
 * 高级用户及以上可访问的守卫
 */
export function PowerUserGuard({
  children,
  fallback,
  redirectTo = '/access-denied',
}: {
  children: ReactNode;
  fallback?: ReactNode;
  redirectTo?: string;
}) {
  return (
    <PermissionGuard minRole="power" fallback={fallback} redirectTo={redirectTo}>
      {children}
    </PermissionGuard>
  );
}

/**
 * 普通用户及以上可访问的守卫（排除访客）
 */
export function UserGuard({
  children,
  fallback,
  redirectTo = '/access-denied',
}: {
  children: ReactNode;
  fallback?: ReactNode;
  redirectTo?: string;
}) {
  return (
    <PermissionGuard minRole="user" fallback={fallback} redirectTo={redirectTo}>
      {children}
    </PermissionGuard>
  );
}

export default PermissionGuard;
