/**
 * useUploadManager Hook 配额集成测试
 * 
 * Requirements: 5.1, 5.2, 5.3, 5.4
 */

import { renderHook, act } from '@testing-library/react';

// Mock stores
const mockQuotaStore = {
  canUpload: jest.fn(),
  consumeStorage: jest.fn(),
  releaseStorage: jest.fn(),
};

const mockUploadStore = {
  tasks: [],
  maxConcurrent: 3,
  isAllPaused: false,
  addTask: jest.fn(),
  addTasks: jest.fn(),
  updateTask: jest.fn(),
  updateProgress: jest.fn(),
  pauseTask: jest.fn(),
  resumeTask: jest.fn(),
  cancelTask: jest.fn(),
  retryTask: jest.fn(),
  removeTask: jest.fn(),
  clearCompleted: jest.fn(),
  clearAll: jest.fn(),
  pauseAll: jest.fn(),
  resumeAll: jest.fn(),
  getAllTasks: jest.fn(() => []),
  getStats: jest.fn(() => ({ total: 0, pending: 0, uploading: 0, completed: 0, error: 0 })),
  getNextPendingTask: jest.fn(() => null),
  getUploadingCount: jest.fn(() => 0),
  setPanelOpen: jest.fn(),
  togglePanel: jest.fn(),
};

jest.mock('@/stores/quotaStore', () => ({
  useQuotaStore: () => mockQuotaStore,
}));

jest.mock('@/stores/uploadStore', () => ({
  useUploadStore: () => mockUploadStore,
}));

jest.mock('@tanstack/react-query', () => ({
  useQueryClient: () => ({
    invalidateQueries: jest.fn(),
  }),
}));

jest.mock('@/lib/api', () => ({
  api: {
    post: jest.fn(),
  },
}));

jest.mock('@/types/permission', () => ({
  getQuotaErrorMessage: (code: string) => {
    const messages: Record<string, string> = {
      QUOTA_001: '存储配额不足',
      QUOTA_002: '单文件大小超过限制',
    };
    return messages[code] || '配额检查失败';
  },
}));

// 导入被测试的 hook
import { useUploadManager } from '@/hooks/useUploadManager';

describe('useUploadManager 配额集成', () => {
  beforeEach(() => {
    jest.clearAllMocks();
    mockQuotaStore.canUpload.mockReturnValue({ isAllowed: true });
  });

  describe('preCheckQuota', () => {
    it('配额充足时应该返回 allowed: true', () => {
      mockQuotaStore.canUpload.mockReturnValue({ isAllowed: true });

      const { result } = renderHook(() => useUploadManager());
      
      const file = new File(['test'], 'test.txt', { type: 'text/plain' });
      const checkResult = result.current.preCheckQuota(file);

      expect(checkResult.allowed).toBe(true);
      expect(checkResult.error).toBeUndefined();
    });

    it('配额不足时应该返回 allowed: false 和错误信息', () => {
      mockQuotaStore.canUpload.mockReturnValue({
        isAllowed: false,
        errorCode: 'QUOTA_001',
        errorMessage: '存储配额不足',
      });

      const { result } = renderHook(() => useUploadManager());
      
      const file = new File(['test'], 'test.txt', { type: 'text/plain' });
      const checkResult = result.current.preCheckQuota(file);

      expect(checkResult.allowed).toBe(false);
      expect(checkResult.error).toBe('存储配额不足');
    });

    it('单文件超限时应该返回正确的错误信息', () => {
      mockQuotaStore.canUpload.mockReturnValue({
        isAllowed: false,
        errorCode: 'QUOTA_002',
        errorMessage: '单文件大小超过限制',
      });

      const { result } = renderHook(() => useUploadManager());
      
      const largeFile = new File(['x'.repeat(1000)], 'large.txt', { type: 'text/plain' });
      const checkResult = result.current.preCheckQuota(largeFile);

      expect(checkResult.allowed).toBe(false);
      expect(checkResult.error).toBe('单文件大小超过限制');
    });
  });

  describe('preCheckBatchQuota', () => {
    it('所有文件都通过检查时应该返回 allowed: true', () => {
      mockQuotaStore.canUpload.mockReturnValue({ isAllowed: true });

      const { result } = renderHook(() => useUploadManager());
      
      const files = [
        new File(['test1'], 'test1.txt', { type: 'text/plain' }),
        new File(['test2'], 'test2.txt', { type: 'text/plain' }),
      ];
      const checkResult = result.current.preCheckBatchQuota(files);

      expect(checkResult.allowed).toBe(true);
      expect(checkResult.failedFiles).toBeUndefined();
    });

    it('部分文件失败时应该返回失败文件列表', () => {
      // 第一个文件通过，第二个文件失败
      mockQuotaStore.canUpload
        .mockReturnValueOnce({ isAllowed: true })
        .mockReturnValueOnce({
          isAllowed: false,
          errorCode: 'QUOTA_002',
          errorMessage: '单文件大小超过限制',
        })
        .mockReturnValue({ isAllowed: true }); // 总大小检查

      const { result } = renderHook(() => useUploadManager());
      
      const files = [
        new File(['test1'], 'test1.txt', { type: 'text/plain' }),
        new File(['x'.repeat(1000)], 'large.txt', { type: 'text/plain' }),
      ];
      const checkResult = result.current.preCheckBatchQuota(files);

      expect(checkResult.allowed).toBe(false);
      expect(checkResult.failedFiles).toHaveLength(1);
      expect(checkResult.failedFiles?.[0].name).toBe('large.txt');
    });
  });

  describe('upload', () => {
    it('配额检查通过时应该添加任务', () => {
      mockQuotaStore.canUpload.mockReturnValue({ isAllowed: true });

      const { result } = renderHook(() => useUploadManager());
      
      const file = new File(['test'], 'test.txt', { type: 'text/plain' });
      const uploadResult = result.current.upload(file, null);

      expect(uploadResult.success).toBe(true);
      expect(mockUploadStore.addTask).toHaveBeenCalled();
    });

    it('配额检查失败时不应该添加任务', () => {
      mockQuotaStore.canUpload.mockReturnValue({
        isAllowed: false,
        errorCode: 'QUOTA_001',
        errorMessage: '存储配额不足',
      });

      const { result } = renderHook(() => useUploadManager());
      
      const file = new File(['test'], 'test.txt', { type: 'text/plain' });
      const uploadResult = result.current.upload(file, null);

      expect(uploadResult.success).toBe(false);
      expect(uploadResult.error).toBe('存储配额不足');
      expect(mockUploadStore.addTask).not.toHaveBeenCalled();
    });

    it('跳过配额检查时应该直接添加任务', () => {
      mockQuotaStore.canUpload.mockReturnValue({
        isAllowed: false,
        errorCode: 'QUOTA_001',
      });

      const { result } = renderHook(() => useUploadManager());
      
      const file = new File(['test'], 'test.txt', { type: 'text/plain' });
      const uploadResult = result.current.upload(file, null, { skipQuotaCheck: true });

      expect(uploadResult.success).toBe(true);
      expect(mockUploadStore.addTask).toHaveBeenCalled();
    });

    it('批量上传时应该检查所有文件', () => {
      mockQuotaStore.canUpload.mockReturnValue({ isAllowed: true });

      const { result } = renderHook(() => useUploadManager());
      
      const files = [
        new File(['test1'], 'test1.txt', { type: 'text/plain' }),
        new File(['test2'], 'test2.txt', { type: 'text/plain' }),
      ];
      const uploadResult = result.current.upload(files, null);

      expect(uploadResult.success).toBe(true);
      expect(mockUploadStore.addTasks).toHaveBeenCalled();
    });
  });
});
