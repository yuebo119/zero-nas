/**
 * TerminalToolbar 组件单元测试
 *
 * 测试内容：
 * 1. 渲染会话标签页列表
 * 2. 活跃会话标签高亮
 * 3. 无会话时显示占位文本
 * 4. 连接状态指示器显示正确颜色和文本
 * 5. 新建终端按钮在断开时禁用
 *
 * Feature: container-terminal
 * **Validates: Requirements 8.3**
 */

import { render, screen, fireEvent } from '@testing-library/react';
import '@testing-library/jest-dom';
import { TerminalToolbar, type TerminalToolbarProps } from '@/components/docker/terminal/TerminalToolbar';
import type { TerminalSessionInfo } from '@/types/terminal';
import type { ConnectionState } from '@/hooks/useTerminalHub';

// ============================================================================
// Mock shadcn/ui 组件
// ============================================================================

// Mock Tooltip 组件（Radix UI Tooltip 需要 TooltipProvider 包裹，在 jsdom 中直接渲染子元素）
jest.mock('@/components/ui/tooltip', () => ({
  Tooltip: ({ children }: { children: React.ReactNode }) => <>{children}</>,
  TooltipTrigger: ({ children, asChild, ...props }: { children: React.ReactNode; asChild?: boolean; [key: string]: unknown }) => {
    if (asChild) return <>{children}</>;
    return <span {...props}>{children}</span>;
  },
  TooltipContent: ({ children }: { children: React.ReactNode }) => <div data-testid="tooltip-content">{children}</div>,
  TooltipProvider: ({ children }: { children: React.ReactNode }) => <>{children}</>,
}));

// Mock DropdownMenu 组件（Radix UI Portal 在 jsdom 中无法正常工作）
jest.mock('@/components/ui/dropdown-menu', () => ({
  DropdownMenu: ({ children }: { children: React.ReactNode }) => <div>{children}</div>,
  DropdownMenuTrigger: ({ children, asChild }: { children: React.ReactNode; asChild?: boolean }) => {
    if (asChild) return <>{children}</>;
    return <button>{children}</button>;
  },
  DropdownMenuContent: ({ children }: { children: React.ReactNode }) => <div data-testid="dropdown-content">{children}</div>,
  DropdownMenuItem: ({ children, onClick, ...props }: { children: React.ReactNode; onClick?: () => void; [key: string]: unknown }) => (
    <button role="menuitem" onClick={onClick} {...props}>{children}</button>
  ),
}));

// ============================================================================
// 测试工具函数
// ============================================================================

/**
 * 创建模拟终端会话数据
 */
function createMockSession(overrides: Partial<TerminalSessionInfo> = {}): TerminalSessionInfo {
  return {
    sessionId: `session-${Math.random().toString(36).substr(2, 6)}`,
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
function createDefaultProps(overrides: Partial<TerminalToolbarProps> = {}): TerminalToolbarProps {
  return {
    sessions: [],
    activeSessionId: null,
    onSessionSelect: jest.fn(),
    onNewTerminal: jest.fn(),
    onCloseSession: jest.fn(),
    connectionState: 'connected',
    ...overrides,
  };
}

// ============================================================================
// 测试套件
// ============================================================================

describe('TerminalToolbar 组件', () => {
  beforeEach(() => {
    jest.clearAllMocks();
  });

  // --------------------------------------------------------------------------
  // 1. 渲染会话标签页列表
  // --------------------------------------------------------------------------
  describe('会话标签页列表渲染', () => {
    test('应正确渲染多个会话标签页', () => {
      const sessions = [
        createMockSession({ sessionId: 's1', containerName: 'nginx-web', shell: '/bin/bash' }),
        createMockSession({ sessionId: 's2', containerName: 'redis-cache', shell: '/bin/sh' }),
        createMockSession({ sessionId: 's3', containerName: 'postgres-db', shell: '/bin/zsh' }),
      ];

      render(<TerminalToolbar {...createDefaultProps({ sessions, activeSessionId: 's1' })} />);

      // 验证每个会话的容器名称都显示
      expect(screen.getByText('nginx-web')).toBeInTheDocument();
      expect(screen.getByText('redis-cache')).toBeInTheDocument();
      expect(screen.getByText('postgres-db')).toBeInTheDocument();
    });

    test('应显示 Shell 类型简称', () => {
      const sessions = [
        createMockSession({ sessionId: 's1', shell: '/bin/bash' }),
        createMockSession({ sessionId: 's2', shell: '/bin/sh' }),
      ];

      render(<TerminalToolbar {...createDefaultProps({ sessions, activeSessionId: 's1' })} />);

      // Shell 名称从路径中提取最后一段
      expect(screen.getByText('(bash)')).toBeInTheDocument();
      expect(screen.getByText('(sh)')).toBeInTheDocument();
    });

    test('每个标签页应有关闭按钮', () => {
      const sessions = [
        createMockSession({ sessionId: 's1', containerName: 'nginx-web' }),
      ];

      render(<TerminalToolbar {...createDefaultProps({ sessions, activeSessionId: 's1' })} />);

      const closeButton = screen.getByLabelText('关闭终端会话 nginx-web');
      expect(closeButton).toBeInTheDocument();
    });
  });

  // --------------------------------------------------------------------------
  // 2. 活跃会话标签高亮
  // --------------------------------------------------------------------------
  describe('活跃会话标签高亮', () => {
    test('活跃会话标签应有高亮样式', () => {
      const sessions = [
        createMockSession({ sessionId: 's1', containerName: 'active-container' }),
        createMockSession({ sessionId: 's2', containerName: 'inactive-container' }),
      ];

      render(<TerminalToolbar {...createDefaultProps({ sessions, activeSessionId: 's1' })} />);

      // 活跃标签应包含 bg-accent 样式
      const activeTab = screen.getByText('active-container').closest('button');
      expect(activeTab).toHaveClass('bg-accent');

      // 非活跃标签不应包含 bg-accent 样式
      const inactiveTab = screen.getByText('inactive-container').closest('button');
      expect(inactiveTab).not.toHaveClass('bg-accent');
    });

    test('点击标签页应触发 onSessionSelect 回调', () => {
      const onSessionSelect = jest.fn();
      const sessions = [
        createMockSession({ sessionId: 's1', containerName: 'container-a' }),
        createMockSession({ sessionId: 's2', containerName: 'container-b' }),
      ];

      render(
        <TerminalToolbar
          {...createDefaultProps({ sessions, activeSessionId: 's1', onSessionSelect })}
        />,
      );

      // 点击非活跃标签
      const tabB = screen.getByText('container-b').closest('button')!;
      fireEvent.click(tabB);

      expect(onSessionSelect).toHaveBeenCalledWith('s2');
    });
  });

  // --------------------------------------------------------------------------
  // 3. 无会话时显示占位文本
  // --------------------------------------------------------------------------
  describe('空会话状态', () => {
    test('无会话时应显示"暂无终端会话"占位文本', () => {
      render(<TerminalToolbar {...createDefaultProps({ sessions: [] })} />);

      expect(screen.getByText('暂无终端会话')).toBeInTheDocument();
    });

    test('有会话时不应显示占位文本', () => {
      const sessions = [createMockSession({ sessionId: 's1' })];

      render(<TerminalToolbar {...createDefaultProps({ sessions, activeSessionId: 's1' })} />);

      expect(screen.queryByText('暂无终端会话')).not.toBeInTheDocument();
    });
  });

  // --------------------------------------------------------------------------
  // 4. 连接状态指示器
  // --------------------------------------------------------------------------
  describe('连接状态指示器', () => {
    const stateTests: Array<{
      state: ConnectionState;
      expectedLabel: string;
      expectedColor: string;
    }> = [
      { state: 'connected', expectedLabel: '已连接', expectedColor: 'bg-green-500' },
      { state: 'connecting', expectedLabel: '连接中', expectedColor: 'bg-yellow-500' },
      { state: 'reconnecting', expectedLabel: '重连中', expectedColor: 'bg-yellow-500' },
      { state: 'disconnected', expectedLabel: '已断开', expectedColor: 'bg-red-500' },
    ];

    test.each(stateTests)(
      '连接状态为 $state 时应显示 "$expectedLabel" 和对应颜色',
      ({ state, expectedLabel, expectedColor }) => {
        render(<TerminalToolbar {...createDefaultProps({ connectionState: state })} />);

        // 验证状态文本
        expect(screen.getByText(expectedLabel)).toBeInTheDocument();

        // 验证状态圆点颜色
        const indicator = screen.getByText(expectedLabel).previousElementSibling;
        expect(indicator).toHaveClass(expectedColor);
      },
    );

    test('连接中和重连中状态应有脉冲动画', () => {
      const { rerender } = render(
        <TerminalToolbar {...createDefaultProps({ connectionState: 'connecting' })} />,
      );

      let indicator = screen.getByText('连接中').previousElementSibling;
      expect(indicator).toHaveClass('animate-pulse');

      rerender(
        <TerminalToolbar {...createDefaultProps({ connectionState: 'reconnecting' })} />,
      );

      indicator = screen.getByText('重连中').previousElementSibling;
      expect(indicator).toHaveClass('animate-pulse');
    });

    test('已连接和已断开状态不应有脉冲动画', () => {
      const { rerender } = render(
        <TerminalToolbar {...createDefaultProps({ connectionState: 'connected' })} />,
      );

      let indicator = screen.getByText('已连接').previousElementSibling;
      expect(indicator).not.toHaveClass('animate-pulse');

      rerender(
        <TerminalToolbar {...createDefaultProps({ connectionState: 'disconnected' })} />,
      );

      indicator = screen.getByText('已断开').previousElementSibling;
      expect(indicator).not.toHaveClass('animate-pulse');
    });
  });

  // --------------------------------------------------------------------------
  // 5. 新建终端按钮
  // --------------------------------------------------------------------------
  describe('新建终端按钮', () => {
    test('已连接时新建按钮应可用', () => {
      render(<TerminalToolbar {...createDefaultProps({ connectionState: 'connected' })} />);

      const newButton = screen.getByRole('button', { name: /新建/ });
      expect(newButton).not.toBeDisabled();
    });

    test('断开时新建按钮应禁用', () => {
      render(<TerminalToolbar {...createDefaultProps({ connectionState: 'disconnected' })} />);

      const newButton = screen.getByRole('button', { name: /新建/ });
      expect(newButton).toBeDisabled();
    });

    test('连接中时新建按钮应禁用', () => {
      render(<TerminalToolbar {...createDefaultProps({ connectionState: 'connecting' })} />);

      const newButton = screen.getByRole('button', { name: /新建/ });
      expect(newButton).toBeDisabled();
    });

    test('重连中时新建按钮应禁用', () => {
      render(<TerminalToolbar {...createDefaultProps({ connectionState: 'reconnecting' })} />);

      const newButton = screen.getByRole('button', { name: /新建/ });
      expect(newButton).toBeDisabled();
    });

    test('下拉菜单应包含自动检测和三种 Shell 选项', () => {
      render(<TerminalToolbar {...createDefaultProps({ connectionState: 'connected' })} />);

      // 下拉菜单内容（已 mock 为直接渲染）
      expect(screen.getByText('自动检测')).toBeInTheDocument();
      expect(screen.getByText('Bash')).toBeInTheDocument();
      expect(screen.getByText('Shell')).toBeInTheDocument();
      expect(screen.getByText('Zsh')).toBeInTheDocument();
    });

    test('点击自动检测应调用 onNewTerminal 且不传 shell 参数', () => {
      const onNewTerminal = jest.fn();
      render(
        <TerminalToolbar {...createDefaultProps({ connectionState: 'connected', onNewTerminal })} />,
      );

      fireEvent.click(screen.getByText('自动检测'));
      expect(onNewTerminal).toHaveBeenCalledWith();
    });

    test('点击指定 Shell 应调用 onNewTerminal 并传入对应 shell 路径', () => {
      const onNewTerminal = jest.fn();
      render(
        <TerminalToolbar {...createDefaultProps({ connectionState: 'connected', onNewTerminal })} />,
      );

      fireEvent.click(screen.getByText('Bash'));
      expect(onNewTerminal).toHaveBeenCalledWith('/bin/bash');

      fireEvent.click(screen.getByText('Shell'));
      expect(onNewTerminal).toHaveBeenCalledWith('/bin/sh');

      fireEvent.click(screen.getByText('Zsh'));
      expect(onNewTerminal).toHaveBeenCalledWith('/bin/zsh');
    });
  });

  // --------------------------------------------------------------------------
  // 关闭会话交互
  // --------------------------------------------------------------------------
  describe('关闭会话交互', () => {
    test('点击关闭按钮应调用 onCloseSession 并传入正确的 sessionId', () => {
      const onCloseSession = jest.fn();
      const sessions = [
        createMockSession({ sessionId: 's1', containerName: 'test-container' }),
      ];

      render(
        <TerminalToolbar
          {...createDefaultProps({ sessions, activeSessionId: 's1', onCloseSession })}
        />,
      );

      const closeButton = screen.getByLabelText('关闭终端会话 test-container');
      fireEvent.click(closeButton);

      expect(onCloseSession).toHaveBeenCalledWith('s1');
    });

    test('点击关闭按钮不应触发标签页选择（事件冒泡阻止）', () => {
      const onSessionSelect = jest.fn();
      const onCloseSession = jest.fn();
      const sessions = [
        createMockSession({ sessionId: 's1', containerName: 'test-container' }),
      ];

      render(
        <TerminalToolbar
          {...createDefaultProps({
            sessions,
            activeSessionId: 's1',
            onSessionSelect,
            onCloseSession,
          })}
        />,
      );

      const closeButton = screen.getByLabelText('关闭终端会话 test-container');
      fireEvent.click(closeButton);

      // 关闭回调应被调用
      expect(onCloseSession).toHaveBeenCalledWith('s1');
      // 选择回调不应被调用（事件冒泡已阻止）
      expect(onSessionSelect).not.toHaveBeenCalled();
    });
  });
});
