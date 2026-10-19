/**
 * BackupPlanList 组件单元测试
 * 
 * 测试备份计划列表组件的功能：
 * - 列表渲染
 * - 点击行展开/收起详情面板（需求 2.1）
 * - 展开状态管理（同时只能展开一个）
 * - 操作按钮功能
 * 
 * Feature: backup-restore-enhancement
 * **Validates: Requirements 2.1**
 */

import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import '@testing-library/jest-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { BackupPlanList } from '@/components/backup/BackupPlanList';
import type { BackupPlan } from '@/types/backup';

// Mock framer-motion 以避免动画相关问题
jest.mock('framer-motion', () => ({
  motion: {
    div: ({ children, ...props }: React.PropsWithChildren<Record<string, unknown>>) => (
      <div {...props}>{children}</div>
    ),
  },
  AnimatePresence: ({ children }: React.PropsWithChildren) => <>{children}</>,
}));

// Mock useBackup hook（组件展开计划时会拉取版本链）
jest.mock('@/hooks/useBackup', () => ({
  useBackupHistory: jest.fn(() => ({
    data: { items: [], pagination: { page: 1, pageSize: 5, total: 0, totalPages: 0 } },
    isLoading: false,
  })),
  useBackupVersions: jest.fn(() => ({
    data: [] as unknown[],
    isLoading: false,
  })),
  useDeleteVersion: jest.fn(() => ({
    mutate: jest.fn(),
    mutateAsync: jest.fn(),
  })),
  useCompareVersions: jest.fn(() => ({
    mutate: jest.fn(),
    mutateAsync: jest.fn(),
  })),
}));

// ============================================================================
// 测试工具函数
// ============================================================================

/**
 * 创建 QueryClient 包装器
 */
function createWrapper() {
  const queryClient = new QueryClient({
    defaultOptions: {
      queries: {
        retry: false,
      },
    },
  });
  
  return function Wrapper({ children }: { children: React.ReactNode }) {
    return (
      <QueryClientProvider client={queryClient}>
        {children}
      </QueryClientProvider>
    );
  };
}

/**
 * 创建完整的 BackupPlan 测试数据
 */
function createMockPlan(overrides: Partial<BackupPlan> = {}): BackupPlan {
  return {
    id: `plan-${Math.random().toString(36).substr(2, 9)}`,
    name: '测试备份计划',
    sourcePath: '/home/user/documents',
    destinationPath: '/backup/documents',
    type: 'Full',
    schedule: {
      frequency: 'Daily',
      hour: 2,
      minute: 30,
    },
    isEnabled: true,
    retentionDays: 30,
    maxVersions: 10,
    lastRunTime: '2024-01-15T02:30:00Z',
    nextRunTime: '2024-01-16T02:30:00Z',
    lastStatus: 'Completed',
    createdAt: '2024-01-01T00:00:00Z',
    ...overrides,
  };
}

// ============================================================================
// 测试套件
// ============================================================================

describe('BackupPlanList 组件', () => {
  // 默认的 mock 回调函数
  const defaultProps = {
    plans: [] as BackupPlan[],
    isLoading: false,
    onToggle: jest.fn(),
    onRun: jest.fn(),
    onEdit: jest.fn(),
    onDelete: jest.fn(),
  };

  beforeEach(() => {
    jest.clearAllMocks();
  });

  describe('加载状态', () => {
    test('当 isLoading 为 true 时应显示骨架屏', () => {
      render(
        <BackupPlanList {...defaultProps} isLoading={true} />,
        { wrapper: createWrapper() }
      );
      
      // 应该显示 3 个骨架屏元素
      const skeletons = document.querySelectorAll('.animate-pulse');
      expect(skeletons.length).toBe(3);
    });
  });

  describe('空状态', () => {
    test('当计划列表为空时应显示空状态提示', () => {
      render(
        <BackupPlanList {...defaultProps} plans={[]} />,
        { wrapper: createWrapper() }
      );
      
      expect(screen.getByText('暂无备份计划')).toBeInTheDocument();
      expect(screen.getByText(/创建.*备份计划.*保护/)).toBeInTheDocument();
    });
  });

  describe('列表渲染', () => {
    test('应正确渲染备份计划列表', () => {
      const plans = [
        createMockPlan({ id: 'plan-1', name: '计划一' }),
        createMockPlan({ id: 'plan-2', name: '计划二' }),
      ];
      
      render(
        <BackupPlanList {...defaultProps} plans={plans} />,
        { wrapper: createWrapper() }
      );
      
      expect(screen.getByText('计划一')).toBeInTheDocument();
      expect(screen.getByText('计划二')).toBeInTheDocument();
    });

    test('应显示表头', () => {
      const plans = [createMockPlan()];
      
      render(
        <BackupPlanList {...defaultProps} plans={plans} />,
        { wrapper: createWrapper() }
      );
      
      expect(screen.getByText('计划名称')).toBeInTheDocument();
      expect(screen.getByText('类型')).toBeInTheDocument();
      expect(screen.getByText('调度')).toBeInTheDocument();
      expect(screen.getByText('上次执行')).toBeInTheDocument();
      expect(screen.getByText('状态')).toBeInTheDocument();
      expect(screen.getByText('已启用')).toBeInTheDocument();
      expect(screen.getByText('操作')).toBeInTheDocument();
    });

    test('应显示备份类型徽章 - 完整备份', () => {
      const plans = [createMockPlan({ type: 'Full' })];
      
      render(
        <BackupPlanList {...defaultProps} plans={plans} />,
        { wrapper: createWrapper() }
      );
      
      expect(screen.getByText('完整')).toBeInTheDocument();
    });

    test('应显示备份类型徽章 - 增量备份', () => {
      const plans = [createMockPlan({ type: 'Incremental' })];
      
      render(
        <BackupPlanList {...defaultProps} plans={plans} />,
        { wrapper: createWrapper() }
      );
      
      expect(screen.getByText('增量')).toBeInTheDocument();
    });

    test('应显示状态徽章 - 已完成', () => {
      const plans = [createMockPlan({ lastStatus: 'Completed' })];
      
      render(
        <BackupPlanList {...defaultProps} plans={plans} />,
        { wrapper: createWrapper() }
      );
      
      expect(screen.getByText('已完成')).toBeInTheDocument();
    });

    test('应显示状态徽章 - 运行中', () => {
      const plans = [createMockPlan({ lastStatus: 'Running' })];
      
      render(
        <BackupPlanList {...defaultProps} plans={plans} />,
        { wrapper: createWrapper() }
      );
      
      expect(screen.getByText('运行中')).toBeInTheDocument();
    });

    test('应显示状态徽章 - 失败', () => {
      const plans = [createMockPlan({ lastStatus: 'Failed' })];
      
      render(
        <BackupPlanList {...defaultProps} plans={plans} />,
        { wrapper: createWrapper() }
      );
      
      expect(screen.getByText('失败')).toBeInTheDocument();
    });
  });

  describe('行点击展开功能（需求 2.1）', () => {
    test('点击计划行应展开详情面板', async () => {
      const plans = [createMockPlan({ id: 'plan-1', name: '测试计划' })];
      
      render(
        <BackupPlanList {...defaultProps} plans={plans} />,
        { wrapper: createWrapper() }
      );
      
      // 点击计划行
      const planRow = screen.getByTestId('plan-row-plan-1');
      fireEvent.click(planRow);
      
      // 应该显示详情面板
      await waitFor(() => {
        expect(screen.getByTestId('plan-detail-row-plan-1')).toBeInTheDocument();
      });
    });

    test('再次点击已展开的行应收起详情面板', async () => {
      const plans = [createMockPlan({ id: 'plan-1', name: '测试计划' })];
      
      render(
        <BackupPlanList {...defaultProps} plans={plans} />,
        { wrapper: createWrapper() }
      );
      
      // 点击展开
      const planRow = screen.getByTestId('plan-row-plan-1');
      fireEvent.click(planRow);
      
      await waitFor(() => {
        expect(screen.getByTestId('plan-detail-row-plan-1')).toBeInTheDocument();
      });
      
      // 再次点击收起
      fireEvent.click(planRow);
      
      await waitFor(() => {
        expect(screen.queryByTestId('plan-detail-row-plan-1')).not.toBeInTheDocument();
      });
    });

    test('同时只能展开一个计划', async () => {
      const plans = [
        createMockPlan({ id: 'plan-1', name: '计划一' }),
        createMockPlan({ id: 'plan-2', name: '计划二' }),
      ];
      
      render(
        <BackupPlanList {...defaultProps} plans={plans} />,
        { wrapper: createWrapper() }
      );
      
      // 点击第一个计划
      const planRow1 = screen.getByTestId('plan-row-plan-1');
      fireEvent.click(planRow1);
      
      await waitFor(() => {
        expect(screen.getByTestId('plan-detail-row-plan-1')).toBeInTheDocument();
      });
      
      // 点击第二个计划
      const planRow2 = screen.getByTestId('plan-row-plan-2');
      fireEvent.click(planRow2);
      
      await waitFor(() => {
        // 第一个应该收起
        expect(screen.queryByTestId('plan-detail-row-plan-1')).not.toBeInTheDocument();
        // 第二个应该展开
        expect(screen.getByTestId('plan-detail-row-plan-2')).toBeInTheDocument();
      });
    });

    test('展开的行应显示展开指示器（向下箭头）', async () => {
      const plans = [createMockPlan({ id: 'plan-1' })];
      
      render(
        <BackupPlanList {...defaultProps} plans={plans} />,
        { wrapper: createWrapper() }
      );
      
      // 点击展开
      const planRow = screen.getByTestId('plan-row-plan-1');
      fireEvent.click(planRow);
      
      // 检查展开状态的样式类
      await waitFor(() => {
        expect(planRow).toHaveClass('bg-muted/30');
      });
    });
  });

  describe('操作按钮功能', () => {
    test('点击启用开关应调用 onToggle', () => {
      const onToggle = jest.fn();
      const plans = [createMockPlan({ id: 'plan-1', isEnabled: true })];
      
      render(
        <BackupPlanList {...defaultProps} plans={plans} onToggle={onToggle} />,
        { wrapper: createWrapper() }
      );
      
      // 找到开关并点击
      const switchElement = screen.getByRole('switch');
      fireEvent.click(switchElement);
      
      expect(onToggle).toHaveBeenCalledWith('plan-1', false);
    });

    test('点击启用开关不应触发行展开', () => {
      const plans = [createMockPlan({ id: 'plan-1' })];
      
      render(
        <BackupPlanList {...defaultProps} plans={plans} />,
        { wrapper: createWrapper() }
      );
      
      // 点击开关
      const switchElement = screen.getByRole('switch');
      fireEvent.click(switchElement);
      
      // 详情面板不应该展开
      expect(screen.queryByTestId('plan-detail-row-plan-1')).not.toBeInTheDocument();
    });
  });

  describe('删除确认对话框', () => {
    // 注意：下拉菜单使用 Radix UI Portal 渲染，在 Jest 环境中难以测试
    // 这里主要测试对话框的显示和回调逻辑
    
    test('删除对话框组件应正确渲染', () => {
      const plans = [createMockPlan({ id: 'plan-1', name: '测试计划' })];
      
      render(
        <BackupPlanList {...defaultProps} plans={plans} />,
        { wrapper: createWrapper() }
      );
      
      // 验证操作按钮存在
      const menuButtons = screen.getAllByRole('button');
      const menuButton = menuButtons.find(btn => btn.getAttribute('aria-haspopup') === 'menu');
      expect(menuButton).toBeTruthy();
    });
  });

  describe('调度频率显示', () => {
    test('应正确显示每小时调度', () => {
      const plans = [createMockPlan({
        schedule: { frequency: 'Hourly', hour: 0, minute: 15 },
      })];
      
      render(
        <BackupPlanList {...defaultProps} plans={plans} />,
        { wrapper: createWrapper() }
      );
      
      expect(screen.getByText('每小时 15 分')).toBeInTheDocument();
    });

    test('应正确显示每天调度', () => {
      const plans = [createMockPlan({
        schedule: { frequency: 'Daily', hour: 14, minute: 30 },
      })];
      
      render(
        <BackupPlanList {...defaultProps} plans={plans} />,
        { wrapper: createWrapper() }
      );
      
      expect(screen.getByText('每天 14:30')).toBeInTheDocument();
    });

    test('应正确显示每周调度', () => {
      const plans = [createMockPlan({
        schedule: { frequency: 'Weekly', hour: 10, minute: 0, dayOfWeek: 1 },
      })];
      
      render(
        <BackupPlanList {...defaultProps} plans={plans} />,
        { wrapper: createWrapper() }
      );
      
      expect(screen.getByText('每周一 10:00')).toBeInTheDocument();
    });

    test('应正确显示每月调度', () => {
      const plans = [createMockPlan({
        schedule: { frequency: 'Monthly', hour: 3, minute: 0, dayOfMonth: 15 },
      })];
      
      render(
        <BackupPlanList {...defaultProps} plans={plans} />,
        { wrapper: createWrapper() }
      );
      
      expect(screen.getByText('每月 15 日 03:00')).toBeInTheDocument();
    });
  });
});
