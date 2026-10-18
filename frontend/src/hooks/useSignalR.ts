/**
 * SignalR 实时通信 Hook
 * 管理与后端的 WebSocket 连接
 * Requirements: 12.1, 12.2, 12.3, 12.4, 12.5
 */

import { useEffect, useRef, useCallback } from 'react';
import {
  HubConnectionBuilder,
  HubConnection,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import { toast } from 'sonner';
import { useTranslations } from 'next-intl';
import { useAuthStore } from '@/stores/authStore';
import { useNotificationStore } from '@/stores/notificationStore';
import { useQueryClient } from '@tanstack/react-query';
import type {
  SystemNotification,
  FolderChangedNotification,
  UploadProgressNotification,
  UploadCompletedNotification,
  UploadFailedNotification,
} from '@/types/notification';

const API_URL = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:5000';
const HUB_URL = `${API_URL}/hubs/notification`;

/**
 * SignalR 连接 Hook
 */
export function useSignalR() {
  const connectionRef = useRef<HubConnection | null>(null);
  const { isAuthenticated } = useAuthStore();
  const { setConnectionState, addNotification, addSubscribedFolder, removeSubscribedFolder } =
    useNotificationStore();
  const queryClient = useQueryClient();
  const t = useTranslations('errors.signalr');
  const tActions = useTranslations('errors.signalr.fileAction');

  // 处理文件夹变更通知
  const handleFolderChanged = useCallback(
    (notification: FolderChangedNotification) => {
      // 添加到通知列表
      addNotification({
        type: 'folder',
        data: notification,
      });

      // 刷新文件列表
      queryClient.invalidateQueries({
        queryKey: ['files', notification.folderId || 'root'],
      });

      // 显示 Toast（使用翻译后的操作文本）
      const actionText = tActions(notification.changeType as 'created' | 'updated' | 'deleted' | 'moved' | 'renamed');

      toast.info(t('fileChanged', { action: actionText, name: notification.file.name }));
    },
    [addNotification, queryClient, t, tActions]
  );

  // 处理上传进度通知
  const handleUploadProgress = useCallback(
    (notification: UploadProgressNotification) => {
      // 更新上传进度（可以通过 uploadStore 处理）
      addNotification({
        type: 'upload',
        data: notification,
      });
    },
    [addNotification]
  );

  // 处理上传完成通知
  const handleUploadCompleted = useCallback(
    (notification: UploadCompletedNotification) => {
      toast.success(t('uploadCompleted', { fileName: notification.fileName }));

      // 刷新文件列表
      queryClient.invalidateQueries({ queryKey: ['files'] });
    },
    [queryClient, t]
  );

  // 处理上传失败通知
  const handleUploadFailed = useCallback(
    (notification: UploadFailedNotification) => {
      toast.error(t('uploadFailed', { fileName: notification.fileName, error: notification.error }));
    },
    [t]
  );

  // 处理系统通知
  const handleSystemNotification = useCallback(
    (notification: SystemNotification) => {
      // 系统通知已由服务端持久化（/api/v1/notifications）：刷新持久化列表即可，
      // 不再写入内存 store，避免同一条通知在 SignalR 与接口两个来源重复显示
      queryClient.invalidateQueries({ queryKey: ['notifications'] });

      // 根据级别显示不同的 Toast
      const toastFn = {
        info: toast.info,
        success: toast.success,
        warning: toast.warning,
        error: toast.error,
      }[notification.level] || toast.info;

      toastFn(notification.message, { description: notification.title });
    },
    [queryClient]
  );

  // 建立连接
  const connect = useCallback(async () => {
    if (connectionRef.current?.state === HubConnectionState.Connected) {
      return;
    }

    const accessToken = localStorage.getItem('accessToken');
    if (!accessToken) {
      return;
    }

    try {
      setConnectionState('connecting');

      const connection = new HubConnectionBuilder()
        .withUrl(HUB_URL, {
          accessTokenFactory: () => accessToken,
        })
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
      connection.on('FolderChanged', handleFolderChanged);
      connection.on('UploadProgress', handleUploadProgress);
      connection.on('UploadCompleted', handleUploadCompleted);
      connection.on('UploadFailed', handleUploadFailed);
      connection.on('SystemNotification', handleSystemNotification);
      connection.on('Pong', () => {
        // 心跳响应
      });

      // 连接状态变化
      connection.onreconnecting(() => {
        setConnectionState('reconnecting');
        toast.warning(t('reconnecting'));
      });

      connection.onreconnected(() => {
        setConnectionState('connected');
        toast.success(t('reconnected'));
      });

      connection.onclose(() => {
        setConnectionState('disconnected');
      });

      await connection.start();
      connectionRef.current = connection;
      setConnectionState('connected');
    } catch (error) {
      console.error('SignalR 连接失败:', error);
      setConnectionState('disconnected');
    }
  }, [
    setConnectionState,
    handleFolderChanged,
    handleUploadProgress,
    handleUploadCompleted,
    handleUploadFailed,
    handleSystemNotification,
    t,
  ]);

  // 断开连接
  const disconnect = useCallback(async () => {
    if (connectionRef.current) {
      await connectionRef.current.stop();
      connectionRef.current = null;
      setConnectionState('disconnected');
    }
  }, [setConnectionState]);

  // 订阅文件夹
  const subscribeToFolder = useCallback(async (folderId: string | null) => {
    if (connectionRef.current?.state === HubConnectionState.Connected) {
      await connectionRef.current.invoke('SubscribeToFolder', folderId);
      addSubscribedFolder(folderId || 'root');
    }
  }, [addSubscribedFolder]);

  // 取消订阅文件夹
  const unsubscribeFromFolder = useCallback(async (folderId: string | null) => {
    if (connectionRef.current?.state === HubConnectionState.Connected) {
      await connectionRef.current.invoke('UnsubscribeFromFolder', folderId);
      removeSubscribedFolder(folderId || 'root');
    }
  }, [removeSubscribedFolder]);

  // 发送心跳
  const ping = useCallback(async () => {
    if (connectionRef.current?.state === HubConnectionState.Connected) {
      await connectionRef.current.invoke('Ping');
    }
  }, []);

  // 自动连接/断开
  useEffect(() => {
    if (isAuthenticated) {
      connect();
    } else {
      disconnect();
    }

    return () => {
      disconnect();
    };
  }, [isAuthenticated, connect, disconnect]);

  // 心跳检测
  useEffect(() => {
    if (!isAuthenticated) return;

    const interval = setInterval(() => {
      ping();
    }, 30000); // 每 30 秒发送心跳

    return () => clearInterval(interval);
  }, [isAuthenticated, ping]);

  return {
    connect,
    disconnect,
    subscribeToFolder,
    unsubscribeFromFolder,
    ping,
    isConnected: connectionRef.current?.state === HubConnectionState.Connected,
  };
}
