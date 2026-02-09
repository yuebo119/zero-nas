'use client';

import { useCallback, useEffect, useRef } from 'react';
import { useRouter } from '@/i18n/navigation';
import { useAuthStore } from '@/stores/authStore';
import { api, ApiResponse, getRefreshToken, saveTokens } from '@/lib/api';
import { ROUTES, TOKEN_KEYS } from '@/lib/constants';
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
  const refreshToken = useCallback(async (): Promise<TokenInfo | null> => {
    const currentRefreshToken = getRefreshToken();
    
    if (!currentRefreshToken) {
      console.warn('没有可用的 Refresh Token');
      return null;
    }
    
    try {
      const response = await api.post<ApiResponse<TokenInfo>>('/auth/refresh', { 
        refreshToken: currentRefreshToken 
      });
      
      if (response.data.success && response.data.data) {
        const { accessToken, refreshToken: newRefreshToken, expiresIn } = response.data.data;
        
        // 保存新 Token
        saveTokens(accessToken, newRefreshToken);
        
        return { accessToken, refreshToken: newRefreshToken, expiresIn };
      }
      
      return null;
    } catch (error) {
      console.error('Token 刷新失败:', error);
      // Token 刷新失败，清除认证状态
      clearAuth();
      return null;
    }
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
      const { user, tokens } = response.data.data;
      setAuth(user, tokens);
      
      // 启动 Token 自动刷新
      startTokenRefresh();
      
      return { user, tokens };
    }
    
    throw response.data.error || new Error('登录失败');
  }, [setAuth, startTokenRefresh]);

  /**
   * 用户注册
   * @param data - 注册数据
   * @returns 认证结果
   */
  const register = useCallback(async (data: Omit<RegisterRequest, 'confirmPassword'>): Promise<AuthResult> => {
    const response = await api.post<ApiResponse<AuthResult>>('/auth/register', data);
    
    if (response.data.success && response.data.data) {
      const { user, tokens } = response.data.data;
      setAuth(user, tokens);
      
      // 启动 Token 自动刷新
      startTokenRefresh();
      
      return { user, tokens };
    }
    
    throw response.data.error || new Error('注册失败');
  }, [setAuth, startTokenRefresh]);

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
      // 清除认证状态
      clearAuth();
      // 跳转到登录页
      router.push(ROUTES.LOGIN);
    }
  }, [clearAuth, router, stopTokenRefresh]);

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
   */
  const checkAuth = useCallback(async (): Promise<boolean> => {
    setLoading(true);
    
    try {
      // 检查是否有存储的 Token
      const accessToken = typeof window !== 'undefined' 
        ? localStorage.getItem(TOKEN_KEYS.ACCESS_TOKEN) 
        : null;
      
      if (!accessToken) {
        setLoading(false);
        return false;
      }
      
      // 尝试获取用户信息来验证 Token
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
    }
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
