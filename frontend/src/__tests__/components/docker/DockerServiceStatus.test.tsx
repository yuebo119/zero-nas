/**
 * Docker 服务状态面板测试：
 * 锁定跨平台运行时探测展示（Docker / WSL+wslc）、wslc-only 提示、管理员安装入口与进度/取消。
 */
import React from 'react';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';

jest.mock('@/hooks/useDocker', () => ({
  useDockerServiceInfo: jest.fn(),
  useStartDockerService: jest.fn(),
  useStartRuntimeInstall: jest.fn(),
  useCancelRuntimeInstall: jest.fn(),
}));

jest.mock('@/stores/authStore', () => ({
  useAuthStore: jest.fn(),
}));

jest.mock('sonner', () => ({
  toast: { success: jest.fn(), error: jest.fn(), info: jest.fn() },
}));

import { useAuthStore } from '@/stores/authStore';
import {
  useCancelRuntimeInstall,
  useDockerServiceInfo,
  useStartDockerService,
  useStartRuntimeInstall,
} from '@/hooks/useDocker';
import { DockerServiceStatus } from '@/components/docker/DockerServiceStatus';
import type { DockerServiceInfo } from '@/hooks/useDocker';

const mockedServiceInfo = useDockerServiceInfo as jest.Mock;
const mockedStartService = useStartDockerService as jest.Mock;
const mockedStartInstall = useStartRuntimeInstall as jest.Mock;
const mockedCancelInstall = useCancelRuntimeInstall as jest.Mock;
const mockedAuth = useAuthStore as unknown as jest.Mock;

const baseInfo: DockerServiceInfo = {
  available: false,
  platform: 'windows',
  version: null,
  status: 'stopped',
  runtime: {
    platform: 'windows',
    architecture: 'x64',
    state: 'wslc-only',
    activeRuntime: 'wslc',
    dockerManagerAvailable: false,
    docker: {
      installed: false,
      daemonAvailable: false,
      desktopInstalled: false,
      executablePath: null,
      version: null,
      endpoint: 'npipe://./pipe/docker_engine',
    },
    wslc: {
      platformSupported: true,
      installed: true,
      version: '3.0.5.0',
      executablePath: 'C:\\Program Files\\WSL\\wslc.exe',
      wslInstalled: true,
      wslVersion: '3.0.5.0',
      wslExecutablePath: 'C:\\Windows\\System32\\wsl.exe',
    },
    installOptions: [
      {
        runtime: 'docker',
        displayName: 'Docker Desktop',
        sourceName: 'desktop.docker.com',
        sourceUrl: 'https://desktop.docker.com/win/main/amd64/Docker%20Desktop%20Installer.exe',
        command: 'Docker Desktop Installer.exe install --user --quiet --accept-license --backend=wsl-2',
        autoInstallSupported: true,
        requiresAdmin: false,
      },
    ],
  },
  installProgress: {
    state: 'idle',
    runtime: '',
    downloadedBytes: 0,
    totalBytes: 0,
    percent: 0,
    message: '',
    error: null,
    sourceUrl: null,
    version: null,
    startedAt: null,
    completedAt: null,
  },
};

function renderStatus() {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <DockerServiceStatus />
    </QueryClientProvider>
  );
}

describe('DockerServiceStatus', () => {
  let startServiceMutate: jest.Mock;
  let startInstallMutate: jest.Mock;
  let cancelInstallMutate: jest.Mock;
  let refetch: jest.Mock;

  beforeEach(() => {
    jest.clearAllMocks();
    startServiceMutate = jest.fn();
    startInstallMutate = jest.fn();
    cancelInstallMutate = jest.fn();
    refetch = jest.fn();
    mockedAuth.mockReturnValue({ user: { role: 'admin' } });
    mockedServiceInfo.mockReturnValue({ data: baseInfo, isLoading: false, refetch });
    mockedStartService.mockReturnValue({ mutateAsync: startServiceMutate, isPending: false });
    mockedStartInstall.mockReturnValue({ mutate: startInstallMutate, isPending: false });
    mockedCancelInstall.mockReturnValue({ mutate: cancelInstallMutate, isPending: false });
  });

  it('detects wslc and offers authoritative Docker install option to admin', async () => {
    const user = userEvent.setup();
    renderStatus();

    expect(screen.getByText('检测到 wslc，Docker 管理暂不可用')).toBeInTheDocument();
    expect(screen.getAllByText(/3\.0\.5\.0/).length).toBeGreaterThan(0);
    expect(screen.getByText('Docker Desktop')).toBeInTheDocument();
    expect(screen.getByText(/权威来源：desktop\.docker\.com/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /启动 Docker/ })).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: /从官方源下载安装/ }));
    expect(startInstallMutate).toHaveBeenCalledWith('docker', expect.any(Object));
  });

  it('shows admin-only notice to non-admin users without download button', () => {
    mockedAuth.mockReturnValue({ user: { role: 'user' } });
    renderStatus();

    expect(screen.getByText('请联系管理员安装或启动容器运行时。')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /从官方源下载安装/ })).not.toBeInTheDocument();
  });

  it('shows download progress and cancel action while installing', async () => {
    const user = userEvent.setup();
    mockedServiceInfo.mockReturnValue({
      data: {
        ...baseInfo,
        installProgress: {
          ...baseInfo.installProgress!,
          state: 'downloading',
          runtime: 'docker',
          downloadedBytes: 5 * 1024 * 1024,
          totalBytes: 10 * 1024 * 1024,
          percent: 50,
          message: '正在下载容器运行时...',
        },
      },
      isLoading: false,
      refetch,
    });
    renderStatus();

    expect(screen.getAllByText('正在下载容器运行时...').length).toBeGreaterThan(0);
    expect(screen.getByText(/5\.0 MB \/ 10\.0 MB/)).toBeInTheDocument();
    expect(screen.getByText(/50%/)).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: /取消安装/ }));
    expect(cancelInstallMutate).toHaveBeenCalledWith(undefined, expect.any(Object));
  });

  it('hides the panel when Docker is available', () => {
    mockedServiceInfo.mockReturnValue({
      data: { ...baseInfo, available: true, status: 'running' },
      isLoading: false,
      refetch,
    });
    const { container } = renderStatus();
    expect(container).toBeEmptyDOMElement();
  });
});
