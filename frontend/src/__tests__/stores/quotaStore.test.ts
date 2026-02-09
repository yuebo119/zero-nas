/**
 * quotaStore 单元测试
 * 测试配额状态管理的核心逻辑
 * 
 * **Validates: Requirements 6.1, 6.2**
 */
import { act } from '@testing-library/react';
import {
  useQuotaStore,
  QUOTA_WARNING_THRESHOLD,
  QUOTA_CRITICAL_THRESHOLD,
} from '@/stores/quotaStore';
import { UserQuota } from '@/types/user';

describe('quotaStore', () => {
  // 普通用户配额（100GB 限制，10GB 已用）
  const normalQuota: UserQuota = {
    userId: 'user-123',
    storageLimit: 100 * 1024 * 1024 * 1024, // 100GB
    storageUsed: 10 * 1024 * 1024 * 1024, // 10GB
    storageAvailable: 90 * 1024 * 1024 * 1024, // 90GB
    usagePercent: 10,
    singleFileLimit: 2 * 1024 * 1024 * 1024, // 2GB
    fileCountLimit: null,
    unlimitedStorage: false,
    lastCalculatedAt: '2024-01-15T00:00:00Z',
  };

  // 接近限制的配额（85% 使用）
  const nearLimitQuota: UserQuota = {
    ...normalQuota,
    storageUsed: 85 * 1024 * 1024 * 1024, // 85GB
    storageAvailable: 15 * 1024 * 1024 * 1024, // 15GB
    usagePercent: 85,
  };

  // 达到限制的配额（96% 使用）
  const atLimitQuota: UserQuota = {
    ...normalQuota,
    storageUsed: 96 * 1024 * 1024 * 1024, // 96GB
    storageAvailable: 4 * 1024 * 1024 * 1024, // 4GB
    usagePercent: 96,
  };

  // 无限存储配额
  const unlimitedQuota: UserQuota = {
    ...normalQuota,
    storageLimit: -1,
    storageAvailable: Number.MAX_SAFE_INTEGER,
    usagePercent: 0,
    singleFileLimit: -1,
    unlimitedStorage: true,
  };

  // 每个测试前重置 store
  beforeEach(() => {
    act(() => {
      useQuotaStore.getState().reset();
    });
  });

  describe('初始状态', () => {
    /**
     * 测试：初始状态应为空配额
     */
    it('初始状态应为空配额', () => {
      const state = useQuotaStore.getState();

      expect(state.quota).toBeNull();
      expect(state.isLoading).toBe(false);
      expect(state.error).toBeNull();
    });
  });

  describe('setQuota 操作', () => {
    /**
     * 测试：设置配额信息
     */
    it('应正确设置配额信息', () => {
      act(() => {
        useQuotaStore.getState().setQuota(normalQuota);
      });

      const state = useQuotaStore.getState();

      expect(state.quota).toEqual(normalQuota);
      expect(state.isLoading).toBe(false);
      expect(state.error).toBeNull();
      expect(state.lastUpdatedAt).not.toBeNull();
    });
  });

  describe('updateStorageUsed 操作', () => {
    /**
     * 测试：更新存储使用量应重新计算可用空间和百分比
     */
    it('应正确更新存储使用量', () => {
      act(() => {
        useQuotaStore.getState().setQuota(normalQuota);
      });

      const newStorageUsed = 50 * 1024 * 1024 * 1024; // 50GB

      act(() => {
        useQuotaStore.getState().updateStorageUsed(newStorageUsed);
      });

      const state = useQuotaStore.getState();

      expect(state.quota?.storageUsed).toBe(newStorageUsed);
      expect(state.quota?.storageAvailable).toBe(50 * 1024 * 1024 * 1024); // 50GB
      expect(state.quota?.usagePercent).toBe(50);
    });

    /**
     * 测试：无限存储用户更新使用量不影响可用空间
     */
    it('无限存储用户更新使用量不影响可用空间', () => {
      act(() => {
        useQuotaStore.getState().setQuota(unlimitedQuota);
      });

      act(() => {
        useQuotaStore.getState().updateStorageUsed(100 * 1024 * 1024 * 1024);
      });

      const state = useQuotaStore.getState();

      expect(state.quota?.storageAvailable).toBe(Number.MAX_SAFE_INTEGER);
      expect(state.quota?.usagePercent).toBe(0);
    });
  });

  describe('consumeStorage 操作', () => {
    /**
     * 测试：消费存储空间
     */
    it('应正确增加存储使用量', () => {
      act(() => {
        useQuotaStore.getState().setQuota(normalQuota);
      });

      const additionalBytes = 5 * 1024 * 1024 * 1024; // 5GB

      act(() => {
        useQuotaStore.getState().consumeStorage(additionalBytes);
      });

      const state = useQuotaStore.getState();

      expect(state.quota?.storageUsed).toBe(15 * 1024 * 1024 * 1024); // 10GB + 5GB
    });
  });

  describe('releaseStorage 操作', () => {
    /**
     * 测试：释放存储空间
     */
    it('应正确减少存储使用量', () => {
      act(() => {
        useQuotaStore.getState().setQuota(normalQuota);
      });

      const releasedBytes = 5 * 1024 * 1024 * 1024; // 5GB

      act(() => {
        useQuotaStore.getState().releaseStorage(releasedBytes);
      });

      const state = useQuotaStore.getState();

      expect(state.quota?.storageUsed).toBe(5 * 1024 * 1024 * 1024); // 10GB - 5GB
    });

    /**
     * 测试：释放存储不应导致负数
     */
    it('释放存储不应导致负数', () => {
      act(() => {
        useQuotaStore.getState().setQuota(normalQuota);
      });

      act(() => {
        useQuotaStore.getState().releaseStorage(100 * 1024 * 1024 * 1024); // 释放 100GB
      });

      const state = useQuotaStore.getState();

      expect(state.quota?.storageUsed).toBe(0);
    });
  });

  describe('canUpload 操作', () => {
    /**
     * 测试：配额充足时应允许上传
     * Validates: Requirements 5.1
     */
    it('配额充足时应允许上传', () => {
      act(() => {
        useQuotaStore.getState().setQuota(normalQuota);
      });

      const result = useQuotaStore.getState().canUpload(1 * 1024 * 1024 * 1024); // 1GB

      expect(result.isAllowed).toBe(true);
      expect(result.errorCode).toBeNull();
    });

    /**
     * 测试：存储配额不足时应拒绝上传
     * Validates: Requirements 5.1
     */
    it('存储配额不足时应拒绝上传', async () => {
      // 使用一个接近配额限制的配额，且文件大小不超过单文件限制
      const almostFullQuota: UserQuota = {
        ...normalQuota,
        storageUsed: 99 * 1024 * 1024 * 1024, // 99GB
        storageAvailable: 1 * 1024 * 1024 * 1024, // 1GB
        usagePercent: 99,
      };

      act(() => {
        useQuotaStore.getState().setQuota(almostFullQuota);
      });

      // 尝试上传 1.5GB 文件（小于单文件限制 2GB，但大于可用空间 1GB）
      const result = useQuotaStore.getState().canUpload(1.5 * 1024 * 1024 * 1024);

      expect(result.isAllowed).toBe(false);
      expect(result.errorCode).toBe('QUOTA_001');
      expect(result.errorMessage).toBe('存储配额不足');
    });

    /**
     * 测试：单文件超过限制时应拒绝上传
     * Validates: Requirements 5.2
     */
    it('单文件超过限制时应拒绝上传', () => {
      act(() => {
        useQuotaStore.getState().setQuota(normalQuota);
      });

      const result = useQuotaStore.getState().canUpload(5 * 1024 * 1024 * 1024); // 5GB > 2GB 限制

      expect(result.isAllowed).toBe(false);
      expect(result.errorCode).toBe('QUOTA_002');
      expect(result.errorMessage).toBe('单文件大小超过限制');
      expect(result.maxAllowedSize).toBe(2 * 1024 * 1024 * 1024);
    });

    /**
     * 测试：无限存储用户应始终允许上传
     * Validates: Requirements 4.7
     */
    it('无限存储用户应始终允许上传', () => {
      act(() => {
        useQuotaStore.getState().setQuota(unlimitedQuota);
      });

      const result = useQuotaStore.getState().canUpload(1000 * 1024 * 1024 * 1024); // 1TB

      expect(result.isAllowed).toBe(true);
      expect(result.errorCode).toBeNull();
    });

    /**
     * 测试：配额未加载时应拒绝上传
     */
    it('配额未加载时应拒绝上传', () => {
      const result = useQuotaStore.getState().canUpload(1024);

      expect(result.isAllowed).toBe(false);
      expect(result.errorCode).toBe('QUOTA_004');
    });
  });

  describe('isNearLimit 操作', () => {
    /**
     * 测试：使用量低于 80% 时不应触发警告
     * Validates: Requirements 5.7
     */
    it('使用量低于 80% 时不应触发警告', () => {
      act(() => {
        useQuotaStore.getState().setQuota(normalQuota); // 10% 使用
      });

      expect(useQuotaStore.getState().isNearLimit()).toBe(false);
    });

    /**
     * 测试：使用量达到 80% 时应触发警告
     * Validates: Requirements 5.7
     */
    it('使用量达到 80% 时应触发警告', () => {
      act(() => {
        useQuotaStore.getState().setQuota(nearLimitQuota); // 85% 使用
      });

      expect(useQuotaStore.getState().isNearLimit()).toBe(true);
    });

    /**
     * 测试：无限存储用户不应触发警告
     */
    it('无限存储用户不应触发警告', () => {
      act(() => {
        useQuotaStore.getState().setQuota(unlimitedQuota);
      });

      expect(useQuotaStore.getState().isNearLimit()).toBe(false);
    });
  });

  describe('isAtLimit 操作', () => {
    /**
     * 测试：使用量低于 95% 时不应触发紧急警告
     * Validates: Requirements 5.8
     */
    it('使用量低于 95% 时不应触发紧急警告', () => {
      act(() => {
        useQuotaStore.getState().setQuota(nearLimitQuota); // 85% 使用
      });

      expect(useQuotaStore.getState().isAtLimit()).toBe(false);
    });

    /**
     * 测试：使用量达到 95% 时应触发紧急警告
     * Validates: Requirements 5.8
     */
    it('使用量达到 95% 时应触发紧急警告', () => {
      act(() => {
        useQuotaStore.getState().setQuota(atLimitQuota); // 96% 使用
      });

      expect(useQuotaStore.getState().isAtLimit()).toBe(true);
    });
  });

  describe('isUnlimited 操作', () => {
    /**
     * 测试：普通用户不是无限存储
     */
    it('普通用户不是无限存储', () => {
      act(() => {
        useQuotaStore.getState().setQuota(normalQuota);
      });

      expect(useQuotaStore.getState().isUnlimited()).toBe(false);
    });

    /**
     * 测试：无限存储用户应返回 true
     */
    it('无限存储用户应返回 true', () => {
      act(() => {
        useQuotaStore.getState().setQuota(unlimitedQuota);
      });

      expect(useQuotaStore.getState().isUnlimited()).toBe(true);
    });
  });

  describe('getAvailableSpace 操作', () => {
    /**
     * 测试：获取可用空间
     */
    it('应返回正确的可用空间', () => {
      act(() => {
        useQuotaStore.getState().setQuota(normalQuota);
      });

      expect(useQuotaStore.getState().getAvailableSpace()).toBe(
        90 * 1024 * 1024 * 1024
      );
    });

    /**
     * 测试：无限存储用户应返回最大值
     */
    it('无限存储用户应返回最大值', () => {
      act(() => {
        useQuotaStore.getState().setQuota(unlimitedQuota);
      });

      expect(useQuotaStore.getState().getAvailableSpace()).toBe(
        Number.MAX_SAFE_INTEGER
      );
    });

    /**
     * 测试：配额未加载时应返回 0
     */
    it('配额未加载时应返回 0', () => {
      expect(useQuotaStore.getState().getAvailableSpace()).toBe(0);
    });
  });

  describe('getUsagePercent 操作', () => {
    /**
     * 测试：获取使用百分比
     */
    it('应返回正确的使用百分比', () => {
      act(() => {
        useQuotaStore.getState().setQuota(normalQuota);
      });

      expect(useQuotaStore.getState().getUsagePercent()).toBe(10);
    });

    /**
     * 测试：无限存储用户应返回 0
     */
    it('无限存储用户应返回 0', () => {
      act(() => {
        useQuotaStore.getState().setQuota(unlimitedQuota);
      });

      expect(useQuotaStore.getState().getUsagePercent()).toBe(0);
    });
  });

  describe('clearQuota 操作', () => {
    /**
     * 测试：清除配额应重置状态
     */
    it('清除配额应重置状态', () => {
      act(() => {
        useQuotaStore.getState().setQuota(normalQuota);
      });

      act(() => {
        useQuotaStore.getState().clearQuota();
      });

      const state = useQuotaStore.getState();

      expect(state.quota).toBeNull();
      expect(state.error).toBeNull();
    });
  });

  describe('错误处理', () => {
    /**
     * 测试：设置错误信息
     */
    it('应正确设置错误信息', () => {
      act(() => {
        useQuotaStore.getState().setError('配额加载失败');
      });

      const state = useQuotaStore.getState();

      expect(state.error).toBe('配额加载失败');
      expect(state.isLoading).toBe(false);
    });

    /**
     * 测试：设置加载状态
     */
    it('应正确设置加载状态', () => {
      act(() => {
        useQuotaStore.getState().setLoading(true);
      });

      expect(useQuotaStore.getState().isLoading).toBe(true);

      act(() => {
        useQuotaStore.getState().setLoading(false);
      });

      expect(useQuotaStore.getState().isLoading).toBe(false);
    });
  });

  describe('阈值常量', () => {
    /**
     * 测试：警告阈值应为 80
     */
    it('警告阈值应为 80', () => {
      expect(QUOTA_WARNING_THRESHOLD).toBe(80);
    });

    /**
     * 测试：紧急阈值应为 95
     */
    it('紧急阈值应为 95', () => {
      expect(QUOTA_CRITICAL_THRESHOLD).toBe(95);
    });
  });
});
