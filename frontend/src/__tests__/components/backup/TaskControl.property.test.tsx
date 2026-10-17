/**
 * 任务控制属性测试
 * 
 * Feature: backup-restore-enhancement
 * 属性 20: 任务取消后状态更新
 * 属性 21: 运行中任务列表完整性
 * 
 * **验证: 需求 8.2, 8.3**
 */

import * as fc from 'fast-check';
import type { RunningTask, BackupStatus } from '@/types/backup';

// ============================================
// 测试辅助函数
// ============================================

/**
 * 模拟任务取消后的状态更新
 * 需求: 属性 20 - 任务取消后状态更新
 */
function cancelTask(
  tasks: Map<string, { status: BackupStatus }>,
  taskId: string
): { success: boolean; newStatus: BackupStatus | null } {
  const task = tasks.get(taskId);
  
  if (!task) {
    return { success: false, newStatus: null };
  }
  
  if (task.status !== 'Running') {
    return { success: false, newStatus: task.status };
  }
  
  // 更新状态为已取消
  task.status = 'Cancelled';
  tasks.set(taskId, task);
  
  return { success: true, newStatus: 'Cancelled' };
}

/**
 * 获取运行中任务列表
 * 需求: 属性 21 - 运行中任务列表完整性
 */
function getRunningTasks(
  allTasks: Array<{ taskId: string; status: BackupStatus; planName: string; progress: number; startTime: string }>
): RunningTask[] {
  return allTasks
    .filter(task => task.status === 'Running')
    .map(task => ({
      taskId: task.taskId,
      type: 'backup' as const,
      planName: task.planName,
      progress: task.progress,
      startTime: task.startTime
    }));
}

/**
 * 验证任务列表只包含运行中的任务
 */
function validateRunningTasksList(
  runningTasks: RunningTask[],
  allTasks: Array<{ taskId: string; status: BackupStatus }>
): boolean {
  // 所有返回的任务都应该是运行中状态
  const runningTaskIds = new Set(runningTasks.map(t => t.taskId));
  
  for (const task of allTasks) {
    if (task.status === 'Running') {
      // 运行中的任务应该在列表中
      if (!runningTaskIds.has(task.taskId)) {
        return false;
      }
    } else {
      // 非运行中的任务不应该在列表中
      if (runningTaskIds.has(task.taskId)) {
        return false;
      }
    }
  }
  
  return true;
}

// ============================================
// 生成器
// ============================================

/**
 * 备份状态生成器
 */
const backupStatusArb = fc.constantFrom(
  'Pending', 'Running', 'Completed', 'Failed', 'Cancelled'
) as fc.Arbitrary<BackupStatus>;

/**
 * 任务生成器
 */
const taskArb = fc.record({
  taskId: fc.uuid(),
  status: backupStatusArb,
  planName: fc.string({ minLength: 1, maxLength: 50 }),
  progress: fc.integer({ min: 0, max: 100 }),
  startTime: fc.constant(new Date().toISOString())
});

/**
 * 任务列表生成器
 */
const tasksArb = fc.array(taskArb, { minLength: 0, maxLength: 20 });

/**
 * 包含至少一个运行中任务的列表生成器
 */
const tasksWithRunningArb = fc.tuple(
  fc.array(taskArb, { minLength: 0, maxLength: 10 }),
  fc.record({
    taskId: fc.uuid(),
    status: fc.constant('Running' as BackupStatus),
    planName: fc.string({ minLength: 1, maxLength: 50 }),
    progress: fc.integer({ min: 0, max: 100 }),
    startTime: fc.constant(new Date().toISOString())
  }),
  fc.array(taskArb, { minLength: 0, maxLength: 10 })
).map(([before, running, after]) => [...before, running, ...after]);

// ============================================
// 属性测试
// ============================================

describe('任务控制属性测试', () => {
  /**
   * 属性 20: 任务取消后状态更新
   * 
   * *对于任意* 正在执行的任务，取消操作后任务状态应变为 'Cancelled'。
   * 
   * **验证: 需求 8.2**
   */
  describe('属性 20: 任务取消后状态更新', () => {
    it('取消运行中的任务后状态应变为 Cancelled', () => {
      fc.assert(
        fc.property(
          fc.uuid(),
          fc.string({ minLength: 1, maxLength: 50 }),
          (taskId, _planName) => {
            const tasks = new Map<string, { status: BackupStatus }>();
            tasks.set(taskId, { status: 'Running' });
            
            const result = cancelTask(tasks, taskId);
            
            return result.success && result.newStatus === 'Cancelled';
          }
        ),
        { numRuns: 100 }
      );
    });

    it('取消不存在的任务应返回失败', () => {
      fc.assert(
        fc.property(
          fc.uuid(),
          fc.uuid(),
          (existingTaskId, nonExistingTaskId) => {
            fc.pre(existingTaskId !== nonExistingTaskId);
            
            const tasks = new Map<string, { status: BackupStatus }>();
            tasks.set(existingTaskId, { status: 'Running' });
            
            const result = cancelTask(tasks, nonExistingTaskId);
            
            return !result.success && result.newStatus === null;
          }
        ),
        { numRuns: 100 }
      );
    });

    it('取消非运行中的任务应返回失败', () => {
      fc.assert(
        fc.property(
          fc.uuid(),
          fc.constantFrom('Pending', 'Completed', 'Failed', 'Cancelled') as fc.Arbitrary<BackupStatus>,
          (taskId, status) => {
            const tasks = new Map<string, { status: BackupStatus }>();
            tasks.set(taskId, { status });
            
            const result = cancelTask(tasks, taskId);
            
            return !result.success && result.newStatus === status;
          }
        ),
        { numRuns: 100 }
      );
    });

    it('取消后任务状态应持久化', () => {
      fc.assert(
        fc.property(
          fc.uuid(),
          (taskId) => {
            const tasks = new Map<string, { status: BackupStatus }>();
            tasks.set(taskId, { status: 'Running' });
            
            cancelTask(tasks, taskId);
            
            // 验证状态已更新
            const task = tasks.get(taskId);
            return task?.status === 'Cancelled';
          }
        ),
        { numRuns: 100 }
      );
    });
  });

  /**
   * 属性 21: 运行中任务列表完整性
   * 
   * *对于任意* 任务集合，运行中任务列表应包含且仅包含 status='Running' 的任务。
   * 
   * **验证: 需求 8.3**
   */
  describe('属性 21: 运行中任务列表完整性', () => {
    it('运行中任务列表应只包含 Running 状态的任务', () => {
      fc.assert(
        fc.property(tasksArb, (allTasks) => {
          const runningTasks = getRunningTasks(allTasks);
          
          // 所有返回的任务都应该是运行中状态
          return runningTasks.every(rt => {
            const original = allTasks.find(t => t.taskId === rt.taskId);
            return original?.status === 'Running';
          });
        }),
        { numRuns: 100 }
      );
    });

    it('所有 Running 状态的任务都应在列表中', () => {
      fc.assert(
        fc.property(tasksArb, (allTasks) => {
          const runningTasks = getRunningTasks(allTasks);
          const runningTaskIds = new Set(runningTasks.map(t => t.taskId));
          
          // 所有运行中的任务都应该在列表中
          return allTasks
            .filter(t => t.status === 'Running')
            .every(t => runningTaskIds.has(t.taskId));
        }),
        { numRuns: 100 }
      );
    });

    it('非 Running 状态的任务不应在列表中', () => {
      fc.assert(
        fc.property(tasksArb, (allTasks) => {
          const runningTasks = getRunningTasks(allTasks);
          const runningTaskIds = new Set(runningTasks.map(t => t.taskId));
          
          // 非运行中的任务不应该在列表中
          return allTasks
            .filter(t => t.status !== 'Running')
            .every(t => !runningTaskIds.has(t.taskId));
        }),
        { numRuns: 100 }
      );
    });

    it('运行中任务列表长度应等于 Running 状态任务数量', () => {
      fc.assert(
        fc.property(tasksArb, (allTasks) => {
          const runningTasks = getRunningTasks(allTasks);
          const expectedCount = allTasks.filter(t => t.status === 'Running').length;
          
          return runningTasks.length === expectedCount;
        }),
        { numRuns: 100 }
      );
    });

    it('运行中任务列表验证应通过', () => {
      fc.assert(
        fc.property(tasksArb, (allTasks) => {
          const runningTasks = getRunningTasks(allTasks);
          return validateRunningTasksList(runningTasks, allTasks);
        }),
        { numRuns: 100 }
      );
    });

    it('空任务列表应返回空的运行中任务列表', () => {
      const runningTasks = getRunningTasks([]);
      expect(runningTasks).toHaveLength(0);
    });

    it('包含运行中任务的列表应返回非空结果', () => {
      fc.assert(
        fc.property(tasksWithRunningArb, (allTasks) => {
          const runningTasks = getRunningTasks(allTasks);
          return runningTasks.length > 0;
        }),
        { numRuns: 100 }
      );
    });
  });

  /**
   * 任务信息完整性测试
   */
  describe('任务信息完整性', () => {
    it('运行中任务应包含所有必要字段', () => {
      fc.assert(
        fc.property(tasksWithRunningArb, (allTasks) => {
          const runningTasks = getRunningTasks(allTasks);
          
          return runningTasks.every(task => 
            task.taskId !== undefined &&
            task.type !== undefined &&
            task.planName !== undefined &&
            task.progress !== undefined &&
            task.startTime !== undefined
          );
        }),
        { numRuns: 100 }
      );
    });

    it('进度值应在 0-100 范围内', () => {
      fc.assert(
        fc.property(tasksWithRunningArb, (allTasks) => {
          const runningTasks = getRunningTasks(allTasks);
          
          return runningTasks.every(task => 
            task.progress >= 0 && task.progress <= 100
          );
        }),
        { numRuns: 100 }
      );
    });

    it('任务类型应为 backup 或 restore', () => {
      fc.assert(
        fc.property(tasksWithRunningArb, (allTasks) => {
          const runningTasks = getRunningTasks(allTasks);
          
          return runningTasks.every(task => 
            task.type === 'backup' || task.type === 'restore'
          );
        }),
        { numRuns: 100 }
      );
    });
  });
});
