/**
 * 配额状态管理
 * 使用 Zustand 管理用户配额状态
 * 
 * Requirements: 6.1, 6.2
 */

import { create } from "zustand";
import { persist, createJSONStorage } from "zustand/middleware";
import { UserQuota, QuotaCheckResult } from "@/types/user";

/**
 * 配额警告阈值
 */
export const QUOTA_WARNING_THRESHOLD = 80; // 80%
export const QUOTA_CRITICAL_THRESHOLD = 95; // 95%

/**
 * 配额状态接口
 */
interface QuotaState {
  /** 当前用户的配额信息 */
  quota: UserQuota | null;
  /** 配额加载状态 */
  isLoading: boolean;
  /** 配额加载错误 */
  error: string | null;
  /** 配额最后更新时间 */
  lastUpdatedAt: string | null;
}

/**
 * 配额操作接口
 */
interface QuotaActions {
  /**
   * 设置配额信息
   * @param quota - 配额信息
   */
  setQuota: (quota: UserQuota) => void;

  /**
   * 更新已使用存储量
   * @param storageUsed - 已使用存储量（字节）
   */
  updateStorageUsed: (storageUsed: number) => void;

  /**
   * 增加存储使用量（上传后调用）
   * @param bytes - 增加的字节数
   */
  consumeStorage: (bytes: number) => void;

  /**
   * 减少存储使用量（删除后调用）
   * @param bytes - 减少的字节数
   */
  releaseStorage: (bytes: number) => void;

  /**
   * 检查是否可以上传指定大小的文件
   * @param fileSize - 文件大小（字节）
   */
  canUpload: (fileSize: number) => QuotaCheckResult;

  /**
   * 检查是否接近配额限制（>80%）
   */
  isNearLimit: () => boolean;

  /**
   * 检查是否达到配额限制（>95%）
   */
  isAtLimit: () => boolean;

  /**
   * 检查是否为无限存储
   */
  isUnlimited: () => boolean;

  /**
   * 获取可用空间（字节）
   */
  getAvailableSpace: () => number;

  /**
   * 获取使用百分比
   */
  getUsagePercent: () => number;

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
   * 清除配额信息
   */
  clearQuota: () => void;

  /**
   * 重置状态
   */
  reset: () => void;
}

/**
 * 配额 Store 类型
 */
type QuotaStore = QuotaState & QuotaActions;

/**
 * 初始状态
 */
const initialState: QuotaState = {
  quota: null,
  isLoading: false,
  error: null,
  lastUpdatedAt: null,
};

/**
 * 配额状态 Store
 */
export const useQuotaStore = create<QuotaStore>()(
  persist(
    (set, get) => ({
      ...initialState,

      setQuota: (quota) => {
        set({
          quota,
          isLoading: false,
          error: null,
          lastUpdatedAt: new Date().toISOString(),
        });
      },

      updateStorageUsed: (storageUsed) => {
        const { quota } = get();
        if (!quota) return;

        const storageAvailable = quota.unlimitedStorage || quota.storageLimit < 0
          ? Number.MAX_SAFE_INTEGER
          : Math.max(0, quota.storageLimit - storageUsed);

        const usagePercent = quota.unlimitedStorage || quota.storageLimit <= 0
          ? 0
          : (storageUsed / quota.storageLimit) * 100;

        set({
          quota: {
            ...quota,
            storageUsed,
            storageAvailable,
            usagePercent,
          },
          lastUpdatedAt: new Date().toISOString(),
        });
      },

      consumeStorage: (bytes) => {
        const { quota, updateStorageUsed } = get();
        if (!quota) return;
        updateStorageUsed(quota.storageUsed + bytes);
      },

      releaseStorage: (bytes) => {
        const { quota, updateStorageUsed } = get();
        if (!quota) return;
        updateStorageUsed(Math.max(0, quota.storageUsed - bytes));
      },

      canUpload: (fileSize) => {
        const { quota } = get();
        
        if (!quota) {
          return {
            isAllowed: false,
            errorCode: "QUOTA_004",
            errorMessage: "配额信息未加载",
            requiredSpace: fileSize,
            availableSpace: null,
            maxAllowedSize: null,
          };
        }

        // 无限存储用户始终允许
        if (quota.unlimitedStorage) {
          return {
            isAllowed: true,
            errorCode: null,
            errorMessage: null,
            requiredSpace: null,
            availableSpace: null,
            maxAllowedSize: null,
          };
        }

        // 检查单文件大小限制
        if (quota.singleFileLimit > 0 && fileSize > quota.singleFileLimit) {
          return {
            isAllowed: false,
            errorCode: "QUOTA_002",
            errorMessage: "单文件大小超过限制",
            requiredSpace: fileSize,
            availableSpace: quota.storageAvailable,
            maxAllowedSize: quota.singleFileLimit,
          };
        }

        // 检查存储配额
        if (quota.storageLimit > 0 && fileSize > quota.storageAvailable) {
          return {
            isAllowed: false,
            errorCode: "QUOTA_001",
            errorMessage: "存储配额不足",
            requiredSpace: fileSize,
            availableSpace: quota.storageAvailable,
            maxAllowedSize: null,
          };
        }

        return {
          isAllowed: true,
          errorCode: null,
          errorMessage: null,
          requiredSpace: null,
          availableSpace: quota.storageAvailable,
          maxAllowedSize: quota.singleFileLimit > 0 ? quota.singleFileLimit : null,
        };
      },

      isNearLimit: () => {
        const { quota } = get();
        if (!quota || quota.unlimitedStorage || quota.storageLimit <= 0) {
          return false;
        }
        return quota.usagePercent >= QUOTA_WARNING_THRESHOLD;
      },

      isAtLimit: () => {
        const { quota } = get();
        if (!quota || quota.unlimitedStorage || quota.storageLimit <= 0) {
          return false;
        }
        return quota.usagePercent >= QUOTA_CRITICAL_THRESHOLD;
      },

      isUnlimited: () => {
        const { quota } = get();
        return quota?.unlimitedStorage ?? false;
      },

      getAvailableSpace: () => {
        const { quota } = get();
        if (!quota) return 0;
        if (quota.unlimitedStorage || quota.storageLimit < 0) {
          return Number.MAX_SAFE_INTEGER;
        }
        return quota.storageAvailable;
      },

      getUsagePercent: () => {
        const { quota } = get();
        if (!quota || quota.unlimitedStorage || quota.storageLimit <= 0) {
          return 0;
        }
        return quota.usagePercent;
      },

      setLoading: (isLoading) => set({ isLoading }),

      setError: (error) => set({ error, isLoading: false }),

      clearQuota: () => {
        set({
          quota: null,
          error: null,
          lastUpdatedAt: null,
        });
      },

      reset: () => set(initialState),
    }),
    {
      name: "nexus-quota-storage",
      storage: createJSONStorage(() => localStorage),
      // 只持久化部分状态
      partialize: (state) => ({
        quota: state.quota,
        lastUpdatedAt: state.lastUpdatedAt,
      }),
    }
  )
);

/**
 * 监听登出事件，清除配额
 */
if (typeof window !== "undefined") {
  window.addEventListener("auth:logout", () => {
    useQuotaStore.getState().clearQuota();
  });
}

// ============================================================================
// 选择器
// ============================================================================

/**
 * 选择器：获取配额信息
 */
export const selectQuota = (state: QuotaStore) => state.quota;

/**
 * 选择器：获取存储限制
 */
export const selectStorageLimit = (state: QuotaStore) =>
  state.quota?.storageLimit ?? 0;

/**
 * 选择器：获取已使用存储
 */
export const selectStorageUsed = (state: QuotaStore) =>
  state.quota?.storageUsed ?? 0;

/**
 * 选择器：获取可用存储
 */
export const selectStorageAvailable = (state: QuotaStore) =>
  state.quota?.storageAvailable ?? 0;

/**
 * 选择器：获取使用百分比
 */
export const selectUsagePercent = (state: QuotaStore) =>
  state.quota?.usagePercent ?? 0;

/**
 * 选择器：获取单文件限制
 */
export const selectSingleFileLimit = (state: QuotaStore) =>
  state.quota?.singleFileLimit ?? 0;

/**
 * 选择器：检查是否为无限存储
 */
export const selectIsUnlimited = (state: QuotaStore) =>
  state.quota?.unlimitedStorage ?? false;

/**
 * 选择器：获取加载状态
 */
export const selectQuotaLoading = (state: QuotaStore) => state.isLoading;

/**
 * 选择器：获取错误信息
 */
export const selectQuotaError = (state: QuotaStore) => state.error;

/**
 * 选择器：检查是否接近限制
 */
export const selectIsNearLimit = (state: QuotaStore) => {
  const quota = state.quota;
  if (!quota || quota.unlimitedStorage || quota.storageLimit <= 0) {
    return false;
  }
  return quota.usagePercent >= QUOTA_WARNING_THRESHOLD;
};

/**
 * 选择器：检查是否达到限制
 */
export const selectIsAtLimit = (state: QuotaStore) => {
  const quota = state.quota;
  if (!quota || quota.unlimitedStorage || quota.storageLimit <= 0) {
    return false;
  }
  return quota.usagePercent >= QUOTA_CRITICAL_THRESHOLD;
};

/**
 * 选择器：获取存储信息摘要
 */
export const selectStorageSummary = (state: QuotaStore) => {
  const quota = state.quota;
  if (!quota) return null;
  
  return {
    limit: quota.storageLimit,
    used: quota.storageUsed,
    available: quota.storageAvailable,
    percent: quota.usagePercent,
    singleFileLimit: quota.singleFileLimit,
    isUnlimited: quota.unlimitedStorage,
    isNearLimit: quota.usagePercent >= QUOTA_WARNING_THRESHOLD,
    isAtLimit: quota.usagePercent >= QUOTA_CRITICAL_THRESHOLD,
  };
};
