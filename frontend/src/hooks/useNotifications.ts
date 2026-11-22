'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api';

/** 后端持久化通知（站内通知，含广播） */
export interface PersistedNotification {
  id: string;
  userId: string | null;
  title: string;
  message: string;
  level: 'Info' | 'Success' | 'Warning' | 'Error';
  category: string;
  isRead: boolean;
  createdAt: string;
}

/** 通知查询键 */
export const NOTIFICATION_KEYS = {
  all: ['notifications'] as const,
  list: (unreadOnly: boolean, page: number) => ['notifications', 'list', unreadOnly, page] as const,
  unreadCount: ['notifications', 'unread-count'] as const,
};

/** 分页结果 */
interface PagedResult<T> {
  items: T[];
  pagination: { page: number; pageSize: number; total: number; totalPages: number };
}

/** 通知列表（分页） */
export function useNotificationList(unreadOnly = false, page = 1, pageSize = 20) {
  return useQuery({
    queryKey: NOTIFICATION_KEYS.list(unreadOnly, page),
    queryFn: async () => {
      // api 是 axios 实例：response.data 是 ApiResponse 外壳，业务数据在 .data.data
      const response = await api.get<{ data: PagedResult<PersistedNotification> }>(
        `/notifications?unreadOnly=${unreadOnly}&page=${page}&pageSize=${pageSize}`
      );
      return response.data.data;
    },
    refetchInterval: 60_000,
  });
}

/** 未读数量 */
export function useUnreadNotificationCount() {
  return useQuery({
    queryKey: NOTIFICATION_KEYS.unreadCount,
    queryFn: async () => {
      const response = await api.get<{ data: { count: number } }>('/notifications/unread-count');
      return response.data.data.count;
    },
    refetchInterval: 30_000,
  });
}

/** 标记单条已读 */
export function useMarkNotificationRead() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/notifications/${id}/read`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: NOTIFICATION_KEYS.all });
    },
  });
}

/** 全部标记已读 */
export function useMarkAllNotificationsRead() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async () => {
      await api.post('/notifications/read-all');
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: NOTIFICATION_KEYS.all });
    },
  });
}

/** 删除通知 */
export function useDeleteNotification() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/notifications/${id}`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: NOTIFICATION_KEYS.all });
    },
  });
}
