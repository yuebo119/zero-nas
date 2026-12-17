/**
 * ffmpeg 提示与安装面板测试：
 * 锁定未安装提示、安装位置选择（项目/系统）、下载进度展示、取消与就绪状态。
 */
import React from 'react';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';

jest.mock('@/hooks/useFfmpeg', () => ({
  useFfmpegStatus: jest.fn(),
  useStartFfmpegDownload: jest.fn(),
  useCancelFfmpegDownload: jest.fn(),
}));

jest.mock('@/stores/authStore', () => ({
  useAuthStore: jest.fn(),
}));

jest.mock('sonner', () => ({
  toast: { success: jest.fn(), error: jest.fn() },
}));

import { useAuthStore } from '@/stores/authStore';
import {
  useCancelFfmpegDownload,
  useFfmpegStatus,
  useStartFfmpegDownload,
} from '@/hooks/useFfmpeg';
import { FfmpegSetupPrompt } from '@/components/media/FfmpegSetupPrompt';
import type { FfmpegStatus } from '@/types/ffmpeg';

const mockedStatus = useFfmpegStatus as jest.Mock;
const mockedStart = useStartFfmpegDownload as jest.Mock;
const mockedCancel = useCancelFfmpegDownload as jest.Mock;
const mockedAuth = useAuthStore as unknown as jest.Mock;

const baseStatus: FfmpegStatus = {
  available: false,
  executablePath: null,
  source: null,
  version: null,
  projectInstallDirectory: 'C:\\Users\\demo\\NexusData\\tools\\ffmpeg',
  systemInstallDirectory: 'C:\\Users\\demo\\AppData\\Local\\NexusNAS\\tools\\ffmpeg',
  recommendedTarget: 'project',
  canAutoInstall: true,
  platformNote: null,
  progress: {
    state: 'idle',
    target: 'project',
    downloadedBytes: 0,
    totalBytes: 0,
    percent: 0,
    message: '',
    error: null,
    installedPath: null,
    version: null,
    startedAt: null,
    completedAt: null,
  },
};

function renderPrompt() {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <FfmpegSetupPrompt />
    </QueryClientProvider>
  );
}

describe('FfmpegSetupPrompt', () => {
  let startMutate: jest.Mock;
  let cancelMutate: jest.Mock;

  beforeEach(() => {
    jest.clearAllMocks();
    startMutate = jest.fn();
    cancelMutate = jest.fn();
    mockedAuth.mockReturnValue({ user: { role: 'admin' } });
    mockedStatus.mockReturnValue({ data: baseStatus, isLoading: false });
    mockedStart.mockReturnValue({ mutate: startMutate, isPending: false });
    mockedCancel.mockReturnValue({ mutate: cancelMutate, isPending: false });
  });

  it('未安装时展示提示与两种安装位置，选择系统目录后发起下载', async () => {
    const user = userEvent.setup();
    renderPrompt();

    expect(screen.getByText('未检测到 ffmpeg')).toBeInTheDocument();
    expect(screen.getByText('项目默认目录（推荐）')).toBeInTheDocument();
    expect(screen.getByText(baseStatus.projectInstallDirectory)).toBeInTheDocument();
    expect(screen.getByText('系统用户目录')).toBeInTheDocument();
    expect(screen.getByText(baseStatus.systemInstallDirectory)).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: /系统用户目录/ }));
    await user.click(screen.getByRole('button', { name: /下载并安装 ffmpeg/ }));

    expect(startMutate).toHaveBeenCalledWith('system', expect.any(Object));
  });

  it('普通用户只提示联系管理员，不显示下载按钮', () => {
    mockedAuth.mockReturnValue({ user: { role: 'user' } });
    renderPrompt();

    expect(screen.getByText('请联系管理员下载并安装 ffmpeg。')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /下载并安装 ffmpeg/ })).not.toBeInTheDocument();
  });

  it('下载中展示进度、字节数与取消按钮', async () => {
    const user = userEvent.setup();
    mockedStatus.mockReturnValue({
      data: {
        ...baseStatus,
        progress: {
          ...baseStatus.progress,
          state: 'downloading',
          downloadedBytes: 42 * 1024 * 1024,
          totalBytes: 100 * 1024 * 1024,
          percent: 42,
          message: '正在下载 ffmpeg 最新版... 5.0 MB/s',
        },
      },
      isLoading: false,
    });
    renderPrompt();

    expect(screen.getByText('正在下载 ffmpeg...')).toBeInTheDocument();
    expect(screen.getByText(/42\.0 MB \/ 100\.0 MB/)).toBeInTheDocument();
    expect(screen.getByText(/42%/)).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: /取消下载/ }));
    expect(cancelMutate).toHaveBeenCalled();
  });

  it('已安装时展示就绪版本', () => {
    mockedStatus.mockReturnValue({
      data: {
        ...baseStatus,
        available: true,
        version: 'ffmpeg version 9.1-essentials_build',
        executablePath: 'C:\\Users\\demo\\NexusData\\tools\\ffmpeg\\ffmpeg.exe',
        source: 'project',
      },
      isLoading: false,
    });
    renderPrompt();

    expect(screen.getByText('ffmpeg 已就绪：ffmpeg version 9.1-essentials_build')).toBeInTheDocument();
    expect(screen.queryByText('未检测到 ffmpeg')).not.toBeInTheDocument();
  });
});
