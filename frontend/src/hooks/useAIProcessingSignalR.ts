/**
 * AI 处理 SignalR 实时通信 Hook
 * 管理与后端 AI 处理 Hub 的 WebSocket 连接
 * Requirements: 8.1, 8.2, 8.3, 8.4, 8.5
 */

import { useEffect, useRef, useCallback, useState } from 'react';
import {
  HubConnectionBuilder,
  HubConnection,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import { toast } from 'sonner';
import { useTranslations } from 'next-intl';
import { useAuthStore } from '@/stores/authStore';
import { useQueryClient } from '@tanstack/react-query';

import { getHubUrl } from '@/lib/constants';

const HUB_URL = '/hubs/ai-processing';

/**
 * AI 处理进度信息
 */
export interface AIProcessingProgress {
  photoId: string;
  photoName: string;
  processedCount: number;
  totalCount: number;
  detectedFaces: number;
  newPersonIds: string[];
  status: 'processing' | 'completed' | 'error';
  error?: string;
  progress: number;
  timestamp: string;
}

/**
 * 处理开始通知
 */
export interface ProcessingStartedNotification {
  totalPhotos: number;
  status: string;
  timestamp: string;
}

/**
 * 新人物检测通知
 */
export interface NewPersonDetectedNotification {
  personId: string;
  personName?: string;
  coverPhotoUrl: string;
  faceCount: number;
  timestamp: string;
}

/**
 * 处理完成通知
 */
export interface ProcessingCompletedNotification {
  totalProcessed: number;
  totalFaces: number;
  totalPersons: number;
  newPersons: number;
  status: string;
  timestamp: string;
}

/**
 * 处理错误通知
 */
export interface ProcessingErrorNotification {
  photoId: string;
  photoName: string;
  error: string;
  status: string;
  timestamp: string;
}

/**
 * 模型状态变更通知
 */
export interface ModelStatusChangedNotification {
  modelName: string;
  isLoaded: boolean;
  error?: string;
  timestamp: string;
}

/**
 * 连接状态
 */
export type ConnectionState = 'disconnected' | 'connecting' | 'connected' | 'reconnecting';

/**
 * AI 处理 SignalR Hook 配置
 */
export interface UseAIProcessingSignalROptions {
  /** 是否自动连接 */
  autoConnect?: boolean;
  /** 处理开始回调 */
  onProcessingStarted?: (notification: ProcessingStartedNotification) => void;
  /** 处理进度回调 */
  onProcessingProgress?: (progress: AIProcessingProgress) => void;
  /** 新人物检测回调 */
  onNewPersonDetected?: (notification: NewPersonDetectedNotification) => void;
  /** 处理完成回调 */
  onProcessingCompleted?: (notification: ProcessingCompletedNotification) => void;
  /** 处理错误回调 */
  onProcessingError?: (notification: ProcessingErrorNotification) => void;
  /** 模型状态变更回调 */
  onModelStatusChanged?: (notification: ModelStatusChangedNotification) => void;
}

/**
 * AI 处理 SignalR 连接 Hook
 * 
 * @param options 配置选项
 * @returns Hook 返回值
 */
export function useAIProcessingSignalR(options: UseAIProcessingSignalROptions = {}) {
  const { autoConnect = true } = options;

  const connectionRef = useRef<HubConnection | null>(null);
  const { isAuthenticated, user } = useAuthStore();
  const queryClient = useQueryClient();
  const t = useTranslations('errors.ai');

  // 回调与翻译函数放 ref：调用方通常传内联箭头函数，若进入 connect 依赖会每次渲染
  // 重建 connect → effect 清理重连形成无限连接循环（失败时每秒数百次重试）。
  const optionsRef = useRef(options);
  optionsRef.current = options;
  const tRef = useRef(t);
  tRef.current = t;

  const [connectionState, setConnectionState] = useState<ConnectionState>('disconnected');
  const [currentProgress, setCurrentProgress] = useState<AIProcessingProgress | null>(null);
  const [isProcessing, setIsProcessing] = useState(false);

  // 处理开始通知
  const handleProcessingStarted = useCallback((notification: ProcessingStartedNotification) => {
    setIsProcessing(true);
    setCurrentProgress(null);

    optionsRef.current.onProcessingStarted?.(notification);

    toast.info(tRef.current('processingStarted', { count: notification.totalPhotos }), {
      description: tRef.current('processingStartedDesc'),
    });
  }, []);

  // 处理进度通知
  const handleProcessingProgress = useCallback((progress: AIProcessingProgress) => {
    setCurrentProgress(progress);
    optionsRef.current.onProcessingProgress?.(progress);
  }, []);

  // 新人物检测通知
  const handleNewPersonDetected = useCallback(
    (notification: NewPersonDetectedNotification) => {
      optionsRef.current.onNewPersonDetected?.(notification);

      // 刷新人物列表
      queryClient.invalidateQueries({ queryKey: ['persons'] });

      toast.success(tRef.current('newPersonDetected'), {
        description: notification.personName || tRef.current('unnamed'),
      });
    },
    [queryClient]
  );

  // 处理完成通知
  const handleProcessingCompleted = useCallback(
    (notification: ProcessingCompletedNotification) => {
      setIsProcessing(false);
      setCurrentProgress(null);

      optionsRef.current.onProcessingCompleted?.(notification);

      // 刷新相关数据
      queryClient.invalidateQueries({ queryKey: ['persons'] });
      queryClient.invalidateQueries({ queryKey: ['ai-status'] });
      queryClient.invalidateQueries({ queryKey: ['ai-stats'] });

      toast.success(tRef.current('processingCompleted'), {
        description: tRef.current('processingCompletedDesc', {
          totalProcessed: notification.totalProcessed,
          totalFaces: notification.totalFaces,
          newPersons: notification.newPersons,
        }),
      });
    },
    [queryClient]
  );

  // 处理错误通知
  const handleProcessingError = useCallback((notification: ProcessingErrorNotification) => {
    optionsRef.current.onProcessingError?.(notification);

    toast.error(tRef.current('processingFailed', { photoName: notification.photoName }), {
      description: notification.error,
    });
  }, []);

  // 模型状态变更通知
  const handleModelStatusChanged = useCallback(
    (notification: ModelStatusChangedNotification) => {
      optionsRef.current.onModelStatusChanged?.(notification);

      // 刷新模型状态
      queryClient.invalidateQueries({ queryKey: ['ai-models'] });

      if (notification.isLoaded) {
        toast.success(tRef.current('modelLoaded', { modelName: notification.modelName }));
      } else if (notification.error) {
        toast.error(tRef.current('modelLoadFailed', { modelName: notification.modelName }), {
          description: notification.error,
        });
      }
    },
    [queryClient]
  );

  // 建立连接
  const connect = useCallback(async () => {
    if (connectionRef.current?.state === HubConnectionState.Connected) {
      return;
    }

    try {
      setConnectionState('connecting');

      const connection = new HubConnectionBuilder()
        .withUrl(getHubUrl(HUB_URL), { withCredentials: true })
        .withAutomaticReconnect({
          nextRetryDelayInMilliseconds: (retryContext) => {
            // 重连策略：0s, 2s, 10s, 30s, 然后每 30s 重试
            if (retryContext.previousRetryCount < 4) {
              return [0, 2000, 10000, 30000][retryContext.previousRetryCount];
            }
            return 30000;
          },
        })
        .configureLogging(LogLevel.Warning)
        .build();

      // 注册事件处理器
      connection.on('Connected', () => {
        setConnectionState('connected');
      });
      connection.on('ProcessingStarted', handleProcessingStarted);
      connection.on('ProcessingProgress', handleProcessingProgress);
      connection.on('NewPersonDetected', handleNewPersonDetected);
      connection.on('ProcessingCompleted', handleProcessingCompleted);
      connection.on('ProcessingError', handleProcessingError);
      connection.on('ModelStatusChanged', handleModelStatusChanged);
      connection.on('Pong', () => {
        // 心跳响应
      });

      // 连接状态变化
      connection.onreconnecting(() => {
        setConnectionState('reconnecting');
      });

      connection.onreconnected(() => {
        setConnectionState('connected');
        // 重新加入用户组
        if (user?.id) {
          connection.invoke('JoinUserGroup', user.id).catch(console.error);
        }
      });

      connection.onclose(() => {
        setConnectionState('disconnected');
        setIsProcessing(false);
      });

      await connection.start();
      connectionRef.current = connection;
      setConnectionState('connected');
      
      // 自动加入用户组
      if (user?.id) {
        await connection.invoke('JoinUserGroup', user.id);
      }
    } catch (error) {
      console.error('AI 处理 SignalR 连接失败:', error);
      setConnectionState('disconnected');
    }
  }, [
    user?.id,
    handleProcessingStarted,
    handleProcessingProgress,
    handleNewPersonDetected,
    handleProcessingCompleted,
    handleProcessingError,
    handleModelStatusChanged,
  ]);

  // 断开连接
  const disconnect = useCallback(async () => {
    if (connectionRef.current) {
      // 离开用户组
      if (user?.id && connectionRef.current.state === HubConnectionState.Connected) {
        try {
          await connectionRef.current.invoke('LeaveUserGroup', user.id);
        } catch {
          // 忽略错误
        }
      }
      
      await connectionRef.current.stop();
      connectionRef.current = null;
      setConnectionState('disconnected');
      setIsProcessing(false);
      setCurrentProgress(null);
    }
  }, [user?.id]);

  // 发送心跳
  const ping = useCallback(async () => {
    if (connectionRef.current?.state === HubConnectionState.Connected) {
      try {
        await connectionRef.current.invoke('Ping');
      } catch {
        // 忽略错误
      }
    }
  }, []);

  // 获取连接状态
  const getConnectionStatus = useCallback(async () => {
    if (connectionRef.current?.state === HubConnectionState.Connected) {
      try {
        await connectionRef.current.invoke('GetConnectionStatus');
      } catch {
        // 忽略错误
      }
    }
  }, []);

  // 自动连接/断开
  useEffect(() => {
    if (autoConnect && isAuthenticated) {
      connect();
    } else if (!isAuthenticated) {
      disconnect();
    }

    return () => {
      disconnect();
    };
  }, [autoConnect, isAuthenticated, connect, disconnect]);

  // 心跳检测
  useEffect(() => {
    if (!isAuthenticated || connectionState !== 'connected') return;

    const interval = setInterval(() => {
      ping();
    }, 30000); // 每 30 秒发送心跳

    return () => clearInterval(interval);
  }, [isAuthenticated, connectionState, ping]);

  return {
    // 连接方法
    connect,
    disconnect,
    ping,
    getConnectionStatus,
    
    // 状态
    connectionState,
    isConnected: connectionState === 'connected',
    isProcessing,
    currentProgress,
  };
}
