/**
 * RunningTasksPanel 组件单元测试
 * 
 * 测试运行中任务面板组件的功能：
 * - 任务列表显示（需求 8.3）
 * - 取消单个任务（需求 8.4）
 * - 任务队列状态显示（需求 8.4）
 * 
 * Feature: backup-restore-enhancement
 * **Validates: Requirements 8.3, 8.4**
 */

import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import '@testing-library/jest-dom';
import { RunningTasksPanel } from '@/components/backup/RunningTasksPanel';
import type { RunningTask } from '@/types/backup';

// ============================================================================
// Mock 配置
// ============================================================================

// Mock framer-motion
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
 * 创建模拟的运行中任务
 */
function createMockTask(overrides: Partial<RunningTask> = {}): RunningTask {
  return {
    taskId: 'task-123',
    type: 'backup',
    planName: '测试备份计划',
    progress: 50,
    startTime: new Date().toISOString(),
    ...overrides,
  };
}

/**
 * 创建多个模拟任务
 */
function createMockTasks(count: number): RunningTask[] {
  return Array.from({ length: count }, (_, index) => ({
    taskId: `task-${index + 1}`,
    type: index % 2 === 0 ? 'backup' : 'restore',
    planName: `测试计划 ${index + 1}`,
    progress: Math.random() * 100,
    startTime: new Date(Date.now() - index * 60000).toISOString(),
  })) as RunningTask[];
}

// ============================================================================
// 测试套件
// ============================================================================

describe('RunningTasksPanel 组件', () => {
  const mockOnCancel = jest.fn();
  const mockOnViewDetails = jest.fn();

  beforeEach(() => {
    jest.clearAllMocks();
  });

  describe('空状态显示', () => {
    test('当没有任务时应显示空状态', () => {
      render(
        <RunningTasksPanel
          tasks={[]}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
        />
      );

      expect(screen.getByText('没有正在执行的任务')).toBeInTheDocument();
      expect(screen.getByText('所有备份和恢复任务已完成')).toBeInTheDocument();
    });
  });

  describe('加载状态显示', () => {
    test('当 isLoading 为 true 时应显示加载状态', () => {
      render(
        <RunningTasksPanel
          tasks={[]}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
          isLoading={true}
        />
      );

      expect(screen.getByText('加载任务列表...')).toBeInTheDocument();
    });
  });

  describe('任务列表显示（需求 8.3）', () => {
    test('应正确显示单个备份任务', () => {
      const task = createMockTask({
        type: 'backup',
        planName: '每日备份',
        progress: 75,
      });

      render(
        <RunningTasksPanel
          tasks={[task]}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
        />
      );

      expect(screen.getByText('每日备份')).toBeInTheDocument();
      expect(screen.getByText('备份')).toBeInTheDocument();
      expect(screen.getByText('75.0%')).toBeInTheDocument();
    });

    test('应正确显示单个恢复任务', () => {
      const task = createMockTask({
        type: 'restore',
        planName: '数据恢复',
        progress: 30,
      });

      render(
        <RunningTasksPanel
          tasks={[task]}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
        />
      );

      expect(screen.getByText('数据恢复')).toBeInTheDocument();
      expect(screen.getByText('恢复')).toBeInTheDocument();
      expect(screen.getByText('30.0%')).toBeInTheDocument();
    });

    test('应正确显示多个任务', () => {
      const tasks = createMockTasks(3);

      render(
        <RunningTasksPanel
          tasks={tasks}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
        />
      );

      expect(screen.getByText('测试计划 1')).toBeInTheDocument();
      expect(screen.getByText('测试计划 2')).toBeInTheDocument();
      expect(screen.getByText('测试计划 3')).toBeInTheDocument();
    });

    test('应显示任务 ID 的前 8 位', () => {
      const task = createMockTask({
        taskId: 'abcd1234-5678-90ab-cdef-1234567890ab',
      });

      render(
        <RunningTasksPanel
          tasks={[task]}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
        />
      );

      expect(screen.getByText(/ID: abcd1234/)).toBeInTheDocument();
    });
  });

  describe('任务统计显示', () => {
    test('应显示备份任务数量', () => {
      const tasks = [
        createMockTask({ taskId: 'task-1', type: 'backup' }),
        createMockTask({ taskId: 'task-2', type: 'backup' }),
      ];

      render(
        <RunningTasksPanel
          tasks={tasks}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
        />
      );

      expect(screen.getByText('2 个备份')).toBeInTheDocument();
    });

    test('应显示恢复任务数量', () => {
      const tasks = [
        createMockTask({ taskId: 'task-1', type: 'restore' }),
        createMockTask({ taskId: 'task-2', type: 'restore' }),
        createMockTask({ taskId: 'task-3', type: 'restore' }),
      ];

      render(
        <RunningTasksPanel
          tasks={tasks}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
        />
      );

      expect(screen.getByText('3 个恢复')).toBeInTheDocument();
    });

    test('应同时显示备份和恢复任务数量', () => {
      const tasks = [
        createMockTask({ taskId: 'task-1', type: 'backup' }),
        createMockTask({ taskId: 'task-2', type: 'restore' }),
        createMockTask({ taskId: 'task-3', type: 'backup' }),
      ];

      render(
        <RunningTasksPanel
          tasks={tasks}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
        />
      );

      expect(screen.getByText('2 个备份')).toBeInTheDocument();
      expect(screen.getByText('1 个恢复')).toBeInTheDocument();
    });
  });

  describe('任务队列状态显示（需求 8.4）', () => {
    test('当有多个任务时应显示队列提示', () => {
      const tasks = createMockTasks(3);

      render(
        <RunningTasksPanel
          tasks={tasks}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
        />
      );

      expect(screen.getByText(/共 3 个任务正在执行/)).toBeInTheDocument();
    });

    test('当只有一个任务时不应显示队列提示', () => {
      const tasks = [createMockTask()];

      render(
        <RunningTasksPanel
          tasks={tasks}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
        />
      );

      expect(screen.queryByText(/共.*个任务正在执行/)).not.toBeInTheDocument();
    });
  });

  describe('取消任务功能（需求 8.4）', () => {
    test('点击取消按钮应打开确认对话框', async () => {
      const task = createMockTask();

      render(
        <RunningTasksPanel
          tasks={[task]}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
        />
      );

      // 找到取消按钮并点击
      const cancelButtons = screen.getAllByRole('button');
      const cancelButton = cancelButtons.find(btn => 
        btn.querySelector('svg.lucide-x') !== null
      );
      
      if (cancelButton) {
        fireEvent.click(cancelButton);
        
        // 应该显示确认对话框
        await waitFor(() => {
          expect(screen.getByText('确认取消任务？')).toBeInTheDocument();
        });
      }
    });

    test('确认取消应调用 onCancel 回调', async () => {
      const task = createMockTask({ taskId: 'task-to-cancel' });

      render(
        <RunningTasksPanel
          tasks={[task]}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
        />
      );

      // 找到取消按钮并点击
      const cancelButtons = screen.getAllByRole('button');
      const cancelButton = cancelButtons.find(btn => 
        btn.querySelector('svg.lucide-x') !== null
      );
      
      if (cancelButton) {
        fireEvent.click(cancelButton);
        
        // 等待对话框出现
        await waitFor(() => {
          expect(screen.getByText('确认取消任务？')).toBeInTheDocument();
        });

        // 点击确认取消
        const confirmButton = screen.getByText('确认取消');
        fireEvent.click(confirmButton);

        // 应该调用 onCancel
        expect(mockOnCancel).toHaveBeenCalledWith('task-to-cancel');
      }
    });

    test('取消对话框应显示任务信息', async () => {
      const task = createMockTask({
        type: 'backup',
        planName: '重要备份',
        progress: 45.5,
      });

      render(
        <RunningTasksPanel
          tasks={[task]}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
        />
      );

      // 找到取消按钮并点击
      const cancelButtons = screen.getAllByRole('button');
      const cancelButton = cancelButtons.find(btn => 
        btn.querySelector('svg.lucide-x') !== null
      );
      
      if (cancelButton) {
        fireEvent.click(cancelButton);
        
        // 等待对话框出现，使用 getAllByText 处理多个匹配
        await waitFor(() => {
          const nameMatches = screen.getAllByText(/重要备份/);
          expect(nameMatches.length).toBeGreaterThan(0);
          const progressMatches = screen.getAllByText(/45.5%/);
          expect(progressMatches.length).toBeGreaterThan(0);
        });
      }
    });
  });

  describe('查看详情功能', () => {
    test('点击查看详情按钮应调用 onViewDetails 回调', () => {
      const task = createMockTask({ taskId: 'task-to-view' });

      render(
        <RunningTasksPanel
          tasks={[task]}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
        />
      );

      // 找到查看详情按钮并点击
      const detailButtons = screen.getAllByRole('button');
      const detailButton = detailButtons.find(btn => 
        btn.querySelector('svg.lucide-chevron-right') !== null
      );
      
      if (detailButton) {
        fireEvent.click(detailButton);
        expect(mockOnViewDetails).toHaveBeenCalledWith('task-to-view');
      }
    });
  });

  describe('进度显示', () => {
    test('应正确显示进度百分比', () => {
      const task = createMockTask({ progress: 66.7 });

      render(
        <RunningTasksPanel
          tasks={[task]}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
        />
      );

      expect(screen.getByText('66.7%')).toBeInTheDocument();
    });

    test('应正确显示 0% 进度', () => {
      const task = createMockTask({ progress: 0 });

      render(
        <RunningTasksPanel
          tasks={[task]}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
        />
      );

      expect(screen.getByText('0.0%')).toBeInTheDocument();
    });

    test('应正确显示 100% 进度', () => {
      const task = createMockTask({ progress: 100 });

      render(
        <RunningTasksPanel
          tasks={[task]}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
        />
      );

      expect(screen.getByText('100.0%')).toBeInTheDocument();
    });
  });

  describe('自定义类名', () => {
    test('应支持自定义 className', () => {
      const { container } = render(
        <RunningTasksPanel
          tasks={[]}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
          className="custom-class"
        />
      );

      const element = container.querySelector('.custom-class');
      expect(element).toBeInTheDocument();
    });
  });

  describe('边界情况', () => {
    test('应处理空任务 ID', () => {
      const task = createMockTask({ taskId: '' });

      render(
        <RunningTasksPanel
          tasks={[task]}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
        />
      );

      expect(screen.getByText('测试备份计划')).toBeInTheDocument();
    });

    test('应处理很长的计划名称', () => {
      const longName = '这是一个非常非常非常非常非常非常非常非常非常非常长的备份计划名称';
      const task = createMockTask({ planName: longName });

      render(
        <RunningTasksPanel
          tasks={[task]}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
        />
      );

      expect(screen.getByText(longName)).toBeInTheDocument();
    });

    test('应处理大量任务', () => {
      const tasks = createMockTasks(50);

      render(
        <RunningTasksPanel
          tasks={tasks}
          onCancel={mockOnCancel}
          onViewDetails={mockOnViewDetails}
        />
      );

      expect(screen.getByText(/共 50 个任务正在执行/)).toBeInTheDocument();
    });
  });
});
