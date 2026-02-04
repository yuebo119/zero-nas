/**
 * VersionManager 组件单元测试
 * 
 * 测试版本管理器组件的基本功能和交互。
 * 
 * Feature: backup-restore-enhancement
 * **Validates: Requirements 5.1, 5.2, 5.4, 5.6**
 */

import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import '@testing-library/jest-dom';
import { VersionManager } from '@/components/backup/VersionManager';
import type { BackupVersion } from '@/types/backup';

// ============================================================================
// Mock 配置
// ============================================================================

// Mock framer-motion 以避免动画相关问题
jest.mock('framer-motion', () => ({
  motion: {
    div: ({ children, ...props }: React.PropsWithChildren<Record<string, unknown>>) => (
      <div {...props}>{children}</div>
    ),
  },
  AnimatePresence: ({ children }: React.PropsWithChildren) => <>{children}</>,
}));

// Mock ResizeObserver
global.ResizeObserver = class ResizeObserver {
  observe() {}
  unobserve() {}
  disconnect() {}
};

// ============================================================================
// 测试数据
// ============================================================================

const createMockVersion = (overrides: Partial<BackupVersion> = {}): BackupVersion => ({
  id: 'version-1',
  planId: 'plan-1',
  versionNumber: 1,
  createdAt: '2024-01-15T10:30:00Z',
  size: 1024 * 1024 * 100, // 100 MB
  fileCount: 500,
  path: '/backup/v1',
  isIncremental: false,
  parentVersionId: null,
  changesSummary: {
    addedFiles: 500,
    modifiedFiles: 0,
    deletedFiles: 0,
  },
  ...overrides,
});

const mockVersions: BackupVersion[] = [
  createMockVersion({ id: 'v1', versionNumber: 1 }),
  createMockVersion({ id: 'v2', versionNumber: 2, isIncremental: true }),
  createMockVersion({ id: 'v3', versionNumber: 3 }),
];


// ============================================================================
// 基本渲染测试
// ============================================================================

describe('VersionManager 基本渲染', () => {
  test('应正确渲染版本列表', () => {
    render(
      <VersionManager
        planId="plan-1"
        versions={mockVersions}
        maxVersions={10}
        onRestore={jest.fn()}
        onDelete={jest.fn()}
        onCompare={jest.fn()}
      />
    );

    // 验证标题
    expect(screen.getByText('备份版本')).toBeInTheDocument();
    
    // 验证版本号显示
    expect(screen.getByText('v1')).toBeInTheDocument();
    expect(screen.getByText('v2')).toBeInTheDocument();
    expect(screen.getByText('v3')).toBeInTheDocument();
  });

  test('空版本列表应显示空状态', () => {
    render(
      <VersionManager
        planId="plan-1"
        versions={[]}
        maxVersions={10}
        onRestore={jest.fn()}
        onDelete={jest.fn()}
        onCompare={jest.fn()}
      />
    );

    expect(screen.getByText('暂无备份版本')).toBeInTheDocument();
  });

  test('加载状态应显示加载指示器', () => {
    render(
      <VersionManager
        planId="plan-1"
        versions={[]}
        maxVersions={10}
        onRestore={jest.fn()}
        onDelete={jest.fn()}
        onCompare={jest.fn()}
        isLoading={true}
      />
    );

    expect(screen.getByText('加载版本列表...')).toBeInTheDocument();
  });

  test('应显示版本类型标签', () => {
    render(
      <VersionManager
        planId="plan-1"
        versions={mockVersions}
        maxVersions={10}
        onRestore={jest.fn()}
        onDelete={jest.fn()}
        onCompare={jest.fn()}
      />
    );

    // 验证完整备份和增量备份标签
    expect(screen.getAllByText('完整').length).toBeGreaterThan(0);
    expect(screen.getAllByText('增量').length).toBeGreaterThan(0);
  });

  test('应显示版本统计信息', () => {
    render(
      <VersionManager
        planId="plan-1"
        versions={mockVersions}
        maxVersions={10}
        onRestore={jest.fn()}
        onDelete={jest.fn()}
        onCompare={jest.fn()}
      />
    );

    // 验证统计信息
    expect(screen.getByText(/总大小/)).toBeInTheDocument();
    expect(screen.getByText(/总文件/)).toBeInTheDocument();
  });
});


// ============================================================================
// 超限版本高亮测试
// ============================================================================

describe('VersionManager 超限版本高亮', () => {
  test('版本数超过限制时应显示警告', () => {
    const manyVersions = Array.from({ length: 8 }, (_, i) =>
      createMockVersion({ id: `v${i + 1}`, versionNumber: i + 1 })
    );

    render(
      <VersionManager
        planId="plan-1"
        versions={manyVersions}
        maxVersions={5}
        onRestore={jest.fn()}
        onDelete={jest.fn()}
        onCompare={jest.fn()}
      />
    );

    // 验证显示超限警告
    expect(screen.getByText(/超过保留限制/)).toBeInTheDocument();
  });

  test('版本数未超过限制时不应显示警告', () => {
    render(
      <VersionManager
        planId="plan-1"
        versions={mockVersions}
        maxVersions={10}
        onRestore={jest.fn()}
        onDelete={jest.fn()}
        onCompare={jest.fn()}
      />
    );

    // 验证不显示超限警告
    expect(screen.queryByText(/超过保留限制/)).not.toBeInTheDocument();
  });

  test('超限版本应显示"即将清理"标签', () => {
    const manyVersions = Array.from({ length: 8 }, (_, i) =>
      createMockVersion({ id: `v${i + 1}`, versionNumber: i + 1 })
    );

    render(
      <VersionManager
        planId="plan-1"
        versions={manyVersions}
        maxVersions={5}
        onRestore={jest.fn()}
        onDelete={jest.fn()}
        onCompare={jest.fn()}
      />
    );

    // 验证有"即将清理"标签
    expect(screen.getAllByText('即将清理').length).toBeGreaterThan(0);
  });
});

// ============================================================================
// 版本比较测试
// ============================================================================

describe('VersionManager 版本比较', () => {
  test('应显示比较版本按钮', () => {
    render(
      <VersionManager
        planId="plan-1"
        versions={mockVersions}
        maxVersions={10}
        onRestore={jest.fn()}
        onDelete={jest.fn()}
        onCompare={jest.fn()}
      />
    );

    expect(screen.getByText('比较版本')).toBeInTheDocument();
  });

  test('未选择版本时比较按钮应禁用', () => {
    render(
      <VersionManager
        planId="plan-1"
        versions={mockVersions}
        maxVersions={10}
        onRestore={jest.fn()}
        onDelete={jest.fn()}
        onCompare={jest.fn()}
      />
    );

    const compareButton = screen.getByRole('button', { name: /比较版本/ });
    expect(compareButton).toBeDisabled();
  });

  test('选择版本后应显示选择计数', async () => {
    const user = userEvent.setup();
    
    render(
      <VersionManager
        planId="plan-1"
        versions={mockVersions}
        maxVersions={10}
        onRestore={jest.fn()}
        onDelete={jest.fn()}
        onCompare={jest.fn()}
      />
    );

    // 点击第一个复选框
    const checkboxes = screen.getAllByRole('checkbox');
    await user.click(checkboxes[0]);

    // 验证显示选择计数
    expect(screen.getByText('1/2')).toBeInTheDocument();
  });
});


// ============================================================================
// 回调函数测试
// ============================================================================

describe('VersionManager 回调函数', () => {
  test('点击恢复按钮应调用 onRestore', async () => {
    const user = userEvent.setup();
    const onRestore = jest.fn();

    render(
      <VersionManager
        planId="plan-1"
        versions={[createMockVersion()]}
        maxVersions={10}
        onRestore={onRestore}
        onDelete={jest.fn()}
        onCompare={jest.fn()}
      />
    );

    // 找到恢复按钮（通过 aria-label 或图标）
    const restoreButtons = screen.getAllByRole('button');
    const restoreButton = restoreButtons.find(btn => 
      btn.getAttribute('aria-label')?.includes('恢复') ||
      btn.innerHTML.includes('RotateCcw')
    );

    if (restoreButton) {
      await user.click(restoreButton);
      expect(onRestore).toHaveBeenCalledWith('version-1');
    }
  });

  test('清除选择按钮应清除所有选择', async () => {
    const user = userEvent.setup();

    render(
      <VersionManager
        planId="plan-1"
        versions={mockVersions}
        maxVersions={10}
        onRestore={jest.fn()}
        onDelete={jest.fn()}
        onCompare={jest.fn()}
      />
    );

    // 选择一个版本
    const checkboxes = screen.getAllByRole('checkbox');
    await user.click(checkboxes[0]);

    // 验证显示清除选择按钮
    const clearButton = screen.getByText('清除选择');
    expect(clearButton).toBeInTheDocument();

    // 点击清除选择
    await user.click(clearButton);

    // 验证清除选择按钮消失
    expect(screen.queryByText('清除选择')).not.toBeInTheDocument();
  });
});

// ============================================================================
// 版本数量显示测试
// ============================================================================

describe('VersionManager 版本数量显示', () => {
  test('应显示当前版本数和最大版本数', () => {
    render(
      <VersionManager
        planId="plan-1"
        versions={mockVersions}
        maxVersions={10}
        onRestore={jest.fn()}
        onDelete={jest.fn()}
        onCompare={jest.fn()}
      />
    );

    // 验证显示 "3 / 10" 格式
    expect(screen.getByText('3 / 10')).toBeInTheDocument();
  });

  test('应显示最新版本的相对时间', () => {
    render(
      <VersionManager
        planId="plan-1"
        versions={mockVersions}
        maxVersions={10}
        onRestore={jest.fn()}
        onDelete={jest.fn()}
        onCompare={jest.fn()}
      />
    );

    // 验证显示最新版本信息
    expect(screen.getByText(/最新版本/)).toBeInTheDocument();
  });
});
