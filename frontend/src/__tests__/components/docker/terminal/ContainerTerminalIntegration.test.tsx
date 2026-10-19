/**
 * ContainerDetailPanel 终端集成测试
 *
 * 测试内容：
 * 1. 容器运行中（state='running'）时应显示终端按钮
 * 2. 容器停止（state='exited'）时不应显示终端按钮
 * 3. 容器暂停（state='paused'）时不应显示终端按钮
 * 4. 点击终端按钮后应渲染 ContainerTerminalPanel（isOpen=true）
 * 5. 初始状态下 ContainerTerminalPanel 的 isOpen 应为 false
 *
 * Feature: container-terminal
 * **Validates: Requirements 8.4**
 */

import { render, screen, fireEvent } from '@testing-library/react';
import '@testing-library/jest-dom';
import { ContainerDetailPanel } from '@/components/docker/ContainerDetailPanel';
import type { ContainerDetail } from '@/types/docker';

// ============================================================================
// Mock 依赖
// ============================================================================

// ---- 模拟 next-intl ----
jest.mock('next-intl', () => ({
  useTranslations: () => (key: string) => {
    // 返回翻译键本身作为文本，便于断言
    const translations: Record<string, string> = {
      'actions.terminal': '终端',
      'actions.expand': '展开',
      'actions.collapse': '收起',
      'detail.loadFailed': '加载失败',
      'detail.config': '配置',
      'detail.hostname': '主机名',
      'detail.user': '用户',
      'detail.workingDir': '工作目录',
      'detail.networkMode': '网络模式',
      'detail.command': '命令',
      'detail.entrypoint': '入口点',
      'detail.resources': '资源',
      'detail.memoryLimit': '内存限制',
      'detail.memorySwap': '交换内存',
      'detail.cpuQuota': 'CPU 配额',
      'detail.cpuShares': 'CPU 份额',
      'detail.restartPolicy': '重启策略',
      'detail.unlimited': '无限制',
      'detail.default': '默认',
      'detail.network': '网络',
      'detail.noNetwork': '无网络',
      'detail.portMapping': '端口映射',
      'detail.ipAddress': 'IP 地址',
      'detail.gateway': '网关',
      'detail.macAddress': 'MAC 地址',
      'detail.subnetPrefix': '子网前缀',
      'detail.storage': '存储',
      'detail.noStorage': '无存储',
      'detail.readWrite': '读写',
      'detail.readOnly': '只读',
      'detail.envVars': '环境变量',
    };
    return translations[key] ?? key;
  },
}));

// ---- 模拟 useContainerDetail Hook ----
let mockContainerDetail: ContainerDetail | undefined;
let mockIsLoading = false;
let mockError: Error | null = null;

jest.mock('@/hooks/useDocker', () => ({
  useContainerDetail: () => ({
    data: mockContainerDetail,
    isLoading: mockIsLoading,
    error: mockError,
  }),
  useContainerStats: () => ({
    data: null,
  }),
}));

// ---- 模拟 ContainerTerminalPanel（避免深层依赖） ----
let capturedTerminalPanelProps: {
  containerId: string;
  containerName: string;
  isOpen: boolean;
  onClose: () => void;
} | null = null;

jest.mock('@/components/docker/terminal/ContainerTerminalPanel', () => ({
  ContainerTerminalPanel: jest.fn().mockImplementation(
    (props: {
      containerId: string;
      containerName: string;
      isOpen: boolean;
      onClose: () => void;
    }) => {
      // 捕获 props 以便断言
      capturedTerminalPanelProps = props;
      if (!props.isOpen) return null;
      return (
        <div data-testid="container-terminal-panel">
          <span data-testid="terminal-panel-container-id">{props.containerId}</span>
          <span data-testid="terminal-panel-container-name">{props.containerName}</span>
          <span data-testid="terminal-panel-is-open">{String(props.isOpen)}</span>
        </div>
      );
    },
  ),
}));

// ============================================================================
// 测试工具函数
// ============================================================================

/**
 * 创建模拟容器详情数据
 * @param stateOverride - 容器状态覆盖值
 * @param overrides - 其他字段覆盖
 */
function createMockContainerDetail(
  stateOverride: string = 'running',
  overrides: Partial<ContainerDetail> = {},
): ContainerDetail {
  return {
    id: 'container-test-123',
    name: 'test-nginx',
    image: 'nginx:latest',
    imageId: 'sha256:abc123',
    status: stateOverride === 'running' ? 'Up 2 hours' : 'Exited (0) 1 hour ago',
    state: stateOverride,
    created: '2025-01-01T00:00:00Z',
    ports: [],
    resourceUsage: null,
    config: {
      hostname: 'test-host',
      user: '',
      workingDir: '/app',
      entrypoint: [],
      cmd: ['nginx', '-g', 'daemon off;'],
      env: ['PATH=/usr/local/sbin:/usr/local/bin'],
    },
    networkSettings: {
      networks: {},
      ports: {},
    },
    mounts: [],
    hostConfig: {
      memory: 0,
      memorySwap: 0,
      cpuShares: 0,
      nanoCpus: 0,
      restartPolicy: { name: 'no', maximumRetryCount: 0 },
      binds: [],
      networkMode: 'bridge',
    },
    ...overrides,
  };
}

// ============================================================================
// 测试套件
// ============================================================================

describe('ContainerDetailPanel 终端集成测试', () => {
  beforeEach(() => {
    jest.clearAllMocks();
    mockContainerDetail = undefined;
    mockIsLoading = false;
    mockError = null;
    capturedTerminalPanelProps = null;
  });

  // --------------------------------------------------------------------------
  // 1. 容器运行中时应显示终端按钮
  // --------------------------------------------------------------------------
  describe('终端按钮可见性', () => {
    test('容器运行中（state="running"）时应显示终端按钮', () => {
      mockContainerDetail = createMockContainerDetail('running');

      render(
        <ContainerDetailPanel
          containerId="container-test-123"
          isExpanded={true}
          onToggle={jest.fn()}
        />,
      );

      // 终端按钮应存在且包含"终端"文本
      const terminalButton = screen.getByRole('button', { name: /终端/ });
      expect(terminalButton).toBeInTheDocument();
      expect(terminalButton).toBeEnabled();
    });

    test('容器停止（state="exited"）时不应显示终端按钮', () => {
      mockContainerDetail = createMockContainerDetail('exited');

      render(
        <ContainerDetailPanel
          containerId="container-test-123"
          isExpanded={true}
          onToggle={jest.fn()}
        />,
      );

      // 终端按钮不应存在
      const terminalButton = screen.queryByRole('button', { name: /终端/ });
      expect(terminalButton).not.toBeInTheDocument();
    });

    test('容器暂停（state="paused"）时不应显示终端按钮', () => {
      mockContainerDetail = createMockContainerDetail('paused');

      render(
        <ContainerDetailPanel
          containerId="container-test-123"
          isExpanded={true}
          onToggle={jest.fn()}
        />,
      );

      // 终端按钮不应存在
      const terminalButton = screen.queryByRole('button', { name: /终端/ });
      expect(terminalButton).not.toBeInTheDocument();
    });

    test('容器创建中（state="created"）时不应显示终端按钮', () => {
      mockContainerDetail = createMockContainerDetail('created');

      render(
        <ContainerDetailPanel
          containerId="container-test-123"
          isExpanded={true}
          onToggle={jest.fn()}
        />,
      );

      const terminalButton = screen.queryByRole('button', { name: /终端/ });
      expect(terminalButton).not.toBeInTheDocument();
    });
  });

  // --------------------------------------------------------------------------
  // 2. 初始状态下 ContainerTerminalPanel 的 isOpen 应为 false
  // --------------------------------------------------------------------------
  describe('终端面板初始状态', () => {
    test('初始渲染时 ContainerTerminalPanel 的 isOpen 应为 false', () => {
      mockContainerDetail = createMockContainerDetail('running');

      render(
        <ContainerDetailPanel
          containerId="container-test-123"
          isExpanded={true}
          onToggle={jest.fn()}
        />,
      );

      // ContainerTerminalPanel 被渲染但 isOpen 为 false
      expect(capturedTerminalPanelProps).not.toBeNull();
      expect(capturedTerminalPanelProps!.isOpen).toBe(false);

      // 由于 isOpen=false，mock 返回 null，面板内容不应可见
      expect(screen.queryByTestId('container-terminal-panel')).not.toBeInTheDocument();
    });

    test('初始渲染时终端按钮应处于可点击状态（未禁用）', () => {
      mockContainerDetail = createMockContainerDetail('running');

      render(
        <ContainerDetailPanel
          containerId="container-test-123"
          isExpanded={true}
          onToggle={jest.fn()}
        />,
      );

      const terminalButton = screen.getByRole('button', { name: /终端/ });
      expect(terminalButton).not.toBeDisabled();
    });
  });

  // --------------------------------------------------------------------------
  // 3. 点击终端按钮后面板展开
  // --------------------------------------------------------------------------
  describe('点击终端按钮后面板展开', () => {
    test('点击终端按钮后 ContainerTerminalPanel 的 isOpen 应变为 true', () => {
      mockContainerDetail = createMockContainerDetail('running');

      render(
        <ContainerDetailPanel
          containerId="container-test-123"
          isExpanded={true}
          onToggle={jest.fn()}
        />,
      );

      // 点击终端按钮
      const terminalButton = screen.getByRole('button', { name: /终端/ });
      fireEvent.click(terminalButton);

      // 面板应展开
      expect(capturedTerminalPanelProps).not.toBeNull();
      expect(capturedTerminalPanelProps!.isOpen).toBe(true);

      // 面板内容应可见
      expect(screen.getByTestId('container-terminal-panel')).toBeInTheDocument();
    });

    test('点击终端按钮后应传递正确的 containerId 和 containerName', () => {
      mockContainerDetail = createMockContainerDetail('running', {
        id: 'my-container-id',
        name: 'my-web-server',
      });

      render(
        <ContainerDetailPanel
          containerId="my-container-id"
          isExpanded={true}
          onToggle={jest.fn()}
        />,
      );

      // 点击终端按钮
      const terminalButton = screen.getByRole('button', { name: /终端/ });
      fireEvent.click(terminalButton);

      // 验证传递给 ContainerTerminalPanel 的 props
      expect(capturedTerminalPanelProps!.containerId).toBe('my-container-id');
      expect(capturedTerminalPanelProps!.containerName).toBe('my-web-server');
    });

    test('点击终端按钮后按钮应变为禁用状态', () => {
      mockContainerDetail = createMockContainerDetail('running');

      render(
        <ContainerDetailPanel
          containerId="container-test-123"
          isExpanded={true}
          onToggle={jest.fn()}
        />,
      );

      const terminalButton = screen.getByRole('button', { name: /终端/ });

      // 点击前应可用
      expect(terminalButton).not.toBeDisabled();

      // 点击
      fireEvent.click(terminalButton);

      // 点击后应禁用（因为终端已打开）
      expect(terminalButton).toBeDisabled();
    });
  });

  // --------------------------------------------------------------------------
  // 4. 面板未展开时不显示终端按钮
  // --------------------------------------------------------------------------
  describe('面板折叠状态', () => {
    test('isExpanded 为 false 时不应显示终端按钮', () => {
      mockContainerDetail = createMockContainerDetail('running');

      render(
        <ContainerDetailPanel
          containerId="container-test-123"
          isExpanded={false}
          onToggle={jest.fn()}
        />,
      );

      // 面板折叠时只显示展开按钮，不显示终端按钮
      const terminalButton = screen.queryByRole('button', { name: /终端/ });
      expect(terminalButton).not.toBeInTheDocument();
    });
  });

  // --------------------------------------------------------------------------
  // 5. 非运行状态不渲染 ContainerTerminalPanel
  // --------------------------------------------------------------------------
  describe('非运行状态不渲染终端面板', () => {
    test('容器停止时不应渲染 ContainerTerminalPanel', () => {
      mockContainerDetail = createMockContainerDetail('exited');

      render(
        <ContainerDetailPanel
          containerId="container-test-123"
          isExpanded={true}
          onToggle={jest.fn()}
        />,
      );

      // ContainerTerminalPanel 不应被渲染
      expect(screen.queryByTestId('container-terminal-panel')).not.toBeInTheDocument();
      // capturedTerminalPanelProps 应为 null（组件未被调用）
      expect(capturedTerminalPanelProps).toBeNull();
    });

    test('容器暂停时不应渲染 ContainerTerminalPanel', () => {
      mockContainerDetail = createMockContainerDetail('paused');

      render(
        <ContainerDetailPanel
          containerId="container-test-123"
          isExpanded={true}
          onToggle={jest.fn()}
        />,
      );

      expect(screen.queryByTestId('container-terminal-panel')).not.toBeInTheDocument();
      expect(capturedTerminalPanelProps).toBeNull();
    });
  });

  // --------------------------------------------------------------------------
  // 6. 加载和错误状态
  // --------------------------------------------------------------------------
  describe('加载和错误状态', () => {
    test('数据加载中时不应显示终端按钮', () => {
      mockIsLoading = true;
      mockContainerDetail = undefined;

      render(
        <ContainerDetailPanel
          containerId="container-test-123"
          isExpanded={true}
          onToggle={jest.fn()}
        />,
      );

      const terminalButton = screen.queryByRole('button', { name: /终端/ });
      expect(terminalButton).not.toBeInTheDocument();
    });

    test('加载出错时不应显示终端按钮', () => {
      mockError = new Error('加载失败');
      mockContainerDetail = undefined;

      render(
        <ContainerDetailPanel
          containerId="container-test-123"
          isExpanded={true}
          onToggle={jest.fn()}
        />,
      );

      const terminalButton = screen.queryByRole('button', { name: /终端/ });
      expect(terminalButton).not.toBeInTheDocument();
    });
  });
});
