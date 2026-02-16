/**
 * 健康检查 Hook Property 测试
 *
 * 使用 fast-check 对 getStatusColor 和 detectStatusChanges 进行属性测试
 * 验证在所有有效输入空间上的正确性
 *
 * **Feature: health-observability**
 */

import * as fc from 'fast-check';
import { getStatusColor, detectStatusChanges } from '@/hooks/useHealth';
import type {
  HealthCheckData,
  HealthCheckEntry,
  HealthStatus,
  StatusChange,
} from '@/types/health';

// ============================================================
// 自定义 Arbitrary 生成器
// ============================================================

/** 健康状态生成器 */
const healthStatusArb: fc.Arbitrary<HealthStatus> = fc.constantFrom(
  'Healthy',
  'Degraded',
  'Unhealthy',
);

/** 组件名称列表（与后端一致） */
const COMPONENT_NAMES = [
  'sqlite',
  'hangfire',
  'signalr',
  'disk_space',
  'ai_model',
] as const;

/** 健康状态严重程度映射（与源码一致） */
const STATUS_SEVERITY: Record<HealthStatus, number> = {
  Healthy: 0,
  Degraded: 1,
  Unhealthy: 2,
};

/** TimeSpan 格式的持续时间生成器 */
const durationArb: fc.Arbitrary<string> = fc
  .integer({ min: 0, max: 9999999 })
  .map((ticks) => {
    const ms = ticks / 10000;
    const seconds = Math.floor(ms / 1000);
    const fraction = (ms % 1000).toFixed(0).padStart(3, '0');
    return `00:00:${seconds.toString().padStart(2, '0')}.${fraction}0000`;
  });

/** 单个健康检查条目生成器 */
const healthCheckEntryArb = (
  status: HealthStatus,
): fc.Arbitrary<HealthCheckEntry> =>
  durationArb.map((duration) => ({
    status,
    description: `组件状态: ${status}`,
    duration,
    data: {},
    tags: ['ready'],
  }));

/**
 * 生成完整的 HealthCheckData
 * 每个组件独立生成随机状态
 */
const healthCheckDataArb: fc.Arbitrary<HealthCheckData> = fc
  .tuple(
    healthStatusArb, // sqlite
    healthStatusArb, // hangfire
    healthStatusArb, // signalr
    healthStatusArb, // disk_space
    healthStatusArb, // ai_model
  )
  .chain(([sqliteStatus, hangfireStatus, signalrStatus, diskStatus, aiStatus]) => {
    const statuses = [sqliteStatus, hangfireStatus, signalrStatus, diskStatus, aiStatus];

    // 根据组件状态计算整体状态
    const hasUnhealthy = statuses.some((s) => s === 'Unhealthy');
    const hasDegraded = statuses.some((s) => s === 'Degraded');
    const overallStatus: HealthStatus = hasUnhealthy
      ? 'Unhealthy'
      : hasDegraded
        ? 'Degraded'
        : 'Healthy';

    return fc
      .tuple(
        healthCheckEntryArb(sqliteStatus),
        healthCheckEntryArb(hangfireStatus),
        healthCheckEntryArb(signalrStatus),
        healthCheckEntryArb(diskStatus),
        healthCheckEntryArb(aiStatus),
        durationArb,
      )
      .map(([sqlite, hangfire, signalr, disk, ai, totalDuration]) => ({
        status: overallStatus,
        totalDuration,
        entries: {
          sqlite,
          hangfire,
          signalr,
          disk_space: disk,
          ai_model: ai,
        },
      }));
  });

// ============================================================
// Property 7: 健康状态颜色映射正确性
// ============================================================

describe('Feature: health-observability, Property 7: 健康状态颜色映射正确性', () => {
  /**
   * Property 7.1: Healthy 状态始终映射为绿色
   *
   * **Validates: Requirements 5.1**
   */
  it('Healthy 状态始终映射为 green', () => {
    fc.assert(
      fc.property(fc.constant('Healthy' as HealthStatus), (status) => {
        return getStatusColor(status) === 'green';
      }),
      { numRuns: 100 },
    );
  });

  /**
   * Property 7.2: Degraded 状态始终映射为黄色
   *
   * **Validates: Requirements 5.1**
   */
  it('Degraded 状态始终映射为 yellow', () => {
    fc.assert(
      fc.property(fc.constant('Degraded' as HealthStatus), (status) => {
        return getStatusColor(status) === 'yellow';
      }),
      { numRuns: 100 },
    );
  });

  /**
   * Property 7.3: Unhealthy 状态始终映射为红色
   *
   * **Validates: Requirements 5.1**
   */
  it('Unhealthy 状态始终映射为 red', () => {
    fc.assert(
      fc.property(fc.constant('Unhealthy' as HealthStatus), (status) => {
        return getStatusColor(status) === 'red';
      }),
      { numRuns: 100 },
    );
  });

  /**
   * Property 7.4: 对任意有效状态值，颜色映射结果只能是 green/yellow/red 之一
   *
   * **Validates: Requirements 5.1**
   */
  it('任意有效状态值的颜色映射结果只能是 green/yellow/red 之一', () => {
    const validColors = new Set(['green', 'yellow', 'red']);
    fc.assert(
      fc.property(healthStatusArb, (status) => {
        const color = getStatusColor(status);
        return validColors.has(color);
      }),
      { numRuns: 100 },
    );
  });

  /**
   * Property 7.5: 颜色映射是确定性的 — 相同输入始终产生相同输出
   *
   * **Validates: Requirements 5.1**
   */
  it('颜色映射是确定性的', () => {
    fc.assert(
      fc.property(healthStatusArb, (status) => {
        const color1 = getStatusColor(status);
        const color2 = getStatusColor(status);
        return color1 === color2;
      }),
      { numRuns: 100 },
    );
  });

  /**
   * Property 7.6: 三种状态映射到三种不同的颜色（双射性）
   *
   * **Validates: Requirements 5.1**
   */
  it('三种状态映射到三种不同的颜色', () => {
    const colors = new Set([
      getStatusColor('Healthy'),
      getStatusColor('Degraded'),
      getStatusColor('Unhealthy'),
    ]);
    expect(colors.size).toBe(3);
  });
});

// ============================================================
// Property 8: 状态变更通知检测
// ============================================================

describe('Feature: health-observability, Property 8: 状态变更通知检测', () => {
  /**
   * Property 8.1: 相同快照之间不应检测到任何变更
   *
   * **Validates: Requirements 5.3**
   */
  it('相同快照之间不应检测到任何变更', () => {
    fc.assert(
      fc.property(healthCheckDataArb, (data) => {
        const changes = detectStatusChanges(data, data);
        return changes.length === 0;
      }),
      { numRuns: 100 },
    );
  });

  /**
   * Property 8.2: 仅检测状态恶化（severity 增大），不检测恢复
   *
   * **Validates: Requirements 5.3**
   */
  it('仅检测状态恶化，不检测恢复', () => {
    fc.assert(
      fc.property(healthCheckDataArb, healthCheckDataArb, (prev, current) => {
        const changes = detectStatusChanges(prev, current);

        // 所有检测到的变更都应该是恶化（severity 增大）
        return changes.every(
          (change) =>
            STATUS_SEVERITY[change.currentStatus] >
            STATUS_SEVERITY[change.previousStatus],
        );
      }),
      { numRuns: 100 },
    );
  });

  /**
   * Property 8.3: 检测到的变更组件名称必须存在于两个快照中
   *
   * **Validates: Requirements 5.3**
   */
  it('检测到的变更组件必须同时存在于前后快照中', () => {
    fc.assert(
      fc.property(healthCheckDataArb, healthCheckDataArb, (prev, current) => {
        const changes = detectStatusChanges(prev, current);

        return changes.every(
          (change) =>
            change.component in prev.entries &&
            change.component in current.entries,
        );
      }),
      { numRuns: 100 },
    );
  });

  /**
   * Property 8.4: 变更中的 previousStatus 与 prev 快照一致，currentStatus 与 current 快照一致
   *
   * **Validates: Requirements 5.3**
   */
  it('变更中的状态值与对应快照一致', () => {
    fc.assert(
      fc.property(healthCheckDataArb, healthCheckDataArb, (prev, current) => {
        const changes = detectStatusChanges(prev, current);

        return changes.every(
          (change) =>
            change.previousStatus === prev.entries[change.component].status &&
            change.currentStatus === current.entries[change.component].status,
        );
      }),
      { numRuns: 100 },
    );
  });

  /**
   * Property 8.5: 如果所有组件状态未恶化，应返回空列表
   *
   * **Validates: Requirements 5.3**
   */
  it('所有组件状态未恶化时应返回空列表', () => {
    // 生成 prev 和 current，确保 current 的每个组件状态 severity <= prev
    const nonDegradingPairArb = healthCheckDataArb.chain((prev) => {
      // 为每个组件生成一个 severity <= prev 的状态
      const componentArbs = COMPONENT_NAMES.map((name) => {
        const prevSeverity = STATUS_SEVERITY[prev.entries[name].status];
        const allowedStatuses: HealthStatus[] = (['Healthy', 'Degraded', 'Unhealthy'] as HealthStatus[]).filter(
          (s) => STATUS_SEVERITY[s] <= prevSeverity,
        );
        return fc.constantFrom(...allowedStatuses);
      });

      return fc
        .tuple(...componentArbs)
        .map(([sqliteS, hangfireS, signalrS, diskS, aiS]) => {
          const statuses = [sqliteS, hangfireS, signalrS, diskS, aiS];
          const hasUnhealthy = statuses.some((s) => s === 'Unhealthy');
          const hasDegraded = statuses.some((s) => s === 'Degraded');
          const overallStatus: HealthStatus = hasUnhealthy
            ? 'Unhealthy'
            : hasDegraded
              ? 'Degraded'
              : 'Healthy';

          const current: HealthCheckData = {
            status: overallStatus,
            totalDuration: prev.totalDuration,
            entries: {
              sqlite: { ...prev.entries.sqlite, status: sqliteS },
              hangfire: { ...prev.entries.hangfire, status: hangfireS },
              signalr: { ...prev.entries.signalr, status: signalrS },
              disk_space: { ...prev.entries.disk_space, status: diskS },
              ai_model: { ...prev.entries.ai_model, status: aiS },
            },
          };

          return { prev, current };
        });
    });

    fc.assert(
      fc.property(nonDegradingPairArb, ({ prev, current }) => {
        const changes = detectStatusChanges(prev, current);
        return changes.length === 0;
      }),
      { numRuns: 100 },
    );
  });

  /**
   * Property 8.6: 当某组件从 Healthy 变为 Unhealthy，该组件必须出现在变更列表中
   *
   * **Validates: Requirements 5.3**
   */
  it('Healthy → Unhealthy 的恶化必须被检测到', () => {
    // 选择一个随机组件，将其从 Healthy 变为 Unhealthy
    const componentArb = fc.constantFrom(...COMPONENT_NAMES);

    fc.assert(
      fc.property(
        healthCheckDataArb,
        componentArb,
        (baseData, targetComponent) => {
          // 构造 prev：目标组件为 Healthy
          const prev: HealthCheckData = {
            ...baseData,
            entries: {
              ...baseData.entries,
              [targetComponent]: {
                ...baseData.entries[targetComponent],
                status: 'Healthy' as HealthStatus,
              },
            },
          };

          // 构造 current：目标组件为 Unhealthy
          const current: HealthCheckData = {
            ...baseData,
            entries: {
              ...baseData.entries,
              [targetComponent]: {
                ...baseData.entries[targetComponent],
                status: 'Unhealthy' as HealthStatus,
              },
            },
          };

          const changes = detectStatusChanges(prev, current);

          // 目标组件必须出现在变更列表中
          const targetChange = changes.find(
            (c) => c.component === targetComponent,
          );
          return (
            targetChange !== undefined &&
            targetChange.previousStatus === 'Healthy' &&
            targetChange.currentStatus === 'Unhealthy'
          );
        },
      ),
      { numRuns: 100 },
    );
  });

  /**
   * Property 8.7: prev 或 current 为 undefined 时始终返回空列表
   *
   * **Validates: Requirements 5.3**
   */
  it('prev 或 current 为 undefined 时始终返回空列表', () => {
    fc.assert(
      fc.property(healthCheckDataArb, (data) => {
        const changes1 = detectStatusChanges(undefined, data);
        const changes2 = detectStatusChanges(data, undefined);
        const changes3 = detectStatusChanges(undefined, undefined);
        return (
          changes1.length === 0 &&
          changes2.length === 0 &&
          changes3.length === 0
        );
      }),
      { numRuns: 100 },
    );
  });

  /**
   * Property 8.8: 变更列表中不会有重复的组件名称
   *
   * **Validates: Requirements 5.3**
   */
  it('变更列表中不会有重复的组件名称', () => {
    fc.assert(
      fc.property(healthCheckDataArb, healthCheckDataArb, (prev, current) => {
        const changes = detectStatusChanges(prev, current);
        const componentNames = changes.map((c) => c.component);
        const uniqueNames = new Set(componentNames);
        return componentNames.length === uniqueNames.size;
      }),
      { numRuns: 100 },
    );
  });
});
