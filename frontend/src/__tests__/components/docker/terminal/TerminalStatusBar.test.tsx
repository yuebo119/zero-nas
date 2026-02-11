/**
 * TerminalStatusBar 组件单元测试
 *
 * 测试内容：
 * 1. 连接状态显示（已连接/连接中/重连中/已断开）
 * 2. 容器名称和 Shell 类型显示
 * 3. 断开时显示重连按钮
 * 4. 连接时不显示重连按钮
 * 5. 空闲警告倒计时显示
 * 6. 无空闲警告时不显示警告区域
 *
 * Feature: container-terminal
 * **Validates: Requirements 5.2, 5.7, 8.3, 9.2**
 */

import { render, screen, fireEvent } from '@testing-library/react';
import '@testing-library/jest-dom';
import { TerminalStatusBar, type TerminalStatusBarProps } from '@/components/docker/terminal/TerminalStatusBar';
import type { ConnectionState } from '@/hooks/useTerminalHub';

// ============================================================================
// 测试工具函数
// ============================================================================

/**
 * 创建默认 props
 */
function createDefaultProps(overrides: Partial<TerminalStatusBarProps> = {}): TerminalStatusBarProps {
  return {
    connectionState: 'connected',
    ...overrides,
  };
}

// ============================================================================
// 测试套件
// ============================================================================

describe('TerminalStatusBar 组件', () => {
  beforeEach(() => {
    jest.clearAllMocks();
  });

  // --------------------------------------------------------------------------
  // 1. 连接状态显示
  // --------------------------------------------------------------------------
  describe('连接状态显示', () => {
    const stateTests: Array<{
      state: ConnectionState;
      expectedText: string;
    }> = [
      { state: 'connected', expectedText: '已连接' },
      { state: 'connecting', expectedText: '连接中...' },
      { state: 'reconnecting', expectedText: '重连中...' },
      { state: 'disconnected', expectedText: '已断开' },
    ];

    test.each(stateTests)(
      '连接状态为 $state 时应显示 "$expectedText"',
      ({ state, expectedText }) => {
        render(<TerminalStatusBar {...createDefaultProps({ connectionState: state })} />);

        expect(screen.getByText(expectedText)).toBeInTheDocument();
      },
    );

    test('已连接状态文本应为绿色', () => {
      render(<TerminalStatusBar {...createDefaultProps({ connectionState: 'connected' })} />);

      const statusText = screen.getByText('已连接');
      expect(statusText).toHaveClass('text-green-500');
    });

    test('连接中状态文本应为黄色', () => {
      render(<TerminalStatusBar {...createDefaultProps({ connectionState: 'connecting' })} />);

      const statusText = screen.getByText('连接中...');
      expect(statusText).toHaveClass('text-yellow-500');
    });

    test('重连中状态文本应为黄色', () => {
      render(<TerminalStatusBar {...createDefaultProps({ connectionState: 'reconnecting' })} />);

      const statusText = screen.getByText('重连中...');
      expect(statusText).toHaveClass('text-yellow-500');
    });

    test('已断开状态文本应为红色', () => {
      render(<TerminalStatusBar {...createDefaultProps({ connectionState: 'disconnected' })} />);

      const statusText = screen.getByText('已断开');
      expect(statusText).toHaveClass('text-red-500');
    });
  });

  // --------------------------------------------------------------------------
  // 2. 容器名称和 Shell 类型显示
  // --------------------------------------------------------------------------
  describe('容器名称和 Shell 类型显示', () => {
    test('应显示容器名称', () => {
      render(
        <TerminalStatusBar
          {...createDefaultProps({ containerName: 'my-nginx-container' })}
        />,
      );

      expect(screen.getByText('my-nginx-container')).toBeInTheDocument();
      expect(screen.getByText('容器：')).toBeInTheDocument();
    });

    test('应显示 Shell 类型简称', () => {
      render(
        <TerminalStatusBar
          {...createDefaultProps({ shell: '/bin/bash' })}
        />,
      );

      // Shell 名称从路径中提取最后一段
      expect(screen.getByText('bash')).toBeInTheDocument();
      expect(screen.getByText('Shell：')).toBeInTheDocument();
    });

    test('未提供容器名称时不应显示容器信息', () => {
      render(<TerminalStatusBar {...createDefaultProps()} />);

      expect(screen.queryByText('容器：')).not.toBeInTheDocument();
    });

    test('未提供 Shell 时不应显示 Shell 信息', () => {
      render(<TerminalStatusBar {...createDefaultProps()} />);

      expect(screen.queryByText('Shell：')).not.toBeInTheDocument();
    });

    test('同时显示容器名称和 Shell 类型', () => {
      render(
        <TerminalStatusBar
          {...createDefaultProps({
            containerName: 'redis-server',
            shell: '/bin/sh',
          })}
        />,
      );

      expect(screen.getByText('redis-server')).toBeInTheDocument();
      expect(screen.getByText('sh')).toBeInTheDocument();
    });
  });

  // --------------------------------------------------------------------------
  // 3. 断开时显示重连按钮
  // --------------------------------------------------------------------------
  describe('重连按钮 - 断开状态', () => {
    test('断开且提供 onReconnect 时应显示重连按钮', () => {
      const onReconnect = jest.fn();

      render(
        <TerminalStatusBar
          {...createDefaultProps({
            connectionState: 'disconnected',
            onReconnect,
          })}
        />,
      );

      const reconnectButton = screen.getByRole('button', { name: /重新连接/ });
      expect(reconnectButton).toBeInTheDocument();
    });

    test('点击重连按钮应调用 onReconnect 回调', () => {
      const onReconnect = jest.fn();

      render(
        <TerminalStatusBar
          {...createDefaultProps({
            connectionState: 'disconnected',
            onReconnect,
          })}
        />,
      );

      const reconnectButton = screen.getByRole('button', { name: /重新连接/ });
      fireEvent.click(reconnectButton);

      expect(onReconnect).toHaveBeenCalledTimes(1);
    });

    test('断开但未提供 onReconnect 时不应显示重连按钮', () => {
      render(
        <TerminalStatusBar
          {...createDefaultProps({ connectionState: 'disconnected' })}
        />,
      );

      expect(screen.queryByRole('button', { name: /重新连接/ })).not.toBeInTheDocument();
    });
  });

  // --------------------------------------------------------------------------
  // 4. 连接时不显示重连按钮
  // --------------------------------------------------------------------------
  describe('重连按钮 - 非断开状态', () => {
    const nonDisconnectedStates: ConnectionState[] = ['connected', 'connecting', 'reconnecting'];

    test.each(nonDisconnectedStates)(
      '连接状态为 %s 时不应显示重连按钮',
      (state) => {
        const onReconnect = jest.fn();

        render(
          <TerminalStatusBar
            {...createDefaultProps({
              connectionState: state,
              onReconnect,
            })}
          />,
        );

        expect(screen.queryByRole('button', { name: /重新连接/ })).not.toBeInTheDocument();
      },
    );
  });

  // --------------------------------------------------------------------------
  // 5. 空闲警告倒计时显示
  // --------------------------------------------------------------------------
  describe('空闲警告倒计时', () => {
    test('有空闲警告时应显示倒计时', () => {
      render(
        <TerminalStatusBar
          {...createDefaultProps({ idleWarningSeconds: 270 })}
        />,
      );

      // 270 秒 = 4 分 30 秒 → "4:30"
      expect(screen.getByText(/4:30/)).toBeInTheDocument();
      expect(screen.getByText(/空闲超时警告/)).toBeInTheDocument();
    });

    test('倒计时格式化应正确处理整分钟', () => {
      render(
        <TerminalStatusBar
          {...createDefaultProps({ idleWarningSeconds: 120 })}
        />,
      );

      // 120 秒 = 2 分 0 秒 → "2:00"
      expect(screen.getByText(/2:00/)).toBeInTheDocument();
    });

    test('倒计时格式化应正确处理不足一分钟', () => {
      render(
        <TerminalStatusBar
          {...createDefaultProps({ idleWarningSeconds: 45 })}
        />,
      );

      // 45 秒 = 0 分 45 秒 → "0:45"
      expect(screen.getByText(/0:45/)).toBeInTheDocument();
    });

    test('倒计时格式化应正确补零个位秒数', () => {
      render(
        <TerminalStatusBar
          {...createDefaultProps({ idleWarningSeconds: 65 })}
        />,
      );

      // 65 秒 = 1 分 5 秒 → "1:05"
      expect(screen.getByText(/1:05/)).toBeInTheDocument();
    });

    test('应显示"后自动关闭"提示文本', () => {
      render(
        <TerminalStatusBar
          {...createDefaultProps({ idleWarningSeconds: 60 })}
        />,
      );

      expect(screen.getByText(/后自动关闭/)).toBeInTheDocument();
    });
  });

  // --------------------------------------------------------------------------
  // 6. 无空闲警告时不显示警告区域
  // --------------------------------------------------------------------------
  describe('无空闲警告', () => {
    test('idleWarningSeconds 为 null 时不应显示警告', () => {
      render(
        <TerminalStatusBar
          {...createDefaultProps({ idleWarningSeconds: null })}
        />,
      );

      expect(screen.queryByText(/空闲超时警告/)).not.toBeInTheDocument();
    });

    test('idleWarningSeconds 为 undefined 时不应显示警告', () => {
      render(<TerminalStatusBar {...createDefaultProps()} />);

      expect(screen.queryByText(/空闲超时警告/)).not.toBeInTheDocument();
    });

    test('idleWarningSeconds 为 0 时不应显示警告', () => {
      render(
        <TerminalStatusBar
          {...createDefaultProps({ idleWarningSeconds: 0 })}
        />,
      );

      expect(screen.queryByText(/空闲超时警告/)).not.toBeInTheDocument();
    });
  });

  // --------------------------------------------------------------------------
  // 综合场景
  // --------------------------------------------------------------------------
  describe('综合场景', () => {
    test('断开状态下同时显示重连按钮和空闲警告', () => {
      const onReconnect = jest.fn();

      render(
        <TerminalStatusBar
          {...createDefaultProps({
            connectionState: 'disconnected',
            containerName: 'my-app',
            shell: '/bin/bash',
            onReconnect,
            idleWarningSeconds: 180,
          })}
        />,
      );

      // 验证所有元素都正确渲染
      expect(screen.getByText('已断开')).toBeInTheDocument();
      expect(screen.getByText('my-app')).toBeInTheDocument();
      expect(screen.getByText('bash')).toBeInTheDocument();
      expect(screen.getByRole('button', { name: /重新连接/ })).toBeInTheDocument();
      expect(screen.getByText(/3:00/)).toBeInTheDocument();
    });

    test('已连接状态下只显示状态和容器信息，无重连按钮和警告', () => {
      render(
        <TerminalStatusBar
          {...createDefaultProps({
            connectionState: 'connected',
            containerName: 'web-server',
            shell: '/bin/zsh',
            onReconnect: jest.fn(),
          })}
        />,
      );

      expect(screen.getByText('已连接')).toBeInTheDocument();
      expect(screen.getByText('web-server')).toBeInTheDocument();
      expect(screen.getByText('zsh')).toBeInTheDocument();
      expect(screen.queryByRole('button', { name: /重新连接/ })).not.toBeInTheDocument();
      expect(screen.queryByText(/空闲超时警告/)).not.toBeInTheDocument();
    });
  });
});
