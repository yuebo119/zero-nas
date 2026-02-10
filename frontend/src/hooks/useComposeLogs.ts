/**
 * Docker Compose SignalR 实时日志 Hook
 *
 * 管理与后端 ComposeHub 的 WebSocket 连接，用于实时接收：
 * - 部署进度推送
 * - 服务日志流
 * - 服务状态变更通知
 *
 * 特性：
 * - 自动重连逻辑（指数退避）
 * - 项目/服务日志订阅管理
 * - 连接状态监控
 * - 组件卸载时自动清理
 *
 * Requirements: 3.4, 4.3, 4.4, 9.1, 9.3
 */

import { useEffect, useRef, useCallback, useState } from 'react';
import {
  HubConnectionBuilder,
  HubConnection,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import { toast } from 'sonner';
import { useQueryClient } from '@tanstack/react-query';
import {
  ComposeHubEvents,
  ComposeHubMethods,
} from '@/types/compose';
import type {
  ComposeDeployProgress,
  ComposeLogEntry,
  ComposeServiceStatusChanged,
} from '@/types/compose';
import type { DockerOperationResult } from '@/types/docker';
import { COMPOSE_KEYS } from './useCompose';

// ============================================
// 常量定义
// ============================================

/** API 基础 URL */
const API_URL = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:5000';

/** Compose Hub URL */
const COMPOSE_HUB_URL = `${API_URL}/hubs/compose`;

/** 日志缓冲区最大行数，防止内存溢出 */
const MAX_LOG_LINES = 5000;

// ============================================
// 类型定义
// ============================================

/** 连接状态 */
export type ComposeConnectionState = 'disconnected' | 'connecting' | 'connected' | 'reconnecting';

/** 部署失败错误信息 */
export interface ComposeDeployError {
  /** 项目 ID */
  projectId: string;
  /** 错误消息 */
  message: string;
  /** 错误详情 */
  details?: string;
}

/**
 * useComposeHub Hook 配置选项
 */
export interface UseComposeHubOptions {
  /** 是否自动连接（默认 false，需要手动调用 connect） */
  autoConnect?: boolean;
  /** 是否显示连接状态 Toast（默认 true） */
  showToasts?: boolean;
}

/**
 * useComposeHub Hook 返回值
 */
export interface UseComposeHubReturn {
  /** 是否已连接 */
  isConnected: boolean;
  /** 连接状态 */
  connectionState: ComposeConnectionState;
  /** 手动建立连接 */
  connect: () => Promise<void>;
  /** 手动断开连接 */
  disconnect: () => Promise<void>;
  /** 订阅项目事件（部署进度、状态变更） */
  subscribeToProject: (projectId: string) => Promise<void>;
  /** 取消订阅项目事件 */
  unsubscribeFromProject: (projectId: string) => Promise<void>;
  /** 订阅服务日志流 */
  subscribeToServiceLogs: (projectId: string, serviceName: string) => Promise<void>;
  /** 取消订阅服务日志流 */
  unsubscribeFromServiceLogs: (projectId: string, serviceName: string) => Promise<void>;
  /** 获取底层 HubConnection 引用（高级用法） */
  getConnection: () => HubConnection | null;
}

/**
 * useComposeDeployProgress Hook 配置选项
 */
export interface UseComposeDeployProgressOptions {
  /** 部署进度更新回调 */
  onProgress?: (progress: ComposeDeployProgress) => void;
  /** 部署完成回调 */
  onCompleted?: (result: DockerOperationResult) => void;
  /** 部署失败回调 */
  onFailed?: (error: ComposeDeployError) => void;
}

/**
 * useComposeServiceLogs Hook 配置选项
 */
export interface UseComposeServiceLogsOptions {
  /** 日志缓冲区最大行数（默认 5000） */
  maxLines?: number;
  /** 新日志行回调 */
  onLogEntry?: (entry: ComposeLogEntry) => void;
}

/**
 * useComposeServiceStatus Hook 配置选项
 */
export interface UseComposeServiceStatusOptions {
  /** 状态变更回调 */
  onStatusChanged?: (status: ComposeServiceStatusChanged) => void;
}

// ============================================
// useComposeHub - 管理 SignalR 连接
// ============================================

/**
 * Compose SignalR Hub 连接管理 Hook
 *
 * 负责建立和管理与后端 ComposeHub 的 WebSocket 连接，
 * 提供项目订阅和服务日志订阅的方法。
 *
 * @param options - Hook 配置选项
 * @returns 连接状态和操作方法
 *
 * @example
 * ```tsx
 * const { isConnected, connect, subscribeToProject } = useComposeHub();
 *
 * useEffect(() => {
 *   connect();
 *   return () => disconnect();
 * }, []);
 *
 * // 订阅项目事件
 * await subscribeToProject('project-123');
 * ```
 *
 * Requirements: 3.4, 9.1, 9.3
 */
export function useComposeHub(options: UseComposeHubOptions = {}): UseComposeHubReturn {
  const {
    autoConnect = false,
    showToasts = true,
  } = options;

  /** Hub 连接引用 */
  const connectionRef = useRef<HubConnection | null>(null);

  /** 连接状态 */
  const [connectionState, setConnectionState] = useState<ComposeConnectionState>('disconnected');

  /** 已订阅的项目 ID 集合（用于重连后恢复订阅） */
  const subscribedProjectsRef = useRef<Set<string>>(new Set());

  /** 已订阅的服务日志键集合（格式：projectId:serviceName） */
  const subscribedServiceLogsRef = useRef<Set<string>>(new Set());

  /**
   * 建立 SignalR 连接
   */
  const connect = useCallback(async () => {
    // 如果已经连接，直接返回
    if (connectionRef.current?.state === HubConnectionState.Connected) {
      return;
    }

    // 获取访问令牌
    const accessToken = localStorage.getItem('accessToken');
    if (!accessToken) {
      console.warn('Compose Hub: 未找到访问令牌，无法连接');
      return;
    }

    try {
      setConnectionState('connecting');

      // 创建 SignalR 连接
      const connection = new HubConnectionBuilder()
        .withUrl(COMPOSE_HUB_URL, {
          accessTokenFactory: () => accessToken,
        })
        .withAutomaticReconnect({
          nextRetryDelayInMilliseconds: (retryContext) => {
            // 指数退避重连策略：1s, 2s, 4s, 8s, 最大 30s
            const delay = Math.min(
              1000 * Math.pow(2, retryContext.previousRetryCount),
              30000,
            );
            return delay;
          },
        })
        .configureLogging(LogLevel.Warning)
        .build();

      // 连接状态变化处理
      connection.onreconnecting(() => {
        setConnectionState('reconnecting');
        if (showToasts) {
          toast.warning('Compose Hub 正在重连...');
        }
        console.warn('Compose Hub 重连中');
      });

      connection.onreconnected(async () => {
        setConnectionState('connected');
        if (showToasts) {
          toast.success('Compose Hub 已重连');
        }
        console.info('Compose Hub 已重连');

        // 重连后恢复所有项目订阅
        for (const projectId of subscribedProjectsRef.current) {
          try {
            await connection.invoke(ComposeHubMethods.SubscribeToProject, projectId);
          } catch (err) {
            console.error(`重新订阅项目 ${projectId} 失败:`, err);
          }
        }

        // 重连后恢复所有服务日志订阅
        for (const key of subscribedServiceLogsRef.current) {
          const [projectId, serviceName] = key.split(':');
          try {
            await connection.invoke(
              ComposeHubMethods.SubscribeToServiceLogs,
              projectId,
              serviceName,
            );
          } catch (err) {
            console.error(`重新订阅服务日志 ${key} 失败:`, err);
          }
        }
      });

      connection.onclose((error) => {
        setConnectionState('disconnected');
        if (error) {
          console.error('Compose Hub 连接关闭:', error);
        }
      });

      // 启动连接
      await connection.start();
      connectionRef.current = connection;
      setConnectionState('connected');

      console.info('Compose Hub 已连接');
    } catch (error) {
      console.error('Compose Hub 连接失败:', error);
      setConnectionState('disconnected');

      if (showToasts) {
        toast.error('Compose Hub 连接失败');
      }
    }
  }, [showToasts]);

  /**
   * 断开 SignalR 连接
   */
  const disconnect = useCallback(async () => {
    if (connectionRef.current) {
      try {
        // 取消所有项目订阅
        if (connectionRef.current.state === HubConnectionState.Connected) {
          for (const projectId of subscribedProjectsRef.current) {
            try {
              await connectionRef.current.invoke(
                ComposeHubMethods.UnsubscribeFromProject,
                projectId,
              );
            } catch {
              // 断开连接时忽略取消订阅错误
            }
          }

          // 取消所有服务日志订阅
          for (const key of subscribedServiceLogsRef.current) {
            const [projectId, serviceName] = key.split(':');
            try {
              await connectionRef.current.invoke(
                ComposeHubMethods.UnsubscribeFromServiceLogs,
                projectId,
                serviceName,
              );
            } catch {
              // 断开连接时忽略取消订阅错误
            }
          }
        }

        await connectionRef.current.stop();
      } catch (error) {
        console.error('断开 Compose Hub 连接失败:', error);
      }

      connectionRef.current = null;
      subscribedProjectsRef.current.clear();
      subscribedServiceLogsRef.current.clear();
      setConnectionState('disconnected');
    }
  }, []);

  /**
   * 订阅项目事件（部署进度、部署完成/失败、服务状态变更）
   */
  const subscribeToProject = useCallback(async (projectId: string) => {
    if (!projectId) {
      console.warn('订阅项目: 项目 ID 为空');
      return;
    }

    // 如果未连接，先尝试连接
    if (connectionRef.current?.state !== HubConnectionState.Connected) {
      await connect();
    }

    if (connectionRef.current?.state === HubConnectionState.Connected) {
      try {
        await connectionRef.current.invoke(
          ComposeHubMethods.SubscribeToProject,
          projectId,
        );
        subscribedProjectsRef.current.add(projectId);
        console.debug(`已订阅 Compose 项目: ${projectId}`);
      } catch (error) {
        console.error(`订阅 Compose 项目 ${projectId} 失败:`, error);
        throw error;
      }
    } else {
      console.warn('无法订阅项目: Compose Hub 连接未建立');
    }
  }, [connect]);

  /**
   * 取消订阅项目事件
   */
  const unsubscribeFromProject = useCallback(async (projectId: string) => {
    if (!projectId) return;

    if (connectionRef.current?.state === HubConnectionState.Connected) {
      try {
        await connectionRef.current.invoke(
          ComposeHubMethods.UnsubscribeFromProject,
          projectId,
        );
        subscribedProjectsRef.current.delete(projectId);
        console.debug(`已取消订阅 Compose 项目: ${projectId}`);
      } catch (error) {
        console.error(`取消订阅 Compose 项目 ${projectId} 失败:`, error);
      }
    }
  }, []);

  /**
   * 订阅服务日志流
   */
  const subscribeToServiceLogs = useCallback(async (projectId: string, serviceName: string) => {
    if (!projectId || !serviceName) {
      console.warn('订阅服务日志: 项目 ID 或服务名称为空');
      return;
    }

    // 如果未连接，先尝试连接
    if (connectionRef.current?.state !== HubConnectionState.Connected) {
      await connect();
    }

    if (connectionRef.current?.state === HubConnectionState.Connected) {
      try {
        await connectionRef.current.invoke(
          ComposeHubMethods.SubscribeToServiceLogs,
          projectId,
          serviceName,
        );
        const key = `${projectId}:${serviceName}`;
        subscribedServiceLogsRef.current.add(key);
        console.debug(`已订阅服务日志: ${key}`);
      } catch (error) {
        console.error(`订阅服务日志 ${projectId}:${serviceName} 失败:`, error);
        throw error;
      }
    } else {
      console.warn('无法订阅服务日志: Compose Hub 连接未建立');
    }
  }, [connect]);

  /**
   * 取消订阅服务日志流
   */
  const unsubscribeFromServiceLogs = useCallback(async (projectId: string, serviceName: string) => {
    if (!projectId || !serviceName) return;

    if (connectionRef.current?.state === HubConnectionState.Connected) {
      try {
        await connectionRef.current.invoke(
          ComposeHubMethods.UnsubscribeFromServiceLogs,
          projectId,
          serviceName,
        );
        const key = `${projectId}:${serviceName}`;
        subscribedServiceLogsRef.current.delete(key);
        console.debug(`已取消订阅服务日志: ${key}`);
      } catch (error) {
        console.error(`取消订阅服务日志 ${projectId}:${serviceName} 失败:`, error);
      }
    }
  }, []);

  /**
   * 获取底层 HubConnection 引用
   */
  const getConnection = useCallback(() => {
    return connectionRef.current;
  }, []);

  // 自动连接/断开
  useEffect(() => {
    if (autoConnect) {
      connect();
    }

    return () => {
      disconnect();
    };
  }, [autoConnect, connect, disconnect]);

  return {
    isConnected: connectionState === 'connected',
    connectionState,
    connect,
    disconnect,
    subscribeToProject,
    unsubscribeFromProject,
    subscribeToServiceLogs,
    unsubscribeFromServiceLogs,
    getConnection,
  };
}

// ============================================
// useComposeDeployProgress - 监听部署进度
// ============================================

/**
 * Compose 部署进度监听 Hook
 *
 * 订阅指定项目的部署进度事件，包括进度更新、部署完成和部署失败。
 * 组件卸载时自动取消订阅。
 *
 * @param projectId - 要监听的项目 ID
 * @param hub - useComposeHub 返回的 Hub 实例
 * @param options - 配置选项（回调函数）
 * @returns 当前部署进度和部署状态
 *
 * @example
 * ```tsx
 * const hub = useComposeHub({ autoConnect: true });
 * const { progress, isDeploying } = useComposeDeployProgress('project-123', hub, {
 *   onCompleted: (result) => toast.success('部署完成'),
 *   onFailed: (error) => toast.error(`部署失败: ${error.message}`),
 * });
 * ```
 *
 * Requirements: 3.4
 */
export function useComposeDeployProgress(
  projectId: string | null | undefined,
  hub: UseComposeHubReturn,
  options: UseComposeDeployProgressOptions = {},
) {
  const queryClient = useQueryClient();

  /** 当前部署进度 */
  const [progress, setProgress] = useState<ComposeDeployProgress | null>(null);

  /** 是否正在部署 */
  const [isDeploying, setIsDeploying] = useState(false);

  /** 回调引用（避免重新注册事件处理器） */
  const callbacksRef = useRef(options);
  useEffect(() => {
    callbacksRef.current = options;
  }, [options]);

  useEffect(() => {
    if (!projectId || !hub.isConnected) return;

    const connection = hub.getConnection();
    if (!connection) return;

    // 部署进度处理器
    const handleProgress = (data: ComposeDeployProgress) => {
      if (data.projectId !== projectId) return;
      setProgress(data);
      setIsDeploying(true);
      callbacksRef.current.onProgress?.(data);
    };

    // 部署完成处理器
    const handleCompleted = (data: DockerOperationResult) => {
      setIsDeploying(false);
      setProgress(null);
      callbacksRef.current.onCompleted?.(data);

      // 刷新项目相关缓存
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.projects() });
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.project(projectId) });
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.services(projectId) });
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.versions(projectId) });
    };

    // 部署失败处理器
    const handleFailed = (data: ComposeDeployError) => {
      if (data.projectId !== projectId) return;
      setIsDeploying(false);
      setProgress(null);
      callbacksRef.current.onFailed?.(data);

      // 刷新项目状态
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.project(projectId) });
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.services(projectId) });
    };

    // 注册事件处理器
    connection.on(ComposeHubEvents.OnDeployProgress, handleProgress);
    connection.on(ComposeHubEvents.OnDeployCompleted, handleCompleted);
    connection.on(ComposeHubEvents.OnDeployFailed, handleFailed);

    // 订阅项目事件
    hub.subscribeToProject(projectId).catch(console.error);

    // 清理：取消订阅并移除事件处理器
    return () => {
      connection.off(ComposeHubEvents.OnDeployProgress, handleProgress);
      connection.off(ComposeHubEvents.OnDeployCompleted, handleCompleted);
      connection.off(ComposeHubEvents.OnDeployFailed, handleFailed);

      hub.unsubscribeFromProject(projectId).catch(console.error);
    };
  }, [projectId, hub.isConnected, hub, queryClient]);

  return {
    /** 当前部署进度信息 */
    progress,
    /** 是否正在部署 */
    isDeploying,
  };
}

// ============================================
// useComposeServiceLogs - 监听服务实时日志
// ============================================

/**
 * Compose 服务实时日志监听 Hook
 *
 * 订阅指定服务的实时日志流，维护日志缓冲区。
 * 组件卸载时自动取消订阅并释放资源。
 *
 * @param projectId - 项目 ID
 * @param serviceName - 服务名称
 * @param hub - useComposeHub 返回的 Hub 实例
 * @param options - 配置选项
 * @returns 日志行列表和控制方法
 *
 * @example
 * ```tsx
 * const hub = useComposeHub({ autoConnect: true });
 * const { logs, clearLogs, isSubscribed } = useComposeServiceLogs(
 *   'project-123',
 *   'nginx',
 *   hub,
 *   { maxLines: 1000 },
 * );
 * ```
 *
 * Requirements: 4.3, 4.4, 9.1, 9.3
 */
export function useComposeServiceLogs(
  projectId: string | null | undefined,
  serviceName: string | null | undefined,
  hub: UseComposeHubReturn,
  options: UseComposeServiceLogsOptions = {},
) {
  const { maxLines = MAX_LOG_LINES } = options;

  /** 日志行缓冲区 */
  const [logs, setLogs] = useState<ComposeLogEntry[]>([]);

  /** 是否已订阅（使用 ref 避免异步 Promise 在组件卸载后触发状态更新警告） */
  const isSubscribedRef = useRef(false);

  /** 回调引用 */
  const callbacksRef = useRef(options);
  useEffect(() => {
    callbacksRef.current = options;
  }, [options]);

  useEffect(() => {
    if (!projectId || !serviceName || !hub.isConnected) return;

    const connection = hub.getConnection();
    if (!connection) return;

    // 日志条目处理器
    const handleLogEntry = (entry: ComposeLogEntry) => {
      // 仅处理当前订阅的项目和服务的日志
      if (entry.projectId !== projectId || entry.serviceName !== serviceName) return;

      setLogs((prev) => {
        const updated = [...prev, entry];
        // 超过最大行数时，裁剪旧日志
        if (updated.length > maxLines) {
          return updated.slice(updated.length - maxLines);
        }
        return updated;
      });

      callbacksRef.current.onLogEntry?.(entry);
    };

    // 注册事件处理器
    connection.on(ComposeHubEvents.OnServiceLog, handleLogEntry);

    // 订阅服务日志流
    isSubscribedRef.current = false;
    hub.subscribeToServiceLogs(projectId, serviceName)
      .then(() => {
        isSubscribedRef.current = true;
      })
      .catch(console.error);

    // 清理：取消订阅并移除事件处理器
    return () => {
      connection.off(ComposeHubEvents.OnServiceLog, handleLogEntry);

      hub.unsubscribeFromServiceLogs(projectId, serviceName).catch(console.error);
      isSubscribedRef.current = false;
    };
  }, [projectId, serviceName, hub.isConnected, hub, maxLines]);

  /**
   * 清空日志缓冲区
   */
  const clearLogs = useCallback(() => {
    setLogs([]);
  }, []);

  return {
    /** 日志行列表 */
    logs,
    /** 是否已订阅日志流 */
    isSubscribed: isSubscribedRef.current,
    /** 清空日志缓冲区 */
    clearLogs,
  };
}

// ============================================
// useComposeServiceStatus - 监听服务状态变更
// ============================================

/**
 * Compose 服务状态变更监听 Hook
 *
 * 订阅指定项目中所有服务的状态变更事件。
 * 状态变更时自动刷新相关的 TanStack Query 缓存。
 *
 * @param projectId - 项目 ID
 * @param hub - useComposeHub 返回的 Hub 实例
 * @param options - 配置选项
 * @returns 最近的状态变更列表
 *
 * @example
 * ```tsx
 * const hub = useComposeHub({ autoConnect: true });
 * const { statusChanges } = useComposeServiceStatus('project-123', hub, {
 *   onStatusChanged: (status) => {
 *     console.log(`${status.serviceName}: ${status.oldStatus} -> ${status.newStatus}`);
 *   },
 * });
 * ```
 *
 * Requirements: 3.4, 4.3
 */
export function useComposeServiceStatus(
  projectId: string | null | undefined,
  hub: UseComposeHubReturn,
  options: UseComposeServiceStatusOptions = {},
) {
  const queryClient = useQueryClient();

  /** 最近的状态变更记录（保留最近 50 条） */
  const [statusChanges, setStatusChanges] = useState<ComposeServiceStatusChanged[]>([]);

  /** 回调引用 */
  const callbacksRef = useRef(options);
  useEffect(() => {
    callbacksRef.current = options;
  }, [options]);

  useEffect(() => {
    if (!projectId || !hub.isConnected) return;

    const connection = hub.getConnection();
    if (!connection) return;

    // 状态变更处理器
    const handleStatusChanged = (data: ComposeServiceStatusChanged) => {
      if (data.projectId !== projectId) return;

      setStatusChanges((prev) => {
        const updated = [...prev, data];
        // 保留最近 50 条状态变更记录
        if (updated.length > 50) {
          return updated.slice(updated.length - 50);
        }
        return updated;
      });

      callbacksRef.current.onStatusChanged?.(data);

      // 刷新项目和服务状态缓存
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.project(projectId) });
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.services(projectId) });
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.projects() });
    };

    // 注册事件处理器
    connection.on(ComposeHubEvents.OnServiceStatusChanged, handleStatusChanged);

    // 订阅项目事件（状态变更通过项目订阅接收）
    hub.subscribeToProject(projectId).catch(console.error);

    // 清理：移除事件处理器并取消订阅
    return () => {
      connection.off(ComposeHubEvents.OnServiceStatusChanged, handleStatusChanged);

      hub.unsubscribeFromProject(projectId).catch(console.error);
    };
  }, [projectId, hub.isConnected, hub, queryClient]);

  /**
   * 清空状态变更记录
   */
  const clearStatusChanges = useCallback(() => {
    setStatusChanges([]);
  }, []);

  return {
    /** 最近的状态变更记录列表 */
    statusChanges,
    /** 清空状态变更记录 */
    clearStatusChanges,
  };
}
