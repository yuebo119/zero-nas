/**
 * 认证状态管理
 * 使用 Zustand 管理用户认证状态
 */

import { create } from "zustand";
import { persist, createJSONStorage } from "zustand/middleware";
import type { User, TokenInfo } from "@/types/user";
import { clearTokens, saveTokens } from "@/lib/api";
import { resetSessionState } from "@/lib/sessionCleanup";

/**
 * 认证状态接口
 */
interface AuthState {
  /** 当前用户信息 */
  user: User | null;
  /** 是否已认证 */
  isAuthenticated: boolean;
  /** 是否正在加载 */
  isLoading: boolean;
  /** 最后登录时间 */
  lastLoginAt: string | null;
}

/**
 * 认证操作接口
 */
interface AuthActions {
  /**
   * 用户登录
   * @param user - 用户信息
   * @param tokens - Token 信息
   */
  login: (user: User, tokens: TokenInfo) => void;

  /**
   * 用户登出
   */
  logout: () => void;

  /**
   * 更新用户信息
   * @param updates - 要更新的用户信息
   */
  updateUser: (updates: Partial<User>) => void;

  /**
   * 设置加载状态
   * @param isLoading - 是否正在加载
   */
  setLoading: (isLoading: boolean) => void;

  /**
   * 设置用户信息（不更新 Token）
   * @param user - 用户信息
   */
  setUser: (user: User | null) => void;

  /**
   * 更新存储使用量
   * @param storageUsed - 已使用存储量
   */
  updateStorageUsed: (storageUsed: number) => void;

  /**
   * 检查是否为管理员
   */
  isAdmin: () => boolean;

  /**
   * 重置状态
   */
  reset: () => void;
}

/**
 * 认证 Store 类型
 */
type AuthStore = AuthState & AuthActions;

/**
 * 初始状态
 */
const initialState: AuthState = {
  user: null,
  isAuthenticated: false,
  isLoading: true,
  lastLoginAt: null,
};

/**
 * 认证状态 Store
 */
export const useAuthStore = create<AuthStore>()(
  persist(
    (set, get) => ({
      ...initialState,

      login: (user, tokens) => {
        // 保存 Token 到 localStorage
        saveTokens(tokens.accessToken, tokens.refreshToken);

        set({
          user,
          isAuthenticated: true,
          isLoading: false,
          lastLoginAt: new Date().toISOString(),
        });
      },

      logout: () => {
        // 清除 Token
        clearTokens();

        set({
          user: null,
          isAuthenticated: false,
          isLoading: false,
          lastLoginAt: null,
        });
      },

      updateUser: (updates) => {
        const currentUser = get().user;
        if (currentUser) {
          set({
            user: {
              ...currentUser,
              ...updates,
              // 如果更新了存储使用量，重新计算百分比
              storageUsagePercent:
                updates.storageUsed !== undefined
                  ? Math.round(
                      (updates.storageUsed /
                        (updates.storageQuota || currentUser.storageQuota)) *
                        100
                    )
                  : currentUser.storageUsagePercent,
            },
          });
        }
      },

      setLoading: (isLoading) => {
        set({ isLoading });
      },

      setUser: (user) => {
        set({
          user,
          isAuthenticated: user !== null,
          isLoading: false,
        });
      },

      updateStorageUsed: (storageUsed) => {
        const currentUser = get().user;
        if (currentUser) {
          const storageUsagePercent = Math.round(
            (storageUsed / currentUser.storageQuota) * 100
          );
          set({
            user: {
              ...currentUser,
              storageUsed,
              storageUsagePercent,
            },
          });
        }
      },

      isAdmin: () => {
        return get().user?.role === "admin";
      },

      reset: () => {
        clearTokens();
        set(initialState);
      },
    }),
    {
      name: "nexus-auth-storage",
      storage: createJSONStorage(() => localStorage),
      // 只持久化部分状态
      partialize: (state) => ({
        user: state.user,
        isAuthenticated: state.isAuthenticated,
        lastLoginAt: state.lastLoginAt,
      }),
      // 恢复状态时设置 isLoading 为 false
      onRehydrateStorage: () => (state) => {
        if (state) {
          state.isLoading = false;
        }
      },
    }
  )
);

/**
 * 监听登出事件（由 API 拦截器触发）
 */
if (typeof window !== "undefined") {
  window.addEventListener("auth:logout", () => {
    resetSessionState();
    useAuthStore.getState().logout();
  });
}

/**
 * 选择器：获取用户信息
 */
export const selectUser = (state: AuthStore) => state.user;

/**
 * 选择器：获取认证状态
 */
export const selectIsAuthenticated = (state: AuthStore) => state.isAuthenticated;

/**
 * 选择器：获取加载状态
 */
export const selectIsLoading = (state: AuthStore) => state.isLoading;

/**
 * 选择器：获取存储使用信息
 */
export const selectStorageInfo = (state: AuthStore) => {
  const user = state.user;
  if (!user) return null;
  return {
    used: user.storageUsed,
    quota: user.storageQuota,
    percent: user.storageUsagePercent,
  };
};
