/**
 * BackupPlanDetailPanel 组件单元测试
 * 
 * 测试备份计划详情面板组件的功能：
 * - 展开/收起功能（需求 2.1）
 * - 完整配置信息显示（需求 2.2）
 * - 历史记录显示（需求 2.3）
 * - 展开动画效果（需求 2.5）
 * 
 * Feature: backup-restore-enhancement
 * **Validates: Requirements 2.1, 2.2, 2.3, 2.5**
 */

import { render, screen, fireEvent } from '@testing-library/react';
import '@testing-library/jest-dom';
import {
  BackupPlanDetailPanel,
  formatScheduleDescription,
} from '@/components/backup/BackupPlanDetailPanel';
import type { BackupPlan, BackupSchedule, BackupHistory } from '@/types/backup';

// Mock framer-motion 以避免动画相关问题
jest.mock('framer-motion', () => ({
  motion: {
    div: ({ children, ...props }: React.PropsWithChildren<Record<string, unknown>>) => (
      <div {...props}>{children}</div>
    ),
  },
  AnimatePresence: ({ children }: React.PropsWithChildren) => <>{children}</>,
}));

// ============================================================================
// 测试数据
// ============================================================================

/**
 * 创建完整的 BackupPlan 测试数据
 */
function createMockPlan(overrides: Partial<BackupPlan> = {}): BackupPlan {
  return {
    id: 'plan-001',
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

/**
 * 创建模拟的 BackupHistory 数据
 */
function createMockHistory(overrides: Partial<BackupHistory> = {}): BackupHistory {
  return {
    id: `history-${Math.random().toString(36).substr(2, 9)}`,
    planId: 'plan-001',
    planName: '测试备份计划',
    type: 'Full',
    status: 'Completed',
    startTime: '2024-01-15T02:30:00Z',
    endTime: '2024-01-15T02:45:00Z',
    totalSize: 1024 * 1024 * 100, // 100 MB
    fileCount: 1500,
    errorMessage: null,
    backupPath: '/backup/test',
    speed: 1024 * 1024 * 10, // 10 MB/s
    peakSpeed: 1024 * 1024 * 15, // 15 MB/s
    warningCount: 0,
    errorCount: 0,
    ...overrides,
  };
}

// ============================================================================
// 测试套件
// ============================================================================

describe('BackupPlanDetailPanel 组件', () => {
  describe('展开/收起功能（需求 2.1）', () => {
    test('当 isExpanded 为 false 时应显示"展开详情"按钮', () => {
      const plan = createMockPlan();
      const onToggle = jest.fn();
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={false}
          onToggle={onToggle}
        />
      );
      
      expect(screen.getByText('展开详情')).toBeInTheDocument();
    });

    test('当 isExpanded 为 true 时应显示"收起详情"按钮', () => {
      const plan = createMockPlan();
      const onToggle = jest.fn();
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={onToggle}
        />
      );
      
      expect(screen.getByText('收起详情')).toBeInTheDocument();
    });

    test('点击按钮时应调用 onToggle 回调', () => {
      const plan = createMockPlan();
      const onToggle = jest.fn();
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={false}
          onToggle={onToggle}
        />
      );
      
      const button = screen.getByRole('button');
      fireEvent.click(button);
      
      expect(onToggle).toHaveBeenCalledTimes(1);
    });

    test('按钮应具有正确的 aria 属性', () => {
      const plan = createMockPlan();
      const onToggle = jest.fn();
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={onToggle}
        />
      );
      
      const button = screen.getByRole('button');
      expect(button).toHaveAttribute('aria-expanded', 'true');
      expect(button).toHaveAttribute('aria-controls', `plan-detail-${plan.id}`);
    });
  });

  describe('配置信息显示（需求 2.2）', () => {
    test('展开时应显示源路径', () => {
      const plan = createMockPlan({ sourcePath: '/test/source/path' });
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
        />
      );
      
      expect(screen.getByText('源路径')).toBeInTheDocument();
      expect(screen.getByText('/test/source/path')).toBeInTheDocument();
    });

    test('展开时应显示目标路径', () => {
      const plan = createMockPlan({ destinationPath: '/test/dest/path' });
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
        />
      );
      
      expect(screen.getByText('目标路径')).toBeInTheDocument();
      expect(screen.getByText('/test/dest/path')).toBeInTheDocument();
    });

    test('展开时应显示备份类型 - 完整备份', () => {
      const plan = createMockPlan({ type: 'Full' });
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
        />
      );
      
      expect(screen.getByText('备份类型')).toBeInTheDocument();
      expect(screen.getByText('完整备份')).toBeInTheDocument();
    });

    test('展开时应显示备份类型 - 增量备份', () => {
      const plan = createMockPlan({ type: 'Incremental' });
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
        />
      );
      
      expect(screen.getByText('备份类型')).toBeInTheDocument();
      expect(screen.getByText('增量备份')).toBeInTheDocument();
    });

    test('展开时应显示调度策略', () => {
      const plan = createMockPlan({
        schedule: {
          frequency: 'Daily',
          hour: 14,
          minute: 30,
        },
      });
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
        />
      );
      
      expect(screen.getByText('调度策略')).toBeInTheDocument();
      expect(screen.getByText('每天')).toBeInTheDocument();
      expect(screen.getByText(/14:30/)).toBeInTheDocument();
    });

    test('展开时应显示保留天数', () => {
      const plan = createMockPlan({ retentionDays: 60 });
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
        />
      );
      
      expect(screen.getByText('保留天数')).toBeInTheDocument();
      expect(screen.getByText(/60 天/)).toBeInTheDocument();
    });

    test('展开时应显示最大版本数', () => {
      const plan = createMockPlan({ maxVersions: 15 });
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
        />
      );
      
      expect(screen.getByText('最大版本数')).toBeInTheDocument();
      expect(screen.getByText(/15 个版本/)).toBeInTheDocument();
    });

    test('展开时应显示启用状态 - 已启用', () => {
      const plan = createMockPlan({ isEnabled: true });
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
        />
      );
      
      expect(screen.getByText('启用状态')).toBeInTheDocument();
      expect(screen.getByText('已启用')).toBeInTheDocument();
    });

    test('展开时应显示启用状态 - 已禁用', () => {
      const plan = createMockPlan({ isEnabled: false });
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
        />
      );
      
      expect(screen.getByText('启用状态')).toBeInTheDocument();
      expect(screen.getByText('已禁用')).toBeInTheDocument();
    });

    test('展开时应显示创建时间', () => {
      const plan = createMockPlan({ createdAt: '2024-01-01T00:00:00Z' });
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
        />
      );
      
      expect(screen.getByText('创建时间')).toBeInTheDocument();
    });

    test('展开时应显示上次运行时间', () => {
      const plan = createMockPlan({ lastRunTime: '2024-01-15T02:30:00Z' });
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
        />
      );
      
      expect(screen.getByText('上次运行')).toBeInTheDocument();
    });

    test('展开时应显示下次运行时间', () => {
      const plan = createMockPlan({ nextRunTime: '2024-01-16T02:30:00Z' });
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
        />
      );
      
      expect(screen.getByText('下次运行')).toBeInTheDocument();
    });

    test('展开时应显示计划 ID', () => {
      const plan = createMockPlan({ id: 'test-plan-id-123' });
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
        />
      );
      
      expect(screen.getByText('test-plan-id-123')).toBeInTheDocument();
    });
  });

  describe('边界情况处理', () => {
    test('当 lastRunTime 为 null 时应显示"从未运行"', () => {
      const plan = createMockPlan({ lastRunTime: null });
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
        />
      );
      
      expect(screen.getByText('从未运行')).toBeInTheDocument();
    });

    test('当 nextRunTime 为 null 且计划已启用时应显示"计算中..."', () => {
      const plan = createMockPlan({ nextRunTime: null, isEnabled: true });
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
        />
      );
      
      expect(screen.getByText('计算中...')).toBeInTheDocument();
    });

    test('当 nextRunTime 为 null 且计划已禁用时应显示"计划已禁用"', () => {
      const plan = createMockPlan({ nextRunTime: null, isEnabled: false });
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
        />
      );
      
      expect(screen.getByText('计划已禁用')).toBeInTheDocument();
    });

    test('收起状态时不应显示配置详情', () => {
      const plan = createMockPlan();
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={false}
          onToggle={jest.fn()}
        />
      );
      
      // 配置标签不应该显示
      expect(screen.queryByText('源路径')).not.toBeInTheDocument();
      expect(screen.queryByText('目标路径')).not.toBeInTheDocument();
      expect(screen.queryByText('备份类型')).not.toBeInTheDocument();
    });
  });

  describe('自定义类名', () => {
    test('应支持自定义 className', () => {
      const plan = createMockPlan();
      const { container } = render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={false}
          onToggle={jest.fn()}
          className="custom-panel-class"
        />
      );
      
      const panelElement = container.querySelector('.custom-panel-class');
      expect(panelElement).toBeInTheDocument();
    });
  });
});

// ============================================================================
// formatScheduleDescription 函数测试
// ============================================================================

describe('formatScheduleDescription 函数', () => {
  describe('每小时调度', () => {
    test('应正确格式化每小时调度', () => {
      const schedule: BackupSchedule = {
        frequency: 'Hourly',
        hour: 0,
        minute: 15,
      };
      
      const result = formatScheduleDescription(schedule);
      expect(result).toBe('每小时的第 15 分钟执行');
    });

    test('应正确处理 0 分钟', () => {
      const schedule: BackupSchedule = {
        frequency: 'Hourly',
        hour: 0,
        minute: 0,
      };
      
      const result = formatScheduleDescription(schedule);
      expect(result).toBe('每小时的第 0 分钟执行');
    });
  });

  describe('每天调度', () => {
    test('应正确格式化每天调度', () => {
      const schedule: BackupSchedule = {
        frequency: 'Daily',
        hour: 14,
        minute: 30,
      };
      
      const result = formatScheduleDescription(schedule);
      expect(result).toBe('每天 14:30 执行');
    });

    test('应正确处理凌晨时间', () => {
      const schedule: BackupSchedule = {
        frequency: 'Daily',
        hour: 2,
        minute: 0,
      };
      
      const result = formatScheduleDescription(schedule);
      expect(result).toBe('每天 02:00 执行');
    });

    test('应正确处理午夜时间', () => {
      const schedule: BackupSchedule = {
        frequency: 'Daily',
        hour: 0,
        minute: 0,
      };
      
      const result = formatScheduleDescription(schedule);
      expect(result).toBe('每天 00:00 执行');
    });
  });

  describe('每周调度', () => {
    test('应正确格式化周一调度', () => {
      const schedule: BackupSchedule = {
        frequency: 'Weekly',
        hour: 10,
        minute: 0,
        dayOfWeek: 1,
      };
      
      const result = formatScheduleDescription(schedule);
      expect(result).toBe('每周一 10:00 执行');
    });

    test('应正确格式化周日调度', () => {
      const schedule: BackupSchedule = {
        frequency: 'Weekly',
        hour: 23,
        minute: 59,
        dayOfWeek: 0,
      };
      
      const result = formatScheduleDescription(schedule);
      expect(result).toBe('每周日 23:59 执行');
    });

    test('应正确格式化周六调度', () => {
      const schedule: BackupSchedule = {
        frequency: 'Weekly',
        hour: 8,
        minute: 30,
        dayOfWeek: 6,
      };
      
      const result = formatScheduleDescription(schedule);
      expect(result).toBe('每周六 08:30 执行');
    });

    test('当 dayOfWeek 未定义时应默认为周日', () => {
      const schedule: BackupSchedule = {
        frequency: 'Weekly',
        hour: 12,
        minute: 0,
      };
      
      const result = formatScheduleDescription(schedule);
      expect(result).toBe('每周日 12:00 执行');
    });
  });

  describe('每月调度', () => {
    test('应正确格式化每月 1 日调度', () => {
      const schedule: BackupSchedule = {
        frequency: 'Monthly',
        hour: 3,
        minute: 0,
        dayOfMonth: 1,
      };
      
      const result = formatScheduleDescription(schedule);
      expect(result).toBe('每月 1 日 03:00 执行');
    });

    test('应正确格式化每月 15 日调度', () => {
      const schedule: BackupSchedule = {
        frequency: 'Monthly',
        hour: 18,
        minute: 45,
        dayOfMonth: 15,
      };
      
      const result = formatScheduleDescription(schedule);
      expect(result).toBe('每月 15 日 18:45 执行');
    });

    test('应正确格式化每月 31 日调度', () => {
      const schedule: BackupSchedule = {
        frequency: 'Monthly',
        hour: 0,
        minute: 0,
        dayOfMonth: 31,
      };
      
      const result = formatScheduleDescription(schedule);
      expect(result).toBe('每月 31 日 00:00 执行');
    });

    test('当 dayOfMonth 未定义时应默认为 1 日', () => {
      const schedule: BackupSchedule = {
        frequency: 'Monthly',
        hour: 6,
        minute: 30,
      };
      
      const result = formatScheduleDescription(schedule);
      expect(result).toBe('每月 1 日 06:30 执行');
    });
  });
});

// ============================================================================
// 历史记录显示测试（需求 2.3）
// ============================================================================

describe('BackupPlanDetailPanel 历史记录显示（需求 2.3）', () => {
  describe('历史记录区域渲染', () => {
    test('展开时应显示历史记录区域', () => {
      const plan = createMockPlan();
      const history = [createMockHistory()];
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
          history={history}
        />
      );
      
      expect(screen.getByText('最近执行历史')).toBeInTheDocument();
    });

    test('当没有传入历史记录时应显示空状态', () => {
      const plan = createMockPlan();
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
        />
      );
      
      expect(screen.getByText('暂无执行历史')).toBeInTheDocument();
    });

    test('当传入空历史记录数组时应显示空状态', () => {
      const plan = createMockPlan();
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
          history={[]}
        />
      );
      
      expect(screen.getByText('暂无执行历史')).toBeInTheDocument();
    });

    test('当历史记录正在加载时应显示加载状态', () => {
      const plan = createMockPlan();
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
          history={[]}
          isHistoryLoading={true}
        />
      );
      
      expect(screen.getByText('加载历史记录...')).toBeInTheDocument();
    });

    test('收起状态时不应显示历史记录', () => {
      const plan = createMockPlan();
      const history = [createMockHistory()];
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={false}
          onToggle={jest.fn()}
          history={history}
        />
      );
      
      expect(screen.queryByText('最近执行历史')).not.toBeInTheDocument();
    });
  });

  describe('历史记录内容显示', () => {
    test('应显示历史记录的状态', () => {
      const plan = createMockPlan();
      const history = [createMockHistory({ status: 'Completed' })];
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
          history={history}
        />
      );
      
      expect(screen.getByText('成功')).toBeInTheDocument();
    });

    test('应显示历史记录的文件数量', () => {
      const plan = createMockPlan();
      const history = [createMockHistory({ fileCount: 2500 })];
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
          history={history}
        />
      );
      
      expect(screen.getByText(/2,500 个文件/)).toBeInTheDocument();
    });

    test('应显示历史记录的备份大小', () => {
      const plan = createMockPlan();
      const history = [createMockHistory({ totalSize: 1024 * 1024 * 500 })]; // 500 MB
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
          history={history}
        />
      );
      
      expect(screen.getByText(/500 MB/)).toBeInTheDocument();
    });

    test('应显示失败记录的错误信息', () => {
      const plan = createMockPlan();
      const errorMessage = '磁盘空间不足';
      const history = [createMockHistory({ 
        status: 'Failed',
        errorMessage,
      })];
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
          history={history}
        />
      );
      
      expect(screen.getByText(errorMessage)).toBeInTheDocument();
    });
  });

  describe('多条历史记录', () => {
    test('应正确显示多条历史记录', () => {
      const plan = createMockPlan();
      const history = [
        createMockHistory({ id: 'h1', status: 'Completed' }),
        createMockHistory({ id: 'h2', status: 'Failed' }),
        createMockHistory({ id: 'h3', status: 'Completed' }),
      ];
      
      render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
          history={history}
        />
      );
      
      // 应该显示 3 条记录
      expect(screen.getByText(/显示最近 3 条记录/)).toBeInTheDocument();
    });
  });
});
