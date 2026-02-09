'use client';

import { useState } from 'react';
import { useTranslations } from 'next-intl';
import { useNotificationStore, type NotificationItem } from '@/stores/notificationStore';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';
import {
  Bell,
  X,
  CheckCheck,
  Trash2,
  File,
  FolderOpen,
  Upload,
  AlertCircle,
  Info,
  CheckCircle,
  AlertTriangle,
  Wifi,
  WifiOff,
} from 'lucide-react';
import type {
  SystemNotification,
  FolderChangedNotification,
  UploadProgressNotification,
} from '@/types/notification';

/**
 * 通知中心组件
 * 显示实时通知列表和连接状态
 */
export function NotificationCenter() {
  const t = useTranslations('common.notifications');
  const tTime = useTranslations('common.time');

  const [isOpen, setIsOpen] = useState(false);
  const {
    connectionState,
    notifications,
    unreadCount,
    markAsRead,
    markAllAsRead,
    clearNotifications,
    removeNotification,
  } = useNotificationStore();

  // 格式化时间
  const formatTime = (date: Date) => {
    const now = new Date();
    const diff = now.getTime() - date.getTime();
    const minutes = Math.floor(diff / 60000);
    const hours = Math.floor(diff / 3600000);

    if (minutes < 1) return tTime('justNow');
    if (minutes < 60) return tTime('minutesAgo', { count: minutes });
    if (hours < 24) return tTime('hoursAgo', { count: hours });
    return date.toLocaleDateString();
  };

  // 获取通知图标
  const getNotificationIcon = (notification: NotificationItem) => {
    if (notification.type === 'system') {
      const data = notification.data as SystemNotification;
      const icons = {
        info: <Info className="h-4 w-4 text-blue-500" />,
        success: <CheckCircle className="h-4 w-4 text-green-500" />,
        warning: <AlertTriangle className="h-4 w-4 text-yellow-500" />,
        error: <AlertCircle className="h-4 w-4 text-red-500" />,
      };
      return icons[data.level] || icons.info;
    }

    if (notification.type === 'folder') {
      const data = notification.data as FolderChangedNotification;
      return data.file.type === 'folder' ? (
        <FolderOpen className="h-4 w-4 text-primary" />
      ) : (
        <File className="h-4 w-4 text-primary" />
      );
    }

    return <Upload className="h-4 w-4 text-primary" />;
  };

  // 获取通知标题
  const getNotificationTitle = (notification: NotificationItem) => {
    if (notification.type === 'system') {
      return (notification.data as SystemNotification).title;
    }

    if (notification.type === 'folder') {
      const data = notification.data as FolderChangedNotification;
      const action = t(`actions.${data.changeType}`);
      const fileType = data.file.type === 'folder' ? t('fileType.folder') : t('fileType.file');
      return `${action}${fileType}`;
    }

    return t('uploadProgress');
  };

  // 获取通知内容
  const getNotificationContent = (notification: NotificationItem) => {
    if (notification.type === 'system') {
      return (notification.data as SystemNotification).message;
    }

    if (notification.type === 'folder') {
      return (notification.data as FolderChangedNotification).file.name;
    }

    const data = notification.data as UploadProgressNotification;
    return `${data.fileName} - ${data.progress.toFixed(0)}%`;
  };

  // 连接状态指示器
  const ConnectionIndicator = () => {
    const states = {
      connected: { icon: Wifi, color: 'text-green-500', textKey: 'connectionState.connected' as const },
      connecting: { icon: Wifi, color: 'text-yellow-500 animate-pulse', textKey: 'connectionState.connecting' as const },
      reconnecting: { icon: Wifi, color: 'text-yellow-500 animate-pulse', textKey: 'connectionState.reconnecting' as const },
      disconnected: { icon: WifiOff, color: 'text-red-500', textKey: 'connectionState.disconnected' as const },
    };

    const state = states[connectionState];
    const Icon = state.icon;

    return (
      <div className="flex items-center gap-1.5 text-xs text-muted-foreground">
        <Icon className={cn('h-3 w-3', state.color)} />
        <span>{t(state.textKey)}</span>
      </div>
    );
  };

  return (
    <div className="relative">
      {/* 通知按钮 */}
      <Button
        variant="ghost"
        size="sm"
        className="relative h-9 w-9 p-0"
        onClick={() => setIsOpen(!isOpen)}
      >
        <Bell className="h-5 w-5" />
        {unreadCount > 0 && (
          <span className="absolute -top-1 -right-1 h-5 w-5 rounded-full bg-red-500 text-[10px] font-medium text-white flex items-center justify-center">
            {unreadCount > 99 ? '99+' : unreadCount}
          </span>
        )}
      </Button>

      {/* 通知面板 */}
      {isOpen && (
        <>
          {/* 遮罩 */}
          <div
            className="fixed inset-0 z-40"
            onClick={() => setIsOpen(false)}
          />

          {/* 面板 */}
          <div className="absolute right-0 top-full mt-2 w-80 sm:w-96 rounded-lg border bg-card shadow-lg z-50">
            {/* 头部 */}
            <div className="flex items-center justify-between p-3 border-b">
              <div className="flex items-center gap-2">
                <h3 className="font-semibold">{t('title')}</h3>
                <ConnectionIndicator />
              </div>
              <div className="flex items-center gap-1">
                {unreadCount > 0 && (
                  <Button
                    variant="ghost"
                    size="sm"
                    className="h-7 px-2 text-xs"
                    onClick={markAllAsRead}
                  >
                    <CheckCheck className="h-3.5 w-3.5 mr-1" />
                    {t('markAllRead')}
                  </Button>
                )}
                {notifications.length > 0 && (
                  <Button
                    variant="ghost"
                    size="sm"
                    className="h-7 px-2 text-xs text-muted-foreground"
                    onClick={clearNotifications}
                  >
                    <Trash2 className="h-3.5 w-3.5" />
                  </Button>
                )}
              </div>
            </div>

            {/* 通知列表 */}
            <div className="max-h-[400px] overflow-y-auto">
              {notifications.length === 0 ? (
                <div className="flex flex-col items-center justify-center py-12 text-center">
                  <Bell className="h-10 w-10 text-muted-foreground/50 mb-3" />
                  <p className="text-sm text-muted-foreground">{t('noNotifications')}</p>
                </div>
              ) : (
                <div className="divide-y">
                  {notifications.map((notification) => (
                    <div
                      key={notification.id}
                      className={cn(
                        'flex items-start gap-3 p-3 hover:bg-muted/50 transition-colors cursor-pointer',
                        !notification.read && 'bg-primary/5'
                      )}
                      onClick={() => markAsRead(notification.id)}
                    >
                      {/* 图标 */}
                      <div className="flex-shrink-0 mt-0.5">
                        {getNotificationIcon(notification)}
                      </div>

                      {/* 内容 */}
                      <div className="flex-1 min-w-0">
                        <div className="flex items-center justify-between gap-2">
                          <p className="text-sm font-medium truncate">
                            {getNotificationTitle(notification)}
                          </p>
                          <span className="text-[10px] text-muted-foreground whitespace-nowrap">
                            {formatTime(notification.createdAt)}
                          </span>
                        </div>
                        <p className="text-xs text-muted-foreground truncate mt-0.5">
                          {getNotificationContent(notification)}
                        </p>
                      </div>

                      {/* 操作 */}
                      <div className="flex-shrink-0 flex items-center gap-1">
                        {!notification.read && (
                          <div className="h-2 w-2 rounded-full bg-primary" />
                        )}
                        <Button
                          variant="ghost"
                          size="sm"
                          className="h-6 w-6 p-0 opacity-0 group-hover:opacity-100"
                          onClick={(e) => {
                            e.stopPropagation();
                            removeNotification(notification.id);
                          }}
                        >
                          <X className="h-3 w-3" />
                        </Button>
                      </div>
                    </div>
                  ))}
                </div>
              )}
            </div>
          </div>
        </>
      )}
    </div>
  );
}
