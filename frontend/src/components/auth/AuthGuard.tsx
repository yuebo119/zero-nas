"use client";

import { useEffect, useRef, useState } from "react";
import { useTranslations } from "next-intl";
import { useRouter, usePathname } from "@/i18n/navigation";
import { useAuthStore } from "@/stores/authStore";
import { useAuth } from "@/hooks/useAuth";
import { ROUTES } from "@/lib/constants";

/**
 * 路由守卫组件属性
 */
interface AuthGuardProps {
  /** 子组件 */
  children: React.ReactNode;
  /** 是否需要管理员权限 */
  requireAdmin?: boolean;
  /** 自定义加载组件 */
  loadingComponent?: React.ReactNode;
  /** 自定义无权限组件 */
  unauthorizedComponent?: React.ReactNode;
}

/**
 * 默认加载组件 - 轻量级骨架屏
 */
function DefaultLoading() {
  const t = useTranslations('common.authGuard');

  return (
    <div className="min-h-screen flex items-center justify-center bg-background">
      <div className="flex flex-col items-center gap-3">
        <div className="relative">
          <div className="w-10 h-10 border-3 border-primary/20 rounded-full" />
          <div className="absolute top-0 left-0 w-10 h-10 border-3 border-primary border-t-transparent rounded-full animate-spin" />
        </div>
        <p className="text-sm text-muted-foreground">{t('loading')}</p>
      </div>
    </div>
  );
}

/**
 * 默认无权限组件
 */
function DefaultUnauthorized() {
  const t = useTranslations('common.authGuard');
  const router = useRouter();
  
  return (
    <div className="min-h-screen flex items-center justify-center bg-background">
      <div className="flex flex-col items-center gap-6 max-w-md text-center p-6">
        {/* 图标 */}
        <div className="w-16 h-16 rounded-full bg-destructive/10 flex items-center justify-center">
          <svg 
            className="w-8 h-8 text-destructive" 
            fill="none" 
            stroke="currentColor" 
            viewBox="0 0 24 24"
          >
            <path 
              strokeLinecap="round" 
              strokeLinejoin="round" 
              strokeWidth={2} 
              d="M12 9v2m0 4h.01m-6.938 4h13.856c1.54 0 2.502-1.667 1.732-3L13.732 4c-.77-1.333-2.694-1.333-3.464 0L3.34 16c-.77 1.333.192 3 1.732 3z" 
            />
          </svg>
        </div>
        
        {/* 标题和描述 */}
        <div className="space-y-2">
          <h2 className="text-xl font-semibold">{t('accessDenied')}</h2>
          <p className="text-muted-foreground">
            {t('accessDeniedDesc')}
          </p>
        </div>
        
        {/* 操作按钮 */}
        <div className="flex gap-3">
          <button
            onClick={() => router.back()}
            className="px-4 py-2 text-sm border border-input rounded-md hover:bg-accent transition-colors"
          >
            {t('goBack')}
          </button>
          <button
            onClick={() => router.push(ROUTES.DASHBOARD)}
            className="px-4 py-2 text-sm bg-primary text-primary-foreground rounded-md hover:bg-primary/90 transition-colors"
          >
            {t('goHome')}
          </button>
        </div>
      </div>
    </div>
  );
}

/**
 * 路由守卫组件
 * 
 * 用于保护需要认证的页面，功能包括：
 * - 检查用户是否已登录
 * - 检查用户是否有管理员权限（可选）
 * - 未登录时重定向到登录页
 * - 无权限时显示无权限页面
 * 
 * @example
 * ```tsx
 * // 基本用法 - 只需要登录
 * <AuthGuard>
 *   <DashboardPage />
 * </AuthGuard>
 * 
 * // 需要管理员权限
 * <AuthGuard requireAdmin>
 *   <AdminPage />
 * </AuthGuard>
 * ```
 */
export function AuthGuard({
  children,
  requireAdmin = false,
  loadingComponent,
  unauthorizedComponent,
}: AuthGuardProps) {
  const router = useRouter();
  const pathname = usePathname();
  const { checkAuth } = useAuth();
  const { isAuthenticated, isLoading, user } = useAuthStore();
  
  // 本地加载状态，用于首次检查
  const [isChecking, setIsChecking] = useState(true);
  const [authCheckTimedOut, setAuthCheckTimedOut] = useState(false);
  const tErrors = useTranslations('errors');
  const tCommon = useTranslations('common');

  // next-intl 的 router 与 useCallback 链上的 router 依赖在渲染间不保证稳定，
  // 用 ref 持有最新引用，避免它们进入 effect 依赖导致 effect 每次渲染都重跑
  const routerRef = useRef(router);
  routerRef.current = router;
  const checkAuthRef = useRef(checkAuth);
  checkAuthRef.current = checkAuth;

  useEffect(() => {
    let cancelled = false;
    let timedOut = false;
    let timeoutId: ReturnType<typeof setTimeout> | undefined;
    setAuthCheckTimedOut(false);

    const verifyAuth = async () => {
      // 如果已经认证且不在加载中，直接完成检查
      if (isAuthenticated && !isLoading) {
        setIsChecking(false);
        return;
      }

      // 超时只显示可重试状态，不能在认证请求仍在途时把用户踢到登录页。
      timeoutId = setTimeout(() => {
        timedOut = true;
        setAuthCheckTimedOut(true);
        setIsChecking(false);
      }, 3000);

      const isValid = await checkAuthRef.current();
      clearTimeout(timeoutId);

      // 检查期间组件已卸载、路由已变化或已进入超时状态，丢弃过期结果。
      if (cancelled || timedOut) return;

      if (!isValid) {
        const redirectUrl = encodeURIComponent(pathname);
        routerRef.current.replace(`${ROUTES.LOGIN}?redirect=${redirectUrl}`);
      }

      setIsChecking(false);
    };

    verifyAuth();

    return () => {
      cancelled = true;
      if (timeoutId) clearTimeout(timeoutId);
    };
    // 依赖只保留 pathname 与 isAuthenticated。曾把 isLoading 列入依赖，
    // 而 checkAuth 内部会切换 isLoading，未登录时 effect 无限重跑、
    // 每分钟打出两万多次 /users/me 请求；checkAuth 现已做在途去重，
    // router 与 checkAuth 经 ref 读取，不进依赖。
    // eslint-disable-next-line react-hooks/exhaustive-deps -- isLoading/checkAuth/router 的取舍见上方说明
  }, [pathname, isAuthenticated]);

  if (authCheckTimedOut) {
    return (
      <div role="alert" className="min-h-screen flex items-center justify-center bg-background">
        <div className="flex flex-col items-center gap-3">
          <p>{tErrors('requestTimeout')}</p>
          <button type="button" className="text-primary underline" onClick={() => window.location.reload()}>
            {tCommon('retry')}
          </button>
        </div>
      </div>
    );
  }

  // 正在检查认证状态
  if (isChecking || isLoading) {
    return <>{loadingComponent || <DefaultLoading />}</>;
  }

  // 未认证（理论上不会到达这里，因为会被重定向）
  if (!isAuthenticated) {
    return null;
  }

  // 需要管理员权限但用户不是管理员
  if (requireAdmin && user?.role !== "admin") {
    return <>{unauthorizedComponent || <DefaultUnauthorized />}</>;
  }

  // 认证通过，渲染子组件
  return <>{children}</>;
}

/**
 * 高阶组件：为页面添加认证保护
 * 
 * @param Component - 需要保护的组件
 * @param options - 配置选项
 * @returns 包装后的组件
 * 
 * @example
 * ```tsx
 * // 基本用法
 * export default withAuth(DashboardPage);
 * 
 * // 需要管理员权限
 * export default withAuth(AdminPage, { requireAdmin: true });
 * ```
 */
export function withAuth<P extends object>(
  Component: React.ComponentType<P>,
  options: Omit<AuthGuardProps, "children"> = {}
) {
  return function ProtectedComponent(props: P) {
    return (
      <AuthGuard {...options}>
        <Component {...props} />
      </AuthGuard>
    );
  };
}

