/**
 * uploadStore 单元测试
 * 测试上传状态管理的核心逻辑
 * 
 * **Validates: Requirements 2.2, 2.3, 18.1-18.6**
 */
import { act } from '@testing-library/react';
import { useUploadStore } from '@/stores/uploadStore';

describe('uploadStore', () => {
  // 创建模拟文件
  const createMockFile = (name: string, size: number): File => {
    const blob = new Blob(['x'.repeat(size)], { type: 'application/octet-stream' });
    return new File([blob], name, { type: 'application/octet-stream' });
  };

  // 每个测试前重置 store
  beforeEach(() => {
    act(() => {
      useUploadStore.getState().clearAll();
    });
  });

  describe('初始状态', () => {
    /**
     * 测试：初始状态应为空
     */
    it('初始状态应为空', () => {
      const state = useUploadStore.getState();
      
      expect(state.tasks.size).toBe(0);
      expect(state.isPanelOpen).toBe(false);
      expect(state.maxConcurrent).toBe(3);
      expect(state.isAllPaused).toBe(false);
    });
  });

  describe('添加任务', () => {
    /**
     * 测试：添加单个上传任务
     * Validates: Requirements 2.2
     */
    it('应能添加单个上传任务', () => {
      const file = createMockFile('test.txt', 1024);
      
      let taskId: string;
      act(() => {
        taskId = useUploadStore.getState().addTask(file, null);
      });

      const state = useUploadStore.getState();
      expect(state.tasks.size).toBe(1);
      expect(state.isPanelOpen).toBe(true);
      
      const task = state.tasks.get(taskId!);
      expect(task).toBeDefined();
      expect(task?.fileName).toBe('test.txt');
      expect(task?.fileSize).toBe(1024);
      expect(task?.status).toBe('pending');
      expect(task?.isChunked).toBe(false);
    });

    /**
     * 测试：添加大文件应标记为分片上传
     * Validates: Requirements 2.3
     */
    it('添加大文件应标记为分片上传', () => {
      // 创建 15MB 文件（超过 10MB 阈值）
      const file = createMockFile('large.zip', 15 * 1024 * 1024);
      
      let taskId: string;
      act(() => {
        taskId = useUploadStore.getState().addTask(file, null);
      });

      const task = useUploadStore.getState().tasks.get(taskId!);
      expect(task?.isChunked).toBe(true);
      expect(task?.totalChunks).toBeGreaterThan(1);
    });

    /**
     * 测试：批量添加任务
     * Validates: Requirements 18.4
     */
    it('应能批量添加任务', () => {
      const files = [
        createMockFile('file1.txt', 1024),
        createMockFile('file2.txt', 2048),
        createMockFile('file3.txt', 3072),
      ];
      
      let taskIds: string[];
      act(() => {
        taskIds = useUploadStore.getState().addTasks(files, 'folder-1');
      });

      const state = useUploadStore.getState();
      expect(state.tasks.size).toBe(3);
      expect(taskIds!).toHaveLength(3);
    });
  });

  describe('任务状态更新', () => {
    /**
     * 测试：更新任务状态
     */
    it('应能更新任务状态', () => {
      const file = createMockFile('test.txt', 1024);
      
      let taskId: string;
      act(() => {
        taskId = useUploadStore.getState().addTask(file, null);
      });

      act(() => {
        useUploadStore.getState().updateTask(taskId!, { status: 'uploading' });
      });

      const task = useUploadStore.getState().tasks.get(taskId!);
      expect(task?.status).toBe('uploading');
    });

    /**
     * 测试：更新上传进度
     * Validates: Requirements 18.2
     */
    it('应能更新上传进度', () => {
      const file = createMockFile('test.txt', 1000);
      
      let taskId: string;
      act(() => {
        taskId = useUploadStore.getState().addTask(file, null);
        useUploadStore.getState().updateTask(taskId, { 
          status: 'uploading',
          startedAt: Date.now() - 1000, // 1秒前开始
        });
      });

      act(() => {
        useUploadStore.getState().updateProgress(taskId!, 500);
      });

      const task = useUploadStore.getState().tasks.get(taskId!);
      expect(task?.loaded).toBe(500);
      expect(task?.progress).toBe(50);
      expect(task?.speed).toBeGreaterThan(0);
    });
  });

  describe('任务控制', () => {
    /**
     * 测试：暂停任务
     * Validates: Requirements 18.3
     */
    it('应能暂停上传中的任务', () => {
      const file = createMockFile('test.txt', 1024);
      
      let taskId: string;
      act(() => {
        taskId = useUploadStore.getState().addTask(file, null);
        useUploadStore.getState().updateTask(taskId, { status: 'uploading' });
      });

      act(() => {
        useUploadStore.getState().pauseTask(taskId!);
      });

      const task = useUploadStore.getState().tasks.get(taskId!);
      expect(task?.status).toBe('paused');
    });

    /**
     * 测试：恢复任务
     * Validates: Requirements 18.3
     */
    it('应能恢复暂停的任务', () => {
      const file = createMockFile('test.txt', 1024);
      
      let taskId: string;
      act(() => {
        taskId = useUploadStore.getState().addTask(file, null);
        useUploadStore.getState().updateTask(taskId, { status: 'paused' });
      });

      act(() => {
        useUploadStore.getState().resumeTask(taskId!);
      });

      const task = useUploadStore.getState().tasks.get(taskId!);
      expect(task?.status).toBe('pending');
    });

    /**
     * 测试：取消任务
     */
    it('应能取消任务', () => {
      const file = createMockFile('test.txt', 1024);
      
      let taskId: string;
      act(() => {
        taskId = useUploadStore.getState().addTask(file, null);
      });

      act(() => {
        useUploadStore.getState().cancelTask(taskId!);
      });

      expect(useUploadStore.getState().tasks.size).toBe(0);
    });

    /**
     * 测试：重试失败的任务
     */
    it('应能重试失败的任务', () => {
      const file = createMockFile('test.txt', 1024);
      
      let taskId: string;
      act(() => {
        taskId = useUploadStore.getState().addTask(file, null);
        useUploadStore.getState().updateTask(taskId, { 
          status: 'error',
          error: '上传失败',
          loaded: 500,
        });
      });

      act(() => {
        useUploadStore.getState().retryTask(taskId!);
      });

      const task = useUploadStore.getState().tasks.get(taskId!);
      expect(task?.status).toBe('pending');
      expect(task?.loaded).toBe(0);
      expect(task?.error).toBeUndefined();
    });
  });

  describe('批量操作', () => {
    /**
     * 测试：暂停所有任务
     */
    it('应能暂停所有任务', () => {
      const files = [
        createMockFile('file1.txt', 1024),
        createMockFile('file2.txt', 2048),
      ];
      
      act(() => {
        const ids = useUploadStore.getState().addTasks(files, null);
        ids.forEach(id => {
          useUploadStore.getState().updateTask(id, { status: 'uploading' });
        });
      });

      act(() => {
        useUploadStore.getState().pauseAll();
      });

      const state = useUploadStore.getState();
      expect(state.isAllPaused).toBe(true);
      
      const tasks = Array.from(state.tasks.values());
      tasks.forEach(task => {
        expect(task.status).toBe('paused');
      });
    });

    /**
     * 测试：恢复所有任务
     */
    it('应能恢复所有任务', () => {
      const files = [
        createMockFile('file1.txt', 1024),
        createMockFile('file2.txt', 2048),
      ];
      
      act(() => {
        const ids = useUploadStore.getState().addTasks(files, null);
        ids.forEach(id => {
          useUploadStore.getState().updateTask(id, { status: 'paused' });
        });
        useUploadStore.getState().pauseAll();
      });

      act(() => {
        useUploadStore.getState().resumeAll();
      });

      const state = useUploadStore.getState();
      expect(state.isAllPaused).toBe(false);
      
      const tasks = Array.from(state.tasks.values());
      tasks.forEach(task => {
        expect(task.status).toBe('pending');
      });
    });

    /**
     * 测试：清除已完成的任务
     * Validates: Requirements 18.5
     */
    it('应能清除已完成的任务', () => {
      const files = [
        createMockFile('file1.txt', 1024),
        createMockFile('file2.txt', 2048),
      ];
      
      act(() => {
        const ids = useUploadStore.getState().addTasks(files, null);
        useUploadStore.getState().updateTask(ids[0], { status: 'completed' });
        useUploadStore.getState().updateTask(ids[1], { status: 'uploading' });
      });

      act(() => {
        useUploadStore.getState().clearCompleted();
      });

      const state = useUploadStore.getState();
      expect(state.tasks.size).toBe(1);
      
      const remainingTask = Array.from(state.tasks.values())[0];
      expect(remainingTask.status).toBe('uploading');
    });

    /**
     * 测试：清除所有任务
     */
    it('应能清除所有任务', () => {
      const files = [
        createMockFile('file1.txt', 1024),
        createMockFile('file2.txt', 2048),
      ];
      
      act(() => {
        useUploadStore.getState().addTasks(files, null);
      });

      act(() => {
        useUploadStore.getState().clearAll();
      });

      expect(useUploadStore.getState().tasks.size).toBe(0);
    });
  });

  describe('统计信息', () => {
    /**
     * 测试：获取上传统计
     * Validates: Requirements 18.6
     */
    it('应能获取正确的上传统计', () => {
      const files = [
        createMockFile('file1.txt', 1000),
        createMockFile('file2.txt', 2000),
        createMockFile('file3.txt', 3000),
      ];
      
      act(() => {
        const ids = useUploadStore.getState().addTasks(files, null);
        useUploadStore.getState().updateTask(ids[0], { status: 'completed', loaded: 1000 });
        useUploadStore.getState().updateTask(ids[1], { status: 'uploading', loaded: 1000 });
        useUploadStore.getState().updateTask(ids[2], { status: 'error' });
      });

      const stats = useUploadStore.getState().getStats();
      
      expect(stats.total).toBe(3);
      expect(stats.completed).toBe(1);
      expect(stats.uploading).toBe(1);
      expect(stats.error).toBe(1);
      expect(stats.totalSize).toBe(6000);
      expect(stats.uploadedSize).toBe(2000);
      expect(stats.overallProgress).toBe(33); // 2000/6000 ≈ 33%
    });
  });

  describe('队列管理', () => {
    /**
     * 测试：获取下一个待上传任务
     */
    it('应能获取下一个待上传任务', () => {
      const files = [
        createMockFile('file1.txt', 1024),
        createMockFile('file2.txt', 2048),
      ];
      
      act(() => {
        const ids = useUploadStore.getState().addTasks(files, null);
        useUploadStore.getState().updateTask(ids[0], { status: 'uploading' });
      });

      const nextTask = useUploadStore.getState().getNextPendingTask();
      
      expect(nextTask).toBeDefined();
      expect(nextTask?.fileName).toBe('file2.txt');
    });

    /**
     * 测试：获取当前上传中的任务数量
     */
    it('应能获取当前上传中的任务数量', () => {
      const files = [
        createMockFile('file1.txt', 1024),
        createMockFile('file2.txt', 2048),
        createMockFile('file3.txt', 3072),
      ];
      
      act(() => {
        const ids = useUploadStore.getState().addTasks(files, null);
        useUploadStore.getState().updateTask(ids[0], { status: 'uploading' });
        useUploadStore.getState().updateTask(ids[1], { status: 'uploading' });
      });

      const count = useUploadStore.getState().getUploadingCount();
      expect(count).toBe(2);
    });
  });

  describe('面板控制', () => {
    /**
     * 测试：设置面板状态
     */
    it('应能设置面板显示状态', () => {
      act(() => {
        useUploadStore.getState().setPanelOpen(true);
      });

      expect(useUploadStore.getState().isPanelOpen).toBe(true);

      act(() => {
        useUploadStore.getState().setPanelOpen(false);
      });

      expect(useUploadStore.getState().isPanelOpen).toBe(false);
    });

    /**
     * 测试：切换面板状态
     */
    it('应能切换面板显示状态', () => {
      expect(useUploadStore.getState().isPanelOpen).toBe(false);

      act(() => {
        useUploadStore.getState().togglePanel();
      });

      expect(useUploadStore.getState().isPanelOpen).toBe(true);

      act(() => {
        useUploadStore.getState().togglePanel();
      });

      expect(useUploadStore.getState().isPanelOpen).toBe(false);
    });
  });

  describe('并发控制', () => {
    /**
     * 测试：设置最大并发数
     */
    it('应能设置最大并发数', () => {
      act(() => {
        useUploadStore.getState().setMaxConcurrent(5);
      });

      expect(useUploadStore.getState().maxConcurrent).toBe(5);
    });
  });
});
