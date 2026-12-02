'use client';

import { useCallback, useEffect, useRef } from 'react';
import axios from 'axios';
import { api } from '@/lib/api';
import { useUploadStore, UploadTask } from '@/stores/uploadStore';
import { useQuotaStore } from '@/stores/quotaStore';
import { useQueryClient } from '@tanstack/react-query';
import { getQuotaErrorMessage } from '@/types/permission';

/**
 * 分片大小（5MB）
 */
const CHUNK_SIZE = 5 * 1024 * 1024;

/**
 * 上传管理器 Hook
 * 负责处理文件上传逻辑，包括普通上传和分片上传
 * 集成配额预检查功能
 */
export function useUploadManager() {
  const queryClient = useQueryClient();
  const isProcessingRef = useRef(false);
  const quotaStore = useQuotaStore();
  
  const {
    tasks,
    maxConcurrent,
    isAllPaused,
    addTask,
    addTasks,
    updateTask,
    updateProgress,
    pauseTask,
    resumeTask,
    cancelTask,
    retryTask,
    removeTask,
    clearCompleted,
    clearAll,
    pauseAll,
    resumeAll,
    getAllTasks,
    getStats,
    getNextPendingTask,
    getUploadingCount,
    setPanelOpen,
    togglePanel,
  } = useUploadStore();

  /**
   * 配额预检查
   * 在上传前检查存储配额和单文件限制
   */
  const preCheckQuota = useCallback((file: File): { allowed: boolean; error?: string } => {
    const result = quotaStore.canUpload(file.size);
    
    if (!result.isAllowed) {
      const errorMessage = result.errorCode 
        ? getQuotaErrorMessage(result.errorCode)
        : result.errorMessage || '配额检查失败';
      return { allowed: false, error: errorMessage };
    }
    
    return { allowed: true };
  }, [quotaStore]);

  /**
   * 批量配额预检查
   * 检查多个文件的总大小是否超过配额
   */
  const preCheckBatchQuota = useCallback((files: File[]): { 
    allowed: boolean; 
    error?: string;
    failedFiles?: Array<{ name: string; error: string }>;
  } => {
    const failedFiles: Array<{ name: string; error: string }> = [];
    let totalSize = 0;
    
    // 检查每个文件的单文件限制
    for (const file of files) {
      const result = preCheckQuota(file);
      if (!result.allowed) {
        failedFiles.push({ name: file.name, error: result.error || '配额不足' });
      }
      totalSize += file.size;
    }
    
    // 检查总大小是否超过可用空间
    const totalResult = quotaStore.canUpload(totalSize);
    if (!totalResult.isAllowed && failedFiles.length === 0) {
      return { 
        allowed: false, 
        error: totalResult.errorMessage || '存储空间不足，无法上传所有文件' 
      };
    }
    
    if (failedFiles.length > 0) {
      return { 
        allowed: false, 
        error: `${failedFiles.length} 个文件无法上传`,
        failedFiles 
      };
    }
    
    return { allowed: true };
  }, [preCheckQuota, quotaStore]);

  /**
   * 普通上传（小文件）
   */
  const uploadFile = useCallback(async (task: UploadTask) => {
    const abortController = new AbortController();
    
    updateTask(task.id, {
      status: 'uploading',
      startedAt: Date.now(),
      abortController,
    });

    try {
      const formData = new FormData();
      formData.append('file', task.file);
      if (task.targetFolderId) {
        formData.append('folderId', task.targetFolderId);
      }

      const response = await api.post<{ data: { id: string } }>('/files/upload', formData, {
        signal: abortController.signal,
        timeout: 0,
        onUploadProgress: (progressEvent) => {
          if (progressEvent.loaded) {
            updateProgress(task.id, progressEvent.loaded);
          }
        },
      });

      updateTask(task.id, {
        status: 'completed',
        progress: 100,
        loaded: task.fileSize,
        completedAt: Date.now(),
        uploadedFileId: response.data.data.id,
      });

      // 更新配额使用量
      quotaStore.consumeStorage(task.fileSize);

      // 刷新文件列表
      queryClient.invalidateQueries({ queryKey: ['files'] });
    } catch (error: unknown) {
      if (axios.isCancel(error) || (error as { code?: string }).code === 'ERR_CANCELED') {
        // 暂停由 pauseTask 设置状态；此处不能覆盖为失败。
        return;
      }
      
      updateTask(task.id, {
        status: 'error',
        error: (error as Error).message || '上传失败',
      });
    }
  }, [updateTask, updateProgress, queryClient, quotaStore]);

  /**
   * 分片上传（大文件）
   */
  const uploadChunkedFile = useCallback(async (task: UploadTask) => {
    const abortController = new AbortController();
    const fileId = task.uploadId ?? `${Date.now()}_${Math.random().toString(36).substring(2, 9)}`;
    const totalChunks = Math.ceil(task.fileSize / CHUNK_SIZE);

    updateTask(task.id, {
      status: 'uploading',
      startedAt: Date.now(),
      abortController,
      uploadId: fileId,
      totalChunks,
      currentChunk: task.currentChunk ?? 0,
    });

    try {
      let uploadedBytes = (task.currentChunk ?? 0) * CHUNK_SIZE;

      // 上传每个分片
      for (let chunkIndex = task.currentChunk ?? 0; chunkIndex < totalChunks; chunkIndex++) {
        // 检查是否被取消
        if (abortController.signal.aborted) {
          return;
        }

        const start = chunkIndex * CHUNK_SIZE;
        const end = Math.min(start + CHUNK_SIZE, task.fileSize);
        const chunk = task.file.slice(start, end);

        const formData = new FormData();
        formData.append('chunk', chunk);
        formData.append('fileId', fileId);
        formData.append('chunkIndex', chunkIndex.toString());
        formData.append('totalChunks', totalChunks.toString());
        formData.append('fileName', task.fileName);
        formData.append('totalSize', task.fileSize.toString());
        if (task.targetFolderId) {
          formData.append('folderId', task.targetFolderId);
        }

        await api.post('/files/upload/chunk', formData, {
          signal: abortController.signal,
        timeout: 0,
        });

        uploadedBytes += (end - start);
        updateProgress(task.id, uploadedBytes);
        updateTask(task.id, { currentChunk: chunkIndex + 1 });
      }

      // 合并分片
      const mergeResponse = await api.post<{ data: { id: string } }>('/files/upload/merge', {
        fileId,
        fileName: task.fileName,
        folderId: task.targetFolderId,
      }, {
        signal: abortController.signal,
        timeout: 0,
      });

      updateTask(task.id, {
        status: 'completed',
        progress: 100,
        loaded: task.fileSize,
        completedAt: Date.now(),
        uploadedFileId: mergeResponse.data.data.id,
      });

      // 更新配额使用量
      quotaStore.consumeStorage(task.fileSize);

      // 刷新文件列表
      queryClient.invalidateQueries({ queryKey: ['files'] });
    } catch (error: unknown) {
      if (axios.isCancel(error) || (error as { code?: string }).code === 'ERR_CANCELED') {
        return;
      }
      
      updateTask(task.id, {
        status: 'error',
        error: (error as Error).message || '上传失败',
      });
    }
  }, [updateTask, updateProgress, queryClient, quotaStore]);

  /**
   * 处理上传队列
   */
  const processQueue = useCallback(async () => {
    if (isProcessingRef.current || isAllPaused) {
      return;
    }

    isProcessingRef.current = true;

    try {
      while (true) {
        const uploadingCount = getUploadingCount();
        if (uploadingCount >= maxConcurrent) {
          break;
        }

        const nextTask = getNextPendingTask();
        if (!nextTask) {
          break;
        }

        // 根据文件大小选择上传方式
        if (nextTask.isChunked) {
          uploadChunkedFile(nextTask);
        } else {
          uploadFile(nextTask);
        }

        // 等待一小段时间，避免同时启动太多上传
        await new Promise(resolve => setTimeout(resolve, 100));
      }
    } finally {
      isProcessingRef.current = false;
    }
  }, [isAllPaused, maxConcurrent, getUploadingCount, getNextPendingTask, uploadFile, uploadChunkedFile]);

  // 监听任务变化，自动处理队列
  useEffect(() => {
    processQueue();
  }, [tasks, processQueue]);

  /**
   * 添加文件到上传队列
   * 在添加前进行配额预检查
   */
  const upload = useCallback((
    files: File | File[], 
    targetFolderId: string | null = null,
    options?: { skipQuotaCheck?: boolean }
  ): { success: boolean; error?: string; failedFiles?: Array<{ name: string; error: string }> } => {
    const fileArray = Array.isArray(files) ? files : [files];
    
    // 配额预检查（除非明确跳过）
    if (!options?.skipQuotaCheck) {
      if (fileArray.length === 1) {
        const checkResult = preCheckQuota(fileArray[0]);
        if (!checkResult.allowed) {
          return { success: false, error: checkResult.error };
        }
      } else {
        const checkResult = preCheckBatchQuota(fileArray);
        if (!checkResult.allowed) {
          return { 
            success: false, 
            error: checkResult.error,
            failedFiles: checkResult.failedFiles 
          };
        }
      }
    }
    
    if (fileArray.length === 1) {
      addTask(fileArray[0], targetFolderId);
    } else {
      addTasks(fileArray, targetFolderId);
    }

    // 触发队列处理
    setTimeout(processQueue, 0);
    
    return { success: true };
  }, [addTask, addTasks, processQueue, preCheckQuota, preCheckBatchQuota]);

  return {
    // 上传操作
    upload,
    pauseTask,
    resumeTask,
    cancelTask,
    retryTask,
    removeTask,
    clearCompleted,
    clearAll,
    pauseAll,
    resumeAll,
    
    // 配额检查
    preCheckQuota,
    preCheckBatchQuota,
    
    // 状态
    tasks: getAllTasks(),
    stats: getStats(),
    isAllPaused,
    
    // 面板控制
    setPanelOpen,
    togglePanel,
  };
}
