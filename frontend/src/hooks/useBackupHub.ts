/**
 * 备份 SignalR Hub 连接 Hook
 * 
 * 管理与后端备份 Hub 的 WebSocket 连接，用于实时接收备份/恢复任务的进度更新。
 * 
 * 特性：
 * - 自动重连逻辑（指数退避）
 * - 任务订阅管理
 * - 连接状态监控
 * - 多种事件回调支持
 * 
 * Feature: backup-restore-enhancement
 * 需求: 3.6
 */

import { useEffect, useRef, useCallback, useState } from 'react';
import {
  HubConnectionBuilder,
  HubConnection,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import { toast } from 'sonner';
import { useLocaleStore } from '@/stores/localeStore';
import { interpolate } from '@/lib/errorHandler';

// 导入语言包 JSON 文件（非 React 上下文中使用）
import zhCNErrors from '../../messages/zh-CN/errors.json';
import enErrors from '../../messages/en/errors.json';

/**
 * 获取当前语言的备份错误消息
 */
function getBackupMessages() {
  const locale = useLocaleStore.getState().locale;
  const messages = locale === 'en' ? enErrors : zhCNErrors;
  return messages.backup;
}

import type {
  BackupProgress,
  RestoreProgress,
  ExecutionLogEntry,
} from '@/types/backup';

// API 基础 URL
const API_URL = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:5000';
// 备份 Hub URL
const BACKUP_HUB_URL = `${API_URL}/hubs/backup`;

/**
 * 连接状态类型
 */
export type ConnectionState = 'connecting' | 'connected' | 'disconnected' | 'reconnecting';

/**
 * 备份结果类型
 */
export interface BackupResult {
  taskId: string;
  planId: string;
  planName: string;
  status: string;
  totalFiles: number;
  totalSize: number;
  startTime: string;
  endTime: string;
  duration: number;
  backupPath: string;
  warningCount: number;
  errorCount: number;
}

/**
 * 备份错误类型
 */
export interface BackupError {
  taskId: string;
  planId: string;
  planName: string;
  errorMessage: string;
  errorDetails: string | null;
  timestamp: string;
  processedFiles: number;
  processedSize: number;
}

/**
 * 恢复结果类型
 */
export interface RestoreResult {
  taskId: string;
  backupId: string;
  status: string;
  totalFiles: number;
  totalSize: number;
  targetPath: string;
  startTime: string;
  endTime: string;
  duration: number;
}

/**
 * 恢复错误类型
 */
export interface RestoreError {
  taskId: string;
  backupId: string;
  errorMessage: string;
  errorDetails: string | null;
  timestamp: string;
}

/**
 * useBackupHub Hook 配置选项
 */
export interface UseBackupHubOptions {
  /** 备份进度更新回调 */
  onProgressUpdate?: (progress: BackupProgress) => void;
  /** 备份完成回调 */
  onBackupCompleted?: (result: BackupResult) => void;
  /** 备份失败回调 */
  onBackupFailed?: (error: BackupError) => void;
  /** 恢复进度更新回调 */
  onRestoreProgressUpdate?: (progress: RestoreProgress) => void;
  /** 恢复完成回调 */
  onRestoreCompleted?: (result: RestoreResult) => void;
  /** 恢复失败回调 */
  onRestoreFailed?: (error: RestoreError) => void;
  /** 执行日志条目回调 */
  onLogEntry?: (entry: ExecutionLogEntry) => void;
  /** 是否自动连接（默认 true） */
  autoConnect?: boolean;
  /** 是否显示连接状态 Toast（默认 true） */
  showToasts?: boolean;
}

/**
 * useBackupHub Hook 返回值
 */
export interface UseBackupHubReturn {
  /** 是否已连接 */
  isConnected: boolean;
  /** 连接状态 */
  connectionState: ConnectionState;
  /** 订阅任务进度 */
  subscribeToTask: (taskId: string) => Promise<void>;
  /** 取消订阅任务进度 */
  unsubscribeFromTask: (taskId: string) => Promise<void>;
  /** 已订阅的任务 ID 列表 */
  subscribedTasks: string[];
  /** 手动连接 */
  connect: () => Promise<void>;
  /** 手动断开连接 */
  disconnect: () => Promise<void>;
}

/**
 * 备份 SignalR Hub 连接 Hook
 * 
 * 用于管理与后端备份 Hub 的实时通信连接。
 * 
 * @param options - Hook 配置选项
 * @returns Hook 返回值，包含连接状态和操作方法
 * 
 * @example
 * ```tsx
 * const {
 *   isConnected,
 *   connectionState,
 *   subscribeToTask,
 *   unsubscribeFromTask,
 *   subscribedTasks,
 * } = useBackupHub({
 *   onProgressUpdate: (progress) => {
 *     console.log('进度更新:', progress);
 *   },
 *   onBackupCompleted: (result) => {
 *     console.log('备份完成:', result);
 *   },
 * });
 * 
 * // 订阅任务
 * await subscribeToTask('task-123');
 * ```
 */
export function useBackupHub(options: UseBackupHubOptions = {}): UseBackupHubReturn {
  const {
    onProgressUpdate,
    onBackupCompleted,
    onBackupFailed,
    onRestoreProgressUpdate,
    onRestoreCompleted,
    onRestoreFailed,
    onLogEntry,
    autoConnect = true,
    showToasts = true,
  } = options;

  // 连接引用
  const connectionRef = useRef<HubConnection | null>(null);
  
  // 连接状态
  const [connectionState, setConnectionState] = useState<ConnectionState>('disconnected');
  
  // 已订阅的任务列表
  const [subscribedTasks, setSubscribedTasks] = useState<string[]>([]);
  
  // 回调引用（避免重新创建连接）
  const callbacksRef = useRef({
    onProgressUpdate,
    onBackupCompleted,
    onBackupFailed,
    onRestoreProgressUpdate,
    onRestoreCompleted,
    onRestoreFailed,
    onLogEntry,
  });

  // 更新回调引用
  useEffect(() => {
    callbacksRef.current = {
      onProgressUpdate,
      onBackupCompleted,
      onBackupFailed,
      onRestoreProgressUpdate,
      onRestoreCompleted,
      onRestoreFailed,
      onLogEntry,
    };
  }, [
    onProgressUpdate,
    onBackupCompleted,
    onBackupFailed,
    onRestoreProgressUpdate,
    onRestoreCompleted,
    onRestoreFailed,
    onLogEntry,
  ]);

  /**
   * 处理备份进度更新
   */
  const handleBackupProgressUpdate = useCallback((progress: BackupProgress) => {
    callbacksRef.current.onProgressUpdate?.(progress);
  }, []);

  /**
   * 处理备份完成
   */
  const handleBackupCompleted = useCallback((result: BackupResult) => {
    callbacksRef.current.onBackupCompleted?.(result);
  }, []);

  /**
   * 处理备份失败
   */
  const handleBackupFailed = useCallback((error: BackupError) => {
    callbacksRef.current.onBackupFailed?.(error);
  }, []);

  /**
   * 处理恢复进度更新
   */
  const handleRestoreProgressUpdate = useCallback((progress: RestoreProgress) => {
    callbacksRef.current.onRestoreProgressUpdate?.(progress);
  }, []);

  /**
   * 处理恢复完成
   */
  const handleRestoreCompleted = useCallback((result: RestoreResult) => {
    callbacksRef.current.onRestoreCompleted?.(result);
  }, []);

  /**
   * 处理恢复失败
   */
  const handleRestoreFailed = useCallback((error: RestoreError) => {
    callbacksRef.current.onRestoreFailed?.(error);
  }, []);

  /**
   * 处理执行日志条目
   */
  const handleLogEntry = useCallback((entry: ExecutionLogEntry) => {
    callbacksRef.current.onLogEntry?.(entry);
  }, []);

  /**
   * 建立连接
   */
  const connect = useCallback(async () => {
    // 如果已经连接，直接返回
    if (connectionRef.current?.state === HubConnectionState.Connected) {
      return;
    }

    // 获取访问令牌
    const accessToken = localStorage.getItem('accessToken');
    if (!accessToken) {
      console.warn('备份 Hub: 未找到访问令牌，无法连接');
      return;
    }

    try {
      setConnectionState('connecting');

      // 创建连接
      const connection = new HubConnectionBuilder()
        .withUrl(BACKUP_HUB_URL, {
          accessTokenFactory: () => accessToken,
        })
        .withAutomaticReconnect({
          nextRetryDelayInMilliseconds: (retryContext) => {
            // 指数退避重连策略：1s, 2s, 4s, 8s, 最大 30s
            const delay = Math.min(
              1000 * Math.pow(2, retryContext.previousRetryCount),
              30000
            );
            return delay;
          },
        })
        .configureLogging(LogLevel.Warning)
        .build();

      // 注册事件处理器
      connection.on('OnBackupProgressUpdate', handleBackupProgressUpdate);
      connection.on('OnBackupCompleted', handleBackupCompleted);
      connection.on('OnBackupFailed', handleBackupFailed);
      connection.on('OnRestoreProgressUpdate', handleRestoreProgressUpdate);
      connection.on('OnRestoreCompleted', handleRestoreCompleted);
      connection.on('OnRestoreFailed', handleRestoreFailed);
      connection.on('OnLogEntry', handleLogEntry);

      // 连接状态变化处理
      connection.onreconnecting((error) => {
        setConnectionState('reconnecting');
        if (showToasts) {
          toast.warning(getBackupMessages().reconnecting);
        }
        console.warn('备份 Hub 重连中:', error);
      });

      connection.onreconnected((connectionId) => {
        setConnectionState('connected');
        if (showToasts) {
          toast.success(getBackupMessages().reconnected);
        }
        console.info('备份 Hub 已重连:', connectionId);

        // 重新订阅之前的任务
        subscribedTasks.forEach(async (taskId) => {
          try {
            await connection.invoke('SubscribeToTask', taskId);
          } catch (err) {
            console.error(`重新订阅任务 ${taskId} 失败:`, err);
          }
        });
      });

      connection.onclose((error) => {
        setConnectionState('disconnected');
        if (error) {
          console.error('备份 Hub 连接关闭:', error);
        }
      });

      // 启动连接
      await connection.start();
      connectionRef.current = connection;
      setConnectionState('connected');

      console.info('备份 Hub 已连接');
    } catch (error) {
      console.error('备份 Hub 连接失败:', error);
      setConnectionState('disconnected');
      
      if (showToasts) {
        toast.error(getBackupMessages().connectionFailed);
      }
    }
  }, [
    handleBackupProgressUpdate,
    handleBackupCompleted,
    handleBackupFailed,
    handleRestoreProgressUpdate,
    handleRestoreCompleted,
    handleRestoreFailed,
    handleLogEntry,
    showToasts,
    subscribedTasks,
  ]);

  /**
   * 断开连接
   */
  const disconnect = useCallback(async () => {
    if (connectionRef.current) {
      try {
        await connectionRef.current.stop();
      } catch (error) {
        console.error('断开备份 Hub 连接失败:', error);
      }
      connectionRef.current = null;
      setConnectionState('disconnected');
      setSubscribedTasks([]);
    }
  }, []);

  /**
   * 订阅任务进度
   */
  const subscribeToTask = useCallback(async (taskId: string) => {
    if (!taskId) {
      console.warn('订阅任务: 任务 ID 为空');
      return;
    }

    // 如果未连接，先尝试连接
    if (connectionRef.current?.state !== HubConnectionState.Connected) {
      await connect();
    }

    if (connectionRef.current?.state === HubConnectionState.Connected) {
      try {
        await connectionRef.current.invoke('SubscribeToTask', taskId);
        
        // 更新订阅列表
        setSubscribedTasks((prev) => {
          if (prev.includes(taskId)) {
            return prev;
          }
          return [...prev, taskId];
        });

        console.debug(`已订阅任务: ${taskId}`);
      } catch (error) {
        console.error(`订阅任务 ${taskId} 失败:`, error);
        throw error;
      }
    } else {
      console.warn('无法订阅任务: 连接未建立');
    }
  }, [connect]);

  /**
   * 取消订阅任务进度
   */
  const unsubscribeFromTask = useCallback(async (taskId: string) => {
    if (!taskId) {
      return;
    }

    if (connectionRef.current?.state === HubConnectionState.Connected) {
      try {
        await connectionRef.current.invoke('UnsubscribeFromTask', taskId);
        
        // 更新订阅列表
        setSubscribedTasks((prev) => prev.filter((id) => id !== taskId));

        console.debug(`已取消订阅任务: ${taskId}`);
      } catch (error) {
        console.error(`取消订阅任务 ${taskId} 失败:`, error);
      }
    }
  }, []);

  // 自动连接
  useEffect(() => {
    if (autoConnect) {
      connect();
    }

    return () => {
      disconnect();
    };
  }, [autoConnect, connect, disconnect]);

  // 计算是否已连接
  const isConnected = connectionState === 'connected';

  return {
    isConnected,
    connectionState,
    subscribeToTask,
    unsubscribeFromTask,
    subscribedTasks,
    connect,
    disconnect,
  };
}

export default useBackupHub;
