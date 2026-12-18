/**
 * 页头更新提示测试：
 * 仅管理员在发现新版本时显示角标，点击弹出更新面板；无更新/非管理员不渲染。
 */
import React from 'react';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';

jest.mock('@/hooks/useUpdate', () => ({
  useUpdateStatus: jest.fn(),
}));

jest.mock('@/stores/authStore', () => ({
  useAuthStore: jest.fn(),
}));

jest.mock('@/components/settings/UpdatePanel', () => ({
  UpdatePanel: () => <div data-testid="update-panel">update-panel</div>,
}));

import { useAuthStore } from '@/stores/authStore';
import { useUpdateStatus } from '@/hooks/useUpdate';
import { UpdateAvailableIndicator } from '@/components/layout/UpdateAvailableIndicator';
import type { UpdateStatus } from '@/types/update';

const mockedStatus = useUpdateStatus as jest.Mock;
const mockedAuth = useAuthStore as unknown as jest.Mock;

const status: UpdateStatus = {
  currentVersion: '0.1.0',
  enabled: true,
  updateAvailable: true,
  checking: false,
  checkedAt: '2026-12-17T10:00:00Z',
  repository: 'yuebo119/zero-nas',
  includePrereleases: false,
  checkIntervalMinutes: 360,
  latestRelease: {
    version: '0.2.0',
    tagName: 'v0.2.0',
    name: 'Zero-NAS v0.2.0',
    notes: null,
    publishedAt: null,
    htmlUrl: 'https://github.com/yuebo119/zero-nas/releases/tag/v0.2.0',
    prerelease: false,
    packageName: 'zero-nas-0.2.0.zip',
    packageUrl: 'https://api.github.com/repos/yuebo119/zero-nas/zipball/v0.2.0',
    packageSize: null,
    packageDigest: null,
    packageSource: 'source-archive',
    assets: [],
  },
  error: null,
  environment: {
    deploymentMode: 'docker',
    operatingSystem: 'linux',
    architecture: 'x64',
    dataDirectory: '/app/data',
    updateDirectory: '/app/data/updates',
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

describe('UpdateAvailableIndicator', () => {
  beforeEach(() => {
    jest.clearAllMocks();
    mockedAuth.mockReturnValue({ user: { role: 'admin' } });
    mockedStatus.mockReturnValue({ data: status });
  });

  it('管理员发现新版本时显示角标并打开更新弹窗', async () => {
    const user = userEvent.setup();
    render(<UpdateAvailableIndicator />);

    expect(useUpdateStatus).toHaveBeenCalledWith(true);
    const badge = screen.getByRole('button', { name: '发现新版本 v0.2.0，查看升级' });
    expect(badge).toBeInTheDocument();

    await user.click(badge);
    expect(screen.getByTestId('update-panel')).toBeInTheDocument();
  });

  it('没有可用更新时不渲染', () => {
    mockedStatus.mockReturnValue({
      data: { ...status, updateAvailable: false, latestRelease: null },
    });
    const { container } = render(<UpdateAvailableIndicator />);
    expect(container).toBeEmptyDOMElement();
  });

  it('更新检查禁用时不渲染', () => {
    mockedStatus.mockReturnValue({ data: { ...status, enabled: false } });
    const { container } = render(<UpdateAvailableIndicator />);
    expect(container).toBeEmptyDOMElement();
  });

  it('普通用户不渲染且不请求更新状态', () => {
    mockedAuth.mockReturnValue({ user: { role: 'user' } });
    const { container } = render(<UpdateAvailableIndicator />);
    expect(container).toBeEmptyDOMElement();
    expect(useUpdateStatus).toHaveBeenCalledWith(false);
  });
});
