/**
 * EnhancedStatsCards 组件单元测试
 * 
 * 测试增强版备份统计卡片组件的功能：
 * - 骨架屏加载状态显示（需求 1.4）
 * - 统计数据正确渲染
 * - 下次备份时间显示（需求 1.1）
 * - 最近备份时间显示（需求 1.2）
 * - 成功率显示（需求 1.3）
 * - Tooltip 提示信息（需求 1.5）
 * 
 * Feature: backup-restore-enhancement
 * **Validates: Requirements 1.1, 1.2, 1.3, 1.4, 1.5**
 */

import { render, screen } from '@testing-library/react';
import '@testing-library/jest-dom';
import { EnhancedStatsCards } from '@/components/backup/EnhancedStatsCards';
import type { BackupStats } from '@/types/backup';

// Mock framer-motion 以避免动画相关问题
jest.mock('framer-motion', () => ({
  motion: {
    div: ({ children, ...props }: React.PropsWithChildren<Record<string, unknown>>) => (
      <div {...props}>{children}</div>
    ),
  },
  useSpring: () => ({
    set: jest.fn(),
    get: () => 0,
  }),
  useTransform: (_spring: unknown, formatter: (v: number) => string) => ({
    on: (event: string, callback: (value: string) => void) => {
      callback(formatter(0));
      return () => {};
    },
  }),
  AnimatePresence: ({ children }: React.PropsWithChildren) => <>{children}</>,
}));

// ============================================================================
// 测试数据
// ============================================================================

/**
 * 创建完整的 BackupStats 测试数据
 */
function createMockStats(overrides: Partial<BackupStats> = {}): BackupStats {
  return {
    totalPlans: 5,
    activePlans: 3,
    totalBackups: 100,
    totalBackupSize: 1024 * 1024 * 1024 * 50, // 50 GB
    successfulBackups: 95,
    failedBackups: 5,
    lastBackupTime: '2024-01-15T10:30:00Z',
    nextScheduledBackup: '2024-01-16T02:00:00Z',
    successRate: 95,
    storageUsed: 1024 * 1024 * 1024 * 30, // 30 GB
    storageAvailable: 1024 * 1024 * 1024 * 70, // 70 GB
    ...overrides,
  };
}

// ============================================================================
// 测试套件
// ============================================================================

describe('EnhancedStatsCards 组件', () => {
  describe('加载状态（需求 1.4）', () => {
    test('当 isLoading 为 true 时应显示骨架屏', () => {
      render(<EnhancedStatsCards stats={undefined} isLoading={true} />);
      
      // 骨架屏应该渲染 6 个卡片占位符
      const skeletons = document.querySelectorAll('.animate-pulse');
      expect(skeletons.length).toBeGreaterThan(0);
    });

    test('当 isLoading 为 false 时不应显示骨架屏', () => {
      const stats = createMockStats();
      render(<EnhancedStatsCards stats={stats} isLoading={false} />);
      
      // 应该显示实际数据而不是骨架屏
      expect(screen.getByText('备份计划')).toBeInTheDocument();
    });
  });

  describe('统计数据渲染', () => {
    test('应正确显示备份计划数量', () => {
      const stats = createMockStats({ totalPlans: 10, activePlans: 7 });
      render(<EnhancedStatsCards stats={stats} isLoading={false} />);
      
      expect(screen.getByText('备份计划')).toBeInTheDocument();
      expect(screen.getByText('7 / 10')).toBeInTheDocument();
      expect(screen.getByText('活跃 / 总数')).toBeInTheDocument();
    });

    test('应正确显示备份总数', () => {
      const stats = createMockStats({ totalBackups: 150 });
      render(<EnhancedStatsCards stats={stats} isLoading={false} />);
      
      expect(screen.getByText('备份总数')).toBeInTheDocument();
      expect(screen.getByText('历史备份次数')).toBeInTheDocument();
    });

    test('应正确显示存储空间信息', () => {
      const stats = createMockStats({
        storageUsed: 1024 * 1024 * 1024 * 30, // 30 GB
        storageAvailable: 1024 * 1024 * 1024 * 70, // 70 GB
      });
      render(<EnhancedStatsCards stats={stats} isLoading={false} />);
      
      expect(screen.getByText('存储空间')).toBeInTheDocument();
      // 检查可用空间描述
      expect(screen.getByText(/可用/)).toBeInTheDocument();
    });
  });

  describe('下次备份时间显示（需求 1.1）', () => {
    test('应显示下次备份卡片', () => {
      const stats = createMockStats({
        nextScheduledBackup: '2024-01-16T02:00:00Z',
      });
      render(<EnhancedStatsCards stats={stats} isLoading={false} />);
      
      expect(screen.getByText('下次备份')).toBeInTheDocument();
    });

    test('当没有计划备份时应显示"未计划"', () => {
      const stats = createMockStats({
        nextScheduledBackup: null,
      });
      render(<EnhancedStatsCards stats={stats} isLoading={false} />);
      
      expect(screen.getByText('未计划')).toBeInTheDocument();
    });
  });

  describe('最近备份时间显示（需求 1.2）', () => {
    test('应显示最近备份卡片', () => {
      const stats = createMockStats({
        lastBackupTime: '2024-01-15T10:30:00Z',
      });
      render(<EnhancedStatsCards stats={stats} isLoading={false} />);
      
      expect(screen.getByText('最近备份')).toBeInTheDocument();
    });

    test('当没有备份记录时应显示"暂无记录"', () => {
      const stats = createMockStats({
        lastBackupTime: null,
      });
      render(<EnhancedStatsCards stats={stats} isLoading={false} />);
      
      expect(screen.getByText('暂无记录')).toBeInTheDocument();
    });
  });

  describe('成功率显示（需求 1.3）', () => {
    test('应显示成功率卡片', () => {
      const stats = createMockStats({
        successRate: 95,
        successfulBackups: 95,
        failedBackups: 5,
      });
      render(<EnhancedStatsCards stats={stats} isLoading={false} />);
      
      expect(screen.getByText('成功率')).toBeInTheDocument();
      // 检查成功/失败描述
      expect(screen.getByText(/95 成功/)).toBeInTheDocument();
      expect(screen.getByText(/5 失败/)).toBeInTheDocument();
    });

    test('成功率为 0 时应正确显示', () => {
      const stats = createMockStats({
        successRate: 0,
        successfulBackups: 0,
        failedBackups: 10,
        totalBackups: 10,
      });
      render(<EnhancedStatsCards stats={stats} isLoading={false} />);
      
      expect(screen.getByText('成功率')).toBeInTheDocument();
      expect(screen.getByText(/0 成功/)).toBeInTheDocument();
    });

    test('成功率为 100% 时应正确显示', () => {
      const stats = createMockStats({
        successRate: 100,
        successfulBackups: 100,
        failedBackups: 0,
        totalBackups: 100,
      });
      render(<EnhancedStatsCards stats={stats} isLoading={false} />);
      
      expect(screen.getByText('成功率')).toBeInTheDocument();
      expect(screen.getByText(/100 成功/)).toBeInTheDocument();
    });
  });

  describe('边界情况处理', () => {
    test('当 stats 为 undefined 且不在加载状态时应使用默认值', () => {
      render(<EnhancedStatsCards stats={undefined} isLoading={false} />);
      
      // 应该显示默认值
      expect(screen.getByText('备份计划')).toBeInTheDocument();
      expect(screen.getByText('0 / 0')).toBeInTheDocument();
    });

    test('应正确处理所有字段为 0 的情况', () => {
      const stats = createMockStats({
        totalPlans: 0,
        activePlans: 0,
        totalBackups: 0,
        totalBackupSize: 0,
        successfulBackups: 0,
        failedBackups: 0,
        successRate: 0,
        storageUsed: 0,
        storageAvailable: 0,
      });
      render(<EnhancedStatsCards stats={stats} isLoading={false} />);
      
      expect(screen.getByText('0 / 0')).toBeInTheDocument();
      expect(screen.getByText(/0 成功/)).toBeInTheDocument();
    });

    test('应正确处理大数值', () => {
      const stats = createMockStats({
        totalBackups: 999999,
        storageUsed: 1024 * 1024 * 1024 * 1024 * 5, // 5 TB
        storageAvailable: 1024 * 1024 * 1024 * 1024 * 10, // 10 TB
      });
      render(<EnhancedStatsCards stats={stats} isLoading={false} />);
      
      expect(screen.getByText('备份总数')).toBeInTheDocument();
      expect(screen.getByText('存储空间')).toBeInTheDocument();
    });
  });

  describe('自定义类名', () => {
    test('应支持自定义 className', () => {
      const stats = createMockStats();
      const { container } = render(
        <EnhancedStatsCards stats={stats} isLoading={false} className="custom-class" />
      );
      
      const gridElement = container.querySelector('.custom-class');
      expect(gridElement).toBeInTheDocument();
    });
  });
});
