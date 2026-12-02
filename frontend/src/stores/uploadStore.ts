/**
 * 上传状态管理
 * 使用 Zustand 管理文件上传队列和进度
 */

import { create } from "zustand";

/**
 * 上传任务状态
 */
export type UploadStatus =
  | "pending"    // 等待上传
  | "uploading"  // 上传中
  | "paused"     // 已暂停
  | "completed"  // 已完成
  | "error";     // 上传失败

/**
 * 上传任务接口
 */
export interface UploadTask {
  /** 任务 ID */
  id: string;
  /** 文件对象 */
  file: File;
  /** 文件名 */
  fileName: string;
  /** 文件大小 */
  fileSize: number;
  /** 目标文件夹 ID */
  targetFolderId: string | null;
  /** 上传状态 */
  status: UploadStatus;
  /** 已上传字节数 */
  loaded: number;
  /** 上传进度百分比 */
  progress: number;
  /** 上传速度（字节/秒） */
  speed: number;
  /** 预计剩余时间（秒） */
  remainingTime: number;
  /** 错误信息 */
  error?: string;
  /** 上传开始时间 */
  startedAt?: number;
  /** 上传完成时间 */
  completedAt?: number;
  /** 上传后的文件 ID */
  uploadedFileId?: string;
  /** 是否为分片上传 */
  isChunked: boolean;
  /** 当前分片索引 */
  currentChunk?: number;
  /** 总分片数 */
  totalChunks?: number;
  /** 取消控制器 */
  abortController?: AbortController;
  /** 分片上传会话 ID，暂停恢复时必须复用 */
  uploadId?: string;
}

/**
 * 上传统计信息
 */
export interface UploadStats {
  /** 总任务数 */
  total: number;
  /** 等待中数量 */
  pending: number;
  /** 上传中数量 */
  uploading: number;
  /** 已暂停数量 */
  paused: number;
  /** 已完成数量 */
  completed: number;
  /** 失败数量 */
  error: number;
  /** 总上传大小 */
  totalSize: number;
  /** 已上传大小 */
  uploadedSize: number;
  /** 总体进度 */
  overallProgress: number;
}

/**
 * 上传状态接口
 */
interface UploadState {
  /** 上传任务列表 */
  tasks: Map<string, UploadTask>;
  /** 是否显示上传面板 */
  isPanelOpen: boolean;
  /** 最大并发上传数 */
  maxConcurrent: number;
  /** 是否全部暂停 */
  isAllPaused: boolean;
}

/**
 * 上传操作接口
 */
interface UploadActions {
  /**
   * 添加上传任务
   * @param file - 文件对象
   * @param targetFolderId - 目标文件夹 ID
   * @returns 任务 ID
   */
  addTask: (file: File, targetFolderId: string | null) => string;

  /**
   * 批量添加上传任务
   * @param files - 文件列表
   * @param targetFolderId - 目标文件夹 ID
   * @returns 任务 ID 列表
   */
  addTasks: (files: File[], targetFolderId: string | null) => string[];

  /**
   * 更新任务状态
   * @param id - 任务 ID
   * @param updates - 更新内容
   */
  updateTask: (id: string, updates: Partial<UploadTask>) => void;

  /**
   * 更新任务进度
   * @param id - 任务 ID
   * @param loaded - 已上传字节数
   */
  updateProgress: (id: string, loaded: number) => void;

  /**
   * 暂停任务
   * @param id - 任务 ID
   */
  pauseTask: (id: string) => void;

  /**
   * 恢复任务
   * @param id - 任务 ID
   */
  resumeTask: (id: string) => void;

  /**
   * 取消任务
   * @param id - 任务 ID
   */
  cancelTask: (id: string) => void;

  /**
   * 重试失败的任务
   * @param id - 任务 ID
   */
  retryTask: (id: string) => void;

  /**
   * 移除任务
   * @param id - 任务 ID
   */
  removeTask: (id: string) => void;

  /**
   * 清除已完成的任务
   */
  clearCompleted: () => void;

  /**
   * 清除所有任务
   */
  clearAll: () => void;

  /**
   * 暂停所有任务
   */
  pauseAll: () => void;

  /**
   * 恢复所有任务
   */
  resumeAll: () => void;

  /**
   * 获取任务
   * @param id - 任务 ID
   */
  getTask: (id: string) => UploadTask | undefined;

  /**
   * 获取所有任务列表
   */
  getAllTasks: () => UploadTask[];

  /**
   * 获取上传统计信息
   */
  getStats: () => UploadStats;

  /**
   * 获取下一个待上传的任务
   */
  getNextPendingTask: () => UploadTask | undefined;

  /**
   * 获取当前上传中的任务数量
   */
  getUploadingCount: () => number;

  /**
   * 设置面板显示状态
   * @param isOpen - 是否显示
   */
  setPanelOpen: (isOpen: boolean) => void;

  /**
   * 切换面板显示状态
   */
  togglePanel: () => void;

  /**
   * 设置最大并发数
   * @param max - 最大并发数
   */
  setMaxConcurrent: (max: number) => void;
}

/**
 * 上传 Store 类型
 */
type UploadStore = UploadState & UploadActions;

/**
 * 生成唯一任务 ID
 */
function generateTaskId(): string {
  return `upload_${Date.now()}_${Math.random().toString(36).substring(2, 9)}`;
}

/**
 * 分片上传阈值（10MB）
 */
const CHUNK_THRESHOLD = 10 * 1024 * 1024;

/**
 * 上传状态 Store
 */
export const useUploadStore = create<UploadStore>()((set, get) => ({
  tasks: new Map(),
  isPanelOpen: false,
  maxConcurrent: 3,
  isAllPaused: false,

  addTask: (file, targetFolderId) => {
    const id = generateTaskId();
    const isChunked = file.size > CHUNK_THRESHOLD;

    const task: UploadTask = {
      id,
      file,
      fileName: file.name,
      fileSize: file.size,
      targetFolderId,
      status: "pending",
      loaded: 0,
      progress: 0,
      speed: 0,
      remainingTime: 0,
      isChunked,
      totalChunks: isChunked
        ? Math.ceil(file.size / (5 * 1024 * 1024)) // 5MB 分片
        : undefined,
      currentChunk: isChunked ? 0 : undefined,
    };

    set((state) => {
      const newTasks = new Map(state.tasks);
      newTasks.set(id, task);
      return { tasks: newTasks, isPanelOpen: true };
    });

    return id;
  },

  addTasks: (files, targetFolderId) => {
    const ids: string[] = [];
    const newTasks = new Map(get().tasks);

    files.forEach((file) => {
      const id = generateTaskId();
      const isChunked = file.size > CHUNK_THRESHOLD;

      const task: UploadTask = {
        id,
        file,
        fileName: file.name,
        fileSize: file.size,
        targetFolderId,
        status: "pending",
        loaded: 0,
        progress: 0,
        speed: 0,
        remainingTime: 0,
        isChunked,
        totalChunks: isChunked
          ? Math.ceil(file.size / (5 * 1024 * 1024))
          : undefined,
        currentChunk: isChunked ? 0 : undefined,
      };

      newTasks.set(id, task);
      ids.push(id);
    });

    set({ tasks: newTasks, isPanelOpen: true });
    return ids;
  },

  updateTask: (id, updates) => {
    set((state) => {
      const task = state.tasks.get(id);
      if (!task) return state;

      const newTasks = new Map(state.tasks);
      newTasks.set(id, { ...task, ...updates });
      return { tasks: newTasks };
    });
  },

  updateProgress: (id, loaded) => {
    set((state) => {
      const task = state.tasks.get(id);
      if (!task) return state;

      const now = Date.now();
      const elapsed = task.startedAt ? (now - task.startedAt) / 1000 : 0;
      const speed = elapsed > 0 ? loaded / elapsed : 0;
      const remaining = task.fileSize - loaded;
      const remainingTime = speed > 0 ? remaining / speed : 0;
      const progress = Math.round((loaded / task.fileSize) * 100);

      const newTasks = new Map(state.tasks);
      newTasks.set(id, {
        ...task,
        loaded,
        progress,
        speed,
        remainingTime,
      });
      return { tasks: newTasks };
    });
  },

  pauseTask: (id) => {
    const task = get().tasks.get(id);
    if (task && task.status === "uploading") {
      task.abortController?.abort();
      get().updateTask(id, { status: "paused" });
    }
  },

  resumeTask: (id) => {
    const task = get().tasks.get(id);
    if (task && task.status === "paused") {
      get().updateTask(id, { status: "pending" });
    }
  },

  cancelTask: (id) => {
    const task = get().tasks.get(id);
    if (task) {
      task.abortController?.abort();
      get().removeTask(id);
    }
  },

  retryTask: (id) => {
    const task = get().tasks.get(id);
    if (task && task.status === "error") {
      get().updateTask(id, {
        status: "pending",
        loaded: 0,
        progress: 0,
        speed: 0,
        remainingTime: 0,
        error: undefined,
        startedAt: undefined,
      });
    }
  },

  removeTask: (id) => {
    set((state) => {
      const newTasks = new Map(state.tasks);
      newTasks.delete(id);
      return { tasks: newTasks };
    });
  },

  clearCompleted: () => {
    set((state) => {
      const newTasks = new Map(state.tasks);
      for (const [id, task] of newTasks) {
        if (task.status === "completed") {
          newTasks.delete(id);
        }
      }
      return { tasks: newTasks };
    });
  },

  clearAll: () => {
    // 取消所有进行中的上传
    const { tasks } = get();
    for (const task of tasks.values()) {
      task.abortController?.abort();
    }
    set({ tasks: new Map() });
  },

  pauseAll: () => {
    const { tasks } = get();
    for (const task of tasks.values()) {
      if (task.status === "uploading") {
        task.abortController?.abort();
        get().updateTask(task.id, { status: "paused" });
      }
    }
    set({ isAllPaused: true });
  },

  resumeAll: () => {
    const { tasks } = get();
    for (const task of tasks.values()) {
      if (task.status === "paused") {
        get().updateTask(task.id, { status: "pending" });
      }
    }
    set({ isAllPaused: false });
  },

  getTask: (id) => {
    return get().tasks.get(id);
  },

  getAllTasks: () => {
    return Array.from(get().tasks.values());
  },

  getStats: () => {
    const tasks = Array.from(get().tasks.values());
    const stats: UploadStats = {
      total: tasks.length,
      pending: 0,
      uploading: 0,
      paused: 0,
      completed: 0,
      error: 0,
      totalSize: 0,
      uploadedSize: 0,
      overallProgress: 0,
    };

    for (const task of tasks) {
      stats.totalSize += task.fileSize;
      stats.uploadedSize += task.loaded;

      switch (task.status) {
        case "pending":
          stats.pending++;
          break;
        case "uploading":
          stats.uploading++;
          break;
        case "paused":
          stats.paused++;
          break;
        case "completed":
          stats.completed++;
          break;
        case "error":
          stats.error++;
          break;
      }
    }

    stats.overallProgress =
      stats.totalSize > 0
        ? Math.round((stats.uploadedSize / stats.totalSize) * 100)
        : 0;

    return stats;
  },

  getNextPendingTask: () => {
    const tasks = Array.from(get().tasks.values());
    return tasks.find((t) => t.status === "pending");
  },

  getUploadingCount: () => {
    const tasks = Array.from(get().tasks.values());
    return tasks.filter((t) => t.status === "uploading").length;
  },

  setPanelOpen: (isOpen) => {
    set({ isPanelOpen: isOpen });
  },

  togglePanel: () => {
    set((state) => ({ isPanelOpen: !state.isPanelOpen }));
  },

  setMaxConcurrent: (max) => {
    set({ maxConcurrent: max });
  },
}));

/**
 * 选择器：获取上传面板状态
 */
export const selectIsPanelOpen = (state: UploadStore) => state.isPanelOpen;

/**
 * 选择器：获取是否有进行中的上传
 */
export const selectHasActiveUploads = (state: UploadStore) => {
  const tasks = Array.from(state.tasks.values());
  return tasks.some((t) => t.status === "uploading" || t.status === "pending");
};

/**
 * 选择器：获取上传统计
 */
export const selectUploadStats = (state: UploadStore) => state.getStats();
