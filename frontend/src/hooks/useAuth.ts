'use client';

import { useCallback, useEffect, useRef } from 'react';
import { useRouter } from '@/i18n/navigation';
import { clearAppQueryCache } from '@/providers/QueryProvider';
import { useAuthStore } from '@/stores/authStore';
import { usePermissionStore } from '@/stores/permissionStore';
import { useQuotaStore } from '@/stores/quotaStore';
import { useFileStore } from '@/stores/fileStore';
import { api, ApiResponse, saveTokens } from '@/lib/api';
import { ROUTES } from '@/lib/constants';
import type { User, LoginRequest, RegisterRequest, AuthResult, TokenInfo } from '@/types/user';

/**
 * 认证相关的自定义 Hook
 * 提供登录、注册、登出、Token 刷新等认证功能
 * 
 * 功能：
 * - 用户登录/注册
 * - 自动 Token 刷新
 * - 登出处理
 * - 认证状态检查
 */

// Token 刷新间隔（提前 5 分钟刷新，JWT 有效期 480 分钟）
const TOKEN_REFRESH_INTERVAL = 55 * 60 * 1000; // 55 分钟

/**
 * 认证检查在途 Promise。
 * checkAuth 会被 AuthGuard 挂载、路由变化等多处触发，并发调用复用同一次
 * 请求，避免重复打 /users/me 与 /auth/refresh。修复前未登录时这两个端点
 * 一分钟会被打两万多次（AuthGuard effect 依赖 isLoading，而 checkAuth
 * 每次切换 isLoading 都会重跑 effect，形成自持循环，后端日志实测
 * 26286 次 /users/me / 分钟）。
 */
let authCheckInFlight: Promise<boolean> | null = null;

/**
 * 全局单飞刷新：多个 useAuth 实例（DashboardLayout 与 AuthGuard）各有独立定时器，
 * 同时触发会带同一个旧 refresh cookie 并发请求，后端重放检测会撤销整个令牌家族。
 */
let refreshInFlight: Promise<TokenInfo | null> | null = null;

export function useAuth() {
  const router = useRouter();
  const { 
    user, 
    isAuthenticated, 
    isLoading,
    login: setAuth, 
    logout: clearAuth, 
    updateUser,
    setLoading,
    setUser 
  } = useAuthStore();
  
  // Token 刷新定时器引用
  const refreshTimerRef = useRef<NodeJS.Timeout | null>(null);

  /**
   * 清理上一个会话的客户端状态。
   * QueryClient 是 layout 级单例，query key 不含 userId；不清理会让下一个登录
   * 用户在 staleTime 内看到上一个用户的文件/通知/用户列表缓存。
   */
  const resetClientState = useCallback(() => {
    clearAppQueryCache();
    usePermissionStore.getState().reset();
    useQuotaStore.getState().reset();
    useFileStore.getState().reset();
  }, []);

  /**
   * 停止 Token 自动刷新
   * 使用 useRef 避免循环依赖
   */
  const stopTokenRefresh = useCallback(() => {
    if (refreshTimerRef.current) {
      clearInterval(refreshTimerRef.current);
      refreshTimerRef.current = null;
    }
  }, []);

  /**
   * 刷新 Token
   * @returns 新的 Token 信息
   */
  const refreshToken = useCallback((): Promise<TokenInfo | null> => {
    if (refreshInFlight) {
      return refreshInFlight;
    }

    refreshInFlight = (async () => {
      try {
        // Cookie 模式：直接调用 refresh 端点，Refresh Token 由 httpOnly Cookie 自动发送
        const response = await api.post<ApiResponse<TokenInfo>>('/auth/refresh', {});

        if (response.data.success && response.data.data) {
          const { accessToken, refreshToken: newRefreshToken, expiresIn } = response.data.data;

          // 向后兼容：也保存到 localStorage
          saveTokens(accessToken, newRefreshToken);

          return { accessToken, refreshToken: newRefreshToken, expiresIn };
        }

        return null;
      } catch (error) {
        console.error('Token 刷新失败:', error);
        clearAuth();
        return null;
      } finally {
        refreshInFlight = null;
      }
    })();

    return refreshInFlight;
  }, [clearAuth]);

  /**
   * 启动 Token 自动刷新
   */
  const startTokenRefresh = useCallback(() => {
    // 清除已有的定时器
    if (refreshTimerRef.current) {
      clearInterval(refreshTimerRef.current);
      refreshTimerRef.current = null;
    }
    
    // 设置新的定时器
    refreshTimerRef.current = setInterval(async () => {
      const result = await refreshToken();
      if (!result) {
        // 刷新失败，停止定时器并登出
        if (refreshTimerRef.current) {
          clearInterval(refreshTimerRef.current);
          refreshTimerRef.current = null;
        }
        clearAuth();
        router.push(ROUTES.LOGIN);
      }
    }, TOKEN_REFRESH_INTERVAL);
  }, [refreshToken, clearAuth, router]);

  /**
   * 用户登录
   * @param credentials - 登录凭据
   * @returns 认证结果
   */
  const login = useCallback(async (credentials: LoginRequest): Promise<AuthResult> => {
    const response = await api.post<ApiResponse<AuthResult>>('/auth/login', credentials);
    
    if (response.data.success && response.data.data) {
      const { user, tokens, permissions } = response.data.data;
      resetClientState();
      setAuth(user, tokens);
      // 权限 Store 此前从未被任何页面水合，非管理员侧边栏只剩 Dashboard。
      if (permissions) {
        usePermissionStore.getState().setPermissions(permissions);
      }
      
      // 启动 Token 自动刷新
      startTokenRefresh();
      
      return { user, tokens };
    }
    
    throw response.data.error || new Error('登录失败');
  }, [setAuth, startTokenRefresh, resetClientState]);

  /**
   * 用户注册
   * @param data - 注册数据
   * @returns 认证结果
   */
  const register = useCallback(async (data: Omit<RegisterRequest, 'confirmPassword'>): Promise<AuthResult> => {
    const response = await api.post<ApiResponse<AuthResult>>('/auth/register', data);
    
    if (response.data.success && response.data.data) {
      const { user, tokens, permissions } = response.data.data;
      resetClientState();
      setAuth(user, tokens);
      if (permissions) {
        usePermissionStore.getState().setPermissions(permissions);
      }
      
      // 启动 Token 自动刷新
      startTokenRefresh();
      
      return { user, tokens };
    }
    
    throw response.data.error || new Error('注册失败');
  }, [setAuth, startTokenRefresh, resetClientState]);

  /**
   * 用户登出
   */
  const logout = useCallback(async (): Promise<void> => {
    // 停止 Token 刷新
    stopTokenRefresh();
    
    try {
      // 调用后端登出 API
      await api.post('/auth/logout');
    } catch {
      // 即使 API 调用失败，也清除本地状态
      console.warn('登出 API 调用失败，但仍清除本地状态');
    } finally {
      // 清除认证状态与所有用户级缓存（防止同 tab 换号后读到上一用户数据）
      clearAuth();
      resetClientState();
      // 跳转到登录页
      router.push(ROUTES.LOGIN);
    }
  }, [clearAuth, router, stopTokenRefresh, resetClientState]);

  /**
   * 获取当前用户信息
   * @returns 用户信息
   */
  const fetchCurrentUser = useCallback(async (): Promise<User | null> => {
    try {
      const response = await api.get<ApiResponse<User>>('/users/me');
      
      if (response.data.success && response.data.data) {
        const userData = response.data.data;
        setUser(userData);
        return userData;
      }
      
      return null;
    } catch (error) {
      console.error('获取用户信息失败:', error);
      return null;
    }
  }, [setUser]);

  /**
   * 检查认证状态
   * 用于页面加载时验证 Token 是否有效
   * 优化：减少不必要的请求，快速返回
   *
   * 并发去重：已有在途检查时直接复用其结果，不重复发请求。
   * 在途状态在检查结束（含异常）后释放，后续调用可再次发起。
   */
  const checkAuth = useCallback(async (): Promise<boolean> => {
    if (authCheckInFlight) {
      return authCheckInFlight;
    }

    const runCheck = async (): Promise<boolean> => {
      setLoading(true);

      try {
        // 尝试获取用户信息来验证 Token（Cookie 模式下 Token 由 httpOnly Cookie 自动发送）
        const currentUser = await fetchCurrentUser();

        if (currentUser) {
          // Token 有效，启动自动刷新
          startTokenRefresh();
          setLoading(false);
          return true;
        }

        // Token 无效，尝试刷新
        const refreshResult = await refreshToken();

        if (refreshResult) {
          // 刷新成功，重新获取用户信息
          const refreshedUser = await fetchCurrentUser();
          if (refreshedUser) {
            startTokenRefresh();
            setLoading(false);
            return true;
          }
        }

        // 认证失败
        clearAuth();
        setLoading(false);
        return false;
      } catch (error) {
        console.error('认证检查失败:', error);
        clearAuth();
        setLoading(false);
        return false;
      } finally {
        authCheckInFlight = null;
      }
    };

    authCheckInFlight = runCheck();
    return authCheckInFlight;
  }, [setLoading, fetchCurrentUser, refreshToken, startTokenRefresh, clearAuth]);

  // 组件卸载时清理定时器
  useEffect(() => {
    return () => {
      stopTokenRefresh();
    };
  }, [stopTokenRefresh]);

  // 如果已认证，启动 Token 刷新
  useEffect(() => {
    if (isAuthenticated && !refreshTimerRef.current) {
      startTokenRefresh();
    }
  }, [isAuthenticated, startTokenRefresh]);

  return {
    // 状态
    user,
    isAuthenticated,
    isLoading,
    
    // 认证操作
    login,
    register,
    logout,
    refreshToken,
    
    // 用户操作
    fetchCurrentUser,
    updateUser,
    
    // 认证检查
    checkAuth,
    
    // Token 刷新控制
    startTokenRefresh,
    stopTokenRefresh,
  };
}
