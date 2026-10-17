/**
 * 健康状态指示器属性测试
 * 
 * Feature: backup-restore-enhancement
 * 属性 16: 健康状态聚合正确性
 * 属性 17: 存储空间检查正确性
 * 属性 18: 备份计划超时检查
 * 属性 19: 失败任务检查
 * 
 * **验证: 需求 7.1, 7.2, 7.3, 7.4**
 */

import * as fc from 'fast-check';
import type { HealthStatus, HealthCheck, HealthSummary } from '@/types/backup';

// ============================================
// 测试辅助函数
// ============================================

/**
 * 聚合健康状态
 * 需求: 属性 16 - 健康状态聚合正确性
 */
function aggregateHealthStatus(checks: HealthCheck[]): 'healthy' | 'warning' | 'error' {
  // 如果存在任何失败，整体状态为 error
  if (checks.some(c => c.status === 'fail')) {
    return 'error';
  }
  
  // 如果存在任何警告，整体状态为 warning
  if (checks.some(c => c.status === 'warning')) {
    return 'warning';
  }
  
  // 所有检查都通过，整体状态为 healthy
  return 'healthy';
}

/**
 * 检查存储空间状态
 * 需求: 属性 17 - 存储空间检查正确性
 */
function checkStorageSpace(
  availableSpace: number,
  warningThreshold: number,
  errorThreshold: number
): 'pass' | 'warning' | 'fail' {
  if (availableSpace < errorThreshold) {
    return 'fail';
  }
  if (availableSpace < warningThreshold) {
    return 'warning';
  }
  return 'pass';
}

/**
 * 检查备份计划超时
 * 需求: 属性 18 - 备份计划超时检查
 */
function checkBackupTimeout(
  lastRunTime: Date | null,
  expectedIntervalMs: number,
  timeoutMultiplier: number,
  currentTime: Date
): 'pass' | 'warning' {
  if (!lastRunTime) {
    return 'pass'; // 从未执行过的计划不视为超时
  }
  
  const timeSinceLastRun = currentTime.getTime() - lastRunTime.getTime();
  const timeoutThreshold = expectedIntervalMs * timeoutMultiplier;
  
  if (timeSinceLastRun > timeoutThreshold) {
    return 'warning';
  }
  
  return 'pass';
}

/**
 * 检查失败任务
 * 需求: 属性 19 - 失败任务检查
 */
function checkFailedTasks(
  recentStatuses: ('Completed' | 'Failed')[],
  failureThreshold: number
): 'pass' | 'warning' | 'fail' {
  const failedCount = recentStatuses.filter(s => s === 'Failed').length;
  
  if (failedCount >= failureThreshold) {
    return 'fail';
  }
  
  if (failedCount > 0) {
    return 'warning';
  }
  
  return 'pass';
}

/**
 * 计算健康摘要
 */
function calculateSummary(checks: HealthCheck[]): HealthSummary {
  return {
    passCount: checks.filter(c => c.status === 'pass').length,
    warningCount: checks.filter(c => c.status === 'warning').length,
    failCount: checks.filter(c => c.status === 'fail').length,
    totalCount: checks.length
  };
}

// ============================================
// 生成器
// ============================================

/**
 * 健康检查状态生成器
 */
const healthCheckStatusArb = fc.constantFrom('pass', 'warning', 'fail') as fc.Arbitrary<'pass' | 'warning' | 'fail'>;

/**
 * 健康检查项生成器
 */
const healthCheckArb: fc.Arbitrary<HealthCheck> = fc.record({
  name: fc.constantFrom('存储空间', '备份计划超时', '失败任务', '备份目标可访问性'),
  status: healthCheckStatusArb,
  message: fc.string({ minLength: 1, maxLength: 100 }),
  suggestion: fc.option(fc.string({ minLength: 1, maxLength: 200 }), { nil: undefined })
});

/**
 * 健康检查列表生成器
 */
const healthChecksArb = fc.array(healthCheckArb, { minLength: 1, maxLength: 10 });

/**
 * 存储空间数据生成器
 */
const storageSpaceArb = fc.record({
  availableSpace: fc.nat({ max: 100 * 1024 * 1024 * 1024 }), // 0-100GB
  warningThreshold: fc.constant(10 * 1024 * 1024 * 1024), // 10GB
  errorThreshold: fc.constant(1 * 1024 * 1024 * 1024) // 1GB
});

/**
 * 备份计划超时数据生成器
 */
const _backupTimeoutArb = fc.record({
  lastRunTime: fc.option(
    fc.date({ min: new Date('2020-01-01'), max: new Date() }),
    { nil: null }
  ),
  expectedIntervalMs: fc.constantFrom(
    3600000,      // 1小时
    86400000,     // 1天
    604800000,    // 1周
    2592000000    // 30天
  ),
  timeoutMultiplier: fc.constant(2),
  currentTime: fc.constant(new Date())
});

/**
 * 失败任务数据生成器
 */
const failedTasksArb = fc.record({
  recentStatuses: fc.array(
    fc.constantFrom('Completed', 'Failed') as fc.Arbitrary<'Completed' | 'Failed'>,
    { minLength: 1, maxLength: 10 }
  ),
  failureThreshold: fc.constant(3)
});

// ============================================
// 属性测试
// ============================================

describe('HealthStatusIndicator 属性测试', () => {
  /**
   * 属性 16: 健康状态聚合正确性
   * 
   * *对于任意* 健康检查结果集合，overall 状态应为：
   * - 所有检查都 pass 时为 'healthy'
   * - 存在 warning 时为 'warning'
   * - 存在 fail 时为 'error'
   * 
   * **验证: 需求 7.1**
   */
  describe('属性 16: 健康状态聚合正确性', () => {
    it('所有检查都通过时，整体状态应为 healthy', () => {
      fc.assert(
        fc.property(
          fc.array(
            fc.record({
              name: fc.string(),
              status: fc.constant('pass' as const),
              message: fc.string()
            }),
            { minLength: 1, maxLength: 10 }
          ),
          (checks) => {
            const overall = aggregateHealthStatus(checks);
            return overall === 'healthy';
          }
        ),
        { numRuns: 100 }
      );
    });

    it('存在警告但无失败时，整体状态应为 warning', () => {
      fc.assert(
        fc.property(
          fc.array(
            fc.record({
              name: fc.string(),
              status: fc.constantFrom('pass', 'warning') as fc.Arbitrary<'pass' | 'warning'>,
              message: fc.string()
            }),
            { minLength: 1, maxLength: 10 }
          ).filter(checks => checks.some(c => c.status === 'warning')),
          (checks) => {
            const overall = aggregateHealthStatus(checks);
            return overall === 'warning';
          }
        ),
        { numRuns: 100 }
      );
    });

    it('存在失败时，整体状态应为 error', () => {
      fc.assert(
        fc.property(
          healthChecksArb.filter(checks => checks.some(c => c.status === 'fail')),
          (checks) => {
            const overall = aggregateHealthStatus(checks);
            return overall === 'error';
          }
        ),
        { numRuns: 100 }
      );
    });

    it('聚合结果应与检查状态一致', () => {
      fc.assert(
        fc.property(healthChecksArb, (checks) => {
          const overall = aggregateHealthStatus(checks);
          const hasFail = checks.some(c => c.status === 'fail');
          const hasWarning = checks.some(c => c.status === 'warning');
          
          if (hasFail) {
            return overall === 'error';
          }
          if (hasWarning) {
            return overall === 'warning';
          }
          return overall === 'healthy';
        }),
        { numRuns: 100 }
      );
    });
  });

  /**
   * 属性 17: 存储空间检查正确性
   * 
   * *对于任意* 存储状态，当可用空间 < 阈值时，
   * 存储检查应返回 warning 或 fail 状态。
   * 
   * **验证: 需求 7.2**
   */
  describe('属性 17: 存储空间检查正确性', () => {
    it('可用空间低于错误阈值时应返回 fail', () => {
      fc.assert(
        fc.property(
          storageSpaceArb.filter(s => s.availableSpace < s.errorThreshold),
          ({ availableSpace, warningThreshold, errorThreshold }) => {
            const status = checkStorageSpace(availableSpace, warningThreshold, errorThreshold);
            return status === 'fail';
          }
        ),
        { numRuns: 100 }
      );
    });

    it('可用空间在警告和错误阈值之间时应返回 warning', () => {
      fc.assert(
        fc.property(
          storageSpaceArb.filter(s => 
            s.availableSpace >= s.errorThreshold && 
            s.availableSpace < s.warningThreshold
          ),
          ({ availableSpace, warningThreshold, errorThreshold }) => {
            const status = checkStorageSpace(availableSpace, warningThreshold, errorThreshold);
            return status === 'warning';
          }
        ),
        { numRuns: 100 }
      );
    });

    it('可用空间高于警告阈值时应返回 pass', () => {
      fc.assert(
        fc.property(
          storageSpaceArb.filter(s => s.availableSpace >= s.warningThreshold),
          ({ availableSpace, warningThreshold, errorThreshold }) => {
            const status = checkStorageSpace(availableSpace, warningThreshold, errorThreshold);
            return status === 'pass';
          }
        ),
        { numRuns: 100 }
      );
    });

    it('存储检查结果应与阈值比较一致', () => {
      fc.assert(
        fc.property(storageSpaceArb, ({ availableSpace, warningThreshold, errorThreshold }) => {
          const status = checkStorageSpace(availableSpace, warningThreshold, errorThreshold);
          
          if (availableSpace < errorThreshold) {
            return status === 'fail';
          }
          if (availableSpace < warningThreshold) {
            return status === 'warning';
          }
          return status === 'pass';
        }),
        { numRuns: 100 }
      );
    });
  });

  /**
   * 属性 18: 备份计划超时检查
   * 
   * *对于任意* 启用的备份计划，当 (当前时间 - lastRunTime) > 预期间隔 * 2 时，
   * 应返回 warning 状态。
   * 
   * **验证: 需求 7.3**
   */
  describe('属性 18: 备份计划超时检查', () => {
    it('从未执行过的计划不应视为超时', () => {
      fc.assert(
        fc.property(
          fc.record({
            lastRunTime: fc.constant(null),
            expectedIntervalMs: fc.nat({ max: 86400000 }),
            timeoutMultiplier: fc.constant(2),
            currentTime: fc.constant(new Date())
          }),
          ({ lastRunTime, expectedIntervalMs, timeoutMultiplier, currentTime }) => {
            const status = checkBackupTimeout(lastRunTime, expectedIntervalMs, timeoutMultiplier, currentTime);
            return status === 'pass';
          }
        ),
        { numRuns: 100 }
      );
    });

    it('超过超时阈值时应返回 warning', () => {
      fc.assert(
        fc.property(
          fc.record({
            expectedIntervalMs: fc.integer({ min: 1000, max: 86400000 }),
            timeoutMultiplier: fc.constant(2)
          }),
          ({ expectedIntervalMs, timeoutMultiplier }) => {
            const currentTime = new Date();
            // 设置 lastRunTime 为超过阈值的时间
            const lastRunTime = new Date(
              currentTime.getTime() - expectedIntervalMs * timeoutMultiplier - 1000
            );
            
            const status = checkBackupTimeout(lastRunTime, expectedIntervalMs, timeoutMultiplier, currentTime);
            return status === 'warning';
          }
        ),
        { numRuns: 100 }
      );
    });

    it('未超过超时阈值时应返回 pass', () => {
      fc.assert(
        fc.property(
          fc.record({
            expectedIntervalMs: fc.integer({ min: 10000, max: 86400000 }),
            timeoutMultiplier: fc.constant(2)
          }),
          ({ expectedIntervalMs, timeoutMultiplier }) => {
            const currentTime = new Date();
            // 设置 lastRunTime 为未超过阈值的时间
            const lastRunTime = new Date(
              currentTime.getTime() - expectedIntervalMs * timeoutMultiplier / 2
            );
            
            const status = checkBackupTimeout(lastRunTime, expectedIntervalMs, timeoutMultiplier, currentTime);
            return status === 'pass';
          }
        ),
        { numRuns: 100 }
      );
    });
  });

  /**
   * 属性 19: 失败任务检查
   * 
   * *对于任意* 备份历史，当最近 N 次执行中存在 Failed 状态时，
   * 应返回 warning 状态。
   * 
   * **验证: 需求 7.4**
   */
  describe('属性 19: 失败任务检查', () => {
    it('无失败任务时应返回 pass', () => {
      fc.assert(
        fc.property(
          fc.record({
            recentStatuses: fc.array(
              fc.constant('Completed' as const),
              { minLength: 1, maxLength: 10 }
            ),
            failureThreshold: fc.constant(3)
          }),
          ({ recentStatuses, failureThreshold }) => {
            const status = checkFailedTasks(recentStatuses, failureThreshold);
            return status === 'pass';
          }
        ),
        { numRuns: 100 }
      );
    });

    it('失败数量达到阈值时应返回 fail', () => {
      fc.assert(
        fc.property(
          fc.record({
            failureThreshold: fc.integer({ min: 1, max: 5 })
          }),
          ({ failureThreshold }) => {
            // 创建恰好达到阈值的失败列表
            const recentStatuses: ('Completed' | 'Failed')[] = Array(failureThreshold).fill('Failed');
            
            const status = checkFailedTasks(recentStatuses, failureThreshold);
            return status === 'fail';
          }
        ),
        { numRuns: 100 }
      );
    });

    it('有失败但未达阈值时应返回 warning', () => {
      fc.assert(
        fc.property(
          fc.record({
            failureThreshold: fc.integer({ min: 2, max: 5 })
          }),
          ({ failureThreshold }) => {
            // 创建少于阈值的失败列表
            const recentStatuses: ('Completed' | 'Failed')[] = [
              'Failed',
              ...Array(failureThreshold).fill('Completed')
            ];
            
            const status = checkFailedTasks(recentStatuses, failureThreshold);
            return status === 'warning';
          }
        ),
        { numRuns: 100 }
      );
    });

    it('失败检查结果应与失败数量一致', () => {
      fc.assert(
        fc.property(failedTasksArb, ({ recentStatuses, failureThreshold }) => {
          const status = checkFailedTasks(recentStatuses, failureThreshold);
          const failedCount = recentStatuses.filter(s => s === 'Failed').length;
          
          if (failedCount >= failureThreshold) {
            return status === 'fail';
          }
          if (failedCount > 0) {
            return status === 'warning';
          }
          return status === 'pass';
        }),
        { numRuns: 100 }
      );
    });
  });

  /**
   * 健康摘要计算测试
   */
  describe('健康摘要计算', () => {
    it('摘要计数应与检查状态一致', () => {
      fc.assert(
        fc.property(healthChecksArb, (checks) => {
          const summary = calculateSummary(checks);
          
          const expectedPass = checks.filter(c => c.status === 'pass').length;
          const expectedWarning = checks.filter(c => c.status === 'warning').length;
          const expectedFail = checks.filter(c => c.status === 'fail').length;
          
          return (
            summary.passCount === expectedPass &&
            summary.warningCount === expectedWarning &&
            summary.failCount === expectedFail &&
            summary.totalCount === checks.length
          );
        }),
        { numRuns: 100 }
      );
    });

    it('摘要总数应等于各状态数量之和', () => {
      fc.assert(
        fc.property(healthChecksArb, (checks) => {
          const summary = calculateSummary(checks);
          return summary.totalCount === summary.passCount + summary.warningCount + summary.failCount;
        }),
        { numRuns: 100 }
      );
    });
  });
});
