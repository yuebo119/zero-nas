/**
 * QuotaSettings 组件测试
 * 
 * Requirements: 8.6
 */

import React from 'react';
import { render, screen, fireEvent } from '@testing-library/react';
import {
  QuotaSettings,
  QuotaSettingsValue,
  QuotaSlider,
  QuotaDisplay,
} from '@/components/users/QuotaSettings';
import { DefaultRoleQuotas } from '@/types/user';

// Mock formatStorageSize
jest.mock('@/hooks/useQuota', () => ({
  formatStorageSize: (bytes: number) => {
    if (bytes < 0) return '无限';
    if (bytes === 0) return '0 B';
    if (bytes >= 1024 * 1024 * 1024 * 1024) {
      return `${(bytes / (1024 * 1024 * 1024 * 1024)).toFixed(2)} TB`;
    }
    if (bytes >= 1024 * 1024 * 1024) {
      return `${(bytes / (1024 * 1024 * 1024)).toFixed(2)} GB`;
    }
    if (bytes >= 1024 * 1024) {
      return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
    }
    return `${bytes} B`;
  },
}));

// Mock ResizeObserver
global.ResizeObserver = class ResizeObserver {
  observe() {}
  unobserve() {}
  disconnect() {}
};

describe('QuotaSettings', () => {
  const defaultValue: QuotaSettingsValue = {
    storageLimit: 100 * 1024 * 1024 * 1024, // 100GB
    singleFileLimit: 2 * 1024 * 1024 * 1024, // 2GB
    unlimitedStorage: false,
  };

  const mockOnChange = jest.fn();

  beforeEach(() => {
    mockOnChange.mockClear();
  });

  describe('渲染测试', () => {
    it('应该正确渲染配额设置组件', () => {
      render(<QuotaSettings value={defaultValue} onChange={mockOnChange} />);

      expect(screen.getByText('无限存储')).toBeInTheDocument();
      expect(screen.getByText('存储配额')).toBeInTheDocument();
      expect(screen.getByText('单文件大小限制')).toBeInTheDocument();
    });

    it('无限存储开关应该正确显示状态', () => {
      render(<QuotaSettings value={defaultValue} onChange={mockOnChange} />);

      const unlimitedSwitch = screen.getByRole('switch');
      expect(unlimitedSwitch).not.toBeChecked();
    });

    it('无限存储启用时应该隐藏存储配额设置', () => {
      const unlimitedValue: QuotaSettingsValue = {
        ...defaultValue,
        unlimitedStorage: true,
        storageLimit: -1,
      };

      render(<QuotaSettings value={unlimitedValue} onChange={mockOnChange} />);

      // 存储配额输入应该不存在
      expect(screen.queryByText('存储配额')).not.toBeInTheDocument();
    });

    it('应该显示角色默认配额提示', () => {
      render(
        <QuotaSettings value={defaultValue} onChange={mockOnChange} role="user" />
      );

      // 应该显示默认配额标签（可能有多个）
      expect(screen.getAllByText(/默认:/).length).toBeGreaterThanOrEqual(1);
    });
  });

  describe('交互测试', () => {
    it('切换无限存储开关应该调用 onChange', () => {
      render(<QuotaSettings value={defaultValue} onChange={mockOnChange} />);

      const unlimitedSwitch = screen.getByRole('switch');
      fireEvent.click(unlimitedSwitch);

      expect(mockOnChange).toHaveBeenCalledWith(
        expect.objectContaining({
          unlimitedStorage: true,
          storageLimit: -1,
        })
      );
    });

    it('禁用状态下不应该允许交互', () => {
      render(
        <QuotaSettings value={defaultValue} onChange={mockOnChange} disabled />
      );

      const unlimitedSwitch = screen.getByRole('switch');
      expect(unlimitedSwitch).toBeDisabled();
    });
  });

  describe('使用进度测试', () => {
    it('应该显示存储使用进度', () => {
      render(
        <QuotaSettings
          value={defaultValue}
          onChange={mockOnChange}
          storageUsed={50 * 1024 * 1024 * 1024} // 50GB
          showUsageProgress
        />
      );

      expect(screen.getByText('已使用')).toBeInTheDocument();
    });

    it('高使用率应该显示警告', () => {
      render(
        <QuotaSettings
          value={defaultValue}
          onChange={mockOnChange}
          storageUsed={85 * 1024 * 1024 * 1024} // 85GB (85%)
          showUsageProgress
        />
      );

      expect(screen.getByText('存储空间不足')).toBeInTheDocument();
    });

    it('极高使用率应该显示紧张警告', () => {
      render(
        <QuotaSettings
          value={defaultValue}
          onChange={mockOnChange}
          storageUsed={95 * 1024 * 1024 * 1024} // 95GB (95%)
          showUsageProgress
        />
      );

      expect(screen.getByText('存储空间紧张')).toBeInTheDocument();
    });
  });

  describe('紧凑模式测试', () => {
    it('紧凑模式不应该显示预设选项', () => {
      render(
        <QuotaSettings value={defaultValue} onChange={mockOnChange} compact />
      );

      // 预设配额按钮不应该存在
      expect(screen.queryByText('1 GB')).not.toBeInTheDocument();
      expect(screen.queryByText('5 GB')).not.toBeInTheDocument();
    });

    it('紧凑模式不应该显示说明文字', () => {
      render(
        <QuotaSettings value={defaultValue} onChange={mockOnChange} compact />
      );

      expect(
        screen.queryByText('存储配额限制用户可使用的总存储空间')
      ).not.toBeInTheDocument();
    });
  });
});

describe('QuotaSlider', () => {
  const mockOnChange = jest.fn();

  beforeEach(() => {
    mockOnChange.mockClear();
  });

  it('应该正确渲染滑块', () => {
    render(
      <QuotaSlider
        value={100 * 1024 * 1024 * 1024}
        onChange={mockOnChange}
        unit="GB"
      />
    );

    expect(screen.getByText('配额')).toBeInTheDocument();
    expect(screen.getByText('100 GB')).toBeInTheDocument();
  });

  it('应该显示最小和最大值', () => {
    render(
      <QuotaSlider
        value={100 * 1024 * 1024 * 1024}
        onChange={mockOnChange}
        min={1}
        max={1000}
        unit="GB"
      />
    );

    expect(screen.getByText('1 GB')).toBeInTheDocument();
    expect(screen.getByText('1000 GB')).toBeInTheDocument();
  });
});

describe('QuotaDisplay', () => {
  it('应该正确显示配额信息', () => {
    render(
      <QuotaDisplay
        storageLimit={100 * 1024 * 1024 * 1024}
        storageUsed={50 * 1024 * 1024 * 1024}
        singleFileLimit={2 * 1024 * 1024 * 1024}
        unlimitedStorage={false}
      />
    );

    expect(screen.getByText('存储配额')).toBeInTheDocument();
    expect(screen.getByText('单文件大小限制')).toBeInTheDocument();
  });

  it('无限存储应该显示无限标签', () => {
    render(
      <QuotaDisplay
        storageLimit={-1}
        storageUsed={50 * 1024 * 1024 * 1024}
        singleFileLimit={-1}
        unlimitedStorage={true}
      />
    );

    const unlimitedLabels = screen.getAllByText('无限');
    expect(unlimitedLabels.length).toBeGreaterThanOrEqual(1);
  });

  it('应该显示进度条当非无限存储', () => {
    const { container } = render(
      <QuotaDisplay
        storageLimit={100 * 1024 * 1024 * 1024}
        storageUsed={50 * 1024 * 1024 * 1024}
        singleFileLimit={2 * 1024 * 1024 * 1024}
        unlimitedStorage={false}
      />
    );

    // 进度条应该存在
    expect(container.querySelector('[role="progressbar"]')).toBeInTheDocument();
  });

  it('无限存储时不应该显示进度条', () => {
    const { container } = render(
      <QuotaDisplay
        storageLimit={-1}
        storageUsed={50 * 1024 * 1024 * 1024}
        singleFileLimit={-1}
        unlimitedStorage={true}
      />
    );

    // 进度条不应该存在
    expect(container.querySelector('[role="progressbar"]')).not.toBeInTheDocument();
  });
});
