/**
 * 权限状态管理
 * 使用 Zustand 管理用户权限状态
 * 
 * Requirements: 8.2
 */

import { create } from "zustand";
import { persist, createJSONStorage } from "zustand/middleware";
import {
  UserRole,
  FeaturePermission,
  RolePermissions,
  UserPermissionInfo,
} from "@/types/user";

/**
 * 权限状态接口
 */
interface PermissionState {
  /** 当前用户的功能权限（位标志值） */
  featurePermissions: number;
  /** 当前用户的功能权限列表（字符串形式） */
  featurePermissionList: string[];
  /** 当前用户的角色 */
  role: UserRole | null;
  /** 权限加载状态 */
  isLoading: boolean;
  /** 权限加载错误 */
  error: string | null;
  /** 权限最后更新时间 */
  lastUpdatedAt: string | null;
}

/**
 * 权限操作接口
 */
interface PermissionActions {
  /**
   * 设置用户权限信息
   * @param permissionInfo - 用户权限信息
   */
  setPermissions: (permissionInfo: UserPermissionInfo) => void;

  /**
   * 检查是否拥有指定的功能权限
   * @param permission - 功能权限
   */
  hasFeaturePermission: (permission: FeaturePermission) => boolean;

  /**
   * 检查是否拥有任意一个指定的功能权限
   * @param permissions - 功能权限列表
   */
  hasAnyPermission: (permissions: FeaturePermission[]) => boolean;

  /**
   * 检查是否拥有所有指定的功能权限
   * @param permissions - 功能权限列表
   */
  hasAllPermissions: (permissions: FeaturePermission[]) => boolean;

  /**
   * 检查是否为管理员
   */
  isAdmin: () => boolean;

  /**
   * 检查是否为高级用户
   */
  isPower: () => boolean;

  /**
   * 检查是否为普通用户
   */
  isUser: () => boolean;

  /**
   * 检查是否为访客
   */
  isGuest: () => boolean;

  /**
   * 检查角色是否至少为指定级别
   * @param minRole - 最低角色级别
   */
  hasRoleAtLeast: (minRole: UserRole) => boolean;

  /**
   * 设置加载状态
   * @param isLoading - 是否正在加载
   */
  setLoading: (isLoading: boolean) => void;

  /**
   * 设置错误信息
   * @param error - 错误信息
   */
  setError: (error: string | null) => void;

  /**
   * 清除权限信息
   */
  clearPermissions: () => void;

  /**
   * 重置状态
   */
  reset: () => void;
}

/**
 * 权限 Store 类型
 */
type PermissionStore = PermissionState & PermissionActions;

/**
 * 初始状态
 */
const initialState: PermissionState = {
  featurePermissions: 0,
  featurePermissionList: [],
  role: null,
  isLoading: false,
  error: null,
  lastUpdatedAt: null,
};

/**
 * 角色优先级映射（数值越小权限越高）
 */
const rolePriority: Record<UserRole, number> = {
  admin: 0,
  power: 1,
  user: 2,
  guest: 3,
};

/**
 * 权限状态 Store
 */
export const usePermissionStore = create<PermissionStore>()(
  persist(
    (set, get) => ({
      ...initialState,

      setPermissions: (permissionInfo) => {
        set({
          featurePermissions: permissionInfo.featurePermissions,
          featurePermissionList: permissionInfo.featurePermissionList,
          role: permissionInfo.role,
          isLoading: false,
          error: null,
          lastUpdatedAt: new Date().toISOString(),
        });
      },

      hasFeaturePermission: (permission) => {
        const { featurePermissions, role } = get();
        
        // 管理员拥有所有权限
        if (role === "admin") {
          return true;
        }
        
        // 检查位标志
        return (featurePermissions & permission) === permission;
      },

      hasAnyPermission: (permissions) => {
        const { hasFeaturePermission } = get();
        return permissions.some((p) => hasFeaturePermission(p));
      },

      hasAllPermissions: (permissions) => {
        const { hasFeaturePermission } = get();
        return permissions.every((p) => hasFeaturePermission(p));
      },

      isAdmin: () => get().role === "admin",
      isPower: () => get().role === "power",
      isUser: () => get().role === "user",
      isGuest: () => get().role === "guest",

      hasRoleAtLeast: (minRole) => {
        const { role } = get();
        if (!role) return false;
        return rolePriority[role] <= rolePriority[minRole];
      },

      setLoading: (isLoading) => set({ isLoading }),

      setError: (error) => set({ error, isLoading: false }),

      clearPermissions: () => {
        set({
          featurePermissions: 0,
          featurePermissionList: [],
          role: null,
          error: null,
          lastUpdatedAt: null,
        });
      },

      reset: () => set(initialState),
    }),
    {
      name: "nexus-permission-storage",
      storage: createJSONStorage(() => localStorage),
      // 只持久化部分状态
      partialize: (state) => ({
        featurePermissions: state.featurePermissions,
        featurePermissionList: state.featurePermissionList,
        role: state.role,
        lastUpdatedAt: state.lastUpdatedAt,
      }),
    }
  )
);

/**
 * 监听登出事件，清除权限
 */
if (typeof window !== "undefined") {
  window.addEventListener("auth:logout", () => {
    usePermissionStore.getState().clearPermissions();
  });
}

// ============================================================================
// 选择器
// ============================================================================

/**
 * 选择器：获取功能权限
 */
export const selectFeaturePermissions = (state: PermissionStore) =>
  state.featurePermissions;

/**
 * 选择器：获取功能权限列表
 */
export const selectFeaturePermissionList = (state: PermissionStore) =>
  state.featurePermissionList;

/**
 * 选择器：获取角色
 */
export const selectRole = (state: PermissionStore) => state.role;

/**
 * 选择器：获取加载状态
 */
export const selectPermissionLoading = (state: PermissionStore) =>
  state.isLoading;

/**
 * 选择器：获取错误信息
 */
export const selectPermissionError = (state: PermissionStore) => state.error;

/**
 * 选择器：检查是否为管理员
 */
export const selectIsAdmin = (state: PermissionStore) =>
  state.role === "admin";

/**
 * 选择器：检查是否为高级用户或以上
 */
export const selectIsPowerOrAbove = (state: PermissionStore) =>
  state.role === "admin" || state.role === "power";

/**
 * 选择器：检查是否为普通用户或以上
 */
export const selectIsUserOrAbove = (state: PermissionStore) =>
  state.role !== "guest" && state.role !== null;
