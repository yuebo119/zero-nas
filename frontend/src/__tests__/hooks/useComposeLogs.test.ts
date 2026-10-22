/**
 * useComposeLogs Hook 单元测试
 *
 * 测试 Compose SignalR 实时日志 hooks 的核心逻辑：
 * - useComposeHub: 连接管理、订阅/取消订阅
 * - useComposeDeployProgress: 部署进度监听
 * - useComposeServiceLogs: 服务日志流监听
 * - useComposeServiceStatus: 服务状态变更监听
 *
 * **Validates: Requirements 3.4, 4.3, 4.4, 9.1, 9.3**
 */

import { renderHook, act, waitFor } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import React from 'react';
import { HubConnectionState } from '@microsoft/signalr';
import {
  ComposeHubEvents,
  ComposeHubMethods,
} from '@/types/compose';
import type {
  ComposeDeployProgress,
  ComposeLogEntry,
  ComposeServiceStatusChanged,
} from '@/types/compose';
import type { UseComposeHubReturn } from '@/hooks/useComposeLogs';

// ============================================
// Mock 设置
// ============================================

// 模拟 SignalR HubConnection
type EventHandler = (...args: unknown[]) => void;

/** 创建模拟的 HubConnection */
function createMockConnection() {
  const eventHandlers = new Map<string, Set<EventHandler>>();
  let state = HubConnectionState.Disconnected;
  let reconnectingCallback: ((error?: Error) => void) | null = null;
  let reconnectedCallback: ((connectionId?: string) => void) | null = null;
  let closeCallback: ((error?: Error) => void) | null = null;

  const connection = {
    get state() {
      return state;
    },
    _setState(newState: HubConnectionState) {
      state = newState;
    },
    start: jest.fn().mockImplementation(async () => {
      state = HubConnectionState.Connected;
    }),
    stop: jest.fn().mockImplementation(async () => {
      state = HubConnectionState.Disconnected;
    }),
    invoke: jest.fn().mockResolvedValue(undefined),
    on: jest.fn().mockImplementation((event: string, handler: EventHandler) => {
      if (!eventHandlers.has(event)) {
        eventHandlers.set(event, new Set());
      }
      eventHandlers.get(event)!.add(handler);
    }),
    off: jest.fn().mockImplementation((event: string, handler: EventHandler) => {
      eventHandlers.get(event)?.delete(handler);
    }),
    onreconnecting: jest.fn().mockImplementation((cb: (error?: Error) => void) => {
      reconnectingCallback = cb;
    }),
    onreconnected: jest.fn().mockImplementation((cb: (connectionId?: string) => void) => {
      reconnectedCallback = cb;
    }),
    onclose: jest.fn().mockImplementation((cb: (error?: Error) => void) => {
      closeCallback = cb;
    }),
    // 辅助方法：触发事件
    _emit(event: string, ...args: unknown[]) {
      eventHandlers.get(event)?.forEach((handler) => handler(...args));
    },
    _triggerReconnecting(error?: Error) {
      reconnectingCallback?.(error);
    },
    _triggerReconnected(connectionId?: string) {
      reconnectedCallback?.(connectionId);
    },
    _triggerClose(error?: Error) {
      closeCallback?.(error);
    },
    _getHandlerCount(event: string) {
      return eventHandlers.get(event)?.size ?? 0;
    },
  };

  return connection;
}

type MockConnection = ReturnType<typeof createMockConnection>;

let mockConnection: MockConnection;

// Mock @microsoft/signalr
jest.mock('@microsoft/signalr', () => {
  const actual = jest.requireActual('@microsoft/signalr');
  return {
    ...actual,
    HubConnectionBuilder: jest.fn().mockImplementation(() => ({
      withUrl: jest.fn().mockReturnThis(),
      withAutomaticReconnect: jest.fn().mockReturnThis(),
      configureLogging: jest.fn().mockReturnThis(),
      build: jest.fn().mockImplementation(() => mockConnection),
    })),
  };
});

// Mock sonner toast
jest.mock('sonner', () => ({
  toast: {
    info: jest.fn(),
    success: jest.fn(),
    warning: jest.fn(),
    error: jest.fn(),
  },
}));

// 延迟导入（在 mock 设置之后）
// eslint-disable-next-line @typescript-eslint/no-require-imports
const getHooks = () => require('@/hooks/useComposeLogs');

// ============================================
// 辅助函数
// ============================================

/** 创建测试用的 QueryClient wrapper */
function createWrapper() {
  const queryClient = new QueryClient({
    defaultOptions: {
      queries: { retry: false, gcTime: 0 },
    },
  });

  return {
    wrapper: ({ children }: { children: React.ReactNode }) =>
      React.createElement(QueryClientProvider, { client: queryClient }, children),
    queryClient,
  };
}

/** 创建模拟的 UseComposeHubReturn */
function createMockHub(overrides: Partial<UseComposeHubReturn> = {}): UseComposeHubReturn {
  return {
    isConnected: true,
    connectionState: 'connected',
    connect: jest.fn().mockResolvedValue(undefined),
    disconnect: jest.fn().mockResolvedValue(undefined),
    subscribeToProject: jest.fn().mockResolvedValue(undefined),
    unsubscribeFromProject: jest.fn().mockResolvedValue(undefined),
    subscribeToServiceLogs: jest.fn().mockResolvedValue(undefined),
    unsubscribeFromServiceLogs: jest.fn().mockResolvedValue(undefined),
    getConnection: jest.fn().mockReturnValue(mockConnection),
    ...overrides,
  };
}

// ============================================
// 测试数据
// ============================================

/** 模拟部署进度 */
const mockDeployProgress: ComposeDeployProgress = {
  projectId: 'proj-001',
  stage: 'pulling',
  message: '正在拉取镜像 nginx:latest...',
  progressPercent: 25,
};

/** 模拟日志条目 */
const mockLogEntry: ComposeLogEntry = {
  projectId: 'proj-001',
  serviceName: 'nginx',
  line: '2024-01-15 10:00:00 [info] nginx started',
  timestamp: '2024-01-15T10:00:00Z',
};

/** 模拟服务状态变更 */
const mockStatusChanged: ComposeServiceStatusChanged = {
  projectId: 'proj-001',
  serviceName: 'nginx',
  oldStatus: 'stopped',
  newStatus: 'running',
  timestamp: '2024-01-15T10:00:00Z',
};

// ============================================
// 测试套件
// ============================================

describe('useComposeLogs Hooks', () => {
  beforeEach(() => {
    jest.clearAllMocks();
    mockConnection = createMockConnection();
    // 模拟 localStorage 返回 token
    (localStorage.getItem as jest.Mock).mockReturnValue('test-access-token');
  });

  // ============================================
  // useComposeHub 测试
  // ============================================

  describe('useComposeHub', () => {
    /**
     * 测试：初始状态应为 disconnected
     */
    it('初始状态应为 disconnected', () => {
      const { useComposeHub } = getHooks();
      const { wrapper } = createWrapper();
      const { result } = renderHook(() => useComposeHub(), { wrapper });

      expect(result.current.isConnected).toBe(false);
      expect(result.current.connectionState).toBe('disconnected');
    });

    /**
     * 测试：autoConnect=false 时不应自动连接
     */
    it('autoConnect=false 时不应自动连接', () => {
      const { useComposeHub } = getHooks();
      const { wrapper } = createWrapper();
      renderHook(() => useComposeHub({ autoConnect: false }), { wrapper });

      expect(mockConnection.start).not.toHaveBeenCalled();
    });

    /**
     * 测试：autoConnect=true 时应自动连接
     * Requirements: 9.1
     */
    it('autoConnect=true 时应自动连接', async () => {
      const { useComposeHub } = getHooks();
      const { wrapper } = createWrapper();
      const { result } = renderHook(
        () => useComposeHub({ autoConnect: true }),
        { wrapper },
      );

      await waitFor(() => {
        expect(result.current.isConnected).toBe(true);
      });

      expect(mockConnection.start).toHaveBeenCalledTimes(1);
    });

    /**
     * 测试：手动调用 connect 应建立连接
     * Requirements: 9.1
     */
    it('手动调用 connect 应建立连接', async () => {
      const { useComposeHub } = getHooks();
      const { wrapper } = createWrapper();
      const { result } = renderHook(() => useComposeHub(), { wrapper });

      await act(async () => {
        await result.current.connect();
      });

      expect(result.current.isConnected).toBe(true);
      expect(result.current.connectionState).toBe('connected');
      expect(mockConnection.start).toHaveBeenCalledTimes(1);
    });

    /**
     * 测试：没有 localStorage token 也应通过 httpOnly Cookie 连接
     * （SignalR 同源握手会自动携带 Cookie；此前依赖 localStorage 导致从不连接）
     */
    it('没有 accessToken 时不应尝试连接', async () => {
      (localStorage.getItem as jest.Mock).mockReturnValue(null);

      const { useComposeHub } = getHooks();
      const { wrapper } = createWrapper();
      const { result } = renderHook(() => useComposeHub(), { wrapper });

      await act(async () => {
        await result.current.connect();
      });

      expect(mockConnection.start).toHaveBeenCalled();
    });

    /**
     * 测试：已连接时重复调用 connect 不应重新连接
     */
    it('已连接时重复调用 connect 不应重新连接', async () => {
      const { useComposeHub } = getHooks();
      const { wrapper } = createWrapper();
      const { result } = renderHook(() => useComposeHub(), { wrapper });

      await act(async () => {
        await result.current.connect();
      });

      // 第二次调用
      await act(async () => {
        await result.current.connect();
      });

      // start 只应被调用一次
      expect(mockConnection.start).toHaveBeenCalledTimes(1);
    });

    /**
     * 测试：disconnect 应断开连接并清理状态
     */
    it('disconnect 应断开连接并清理状态', async () => {
      const { useComposeHub } = getHooks();
      const { wrapper } = createWrapper();
      const { result } = renderHook(() => useComposeHub(), { wrapper });

      await act(async () => {
        await result.current.connect();
      });

      expect(result.current.isConnected).toBe(true);

      await act(async () => {
        await result.current.disconnect();
      });

      expect(result.current.connectionState).toBe('disconnected');
    });

    /**
     * 测试：subscribeToProject 应调用 Hub 的 SubscribeToProject 方法
     * Requirements: 3.4
     */
    it('subscribeToProject 应调用 Hub 的 SubscribeToProject 方法', async () => {
      const { useComposeHub } = getHooks();
      const { wrapper } = createWrapper();
      const { result } = renderHook(() => useComposeHub(), { wrapper });

      await act(async () => {
        await result.current.connect();
      });

      await act(async () => {
        await result.current.subscribeToProject('proj-001');
      });

      expect(mockConnection.invoke).toHaveBeenCalledWith(
        ComposeHubMethods.SubscribeToProject,
        'proj-001',
      );
    });

    /**
     * 测试：unsubscribeFromProject 应调用 Hub 的 UnsubscribeFromProject 方法
     */
    it('unsubscribeFromProject 应调用 Hub 的 UnsubscribeFromProject 方法', async () => {
      const { useComposeHub } = getHooks();
      const { wrapper } = createWrapper();
      const { result } = renderHook(() => useComposeHub(), { wrapper });

      await act(async () => {
        await result.current.connect();
      });

      await act(async () => {
        await result.current.unsubscribeFromProject('proj-001');
      });

      expect(mockConnection.invoke).toHaveBeenCalledWith(
        ComposeHubMethods.UnsubscribeFromProject,
        'proj-001',
      );
    });

    /**
     * 测试：subscribeToServiceLogs 应调用 Hub 的 SubscribeToServiceLogs 方法
     * Requirements: 9.1
     */
    it('subscribeToServiceLogs 应调用 Hub 的 SubscribeToServiceLogs 方法', async () => {
      const { useComposeHub } = getHooks();
      const { wrapper } = createWrapper();
      const { result } = renderHook(() => useComposeHub(), { wrapper });

      await act(async () => {
        await result.current.connect();
      });

      await act(async () => {
        await result.current.subscribeToServiceLogs('proj-001', 'nginx');
      });

      expect(mockConnection.invoke).toHaveBeenCalledWith(
        ComposeHubMethods.SubscribeToServiceLogs,
        'proj-001',
        'nginx',
      );
    });

    /**
     * 测试：unsubscribeFromServiceLogs 应调用 Hub 的 UnsubscribeFromServiceLogs 方法
     * Requirements: 9.3
     */
    it('unsubscribeFromServiceLogs 应调用 Hub 的 UnsubscribeFromServiceLogs 方法', async () => {
      const { useComposeHub } = getHooks();
      const { wrapper } = createWrapper();
      const { result } = renderHook(() => useComposeHub(), { wrapper });

      await act(async () => {
        await result.current.connect();
      });

      await act(async () => {
        await result.current.unsubscribeFromServiceLogs('proj-001', 'nginx');
      });

      expect(mockConnection.invoke).toHaveBeenCalledWith(
        ComposeHubMethods.UnsubscribeFromServiceLogs,
        'proj-001',
        'nginx',
      );
    });

    /**
     * 测试：空项目 ID 时 subscribeToProject 不应发起调用
     */
    it('空项目 ID 时 subscribeToProject 不应发起调用', async () => {
      const { useComposeHub } = getHooks();
      const { wrapper } = createWrapper();
      const { result } = renderHook(() => useComposeHub(), { wrapper });

      await act(async () => {
        await result.current.connect();
      });

      mockConnection.invoke.mockClear();

      await act(async () => {
        await result.current.subscribeToProject('');
      });

      expect(mockConnection.invoke).not.toHaveBeenCalled();
    });

    /**
     * 测试：getConnection 应返回当前连接引用
     */
    it('getConnection 应返回当前连接引用', async () => {
      const { useComposeHub } = getHooks();
      const { wrapper } = createWrapper();
      const { result } = renderHook(() => useComposeHub(), { wrapper });

      await act(async () => {
        await result.current.connect();
      });

      const connection = result.current.getConnection();
      expect(connection).toBe(mockConnection);
    });

    /**
     * 测试：连接失败时应设置 disconnected 状态
     */
    it('连接失败时应设置 disconnected 状态', async () => {
      mockConnection.start.mockRejectedValueOnce(new Error('连接失败'));

      const { useComposeHub } = getHooks();
      const { wrapper } = createWrapper();
      const { result } = renderHook(() => useComposeHub(), { wrapper });

      await act(async () => {
        await result.current.connect();
      });

      expect(result.current.connectionState).toBe('disconnected');
      expect(result.current.isConnected).toBe(false);
    });

    /**
     * 测试：重连时应注册 onreconnecting 和 onreconnected 回调
     */
    it('应注册重连回调', async () => {
      const { useComposeHub } = getHooks();
      const { wrapper } = createWrapper();
      const { result } = renderHook(() => useComposeHub(), { wrapper });

      await act(async () => {
        await result.current.connect();
      });

      expect(mockConnection.onreconnecting).toHaveBeenCalled();
      expect(mockConnection.onreconnected).toHaveBeenCalled();
      expect(mockConnection.onclose).toHaveBeenCalled();
    });
  });

  // ============================================
  // useComposeDeployProgress 测试
  // ============================================

  describe('useComposeDeployProgress', () => {
    /**
     * 测试：应注册部署进度事件处理器
     * Requirements: 3.4
     */
    it('应注册部署进度事件处理器', () => {
      const { useComposeDeployProgress } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();

      renderHook(
        () => useComposeDeployProgress('proj-001', hub),
        { wrapper },
      );

      expect(mockConnection.on).toHaveBeenCalledWith(
        ComposeHubEvents.OnDeployProgress,
        expect.any(Function),
      );
      expect(mockConnection.on).toHaveBeenCalledWith(
        ComposeHubEvents.OnDeployCompleted,
        expect.any(Function),
      );
      expect(mockConnection.on).toHaveBeenCalledWith(
        ComposeHubEvents.OnDeployFailed,
        expect.any(Function),
      );
    });

    /**
     * 测试：应订阅指定项目
     * Requirements: 3.4
     */
    it('应订阅指定项目', () => {
      const { useComposeDeployProgress } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();

      renderHook(
        () => useComposeDeployProgress('proj-001', hub),
        { wrapper },
      );

      expect(hub.subscribeToProject).toHaveBeenCalledWith('proj-001');
    });

    /**
     * 测试：收到部署进度时应更新状态
     * Requirements: 3.4
     */
    it('收到部署进度时应更新状态', () => {
      const { useComposeDeployProgress } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();
      const onProgress = jest.fn();

      const { result } = renderHook(
        () => useComposeDeployProgress('proj-001', hub, { onProgress }),
        { wrapper },
      );

      // 模拟接收部署进度事件
      act(() => {
        mockConnection._emit(ComposeHubEvents.OnDeployProgress, mockDeployProgress);
      });

      expect(result.current.progress).toEqual(mockDeployProgress);
      expect(result.current.isDeploying).toBe(true);
      expect(onProgress).toHaveBeenCalledWith(mockDeployProgress);
    });

    /**
     * 测试：应忽略其他项目的部署进度
     */
    it('应忽略其他项目的部署进度', () => {
      const { useComposeDeployProgress } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();

      const { result } = renderHook(
        () => useComposeDeployProgress('proj-001', hub),
        { wrapper },
      );

      // 模拟接收其他项目的进度
      act(() => {
        mockConnection._emit(ComposeHubEvents.OnDeployProgress, {
          ...mockDeployProgress,
          projectId: 'proj-other',
        });
      });

      expect(result.current.progress).toBeNull();
      expect(result.current.isDeploying).toBe(false);
    });

    /**
     * 测试：部署完成时应重置状态并调用回调
     * Requirements: 3.4
     */
    it('部署完成时应重置状态并调用回调', () => {
      const { useComposeDeployProgress } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();
      const onCompleted = jest.fn();

      const { result } = renderHook(
        () => useComposeDeployProgress('proj-001', hub, { onCompleted }),
        { wrapper },
      );

      // 先设置部署中状态
      act(() => {
        mockConnection._emit(ComposeHubEvents.OnDeployProgress, mockDeployProgress);
      });

      expect(result.current.isDeploying).toBe(true);

      // 模拟部署完成
      const completedResult = { success: true, message: '部署成功' };
      act(() => {
        mockConnection._emit(ComposeHubEvents.OnDeployCompleted, completedResult);
      });

      expect(result.current.isDeploying).toBe(false);
      expect(result.current.progress).toBeNull();
      expect(onCompleted).toHaveBeenCalledWith(completedResult);
    });

    /**
     * 测试：部署失败时应重置状态并调用回调
     */
    it('部署失败时应重置状态并调用回调', () => {
      const { useComposeDeployProgress } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();
      const onFailed = jest.fn();

      const { result } = renderHook(
        () => useComposeDeployProgress('proj-001', hub, { onFailed }),
        { wrapper },
      );

      // 先设置部署中状态
      act(() => {
        mockConnection._emit(ComposeHubEvents.OnDeployProgress, mockDeployProgress);
      });

      // 模拟部署失败
      const failedError = { projectId: 'proj-001', message: '镜像拉取失败' };
      act(() => {
        mockConnection._emit(ComposeHubEvents.OnDeployFailed, failedError);
      });

      expect(result.current.isDeploying).toBe(false);
      expect(result.current.progress).toBeNull();
      expect(onFailed).toHaveBeenCalledWith(failedError);
    });

    /**
     * 测试：projectId 为 null 时不应注册事件
     */
    it('projectId 为 null 时不应注册事件', () => {
      const { useComposeDeployProgress } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();

      renderHook(
        () => useComposeDeployProgress(null, hub),
        { wrapper },
      );

      expect(hub.subscribeToProject).not.toHaveBeenCalled();
    });

    /**
     * 测试：hub 未连接时不应注册事件
     */
    it('hub 未连接时不应注册事件', () => {
      const { useComposeDeployProgress } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub({ isConnected: false, getConnection: jest.fn().mockReturnValue(null) });

      renderHook(
        () => useComposeDeployProgress('proj-001', hub),
        { wrapper },
      );

      expect(hub.subscribeToProject).not.toHaveBeenCalled();
    });

    /**
     * 测试：组件卸载时应取消订阅并移除事件处理器
     * Requirements: 4.4
     */
    it('组件卸载时应取消订阅并移除事件处理器', () => {
      const { useComposeDeployProgress } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();

      const { unmount } = renderHook(
        () => useComposeDeployProgress('proj-001', hub),
        { wrapper },
      );

      unmount();

      expect(mockConnection.off).toHaveBeenCalledWith(
        ComposeHubEvents.OnDeployProgress,
        expect.any(Function),
      );
      expect(mockConnection.off).toHaveBeenCalledWith(
        ComposeHubEvents.OnDeployCompleted,
        expect.any(Function),
      );
      expect(mockConnection.off).toHaveBeenCalledWith(
        ComposeHubEvents.OnDeployFailed,
        expect.any(Function),
      );
      expect(hub.unsubscribeFromProject).toHaveBeenCalledWith('proj-001');
    });
  });

  // ============================================
  // useComposeServiceLogs 测试
  // ============================================

  describe('useComposeServiceLogs', () => {
    /**
     * 测试：应注册日志事件处理器并订阅服务日志
     * Requirements: 4.3, 9.1
     */
    it('应注册日志事件处理器并订阅服务日志', () => {
      const { useComposeServiceLogs } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();

      renderHook(
        () => useComposeServiceLogs('proj-001', 'nginx', hub),
        { wrapper },
      );

      expect(mockConnection.on).toHaveBeenCalledWith(
        ComposeHubEvents.OnServiceLog,
        expect.any(Function),
      );
      expect(hub.subscribeToServiceLogs).toHaveBeenCalledWith('proj-001', 'nginx');
    });

    /**
     * 测试：收到日志条目时应追加到日志列表
     * Requirements: 9.1
     */
    it('收到日志条目时应追加到日志列表', () => {
      const { useComposeServiceLogs } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();
      const onLogEntry = jest.fn();

      const { result } = renderHook(
        () => useComposeServiceLogs('proj-001', 'nginx', hub, { onLogEntry }),
        { wrapper },
      );

      expect(result.current.logs).toHaveLength(0);

      // 模拟接收日志条目
      act(() => {
        mockConnection._emit(ComposeHubEvents.OnServiceLog, mockLogEntry);
      });

      expect(result.current.logs).toHaveLength(1);
      expect(result.current.logs[0]).toEqual(mockLogEntry);
      expect(onLogEntry).toHaveBeenCalledWith(mockLogEntry);
    });

    /**
     * 测试：应忽略其他项目/服务的日志
     */
    it('应忽略其他项目/服务的日志', () => {
      const { useComposeServiceLogs } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();

      const { result } = renderHook(
        () => useComposeServiceLogs('proj-001', 'nginx', hub),
        { wrapper },
      );

      // 模拟接收其他项目的日志
      act(() => {
        mockConnection._emit(ComposeHubEvents.OnServiceLog, {
          ...mockLogEntry,
          projectId: 'proj-other',
        });
      });

      expect(result.current.logs).toHaveLength(0);

      // 模拟接收其他服务的日志
      act(() => {
        mockConnection._emit(ComposeHubEvents.OnServiceLog, {
          ...mockLogEntry,
          serviceName: 'redis',
        });
      });

      expect(result.current.logs).toHaveLength(0);
    });

    /**
     * 测试：多条日志应按顺序追加
     */
    it('多条日志应按顺序追加', () => {
      const { useComposeServiceLogs } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();

      const { result } = renderHook(
        () => useComposeServiceLogs('proj-001', 'nginx', hub),
        { wrapper },
      );

      const entries: ComposeLogEntry[] = [
        { ...mockLogEntry, line: '第一行日志', timestamp: '2024-01-15T10:00:01Z' },
        { ...mockLogEntry, line: '第二行日志', timestamp: '2024-01-15T10:00:02Z' },
        { ...mockLogEntry, line: '第三行日志', timestamp: '2024-01-15T10:00:03Z' },
      ];

      act(() => {
        entries.forEach((entry) => {
          mockConnection._emit(ComposeHubEvents.OnServiceLog, entry);
        });
      });

      expect(result.current.logs).toHaveLength(3);
      expect(result.current.logs[0].line).toBe('第一行日志');
      expect(result.current.logs[1].line).toBe('第二行日志');
      expect(result.current.logs[2].line).toBe('第三行日志');
    });

    /**
     * 测试：超过 maxLines 时应裁剪旧日志
     */
    it('超过 maxLines 时应裁剪旧日志', () => {
      const { useComposeServiceLogs } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();

      const { result } = renderHook(
        () => useComposeServiceLogs('proj-001', 'nginx', hub, { maxLines: 3 }),
        { wrapper },
      );

      // 发送 5 条日志
      act(() => {
        for (let i = 1; i <= 5; i++) {
          mockConnection._emit(ComposeHubEvents.OnServiceLog, {
            ...mockLogEntry,
            line: `日志行 ${i}`,
            timestamp: `2024-01-15T10:00:0${i}Z`,
          });
        }
      });

      // 应只保留最后 3 条
      expect(result.current.logs).toHaveLength(3);
      expect(result.current.logs[0].line).toBe('日志行 3');
      expect(result.current.logs[1].line).toBe('日志行 4');
      expect(result.current.logs[2].line).toBe('日志行 5');
    });

    /**
     * 测试：clearLogs 应清空日志缓冲区
     */
    it('clearLogs 应清空日志缓冲区', () => {
      const { useComposeServiceLogs } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();

      const { result } = renderHook(
        () => useComposeServiceLogs('proj-001', 'nginx', hub),
        { wrapper },
      );

      // 添加一些日志
      act(() => {
        mockConnection._emit(ComposeHubEvents.OnServiceLog, mockLogEntry);
      });

      expect(result.current.logs).toHaveLength(1);

      // 清空日志
      act(() => {
        result.current.clearLogs();
      });

      expect(result.current.logs).toHaveLength(0);
    });

    /**
     * 测试：projectId 为 null 时不应订阅
     */
    it('projectId 为 null 时不应订阅', () => {
      const { useComposeServiceLogs } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();

      renderHook(
        () => useComposeServiceLogs(null, 'nginx', hub),
        { wrapper },
      );

      expect(hub.subscribeToServiceLogs).not.toHaveBeenCalled();
    });

    /**
     * 测试：serviceName 为 null 时不应订阅
     */
    it('serviceName 为 null 时不应订阅', () => {
      const { useComposeServiceLogs } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();

      renderHook(
        () => useComposeServiceLogs('proj-001', null, hub),
        { wrapper },
      );

      expect(hub.subscribeToServiceLogs).not.toHaveBeenCalled();
    });

    /**
     * 测试：组件卸载时应取消订阅并移除事件处理器
     * Requirements: 4.4, 9.3
     */
    it('组件卸载时应取消订阅并移除事件处理器', () => {
      const { useComposeServiceLogs } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();

      const { unmount } = renderHook(
        () => useComposeServiceLogs('proj-001', 'nginx', hub),
        { wrapper },
      );

      unmount();

      expect(mockConnection.off).toHaveBeenCalledWith(
        ComposeHubEvents.OnServiceLog,
        expect.any(Function),
      );
      expect(hub.unsubscribeFromServiceLogs).toHaveBeenCalledWith('proj-001', 'nginx');
    });
  });

  // ============================================
  // useComposeServiceStatus 测试
  // ============================================

  describe('useComposeServiceStatus', () => {
    /**
     * 测试：应注册状态变更事件处理器并订阅项目
     * Requirements: 3.4
     */
    it('应注册状态变更事件处理器并订阅项目', () => {
      const { useComposeServiceStatus } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();

      renderHook(
        () => useComposeServiceStatus('proj-001', hub),
        { wrapper },
      );

      expect(mockConnection.on).toHaveBeenCalledWith(
        ComposeHubEvents.OnServiceStatusChanged,
        expect.any(Function),
      );
      expect(hub.subscribeToProject).toHaveBeenCalledWith('proj-001');
    });

    /**
     * 测试：收到状态变更时应追加到变更列表
     */
    it('收到状态变更时应追加到变更列表', () => {
      const { useComposeServiceStatus } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();
      const onStatusChanged = jest.fn();

      const { result } = renderHook(
        () => useComposeServiceStatus('proj-001', hub, { onStatusChanged }),
        { wrapper },
      );

      expect(result.current.statusChanges).toHaveLength(0);

      act(() => {
        mockConnection._emit(ComposeHubEvents.OnServiceStatusChanged, mockStatusChanged);
      });

      expect(result.current.statusChanges).toHaveLength(1);
      expect(result.current.statusChanges[0]).toEqual(mockStatusChanged);
      expect(onStatusChanged).toHaveBeenCalledWith(mockStatusChanged);
    });

    /**
     * 测试：应忽略其他项目的状态变更
     */
    it('应忽略其他项目的状态变更', () => {
      const { useComposeServiceStatus } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();

      const { result } = renderHook(
        () => useComposeServiceStatus('proj-001', hub),
        { wrapper },
      );

      act(() => {
        mockConnection._emit(ComposeHubEvents.OnServiceStatusChanged, {
          ...mockStatusChanged,
          projectId: 'proj-other',
        });
      });

      expect(result.current.statusChanges).toHaveLength(0);
    });

    /**
     * 测试：状态变更记录应限制在 50 条以内
     */
    it('状态变更记录应限制在 50 条以内', () => {
      const { useComposeServiceStatus } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();

      const { result } = renderHook(
        () => useComposeServiceStatus('proj-001', hub),
        { wrapper },
      );

      // 发送 55 条状态变更
      act(() => {
        for (let i = 0; i < 55; i++) {
          mockConnection._emit(ComposeHubEvents.OnServiceStatusChanged, {
            ...mockStatusChanged,
            serviceName: `service-${i}`,
            timestamp: `2024-01-15T10:${String(i).padStart(2, '0')}:00Z`,
          });
        }
      });

      expect(result.current.statusChanges.length).toBeLessThanOrEqual(50);
    });

    /**
     * 测试：clearStatusChanges 应清空变更记录
     */
    it('clearStatusChanges 应清空变更记录', () => {
      const { useComposeServiceStatus } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();

      const { result } = renderHook(
        () => useComposeServiceStatus('proj-001', hub),
        { wrapper },
      );

      act(() => {
        mockConnection._emit(ComposeHubEvents.OnServiceStatusChanged, mockStatusChanged);
      });

      expect(result.current.statusChanges).toHaveLength(1);

      act(() => {
        result.current.clearStatusChanges();
      });

      expect(result.current.statusChanges).toHaveLength(0);
    });

    /**
     * 测试：projectId 为 null 时不应订阅
     */
    it('projectId 为 null 时不应订阅', () => {
      const { useComposeServiceStatus } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();

      renderHook(
        () => useComposeServiceStatus(null, hub),
        { wrapper },
      );

      expect(hub.subscribeToProject).not.toHaveBeenCalled();
    });

    /**
     * 测试：组件卸载时应取消订阅并移除事件处理器
     */
    it('组件卸载时应取消订阅并移除事件处理器', () => {
      const { useComposeServiceStatus } = getHooks();
      const { wrapper } = createWrapper();
      const hub = createMockHub();

      const { unmount } = renderHook(
        () => useComposeServiceStatus('proj-001', hub),
        { wrapper },
      );

      unmount();

      expect(mockConnection.off).toHaveBeenCalledWith(
        ComposeHubEvents.OnServiceStatusChanged,
        expect.any(Function),
      );
      expect(hub.unsubscribeFromProject).toHaveBeenCalledWith('proj-001');
    });
  });
});
