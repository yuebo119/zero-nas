/**
 * BackupPlanDetailPanel 组件属性测试
 * 
 * 使用 fast-check 进行属性测试，验证详情面板的历史记录限制和配置完整性。
 * 
 * Feature: backup-restore-enhancement
 * Property 3: 详情面板历史记录限制
 * Property 4: 详情面板配置完整性
 * **Validates: Requirements 2.2, 2.3**
 */

import * as fc from 'fast-check';
import { render, screen } from '@testing-library/react';
import '@testing-library/jest-dom';
import { BackupPlanDetailPanel } from '@/components/backup/BackupPlanDetailPanel';
import { PlanHistoryList, processHistoryRecords, MAX_HISTORY_COUNT } from '@/components/backup/PlanHistoryList';
import type { BackupPlan, BackupHistory, BackupSchedule, BackupType, BackupStatus, ScheduleFrequency } from '@/types/backup';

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

// ============================================================================
// 生成器定义
// ============================================================================


/**
 * 生成有效的 ISO 日期字符串
 */
const validIsoDateArbitrary = fc.integer({
  min: new Date('2020-01-01T00:00:00Z').getTime(),
  max: new Date('2030-12-31T23:59:59Z').getTime(),
}).map(timestamp => new Date(timestamp).toISOString());

/**
 * 生成可选的 ISO 日期字符串（可能为 null）
 */
const optionalIsoDateArbitrary = fc.option(validIsoDateArbitrary, { nil: null });

/**
 * 备份类型生成器
 */
const backupTypeArbitrary: fc.Arbitrary<BackupType> = fc.constantFrom('Full', 'Incremental');

/**
 * 备份状态生成器
 */
const backupStatusArbitrary: fc.Arbitrary<BackupStatus> = fc.constantFrom(
  'Pending', 'Running', 'Completed', 'Failed', 'Cancelled'
);

/**
 * 调度频率生成器
 */
const scheduleFrequencyArbitrary: fc.Arbitrary<ScheduleFrequency> = fc.constantFrom(
  'Hourly', 'Daily', 'Weekly', 'Monthly'
);

/**
 * 调度配置生成器
 */
const backupScheduleArbitrary: fc.Arbitrary<BackupSchedule> = fc.record({
  frequency: scheduleFrequencyArbitrary,
  hour: fc.integer({ min: 0, max: 23 }),
  minute: fc.integer({ min: 0, max: 59 }),
  dayOfWeek: fc.option(fc.integer({ min: 0, max: 6 }), { nil: undefined }),
  dayOfMonth: fc.option(fc.integer({ min: 1, max: 31 }), { nil: undefined }),
});


/**
 * 文件路径生成器
 * 生成类似真实文件路径的字符串
 */
const filePathArbitrary = fc.array(
  fc.string({ minLength: 1, maxLength: 20 }).filter(s => /^[a-z0-9_-]+$/.test(s)),
  { minLength: 1, maxLength: 5 }
).chain(parts => {
  // 如果数组为空，返回根路径
  if (parts.length === 0) {
    return fc.constant('/root');
  }
  return fc.constant('/' + parts.join('/'));
});

/**
 * BackupPlan 数据生成器
 * 
 * 生成符合 BackupPlan 接口的任意数据，用于属性测试。
 */
const backupPlanArbitrary: fc.Arbitrary<BackupPlan> = fc.record({
  id: fc.uuid(),
  name: fc.string({ minLength: 1, maxLength: 50 }),
  sourcePath: filePathArbitrary,
  destinationPath: filePathArbitrary,
  type: backupTypeArbitrary,
  schedule: backupScheduleArbitrary,
  isEnabled: fc.boolean(),
  retentionDays: fc.integer({ min: 1, max: 365 }),
  maxVersions: fc.integer({ min: 1, max: 100 }),
  lastRunTime: optionalIsoDateArbitrary,
  nextRunTime: optionalIsoDateArbitrary,
  lastStatus: backupStatusArbitrary,
  createdAt: validIsoDateArbitrary,
});


/**
 * BackupHistory 数据生成器
 * 
 * 生成符合 BackupHistory 接口的任意数据，用于属性测试。
 */
const backupHistoryArbitrary: fc.Arbitrary<BackupHistory> = fc.record({
  id: fc.uuid(),
  planId: fc.uuid(),
  planName: fc.string({ minLength: 1, maxLength: 50 }),
  type: backupTypeArbitrary,
  status: backupStatusArbitrary,
  startTime: validIsoDateArbitrary,
  endTime: optionalIsoDateArbitrary,
  totalSize: fc.nat({ max: Number.MAX_SAFE_INTEGER }),
  fileCount: fc.nat({ max: 1000000 }),
  errorMessage: fc.option(fc.string({ minLength: 1, maxLength: 200 }), { nil: null }),
  backupPath: filePathArbitrary,
  speed: fc.nat({ max: 1024 * 1024 * 100 }), // 最大 100 MB/s
  peakSpeed: fc.nat({ max: 1024 * 1024 * 200 }), // 最大 200 MB/s
  warningCount: fc.nat({ max: 100 }),
  errorCount: fc.nat({ max: 100 }),
});

/**
 * 生成指定数量的历史记录数组
 */
const historyArrayArbitrary = (minLength: number, maxLength: number): fc.Arbitrary<BackupHistory[]> =>
  fc.array(backupHistoryArbitrary, { minLength, maxLength });


// ============================================================================
// 属性测试套件 - 属性 3：详情面板历史记录限制
// ============================================================================

describe('Feature: backup-restore-enhancement, Property 3: 详情面板历史记录限制', () => {
  /**
   * 属性测试：历史记录数量限制
   * 
   * 对于任意备份计划，详情面板显示的历史记录数量应 <= 5。
   * 
   * **Validates: Requirements 2.3**
   */
  test('对于任意历史记录数组，处理后的数量应 <= 5', () => {
    fc.assert(
      fc.property(
        historyArrayArbitrary(0, 20), // 生成 0-20 条历史记录
        (history) => {
          const processed = processHistoryRecords(history);
          
          // 验证处理后的数量不超过 MAX_HISTORY_COUNT (5)
          return processed.length <= MAX_HISTORY_COUNT;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：历史记录数量正确性
   * 
   * 当原始历史记录数量 <= 5 时，处理后数量应等于原始数量。
   * 当原始历史记录数量 > 5 时，处理后数量应等于 5。
   * 
   * **Validates: Requirements 2.3**
   */
  test('处理后的历史记录数量应为 min(原始数量, 5)', () => {
    fc.assert(
      fc.property(
        historyArrayArbitrary(0, 20),
        (history) => {
          const processed = processHistoryRecords(history);
          const expectedLength = Math.min(history.length, MAX_HISTORY_COUNT);
          
          return processed.length === expectedLength;
        }
      ),
      { numRuns: 100 }
    );
  });


  /**
   * 属性测试：历史记录按时间倒序排列
   * 
   * 对于任意历史记录数组，处理后应按 startTime 倒序排列（最新的在前）。
   * 
   * **Validates: Requirements 2.3**
   */
  test('处理后的历史记录应按时间倒序排列（最新的在前）', () => {
    fc.assert(
      fc.property(
        historyArrayArbitrary(2, 20), // 至少 2 条才能验证排序
        (history) => {
          const processed = processHistoryRecords(history);
          
          // 验证排序：每条记录的 startTime 应 >= 下一条的 startTime
          for (let i = 0; i < processed.length - 1; i++) {
            const currentTime = new Date(processed[i].startTime).getTime();
            const nextTime = new Date(processed[i + 1].startTime).getTime();
            
            if (currentTime < nextTime) {
              return false; // 排序错误
            }
          }
          
          return true;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：处理后的记录应来自原始数组
   * 
   * 处理后的每条记录都应该存在于原始数组中。
   * 
   * **Validates: Requirements 2.3**
   */
  test('处理后的记录应全部来自原始数组', () => {
    fc.assert(
      fc.property(
        historyArrayArbitrary(0, 20),
        (history) => {
          const processed = processHistoryRecords(history);
          const originalIds = new Set(history.map(h => h.id));
          
          // 验证每条处理后的记录都在原始数组中
          return processed.every(record => originalIds.has(record.id));
        }
      ),
      { numRuns: 100 }
    );
  });


  /**
   * 属性测试：处理后应保留最新的 5 条记录
   * 
   * 当原始数组超过 5 条时，处理后应保留时间最新的 5 条。
   * 
   * **Validates: Requirements 2.3**
   */
  test('当超过 5 条时，应保留时间最新的 5 条记录', () => {
    fc.assert(
      fc.property(
        historyArrayArbitrary(6, 20), // 超过 5 条
        (history) => {
          const processed = processHistoryRecords(history);
          
          // 获取原始数组中时间最新的 5 条
          const sortedOriginal = [...history].sort((a, b) => {
            return new Date(b.startTime).getTime() - new Date(a.startTime).getTime();
          });
          const expectedTop5 = sortedOriginal.slice(0, 5);
          const expectedIds = new Set(expectedTop5.map(h => h.id));
          
          // 验证处理后的记录 ID 与预期一致
          const processedIds = new Set(processed.map(h => h.id));
          
          if (processedIds.size !== expectedIds.size) return false;
          
          for (const id of processedIds) {
            if (!expectedIds.has(id)) return false;
          }
          
          return true;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：空数组处理
   * 
   * 空历史记录数组应返回空数组。
   * 
   * **Validates: Requirements 2.3**
   */
  test('空历史记录数组应返回空数组', () => {
    const processed = processHistoryRecords([]);
    expect(processed).toEqual([]);
    expect(processed.length).toBe(0);
  });


  /**
   * 属性测试：PlanHistoryList 组件渲染历史记录数量限制
   * 
   * 对于任意历史记录数组，PlanHistoryList 组件渲染的记录数量应 <= 5。
   * 
   * **Validates: Requirements 2.3**
   */
  test('PlanHistoryList 组件渲染的记录数量应 <= 5', () => {
    fc.assert(
      fc.property(
        historyArrayArbitrary(0, 20),
        (history) => {
          const { unmount } = render(
            <PlanHistoryList history={history} isLoading={false} />
          );

          // 如果没有历史记录，应显示空状态
          if (history.length === 0) {
            const emptyState = screen.queryByText('暂无执行历史');
            unmount();
            return emptyState !== null;
          }

          // 验证显示的记录数量
          const expectedCount = Math.min(history.length, MAX_HISTORY_COUNT);
          const countText = screen.queryByText(new RegExp(`显示最近 ${expectedCount} 条记录`));
          
          unmount();
          return countText !== null;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：MAX_HISTORY_COUNT 常量值验证
   * 
   * MAX_HISTORY_COUNT 应等于 5。
   * 
   * **Validates: Requirements 2.3**
   */
  test('MAX_HISTORY_COUNT 常量应等于 5', () => {
    expect(MAX_HISTORY_COUNT).toBe(5);
  });
});


// ============================================================================
// 属性测试套件 - 属性 4：详情面板配置完整性
// ============================================================================

describe('Feature: backup-restore-enhancement, Property 4: 详情面板配置完整性', () => {
  /**
   * 属性测试：源路径显示完整性
   * 
   * 对于任意 BackupPlan，详情面板展开时应显示源路径。
   * 
   * **Validates: Requirements 2.2**
   */
  test('对于任意 BackupPlan，展开时应显示源路径', () => {
    fc.assert(
      fc.property(backupPlanArbitrary, (plan) => {
        const { unmount, container } = render(
          <BackupPlanDetailPanel
            plan={plan}
            isExpanded={true}
            onToggle={jest.fn()}
          />
        );

        // 使用 container 限定搜索范围
        const textContent = container.textContent ?? '';
        const hasSourcePathLabel = textContent.includes('源路径');
        const hasSourcePathValue = textContent.includes(plan.sourcePath);

        unmount();
        return hasSourcePathLabel && hasSourcePathValue;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：目标路径显示完整性
   * 
   * 对于任意 BackupPlan，详情面板展开时应显示目标路径。
   * 
   * **Validates: Requirements 2.2**
   */
  test('对于任意 BackupPlan，展开时应显示目标路径', () => {
    fc.assert(
      fc.property(backupPlanArbitrary, (plan) => {
        const { unmount, container } = render(
          <BackupPlanDetailPanel
            plan={plan}
            isExpanded={true}
            onToggle={jest.fn()}
          />
        );

        // 使用 container 限定搜索范围，避免跨渲染周期的 DOM 污染
        const destPathLabels = container.querySelectorAll('p');
        const hasDestPathLabel = Array.from(destPathLabels).some(
          el => el.textContent === '目标路径'
        );
        // 验证目标路径值存在
        const hasDestPathValue = container.textContent?.includes(plan.destinationPath) ?? false;

        unmount();
        return hasDestPathLabel && hasDestPathValue;
      }),
      { numRuns: 100 }
    );
  });


  /**
   * 属性测试：备份类型显示完整性
   * 
   * 对于任意 BackupPlan，详情面板展开时应显示备份类型。
   * 
   * **Validates: Requirements 2.2**
   */
  test('对于任意 BackupPlan，展开时应显示备份类型', () => {
    fc.assert(
      fc.property(backupPlanArbitrary, (plan) => {
        const { unmount, container } = render(
          <BackupPlanDetailPanel
            plan={plan}
            isExpanded={true}
            onToggle={jest.fn()}
          />
        );

        // 使用 container 限定搜索范围
        const textContent = container.textContent ?? '';
        const hasTypeLabel = textContent.includes('备份类型');
        
        // 验证备份类型值存在（Full -> 完整备份, Incremental -> 增量备份）
        const expectedTypeText = plan.type === 'Full' ? '完整备份' : '增量备份';
        const hasTypeValue = textContent.includes(expectedTypeText);

        unmount();
        return hasTypeLabel && hasTypeValue;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：调度策略显示完整性
   * 
   * 对于任意 BackupPlan，详情面板展开时应显示调度策略。
   * 
   * **Validates: Requirements 2.2**
   */
  test('对于任意 BackupPlan，展开时应显示调度策略', () => {
    fc.assert(
      fc.property(backupPlanArbitrary, (plan) => {
        const { unmount, container } = render(
          <BackupPlanDetailPanel
            plan={plan}
            isExpanded={true}
            onToggle={jest.fn()}
          />
        );

        // 使用 container 限定搜索范围
        const textContent = container.textContent ?? '';
        const hasScheduleLabel = textContent.includes('调度策略');
        
        // 验证频率显示（Hourly -> 每小时, Daily -> 每天, Weekly -> 每周, Monthly -> 每月）
        const frequencyMap: Record<ScheduleFrequency, string> = {
          'Hourly': '每小时',
          'Daily': '每天',
          'Weekly': '每周',
          'Monthly': '每月',
        };
        const expectedFrequency = frequencyMap[plan.schedule.frequency];
        const hasFrequencyValue = textContent.includes(expectedFrequency);

        unmount();
        return hasScheduleLabel && hasFrequencyValue;
      }),
      { numRuns: 100 }
    );
  });


  /**
   * 属性测试：保留天数显示完整性
   * 
   * 对于任意 BackupPlan，详情面板展开时应显示保留天数。
   * 
   * **Validates: Requirements 2.2**
   */
  test('对于任意 BackupPlan，展开时应显示保留天数', () => {
    fc.assert(
      fc.property(backupPlanArbitrary, (plan) => {
        const { unmount, container } = render(
          <BackupPlanDetailPanel
            plan={plan}
            isExpanded={true}
            onToggle={jest.fn()}
          />
        );

        // 使用 container 限定搜索范围
        const textContent = container.textContent ?? '';
        const hasRetentionLabel = textContent.includes('保留天数');
        const hasRetentionValue = textContent.includes(`${plan.retentionDays} 天`);

        unmount();
        return hasRetentionLabel && hasRetentionValue;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：最大版本数显示完整性
   * 
   * 对于任意 BackupPlan，详情面板展开时应显示最大版本数。
   * 
   * **Validates: Requirements 2.2**
   */
  test('对于任意 BackupPlan，展开时应显示最大版本数', () => {
    fc.assert(
      fc.property(backupPlanArbitrary, (plan) => {
        const { unmount, container } = render(
          <BackupPlanDetailPanel
            plan={plan}
            isExpanded={true}
            onToggle={jest.fn()}
          />
        );

        // 使用 container 限定搜索范围
        const textContent = container.textContent ?? '';
        const hasMaxVersionsLabel = textContent.includes('最大版本数');
        const hasMaxVersionsValue = textContent.includes(`${plan.maxVersions} 个版本`);

        unmount();
        return hasMaxVersionsLabel && hasMaxVersionsValue;
      }),
      { numRuns: 100 }
    );
  });


  /**
   * 属性测试：启用状态显示完整性
   * 
   * 对于任意 BackupPlan，详情面板展开时应显示启用状态。
   * 
   * **Validates: Requirements 2.2**
   */
  test('对于任意 BackupPlan，展开时应显示启用状态', () => {
    fc.assert(
      fc.property(backupPlanArbitrary, (plan) => {
        const { unmount, container } = render(
          <BackupPlanDetailPanel
            plan={plan}
            isExpanded={true}
            onToggle={jest.fn()}
          />
        );

        // 使用 container 限定搜索范围
        const textContent = container.textContent ?? '';
        const hasEnabledLabel = textContent.includes('启用状态');
        
        // 验证启用状态值存在（已启用 或 已禁用）
        const expectedStatus = plan.isEnabled ? '已启用' : '已禁用';
        const hasEnabledValue = textContent.includes(expectedStatus);

        unmount();
        return hasEnabledLabel && hasEnabledValue;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：所有必要配置字段完整性
   * 
   * 对于任意 BackupPlan，详情面板展开时应包含所有必要的配置字段标签。
   * 
   * **Validates: Requirements 2.2**
   */
  test('对于任意 BackupPlan，展开时应包含所有必要的配置字段', () => {
    fc.assert(
      fc.property(backupPlanArbitrary, (plan) => {
        const { unmount, container } = render(
          <BackupPlanDetailPanel
            plan={plan}
            isExpanded={true}
            onToggle={jest.fn()}
          />
        );

        // 使用 container 限定搜索范围
        const textContent = container.textContent ?? '';

        // 需求 2.2 要求的所有配置字段
        const requiredLabels = [
          '源路径',
          '目标路径',
          '备份类型',
          '调度策略',
          '保留天数',
          '最大版本数',
          '启用状态',
          '创建时间',
          '上次运行',
          '下次运行',
        ];

        const allLabelsPresent = requiredLabels.every(label => textContent.includes(label));

        unmount();
        return allLabelsPresent;
      }),
      { numRuns: 100 }
    );
  });


  /**
   * 属性测试：收起状态不显示配置信息
   * 
   * 对于任意 BackupPlan，当 isExpanded 为 false 时，不应显示配置信息。
   * 
   * **Validates: Requirements 2.2**
   */
  test('对于任意 BackupPlan，收起状态时不应显示配置信息', () => {
    fc.assert(
      fc.property(backupPlanArbitrary, (plan) => {
        const { unmount, container } = render(
          <BackupPlanDetailPanel
            plan={plan}
            isExpanded={false}
            onToggle={jest.fn()}
          />
        );

        // 使用 container 限定搜索范围
        const textContent = container.textContent ?? '';

        // 收起状态时，配置标签不应显示
        const configLabels = ['源路径', '目标路径', '备份类型', '调度策略'];
        const noLabelsShown = configLabels.every(label => !textContent.includes(label));

        unmount();
        return noLabelsShown;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：计划 ID 显示
   * 
   * 对于任意 BackupPlan，详情面板展开时应显示计划 ID。
   * 
   * **Validates: Requirements 2.2**
   */
  test('对于任意 BackupPlan，展开时应显示计划 ID', () => {
    fc.assert(
      fc.property(backupPlanArbitrary, (plan) => {
        const { unmount, container } = render(
          <BackupPlanDetailPanel
            plan={plan}
            isExpanded={true}
            onToggle={jest.fn()}
          />
        );

        // 使用 container 限定搜索范围
        const textContent = container.textContent ?? '';
        const hasPlanId = textContent.includes(plan.id);

        unmount();
        return hasPlanId;
      }),
      { numRuns: 100 }
    );
  });


  /**
   * 属性测试：调度时间格式正确性
   * 
   * 对于任意 BackupPlan，调度时间应以正确的格式显示。
   * - Hourly: 显示 "每小时的第 X 分钟执行"
   * - Daily/Weekly/Monthly: 显示 "HH:MM" 格式
   * 
   * **Validates: Requirements 2.2**
   */
  test('对于任意 BackupPlan，调度时间应以正确格式显示', () => {
    fc.assert(
      fc.property(backupPlanArbitrary, (plan) => {
        const { unmount, container } = render(
          <BackupPlanDetailPanel
            plan={plan}
            isExpanded={true}
            onToggle={jest.fn()}
          />
        );

        let timeElementFound = false;
        const textContent = container.textContent ?? '';

        if (plan.schedule.frequency === 'Hourly') {
          // Hourly 频率显示 "每小时的第 X 分钟执行"
          timeElementFound = textContent.includes(`第 ${plan.schedule.minute} 分钟`);
        } else {
          // 其他频率显示 HH:MM 格式
          const hour = plan.schedule.hour.toString().padStart(2, '0');
          const minute = plan.schedule.minute.toString().padStart(2, '0');
          const expectedTime = `${hour}:${minute}`;
          timeElementFound = textContent.includes(expectedTime);
        }

        unmount();
        return timeElementFound;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：展开/收起按钮文本正确性
   * 
   * 对于任意 BackupPlan，展开状态应显示"收起详情"，收起状态应显示"展开详情"。
   * 
   * **Validates: Requirements 2.2**
   */
  test('展开/收起按钮文本应与状态一致', () => {
    fc.assert(
      fc.property(
        backupPlanArbitrary,
        fc.boolean(),
        (plan, isExpanded) => {
          const { unmount, container } = render(
            <BackupPlanDetailPanel
              plan={plan}
              isExpanded={isExpanded}
              onToggle={jest.fn()}
            />
          );

          const expectedText = isExpanded ? '收起详情' : '展开详情';
          const hasButtonText = container.textContent?.includes(expectedText) ?? false;

          unmount();
          return hasButtonText;
        }
      ),
      { numRuns: 100 }
    );
  });


  /**
   * 属性测试：aria 属性正确性
   * 
   * 对于任意 BackupPlan，展开/收起按钮应具有正确的 aria 属性。
   * 
   * **Validates: Requirements 2.2**
   */
  test('展开/收起按钮应具有正确的 aria 属性', () => {
    fc.assert(
      fc.property(
        backupPlanArbitrary,
        fc.boolean(),
        (plan, isExpanded) => {
          const { unmount, container } = render(
            <BackupPlanDetailPanel
              plan={plan}
              isExpanded={isExpanded}
              onToggle={jest.fn()}
            />
          );

          const button = container.querySelector('button');
          if (!button) {
            unmount();
            return false;
          }
          const ariaExpanded = button.getAttribute('aria-expanded');
          const ariaControls = button.getAttribute('aria-controls');

          unmount();
          return (
            ariaExpanded === String(isExpanded) &&
            ariaControls === `plan-detail-${plan.id}`
          );
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：边界值 - 极长路径处理
   * 
   * 对于具有极长路径的 BackupPlan，组件应正常渲染不崩溃。
   * 
   * **Validates: Requirements 2.2**
   */
  test('极长路径应正常渲染', () => {
    fc.assert(
      fc.property(
        fc.string({ minLength: 100, maxLength: 500 }),
        fc.string({ minLength: 100, maxLength: 500 }),
        (longSourcePath, longDestPath) => {
          const plan: BackupPlan = {
            id: 'test-plan-id',
            name: '测试计划',
            sourcePath: '/' + longSourcePath,
            destinationPath: '/' + longDestPath,
            type: 'Full',
            schedule: { frequency: 'Daily', hour: 2, minute: 30 },
            isEnabled: true,
            retentionDays: 30,
            maxVersions: 10,
            lastRunTime: null,
            nextRunTime: null,
            lastStatus: 'Completed',
            createdAt: new Date().toISOString(),
          };

          const { unmount, container } = render(
            <BackupPlanDetailPanel
              plan={plan}
              isExpanded={true}
              onToggle={jest.fn()}
            />
          );

          // 使用 container 限定搜索范围
          const textContent = container.textContent ?? '';
          const hasSourceLabel = textContent.includes('源路径');
          const hasDestLabel = textContent.includes('目标路径');

          unmount();
          return hasSourceLabel && hasDestLabel;
        }
      ),
      { numRuns: 100 }
    );
  });


  /**
   * 属性测试：边界值 - 极端数值处理
   * 
   * 对于具有极端数值的 BackupPlan，组件应正常渲染不崩溃。
   * 
   * **Validates: Requirements 2.2**
   */
  test('极端数值应正常渲染', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 1, max: 9999 }),
        fc.integer({ min: 1, max: 9999 }),
        (retentionDays, maxVersions) => {
          const plan: BackupPlan = {
            id: 'test-plan-id',
            name: '测试计划',
            sourcePath: '/test/source',
            destinationPath: '/test/dest',
            type: 'Full',
            schedule: { frequency: 'Daily', hour: 2, minute: 30 },
            isEnabled: true,
            retentionDays,
            maxVersions,
            lastRunTime: null,
            nextRunTime: null,
            lastStatus: 'Completed',
            createdAt: new Date().toISOString(),
          };

          const { unmount, container } = render(
            <BackupPlanDetailPanel
              plan={plan}
              isExpanded={true}
              onToggle={jest.fn()}
            />
          );

          // 使用 container 限定搜索范围
          const textContent = container.textContent ?? '';
          const hasRetentionText = textContent.includes(`${retentionDays} 天`);
          const hasVersionsText = textContent.includes(`${maxVersions} 个版本`);

          unmount();
          return hasRetentionText && hasVersionsText;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：所有调度频率类型处理
   * 
   * 对于所有调度频率类型，组件应正确显示对应的中文文本。
   * 
   * **Validates: Requirements 2.2**
   */
  test('所有调度频率类型应正确显示', () => {
    const frequencies: ScheduleFrequency[] = ['Hourly', 'Daily', 'Weekly', 'Monthly'];
    const frequencyTexts: Record<ScheduleFrequency, string> = {
      'Hourly': '每小时',
      'Daily': '每天',
      'Weekly': '每周',
      'Monthly': '每月',
    };

    frequencies.forEach(frequency => {
      const plan: BackupPlan = {
        id: 'test-plan-id',
        name: '测试计划',
        sourcePath: '/test/source',
        destinationPath: '/test/dest',
        type: 'Full',
        schedule: { frequency, hour: 2, minute: 30, dayOfWeek: 1, dayOfMonth: 15 },
        isEnabled: true,
        retentionDays: 30,
        maxVersions: 10,
        lastRunTime: null,
        nextRunTime: null,
        lastStatus: 'Completed',
        createdAt: new Date().toISOString(),
      };

      const { unmount, container } = render(
        <BackupPlanDetailPanel
          plan={plan}
          isExpanded={true}
          onToggle={jest.fn()}
        />
      );

      // 使用 container 限定搜索范围
      const textContent = container.textContent ?? '';
      expect(textContent).toContain(frequencyTexts[frequency]);

      unmount();
    });
  });
});
