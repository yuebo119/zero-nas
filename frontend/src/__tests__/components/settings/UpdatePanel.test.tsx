/**
 * 系统更新面板测试：
 * 锁定版本状态展示、发布说明、下载进度/完成/失败、升级步骤与脚本下载。
 */
import React from 'react';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { toast } from 'sonner';

jest.mock('@/hooks/useUpdate', () => ({
  useUpdateStatus: jest.fn(),
  useCheckUpdate: jest.fn(),
  useStartUpdateDownload: jest.fn(),
  useCancelUpdateDownload: jest.fn(),
  useUpgradeScript: jest.fn(),
}));

jest.mock('@/stores/authStore', () => ({
  useAuthStore: jest.fn(),
}));

jest.mock('sonner', () => ({
  toast: { success: jest.fn(), error: jest.fn() },
}));

import { useAuthStore } from '@/stores/authStore';
import {
  useCancelUpdateDownload,
  useCheckUpdate,
  useStartUpdateDownload,
  useUpdateStatus,
  useUpgradeScript,
} from '@/hooks/useUpdate';
import { UpdatePanel } from '@/components/settings/UpdatePanel';
import type { UpdateRelease, UpdateStatus } from '@/types/update';

const mockedStatus = useUpdateStatus as jest.Mock;
const mockedCheck = useCheckUpdate as jest.Mock;
const mockedStart = useStartUpdateDownload as jest.Mock;
const mockedCancel = useCancelUpdateDownload as jest.Mock;
const mockedScript = useUpgradeScript as jest.Mock;
const mockedAuth = useAuthStore as unknown as jest.Mock;

const release: UpdateRelease = {
  version: '0.2.0',
  tagName: 'v0.2.0',
  name: 'Zero-NAS v0.2.0',
  notes: '### 更新内容\n- 新增升级检测',
  publishedAt: '2026-12-17T10:00:00Z',
  htmlUrl: 'https://github.com/yuebo119/zero-nas/releases/tag/v0.2.0',
  prerelease: false,
  packageName: 'zero-nas-0.2.0.zip',
  packageUrl: 'https://api.github.com/repos/yuebo119/zero-nas/zipball/v0.2.0',
  packageSize: null,
  packageDigest: null,
  packageSource: 'source-archive',
  assets: [],
};

const baseStatus: UpdateStatus = {
  currentVersion: '0.1.0',
  enabled: true,
  updateAvailable: false,
  checking: false,
  checkedAt: '2026-12-17T10:00:00Z',
  repository: 'yuebo119/zero-nas',
  includePrereleases: false,
  checkIntervalMinutes: 360,
  latestRelease: null,
  error: null,
  environment: {
    deploymentMode: 'native',
    operatingSystem: 'linux',
    architecture: 'x64',
    dataDirectory: '/opt/nexus-nas/data',
    updateDirectory: '/opt/nexus-nas/data/updates',
  },
  upgradeSteps: [],
  download: {
    state: 'idle',
    version: null,
    fileName: null,
    downloadedBytes: 0,
    totalBytes: 0,
    percent: 0,
    message: '',
    error: null,
    savedPath: null,
    sha256: null,
    verified: false,
    checksumSource: null,
    startedAt: null,
    completedAt: null,
  },
};

const availableStatus: UpdateStatus = {
  ...baseStatus,
  updateAvailable: true,
  latestRelease: release,
  upgradeSteps: [
    { id: 'backup', commands: [] },
    { id: 'extract', commands: ["unzip -o '/opt/nexus-nas/data/updates/0.2.0/zero-nas-0.2.0.zip'"] },
    { id: 'verify', commands: ['curl -sf http://localhost:5000/health/live'] },
  ],
};

describe('UpdatePanel', () => {
  let checkMutate: jest.Mock;
  let startMutate: jest.Mock;
  let cancelMutate: jest.Mock;
  let scriptMutate: jest.Mock;

  beforeEach(() => {
    jest.clearAllMocks();
    checkMutate = jest.fn();
    startMutate = jest.fn();
    cancelMutate = jest.fn();
    scriptMutate = jest.fn();
    mockedAuth.mockReturnValue({ user: { role: 'admin' } });
    mockedStatus.mockReturnValue({ data: baseStatus, isLoading: false, error: null });
    mockedCheck.mockReturnValue({ mutate: checkMutate, isPending: false });
    mockedStart.mockReturnValue({ mutate: startMutate, isPending: false });
    mockedCancel.mockReturnValue({ mutate: cancelMutate, isPending: false });
    mockedScript.mockReturnValue({ mutate: scriptMutate, isPending: false });
  });

  it('发现新版本时展示版本、发布说明、下载按钮与升级步骤', () => {
    mockedStatus.mockReturnValue({ data: availableStatus, isLoading: false, error: null });
    render(<UpdatePanel />);

    expect(screen.getByText('v0.1.0')).toBeInTheDocument();
    expect(screen.getByText('发现新版本 v0.2.0')).toBeInTheDocument();
    expect(screen.getByText(/新增升级检测/)).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /查看 GitHub 发布页/ })).toHaveAttribute(
      'href',
      release.htmlUrl
    );
    expect(screen.getByRole('button', { name: /下载升级包/ })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /下载升级脚本/ })).toBeInTheDocument();
    expect(screen.getByText('备份数据')).toBeInTheDocument();
    expect(screen.getByText('解压升级包')).toBeInTheDocument();
    expect(screen.getByText('验证升级')).toBeInTheDocument();
    expect(screen.getByText(/unzip -o '\/opt\/nexus-nas\/data\/updates\/0\.2\.0\/zero-nas-0\.2\.0\.zip'/)).toBeInTheDocument();
    expect(screen.getByText('原生部署')).toBeInTheDocument();
  });

  it('已是最新版本时提示无需更新并隐藏下载区域', () => {
    mockedStatus.mockReturnValue({
      data: {
        ...baseStatus,
        latestRelease: { ...release, version: '0.1.0', tagName: 'v0.1.0' },
      },
      isLoading: false,
      error: null,
    });
    render(<UpdatePanel />);

    expect(screen.getByText('当前已是最新版本')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /下载升级包/ })).not.toBeInTheDocument();
  });

  it('点击检查更新调用接口并提示发现新版本', async () => {
    const user = userEvent.setup();
    render(<UpdatePanel />);

    await user.click(screen.getByRole('button', { name: /检查更新/ }));

    expect(checkMutate).toHaveBeenCalledTimes(1);
    const options = checkMutate.mock.calls[0][1];
    options.onSuccess(availableStatus);
    expect(toast.success).toHaveBeenCalledWith('发现新版本 v0.2.0');
  });

  it('下载中展示进度并支持取消', async () => {
    const user = userEvent.setup();
    mockedStatus.mockReturnValue({
      data: {
        ...availableStatus,
        download: {
          ...baseStatus.download,
          state: 'downloading',
          version: '0.2.0',
          fileName: 'zero-nas-0.2.0.zip',
          downloadedBytes: 42 * 1024 * 1024,
          totalBytes: 100 * 1024 * 1024,
          percent: 42,
        },
      },
      isLoading: false,
      error: null,
    });
    render(<UpdatePanel />);

    expect(screen.getByText(/42\.0 MB \/ 100\.0 MB/)).toBeInTheDocument();
    expect(screen.getByText(/42%/)).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: /取消下载/ }));
    expect(cancelMutate).toHaveBeenCalled();
  });

  it('点击下载升级包调用下载接口', async () => {
    const user = userEvent.setup();
    mockedStatus.mockReturnValue({ data: availableStatus, isLoading: false, error: null });
    render(<UpdatePanel />);

    await user.click(screen.getByRole('button', { name: /下载升级包/ }));

    expect(startMutate).toHaveBeenCalledTimes(1);
    const options = startMutate.mock.calls[0][1];
    options.onSuccess();
    expect(toast.success).toHaveBeenCalledWith('已开始下载升级包');
  });

  it('下载完成后展示保存路径、SHA-256 与校验状态', () => {
    mockedStatus.mockReturnValue({
      data: {
        ...availableStatus,
        download: {
          ...baseStatus.download,
          state: 'completed',
          version: '0.2.0',
          fileName: 'zero-nas-0.2.0.zip',
          downloadedBytes: 1024,
          totalBytes: 1024,
          percent: 100,
          savedPath: '/opt/nexus-nas/data/updates/0.2.0/zero-nas-0.2.0.zip',
          sha256: 'abcdef0123456789',
          verified: true,
          checksumSource: 'release-digest',
        },
      },
      isLoading: false,
      error: null,
    });
    render(<UpdatePanel />);

    expect(screen.getByText('升级包下载完成并通过发布摘要校验')).toBeInTheDocument();
    expect(screen.getByText('/opt/nexus-nas/data/updates/0.2.0/zero-nas-0.2.0.zip')).toBeInTheDocument();
    expect(screen.getByText('abcdef0123456789')).toBeInTheDocument();
    expect(screen.getByText('已通过发布摘要校验')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /重新下载/ })).toBeInTheDocument();
  });

  it('下载失败时展示错误并支持重试', async () => {
    const user = userEvent.setup();
    mockedStatus.mockReturnValue({
      data: {
        ...availableStatus,
        download: {
          ...baseStatus.download,
          state: 'failed',
          version: '0.2.0',
          fileName: 'zero-nas-0.2.0.zip',
          error: '下载升级包失败: HTTP 502',
        },
      },
      isLoading: false,
      error: null,
    });
    render(<UpdatePanel />);

    expect(screen.getByText('下载升级包失败: HTTP 502')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: /重新下载/ }));
    expect(startMutate).toHaveBeenCalled();
  });

  it('服务端禁用更新检查时展示禁用说明且隐藏检查按钮', () => {
    mockedStatus.mockReturnValue({
      data: { ...baseStatus, enabled: false },
      isLoading: false,
      error: null,
    });
    render(<UpdatePanel />);

    expect(screen.getByText(/UpdateCheck:Enabled=false/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /检查更新/ })).not.toBeInTheDocument();
  });

  it('下载升级脚本触发浏览器文件下载', async () => {
    const user = userEvent.setup();
    mockedStatus.mockReturnValue({ data: availableStatus, isLoading: false, error: null });
    const createObjectUrl = jest.fn(() => 'blob:upgrade');
    const revokeObjectUrl = jest.fn();
    Object.defineProperty(URL, 'createObjectURL', { value: createObjectUrl, configurable: true });
    Object.defineProperty(URL, 'revokeObjectURL', { value: revokeObjectUrl, configurable: true });
    render(<UpdatePanel />);

    await user.click(screen.getByRole('button', { name: /下载升级脚本/ }));
    expect(scriptMutate).toHaveBeenCalledTimes(1);
    const options = scriptMutate.mock.calls[0][1];
    options.onSuccess({
      fileName: 'upgrade-zero-nas-0.2.0.sh',
      content: '#!/usr/bin/env bash\n',
      deploymentMode: 'native',
      version: '0.2.0',
    });

    expect(createObjectUrl).toHaveBeenCalled();
    expect(revokeObjectUrl).toHaveBeenCalledWith('blob:upgrade');
    expect(toast.success).toHaveBeenCalledWith('已下载升级脚本 upgrade-zero-nas-0.2.0.sh，请先阅读再执行');
  });
});
