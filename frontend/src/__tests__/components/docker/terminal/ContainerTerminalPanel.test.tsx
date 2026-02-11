/**
 * ContainerTerminalPanel 组件单元测试
 *
 * 测试内容：
 * 1. 面板打开/关闭渲染
 * 2. 无会话时显示占位提示
 * 3. 拖拽手柄存在
 * 4. 关闭面板按钮
 * 5. 多会话切换（活跃会话可见，非活跃隐藏）
 * 6. 连接状态同步
 *
 * Feature: container-terminal
 * **Validates: Requirements 8.3, 8.4**
 */

import { render, screen, fireEvent, act } from '@testing-library/react';
import '@testing-library/jest-dom';
import {
  ContainerTerminalPanel,
  type ContainerTerminalPanelProps,
} from '@/components/docker/terminal/ContainerTerminalPanel';
import type { TerminalSessionInfo } from '@/types/terminal';
import type { ConnectionState } from '@/hooks/useTerminalHub';

// ============================================================================
// Mock 依赖
// ============================================================================

// ---- 模拟 terminalStore 状态 ----
const mockAddSession = jest.fn();
const mockRemoveSession = jest.fn();
const mockSetActiveSession = jest.fn();
const mockUpdateSessionStatus = jest.fn();
const mockClearSessions = jest.fn();

let mockStoreState: {
  sessions: TerminalSessionInfo[];
  activeSessionId: string | null;
} = {
  sessions: [],
  activeSessionId: null,
};

jest.mock('@/stores/terminalStore', () => ({
  useTerminalStore: (selector?: (state: unknown) => unknown) => {
    const state = {
      ...mockStoreState,
      addSession: mockAddSession,
      removeSession: mockRemoveSession,
      setActiveSession: mockSetActiveSession,
      updateSessionStatus: mockUpdateSessionStatus,
      clearSessions: mockClearSessions,
    };
    if (typeof selector === 'function') {
      return selector(state);
    }
    return state;
  },
}));

// ---- 模拟 themeStore ----
jest.mock('@/stores/themeStore', () => ({
  useThemeStore: (selector?: (state: unknown) => unknown) => {
    const state = { theme: 'spaceos' };
    if (typeof selector === 'function') {
      return selector(state);
    }
    return state;
  },
}));

// ---- 模拟 useTerminalHub Hook ----
let mockConnectionState: ConnectionState = 'connected';
const mockCreateSession = jest.fn().mockResolvedValue(undefined);
const mockSendInput = jest.fn().mockResolvedValue(undefined);
const mockResizeTerminal = jest.fn().mockResolvedValue(undefined);
const mockHubCloseSession = jest.fn().mockResolvedValue(undefined);
const mockConnect = jest.fn().mockResolvedValue(undefined);
const mockDisconnect = jest.fn().mockResolvedValue(undefined);

jest.mock('@/hooks/useTerminalHub', () => ({
  useTerminalHub: () => ({
    connectionState: mockConnectionState,
    isConnected: mockConnectionState === 'connected',
    createSession: mockCreateSession,
    sendInput: mockSendInput,
    resizeTerminal: mockResizeTerminal,
    closeSession: mockHubCloseSession,
    connect: mockConnect,
    disconnect: mockDisconnect,
  }),
}));

// ---- 模拟 TerminalView（xterm.js 在 jsdom 中无法工作） ----
jest.mock('@/components/docker/terminal/TerminalView', () => ({
  TerminalView: jest.fn().mockImplementation(
    // eslint-disable-next-line @typescript-eslint/no-unused-vars
    ({ onData, onResize, theme, autoFocus, ...rest }: Record<string, unknown>) => (
      <div data-testid="terminal-view" {...rest}>
        模拟终端视图
      </div>
    ),
  ),
}));

// ---- 模拟 TerminalToolbar ----
jest.mock('@/components/docker/terminal/TerminalToolbar', () => ({
  TerminalToolbar: jest.fn().mockImplementation(
    ({
      sessions,
      activeSessionId,
      onSessionSelect,
      onNewTerminal,
      onCloseSession,
      connectionState: connState,
    }: {
      sessions: TerminalSessionInfo[];
      activeSessionId: string | null;
      onSessionSelect: (id: string) => void;
      onNewTerminal: (shell?: string) => void;
      onCloseSession: (id: string) => void;
      connectionState: ConnectionState;
    }) => (
      <div data-testid="terminal-toolbar">
        <span data-testid="toolbar-session-count">{sessions.length}</span>
        <span data-testid="toolbar-active-session">{activeSessionId ?? '无'}</span>
        <span data-testid="toolbar-connection-state">{connState}</span>
        <button
          data-testid="toolbar-new-terminal"
          onClick={() => onNewTerminal()}
        >
          新建终端
        </button>
        {sessions.map((s) => (
          <div key={s.sessionId} data-testid={`toolbar-session-${s.sessionId}`}>
            <button
              data-testid={`toolbar-select-${s.sessionId}`}
              onClick={() => onSessionSelect(s.sessionId)}
            >
              {s.containerName}
            </button>
            <button
              data-testid={`toolbar-close-${s.sessionId}`}
              onClick={() => onCloseSession(s.sessionId)}
            >
              关闭
            </button>
          </div>
        ))}
      </div>
    ),
  ),
}));

// ---- 模拟 TerminalStatusBar ----
jest.mock('@/components/docker/terminal/TerminalStatusBar', () => ({
  TerminalStatusBar: jest.fn().mockImplementation(
    ({
      connectionState: connState,
      containerName,
      shell,
      onReconnect,
      idleWarningSeconds,
    }: {
      connectionState: ConnectionState;
      containerName?: string;
      shell?: string;
      onReconnect?: () => void;
      idleWarningSeconds?: number | null;
    }) => (
      <div data-testid="terminal-status-bar">
        <span data-testid="statusbar-connection">{connState}</span>
        {containerName && (
          <span data-testid="statusbar-container">{containerName}</span>
        )}
        {shell && <span data-testid="statusbar-shell">{shell}</span>}
        {onReconnect && (
          <button data-testid="statusbar-reconnect" onClick={onReconnect}>
            重新连接
          </button>
        )}
        {idleWarningSeconds != null && idleWarningSeconds > 0 && (
          <span data-testid="statusbar-idle-warning">{idleWarningSeconds}</span>
        )}
      </div>
    ),
  ),
}));

// ---- 模拟 terminalThemes ----
jest.mock('@/components/docker/terminal/terminalThemes', () => ({
  getTerminalTheme: jest.fn().mockReturnValue({
    background: '#0d1117',
    foreground: '#e6edf3',
    cursor: '#a371f7',
  }),
}));

// ============================================================================
// 测试工具函数
// ============================================================================

/**
 * 创建模拟终端会话数据
 */
function createMockSession(
  overrides: Partial<TerminalSessionInfo> = {},
): TerminalSessionInfo {
  return {
    sessionId: `session-${Math.random().toString(36).substring(2, 8)}`,
    containerId: 'container-abc123',
    containerName: 'my-nginx',
    shell: '/bin/bash',
    status: 'connected',
    createdAt: new Date().toISOString(),
    userId: 'user-1',
    userName: 'admin',
    ...overrides,
  };
}

/**
 * 创建默认 props
 */
function createDefaultProps(
  overrides: Partial<ContainerTerminalPanelProps> = {},
): ContainerTerminalPanelProps {
  return {
    containerId: 'container-abc123',
    containerName: 'my-nginx',
    isOpen: true,
    onClose: jest.fn(),
    ...overrides,
  };
}

/**
 * 设置 mock store 状态
 */
function setMockStoreState(state: {
  sessions?: TerminalSessionInfo[];
  activeSessionId?: string | null;
}) {
  mockStoreState = {
    sessions: state.sessions ?? [],
    activeSessionId: state.activeSessionId ?? null,
  };
}

// ============================================================================
// 测试套件
// ============================================================================

describe('ContainerTerminalPanel 组件', () => {
  beforeEach(() => {
    jest.clearAllMocks();
    mockConnectionState = 'connected';
    setMockStoreState({ sessions: [], activeSessionId: null });
  });

  // --------------------------------------------------------------------------
  // 1. 面板打开/关闭渲染
  // --------------------------------------------------------------------------
  describe('面板打开/关闭渲染', () => {
    test('isOpen 为 true 时应渲染面板', () => {
      render(<ContainerTerminalPanel {...createDefaultProps({ isOpen: true })} />);

      // 面板应存在
      expect(screen.getByTestId('terminal-toolbar')).toBeInTheDocument();
      expect(screen.getByTestId('terminal-status-bar')).toBeInTheDocument();
    });

    test('isOpen 为 false 时不应渲染任何内容', () => {
      const { container } = render(
        <ContainerTerminalPanel {...createDefaultProps({ isOpen: false })} />,
      );

      // 面板不应存在
      expect(container.firstChild).toBeNull();
      expect(screen.queryByTestId('terminal-toolbar')).not.toBeInTheDocument();
      expect(screen.queryByTestId('terminal-status-bar')).not.toBeInTheDocument();
    });

    test('面板打开时应自动调用 connect', () => {
      render(<ContainerTerminalPanel {...createDefaultProps({ isOpen: true })} />);

      expect(mockConnect).toHaveBeenCalled();
    });

    test('面板关闭时不应调用 connect', () => {
      render(<ContainerTerminalPanel {...createDefaultProps({ isOpen: false })} />);

      expect(mockConnect).not.toHaveBeenCalled();
    });
  });

  // --------------------------------------------------------------------------
  // 2. 无会话时显示占位提示
  // --------------------------------------------------------------------------
  describe('无会话时显示占位提示', () => {
    test('无会话时应显示"暂无终端会话"占位文本', () => {
      setMockStoreState({ sessions: [], activeSessionId: null });

      render(<ContainerTerminalPanel {...createDefaultProps()} />);

      expect(screen.getByText('暂无终端会话')).toBeInTheDocument();
      expect(
        screen.getByText('点击工具栏的"新建"按钮创建终端会话'),
      ).toBeInTheDocument();
    });

    test('有会话时不应显示占位文本', () => {
      const session = createMockSession({
        sessionId: 's1',
        containerId: 'container-abc123',
      });
      setMockStoreState({ sessions: [session], activeSessionId: 's1' });

      render(<ContainerTerminalPanel {...createDefaultProps()} />);

      expect(screen.queryByText('暂无终端会话')).not.toBeInTheDocument();
    });
  });

  // --------------------------------------------------------------------------
  // 3. 拖拽手柄存在
  // --------------------------------------------------------------------------
  describe('拖拽手柄', () => {
    test('应渲染拖拽手柄（role=separator）', () => {
      render(<ContainerTerminalPanel {...createDefaultProps()} />);

      const dragHandle = screen.getByRole('separator');
      expect(dragHandle).toBeInTheDocument();
      expect(dragHandle).toHaveAttribute('aria-orientation', 'horizontal');
      expect(dragHandle).toHaveAttribute(
        'aria-label',
        '拖拽调整终端面板高度',
      );
    });

    test('拖拽手柄应有 cursor-row-resize 样式', () => {
      render(<ContainerTerminalPanel {...createDefaultProps()} />);

      const dragHandle = screen.getByRole('separator');
      expect(dragHandle).toHaveClass('cursor-row-resize');
    });
  });

  // --------------------------------------------------------------------------
  // 4. 关闭面板按钮
  // --------------------------------------------------------------------------
  describe('关闭面板按钮', () => {
    test('应渲染关闭面板按钮', () => {
      render(<ContainerTerminalPanel {...createDefaultProps()} />);

      const closeButton = screen.getByRole('button', {
        name: '关闭终端面板',
      });
      expect(closeButton).toBeInTheDocument();
    });

    test('点击关闭按钮应调用 onClose 回调', () => {
      const onClose = jest.fn();
      render(
        <ContainerTerminalPanel {...createDefaultProps({ onClose })} />,
      );

      const closeButton = screen.getByRole('button', {
        name: '关闭终端面板',
      });
      fireEvent.click(closeButton);

      expect(onClose).toHaveBeenCalledTimes(1);
    });
  });

  // --------------------------------------------------------------------------
  // 5. 多会话切换（活跃会话可见，非活跃隐藏）
  // --------------------------------------------------------------------------
  describe('多会话切换', () => {
    test('活跃会话的 TerminalView 应可见，非活跃应隐藏', () => {
      const sessions = [
        createMockSession({
          sessionId: 's1',
          containerId: 'container-abc123',
          containerName: 'nginx-1',
        }),
        createMockSession({
          sessionId: 's2',
          containerId: 'container-abc123',
          containerName: 'nginx-2',
        }),
      ];
      setMockStoreState({ sessions, activeSessionId: 's1' });

      render(<ContainerTerminalPanel {...createDefaultProps()} />);

      // 获取所有 TerminalView 容器
      const terminalViews = screen.getAllByTestId('terminal-view');
      expect(terminalViews).toHaveLength(2);

      // 第一个（活跃）应可见
      const activeContainer = terminalViews[0].closest(
        '[style]',
      ) as HTMLElement;
      expect(activeContainer?.style.visibility).toBe('visible');

      // 第二个（非活跃）应隐藏
      const inactiveContainer = terminalViews[1].closest(
        '[style]',
      ) as HTMLElement;
      expect(inactiveContainer?.style.visibility).toBe('hidden');
    });

    test('仅当前容器的会话应被渲染', () => {
      const sessions = [
        createMockSession({
          sessionId: 's1',
          containerId: 'container-abc123',
          containerName: 'nginx-1',
        }),
        createMockSession({
          sessionId: 's2',
          containerId: 'container-other',
          containerName: 'redis-1',
        }),
      ];
      setMockStoreState({ sessions, activeSessionId: 's1' });

      render(<ContainerTerminalPanel {...createDefaultProps()} />);

      // 只有属于 container-abc123 的会话应被渲染
      const terminalViews = screen.getAllByTestId('terminal-view');
      expect(terminalViews).toHaveLength(1);
    });

    test('工具栏应接收到正确的会话列表和活跃会话 ID', () => {
      const sessions = [
        createMockSession({
          sessionId: 's1',
          containerId: 'container-abc123',
        }),
        createMockSession({
          sessionId: 's2',
          containerId: 'container-abc123',
        }),
      ];
      setMockStoreState({ sessions, activeSessionId: 's1' });

      render(<ContainerTerminalPanel {...createDefaultProps()} />);

      // 工具栏应显示 2 个会话
      expect(screen.getByTestId('toolbar-session-count')).toHaveTextContent(
        '2',
      );
      expect(screen.getByTestId('toolbar-active-session')).toHaveTextContent(
        's1',
      );
    });

    test('点击工具栏会话标签应调用 setActiveSession', () => {
      const sessions = [
        createMockSession({
          sessionId: 's1',
          containerId: 'container-abc123',
          containerName: 'nginx-1',
        }),
        createMockSession({
          sessionId: 's2',
          containerId: 'container-abc123',
          containerName: 'nginx-2',
        }),
      ];
      setMockStoreState({ sessions, activeSessionId: 's1' });

      render(<ContainerTerminalPanel {...createDefaultProps()} />);

      // 点击第二个会话标签
      fireEvent.click(screen.getByTestId('toolbar-select-s2'));

      expect(mockSetActiveSession).toHaveBeenCalledWith('s2');
    });
  });

  // --------------------------------------------------------------------------
  // 6. 连接状态同步
  // --------------------------------------------------------------------------
  describe('连接状态同步', () => {
    test('连接状态应传递给 TerminalToolbar', () => {
      mockConnectionState = 'reconnecting';

      render(<ContainerTerminalPanel {...createDefaultProps()} />);

      expect(
        screen.getByTestId('toolbar-connection-state'),
      ).toHaveTextContent('reconnecting');
    });

    test('连接状态应传递给 TerminalStatusBar', () => {
      mockConnectionState = 'disconnected';

      render(<ContainerTerminalPanel {...createDefaultProps()} />);

      expect(screen.getByTestId('statusbar-connection')).toHaveTextContent(
        'disconnected',
      );
    });

    test('活跃会话的容器名称和 shell 应传递给 TerminalStatusBar', () => {
      const session = createMockSession({
        sessionId: 's1',
        containerId: 'container-abc123',
        containerName: 'web-server',
        shell: '/bin/zsh',
      });
      setMockStoreState({ sessions: [session], activeSessionId: 's1' });

      render(<ContainerTerminalPanel {...createDefaultProps()} />);

      expect(screen.getByTestId('statusbar-container')).toHaveTextContent(
        'web-server',
      );
      expect(screen.getByTestId('statusbar-shell')).toHaveTextContent(
        '/bin/zsh',
      );
    });

    test('无活跃会话时 TerminalStatusBar 不应显示容器名称和 shell', () => {
      setMockStoreState({ sessions: [], activeSessionId: null });

      render(<ContainerTerminalPanel {...createDefaultProps()} />);

      expect(
        screen.queryByTestId('statusbar-container'),
      ).not.toBeInTheDocument();
      expect(screen.queryByTestId('statusbar-shell')).not.toBeInTheDocument();
    });

    test('连接状态变化时应同步更新所有当前容器会话的状态', () => {
      const sessions = [
        createMockSession({
          sessionId: 's1',
          containerId: 'container-abc123',
        }),
        createMockSession({
          sessionId: 's2',
          containerId: 'container-abc123',
        }),
      ];
      setMockStoreState({ sessions, activeSessionId: 's1' });
      mockConnectionState = 'disconnected';

      render(<ContainerTerminalPanel {...createDefaultProps()} />);

      // 应为每个会话调用 updateSessionStatus
      expect(mockUpdateSessionStatus).toHaveBeenCalledWith(
        's1',
        'disconnected',
      );
      expect(mockUpdateSessionStatus).toHaveBeenCalledWith(
        's2',
        'disconnected',
      );
    });
  });

  // --------------------------------------------------------------------------
  // 7. 新建终端会话
  // --------------------------------------------------------------------------
  describe('新建终端会话', () => {
    test('点击新建终端按钮应调用 createSession', async () => {
      render(<ContainerTerminalPanel {...createDefaultProps()} />);

      await act(async () => {
        fireEvent.click(screen.getByTestId('toolbar-new-terminal'));
      });

      expect(mockCreateSession).toHaveBeenCalledWith(
        'container-abc123',
        undefined,
      );
    });
  });

  // --------------------------------------------------------------------------
  // 8. 关闭终端会话
  // --------------------------------------------------------------------------
  describe('关闭终端会话', () => {
    test('点击关闭会话按钮应调用 hubCloseSession', async () => {
      const session = createMockSession({
        sessionId: 's1',
        containerId: 'container-abc123',
      });
      setMockStoreState({ sessions: [session], activeSessionId: 's1' });

      render(<ContainerTerminalPanel {...createDefaultProps()} />);

      await act(async () => {
        fireEvent.click(screen.getByTestId('toolbar-close-s1'));
      });

      expect(mockHubCloseSession).toHaveBeenCalledWith('s1');
    });

    test('hubCloseSession 失败时应回退到 removeSession', async () => {
      mockHubCloseSession.mockRejectedValueOnce(new Error('连接已断开'));
      const session = createMockSession({
        sessionId: 's1',
        containerId: 'container-abc123',
      });
      setMockStoreState({ sessions: [session], activeSessionId: 's1' });

      render(<ContainerTerminalPanel {...createDefaultProps()} />);

      await act(async () => {
        fireEvent.click(screen.getByTestId('toolbar-close-s1'));
      });

      // Hub 关闭失败时应直接从 Store 移除
      expect(mockRemoveSession).toHaveBeenCalledWith('s1');
    });
  });

  // --------------------------------------------------------------------------
  // 9. 手动重连
  // --------------------------------------------------------------------------
  describe('手动重连', () => {
    test('点击重连按钮应先断开再重新连接', async () => {
      mockConnectionState = 'disconnected';

      render(<ContainerTerminalPanel {...createDefaultProps()} />);

      await act(async () => {
        fireEvent.click(screen.getByTestId('statusbar-reconnect'));
      });

      expect(mockDisconnect).toHaveBeenCalled();
      expect(mockConnect).toHaveBeenCalled();
    });
  });

  // --------------------------------------------------------------------------
  // 10. 面板高度样式
  // --------------------------------------------------------------------------
  describe('面板高度', () => {
    test('面板应有默认高度 400px', () => {
      const { container } = render(
        <ContainerTerminalPanel {...createDefaultProps()} />,
      );

      const panel = container.firstChild as HTMLElement;
      expect(panel.style.height).toBe('400px');
    });
  });
});
