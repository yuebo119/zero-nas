/**
 * QuotaInfoCard 组件测试
 * 
 * Requirements: 6.2, 6.3
 */

import React from 'react';
import { render, screen } from '@testing-library/react';
import { QuotaInfoCard, QuotaInfoMini } from '@/components/users/QuotaInfoCard';
import type { UserQuota } from '@/types/user';

// Mock formatStorageSize
jest.mock('@/hooks/useQuota', () => ({
  formatStorageSize: (bytes: number) => {
    if (bytes < 0) return '无限';
    if (bytes === 0) return '0 B';
    if (bytes >= 1024 * 1024 * 1024) {
      return `${(bytes / (1024 * 1024 * 1024)).toFixed(2)} GB`;
    }
    if (bytes >= 1024 * 1024) {
      return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
    }
    return `${bytes} B`;
  },
  getQuotaStatusColor: () => 'text-green-500',
  getQuotaStatusLabel: () => '存储充足',
}));

// Mock quotaStore
jest.mock('@/stores/quotaStore', () => ({
  QUOTA_WARNING_THRESHOLD: 80,
  QUOTA_CRITICAL_THRESHOLD: 95,
}));

describe('QuotaInfoCard', () => {
  const normalQuota: UserQuota = {
    userId: 'user-1',
    storageLimit: 100 * 1024 * 1024 * 1024, // 100GB
    storageUsed: 50 * 1024 * 1024 * 1024, // 50GB
    storageAvailable: 50 * 1024 * 1024 * 1024, // 50GB
    usagePercent: 50,
    singleFileLimit: 2 * 1024 * 1024 * 1024, // 2GB
    fileCountLimit: null,
    unlimitedStorage: false,
    lastCalculatedAt: null,
  };

  const unlimitedQuota: UserQuota = {
    userId: 'user-2',
    storageLimit: -1,
    storageUsed: 50 * 1024 * 1024 * 1024,
    storageAvailable: -1,
    usagePercent: 0,
    singleFileLimit: -1,
    fileCountLimit: null,
    unlimitedStorage: true,
    lastCalculatedAt: null,
  };

  const warningQuota: UserQuota = {
    ...normalQuota,
    storageUsed: 85 * 1024 * 1024 * 1024,
    storageAvailable: 15 * 1024 * 1024 * 1024,
    usagePercent: 85,
  };

  const criticalQuota: UserQuota = {
    ...normalQuota,
    storageUsed: 98 * 1024 * 1024 * 1024,
    storageAvailable: 2 * 1024 * 1024 * 1024,
    usagePercent: 98,
  };

  describe('正常配额状态', () => {
    it('应该正确渲染配额信息', () => {
      render(<QuotaInfoCard quota={normalQuota} />);

      expect(screen.getByText('存储配额')).toBeInTheDocument();
      expect(screen.getByText('存储充足')).toBeInTheDocument();
    });

    it('应该显示详细信息当 showDetails 为 true', () => {
      render(<QuotaInfoCard quota={normalQuota} showDetails />);

      expect(screen.getByText('总配额')).toBeInTheDocument();
      expect(screen.getByText('已使用')).toBeInTheDocument();
      expect(screen.getByText('剩余空间')).toBeInTheDocument();
      expect(screen.getByText('单文件大小限制')).toBeInTheDocument();
    });

    it('不应该显示详细信息当 showDetails 为 false', () => {
      render(<QuotaInfoCard quota={normalQuota} showDetails={false} />);

      expect(screen.queryByText('总配额')).not.toBeInTheDocument();
    });
  });

  describe('无限存储状态', () => {
    it('应该显示无限存储标签', () => {
      render(<QuotaInfoCard quota={unlimitedQuota} />);

      expect(screen.getByText('您拥有无限存储空间')).toBeInTheDocument();
    });

    it('应该显示无限图标', () => {
      render(<QuotaInfoCard quota={unlimitedQuota} showDetails />);

      // 无限存储时应该有多个"无限"文本
      const unlimitedTexts = screen.getAllByText('无限');
      expect(unlimitedTexts.length).toBeGreaterThanOrEqual(1);
    });
  });

  describe('警告状态', () => {
    it('应该显示警告提示当使用率超过 80%', () => {
      render(<QuotaInfoCard quota={warningQuota} />);

      expect(
        screen.getByText(/存储空间即将用尽/)
      ).toBeInTheDocument();
    });
  });

  describe('紧急状态', () => {
    it('应该显示紧急提示当使用率超过 95%', () => {
      render(<QuotaInfoCard quota={criticalQuota} />);

      expect(
        screen.getByText(/存储空间严重不足/)
      ).toBeInTheDocument();
    });
  });

  describe('紧凑模式', () => {
    it('紧凑模式应该只显示基本信息', () => {
      render(<QuotaInfoCard quota={normalQuota} compact />);

      expect(screen.getByText('存储使用')).toBeInTheDocument();
      // 紧凑模式不应该显示卡片标题
      expect(screen.queryByText('存储配额')).not.toBeInTheDocument();
    });
  });
});

describe('QuotaInfoMini', () => {
  const normalQuota: UserQuota = {
    userId: 'user-1',
    storageLimit: 100 * 1024 * 1024 * 1024,
    storageUsed: 50 * 1024 * 1024 * 1024,
    storageAvailable: 50 * 1024 * 1024 * 1024,
    usagePercent: 50,
    singleFileLimit: 2 * 1024 * 1024 * 1024,
    fileCountLimit: null,
    unlimitedStorage: false,
    lastCalculatedAt: null,
  };

  const unlimitedQuota: UserQuota = {
    ...normalQuota,
    unlimitedStorage: true,
    storageLimit: -1,
  };

  it('应该显示使用百分比', () => {
    render(<QuotaInfoMini quota={normalQuota} />);

    expect(screen.getByText('50%')).toBeInTheDocument();
  });

  it('无限存储应该显示无限', () => {
    render(<QuotaInfoMini quota={unlimitedQuota} />);

    expect(screen.getByText('无限')).toBeInTheDocument();
  });
});
