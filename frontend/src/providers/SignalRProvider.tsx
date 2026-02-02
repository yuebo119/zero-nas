'use client';

import { useEffect } from 'react';
import { useSignalR } from '@/hooks/useSignalR';
import { useAuthStore } from '@/stores/authStore';

/**
 * SignalR Provider
 * 在应用中初始化 SignalR 连接
 */
export function SignalRProvider({ children }: { children: React.ReactNode }) {
  const { isAuthenticated } = useAuthStore();
  const { connect, disconnect } = useSignalR();

  useEffect(() => {
    if (isAuthenticated) {
      connect();
    }

    return () => {
      disconnect();
    };
  }, [isAuthenticated, connect, disconnect]);

  return <>{children}</>;
}
