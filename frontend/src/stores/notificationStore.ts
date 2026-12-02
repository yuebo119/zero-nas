/**
 * 实时通知状态管理
 * 管理 SignalR 连接和通知状态
 */

import { create } from 'zustand';
import type {
  SystemNotification,
  FolderChangedNotification,
  UploadProgressNotification,
  HubConnectionState,
} from '@/types/notification';

/**
 * 通知项
 */
export interface NotificationItem {
  id: string;
  type: 'system' | 'folder' | 'upload';
  data: SystemNotification | FolderChangedNotification | UploadProgressNotification;
  read: boolean;
  createdAt: Date;
}

/**
 * 通知状态
 */
interface NotificationState {
  /** SignalR 连接状态 */
  connectionState: HubConnectionState;
  /** 通知列表 */
  notifications: NotificationItem[];
  /** 未读数量 */
  unreadCount: number;
  /** 订阅的文件夹 ID 列表 */
  subscribedFolders: string[];

  /** 设置连接状态 */
  setConnectionState: (state: HubConnectionState) => void;
  /** 添加通知 */
  addNotification: (notification: Omit<NotificationItem, 'id' | 'read' | 'createdAt'>) => void;
  /** 标记通知为已读 */
  markAsRead: (id: string) => void;
  /** 标记所有通知为已读 */
  markAllAsRead: () => void;
  /** 清除所有通知 */
  clearNotifications: () => void;
  /** 重置整个会话状态 */
  reset: () => void;
  /** 移除通知 */
  removeNotification: (id: string) => void;
  /** 添加订阅的文件夹 */
  addSubscribedFolder: (folderId: string) => void;
  /** 移除订阅的文件夹 */
  removeSubscribedFolder: (folderId: string) => void;
}

/**
 * 通知 Store
 */
export const useNotificationStore = create<NotificationState>((set) => ({
  connectionState: 'disconnected',
  notifications: [],
  unreadCount: 0,
  subscribedFolders: [],

  setConnectionState: (state) => set({ connectionState: state }),

  addNotification: (notification) => {
    const newNotification: NotificationItem = {
      ...notification,
      id: `${Date.now()}-${Math.random().toString(36).substr(2, 9)}`,
      read: false,
      createdAt: new Date(),
    };

    set((state) => ({
      notifications: [newNotification, ...state.notifications].slice(0, 100), // 最多保留 100 条
      unreadCount: state.unreadCount + 1,
    }));
  },

  markAsRead: (id) => {
    set((state) => {
      const notification = state.notifications.find((n) => n.id === id);
      if (!notification || notification.read) return state;

      return {
        notifications: state.notifications.map((n) =>
          n.id === id ? { ...n, read: true } : n
        ),
        unreadCount: Math.max(0, state.unreadCount - 1),
      };
    });
  },

  markAllAsRead: () => {
    set((state) => ({
      notifications: state.notifications.map((n) => ({ ...n, read: true })),
      unreadCount: 0,
    }));
  },

  clearNotifications: () => {
    set({ notifications: [], unreadCount: 0 });
  },

  reset: () => set({
    connectionState: 'disconnected',
    notifications: [],
    unreadCount: 0,
    subscribedFolders: [],
  }),

  removeNotification: (id) => {
    set((state) => {
      const notification = state.notifications.find((n) => n.id === id);
      return {
        notifications: state.notifications.filter((n) => n.id !== id),
        unreadCount: notification && !notification.read
          ? Math.max(0, state.unreadCount - 1)
          : state.unreadCount,
      };
    });
  },

  addSubscribedFolder: (folderId) => {
    set((state) => ({
      subscribedFolders: state.subscribedFolders.includes(folderId)
        ? state.subscribedFolders
        : [...state.subscribedFolders, folderId],
    }));
  },

  removeSubscribedFolder: (folderId) => {
    set((state) => ({
      subscribedFolders: state.subscribedFolders.filter((id) => id !== folderId),
    }));
  },
}));
