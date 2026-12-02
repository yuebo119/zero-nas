/**
 * 终端 SignalR Hub Hook
 * 管理与后端终端 Hub 的 WebSocket 连接
 * 支持指数退避重连、Base64 编解码、多会话管理
 * Requirements: 2.1, 2.2, 2.3, 5.1, 5.2, 5.3, 5.7
 */

import { useRef, useCallback, useState, useEffect } from 'react';
import {
  HubConnectionBuilder,
  HubConnection,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import type { TerminalSessionInfo } from '@/types/terminal';

// ============================================
// 常量
// ============================================

import { getHubUrl } from '@/lib/constants';

const TERMINAL_HUB_URL = '/hubs/terminal';

/** 初始重连延迟（毫秒） */
const INITIAL_RETRY_DELAY = 3000;

/** 最大重连延迟（毫秒） */
const MAX_RETRY_DELAY = 30000;

// ============================================
// 连接状态类型
// ============================================

export type ConnectionState = 'disconnected' | 'connecting' | 'connected' | 'reconnecting';

// ============================================
// Hook 选项和返回值接口
// ============================================

export interface UseTerminalHubOptions {
  /** 接收终端输出数据回调 */
  onOutput?: (sessionId: string, data: Uint8Array) => void;
  /** 会话创建成功回调 */
  onSessionCreated?: (session: TerminalSessionInfo) => void;
  /** 会话关闭回调 */
  onSessionClosed?: (sessionId: string, reason: string) => void;
  /** 会话错误回调 */
  onSessionError?: (sessionId: string, error: string) => void;
  /** 空闲警告回调 */
  onIdleWarning?: (sessionId: string, remainingSeconds: number) => void;
  /** 接收历史数据回调 */
  onHistory?: (sessionId: string, data: Uint8Array) => void;
}

export interface UseTerminalHubReturn {
  /** 是否已连接 */
  isConnected: boolean;
  /** 连接状态 */
  connectionState: ConnectionState;
  /** 创建终端会话 */
  createSession: (containerId: string, shell?: string, cols?: number, rows?: number) => Promise<void>;
  /** 发送终端输入（Uint8Array 自动编码为 Base64） */
  sendInput: (sessionId: string, data: Uint8Array) => Promise<void>;
  /** 调整终端窗口大小 */
  resizeTerminal: (sessionId: string, cols: number, rows: number) => Promise<void>;
  /** 关闭终端会话 */
  closeSession: (sessionId: string) => Promise<void>;
  /** 手动连接 */
  connect: () => Promise<void>;
  /** 手动断开 */
  disconnect: () => Promise<void>;
}

// ============================================
// 纯函数：指数退避延迟计算
// ============================================

/**
 * 计算指数退避重连延迟
 * 公式：delay = min(3000 * 2^retryCount, 30000)
 * @param retryCount - 重试次数（从 0 开始）
 * @returns 延迟毫秒数，范围 [3000, 30000]
 */
export function calculateRetryDelay(retryCount: number): number {
  return Math.min(INITIAL_RETRY_DELAY * Math.pow(2, retryCount), MAX_RETRY_DELAY);
}

// ============================================
// 纯函数：Base64 编解码
// ============================================

/**
 * 将 Uint8Array 编码为 Base64 字符串
 * @param data - 二进制数据
 * @returns Base64 编码字符串
 */
export function uint8ArrayToBase64(data: Uint8Array): string {
  let binary = '';
  for (let i = 0; i < data.length; i++) {
    binary += String.fromCharCode(data[i]);
  }
  return btoa(binary);
}

/**
 * 将 Base64 字符串解码为 Uint8Array
 * @param base64 - Base64 编码字符串
 * @returns 二进制数据
 */
export function base64ToUint8Array(base64: string): Uint8Array {
  const binary = atob(base64);
  const bytes = new Uint8Array(binary.length);
  for (let i = 0; i < binary.length; i++) {
    bytes[i] = binary.charCodeAt(i);
  }
  return bytes;
}

// ============================================
// Hook 实现
// ============================================

/**
 * 终端 Hub 连接 Hook
 * 管理 SignalR 连接、事件注册、方法调用
 */
export function useTerminalHub(options: UseTerminalHubOptions = {}): UseTerminalHubReturn {
  const connectionRef = useRef<HubConnection | null>(null);
  const [connectionState, setConnectionState] = useState<ConnectionState>('disconnected');

  // 使用 ref 保存回调，避免重连时闭包过期
  const optionsRef = useRef(options);
  optionsRef.current = options;

  /**
   * 建立 SignalR 连接
   */
  const connect = useCallback(async () => {
    // 如果已连接，跳过
    if (connectionRef.current?.state === HubConnectionState.Connected) {
      return;
    }

    try {
      setConnectionState('connecting');

      const connection = new HubConnectionBuilder()
        .withUrl(getHubUrl(TERMINAL_HUB_URL), { withCredentials: true })
        .withAutomaticReconnect({
          nextRetryDelayInMilliseconds: (retryContext) => {
            return calculateRetryDelay(retryContext.previousRetryCount);
          },
        })
        .configureLogging(LogLevel.Warning)
        .build();

      // 注册服务端事件处理器
      connection.on('SessionCreated', async (session: TerminalSessionInfo) => {
        optionsRef.current.onSessionCreated?.(session);
        // GetSessions 复用 SessionCreated 事件；恢复会话后立即申请历史输出。
        if (connection.state === HubConnectionState.Connected)
        {
          await connection.invoke('GetSessionHistory', session.sessionId);
        }
      });

      connection.on('ReceiveOutput', (sessionId: string, data: string) => {
        // Base64 解码为 Uint8Array
        const decoded = base64ToUint8Array(data);
        optionsRef.current.onOutput?.(sessionId, decoded);
      });

      connection.on('SessionClosed', (sessionId: string, reason: string) => {
        optionsRef.current.onSessionClosed?.(sessionId, reason);
      });

      connection.on('SessionError', (sessionId: string, error: string) => {
        optionsRef.current.onSessionError?.(sessionId, error);
      });

      connection.on('IdleWarning', (sessionId: string, remainingSeconds: number) => {
        optionsRef.current.onIdleWarning?.(sessionId, remainingSeconds);
      });

      connection.on('ReceiveHistory', (sessionId: string, data: string) => {
        // Base64 解码为 Uint8Array
        const decoded = base64ToUint8Array(data);
        optionsRef.current.onHistory?.(sessionId, decoded);
      });

      // 连接状态变化事件
      connection.onreconnecting(() => {
        setConnectionState('reconnecting');
      });

      connection.onreconnected(() => {
        setConnectionState('connected');
      });

      connection.onclose(() => {
        setConnectionState('disconnected');
      });

      connectionRef.current = connection;
      await connection.start();
      setConnectionState('connected');
      await connection.invoke('GetSessions');
    } catch (error) {
      console.error('终端 Hub 连接失败:', error);
      setConnectionState('disconnected');
    }
  }, []);

  /**
   * 断开 SignalR 连接
   */
  const disconnect = useCallback(async () => {
    if (connectionRef.current) {
      await connectionRef.current.stop();
      connectionRef.current = null;
      setConnectionState('disconnected');
    }
  }, []);

  // 面板卸载或会话清理时断开连接，避免输出继续发往已销毁的监听器。
  useEffect(() => {
    const handleDisconnect = () => { void disconnect(); };
    window.addEventListener('terminal:disconnect', handleDisconnect);
    return () => {
      window.removeEventListener('terminal:disconnect', handleDisconnect);
      void disconnect();
    };
  }, [disconnect]);

  /**
   * 创建终端会话
   */
  const createSession = useCallback(async (
    containerId: string,
    shell?: string,
    cols?: number,
    rows?: number,
  ) => {
    if (connectionRef.current?.state !== HubConnectionState.Connected) {
      throw new Error('未连接到终端 Hub');
    }

    await connectionRef.current.invoke('CreateSession', {
      containerId,
      shell: shell ?? null,
      cols: cols ?? 120,
      rows: rows ?? 30,
    });
  }, []);

  /**
   * 发送终端输入
   * 将 Uint8Array 编码为 Base64 后发送
   */
  const sendInput = useCallback(async (sessionId: string, data: Uint8Array) => {
    if (connectionRef.current?.state !== HubConnectionState.Connected) {
      throw new Error('未连接到终端 Hub');
    }

    const base64Data = uint8ArrayToBase64(data);
    await connectionRef.current.invoke('SendInput', sessionId, base64Data);
  }, []);

  /**
   * 调整终端窗口大小
   */
  const resizeTerminal = useCallback(async (
    sessionId: string,
    cols: number,
    rows: number,
  ) => {
    if (connectionRef.current?.state !== HubConnectionState.Connected) {
      throw new Error('未连接到终端 Hub');
    }

    await connectionRef.current.invoke('ResizeTerminal', sessionId, cols, rows);
  }, []);

  /**
   * 关闭终端会话
   */
  const closeSession = useCallback(async (sessionId: string) => {
    if (connectionRef.current?.state !== HubConnectionState.Connected) {
      throw new Error('未连接到终端 Hub');
    }

    await connectionRef.current.invoke('CloseSession', sessionId);
  }, []);

  return {
    isConnected: connectionState === 'connected',
    connectionState,
    createSession,
    sendInput,
    resizeTerminal,
    closeSession,
    connect,
    disconnect,
  };
}
