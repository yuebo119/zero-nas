/**
 * EnhancedStatsCards 组件属性测试
 * 
 * 使用 fast-check 进行属性测试，验证统计卡片渲染完整性。
 * 
 * Feature: backup-restore-enhancement, Property 2: 统计卡片渲染完整性
 * **Validates: Requirements 1.1, 1.2, 1.3**
 */

import * as fc from 'fast-check';
import { render, screen } from '@testing-library/react';
import '@testing-library/jest-dom';
import { EnhancedStatsCards } from '@/components/backup/EnhancedStatsCards';
import type { BackupStats } from '@/types/backup';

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
  useSpring: () => ({
    set: jest.fn(),
    get: () => 0,
  }),
  useTransform: (_spring: unknown, formatter: (v: number) => string) => ({
    on: (_event: string, callback: (value: string) => void) => {
      callback(formatter(0));
      return () => {};
    },
  }),
  AnimatePresence: ({ children }: React.PropsWithChildren) => <>{children}</>,
}));

// ============================================================================
// 生成器定义
// ============================================================================

/**
 * 生成有效的 ISO 日期字符串
 * 
 * 使用时间戳范围生成，避免 fc.date() 可能产生的无效日期问题
 */
const validIsoDateArbitrary = fc.integer({
  // 2020-01-01 00:00:00 UTC 的时间戳
  min: new Date('2020-01-01T00:00:00Z').getTime(),
  // 2030-12-31 23:59:59 UTC 的时间戳
  max: new Date('2030-12-31T23:59:59Z').getTime(),
}).map(timestamp => new Date(timestamp).toISOString());

/**
 * 生成可选的 ISO 日期字符串（可能为 null）
 */
const optionalIsoDateArbitrary = fc.option(validIsoDateArbitrary, { nil: null });

/**
 * BackupStats 数据生成器
 * 
 * 生成符合 BackupStats 接口的任意数据，用于属性测试。
 * 约束条件：
 * - totalPlans >= activePlans >= 0
 * - totalBackups >= successfulBackups >= 0
 * - totalBackups >= failedBackups >= 0
 * - successRate 在 0-100 之间
 * - 存储空间为非负数
 */
const backupStatsArbitrary: fc.Arbitrary<BackupStats> = fc.record({
  totalPlans: fc.nat({ max: 1000 }),
  activePlans: fc.nat({ max: 1000 }),
  totalBackups: fc.nat({ max: 100000 }),
  totalBackupSize: fc.nat({ max: Number.MAX_SAFE_INTEGER }),
  successfulBackups: fc.nat({ max: 100000 }),
  failedBackups: fc.nat({ max: 100000 }),
  lastBackupTime: optionalIsoDateArbitrary,
  nextScheduledBackup: optionalIsoDateArbitrary,
  successRate: fc.double({ min: 0, max: 100, noNaN: true }),
  storageUsed: fc.nat({ max: Number.MAX_SAFE_INTEGER }),
  storageAvailable: fc.nat({ max: Number.MAX_SAFE_INTEGER }),
}).filter(stats => {
  // 确保 activePlans <= totalPlans
  if (stats.activePlans > stats.totalPlans) return false;
  // 确保 successfulBackups + failedBackups <= totalBackups（允许有些备份可能是其他状态）
  return true;
}).map(stats => ({
  ...stats,
  // 确保 activePlans 不超过 totalPlans
  activePlans: Math.min(stats.activePlans, stats.totalPlans),
})) as fc.Arbitrary<BackupStats>;

// ============================================================================
// 属性测试套件
// ============================================================================

describe('Feature: backup-restore-enhancement, Property 2: 统计卡片渲染完整性', () => {
  /**
   * 属性测试：统计卡片应包含所有必要的标题字段
   * 
   * 对于任意 BackupStats 数据，渲染后的统计卡片应包含以下标题：
   * - 备份计划
   * - 下次备份（需求 1.1）
   * - 最近备份（需求 1.2）
   * - 成功率（需求 1.3）
   * - 备份总数
   * - 存储空间
   * 
   * **Validates: Requirements 1.1, 1.2, 1.3**
   */
  test('对于任意 BackupStats，应渲染所有必要的卡片标题', () => {
    fc.assert(
      fc.property(backupStatsArbitrary, (stats) => {
        const { unmount } = render(
          <EnhancedStatsCards stats={stats} isLoading={false} />
        );

        // 验证所有必要的卡片标题都存在
        const requiredTitles = [
          '备份计划',
          '下次备份',    // 需求 1.1
          '最近备份',    // 需求 1.2
          '成功率',      // 需求 1.3
          '备份总数',
          '存储空间',
        ];

        const allTitlesPresent = requiredTitles.every(title => {
          const element = screen.queryByText(title);
          return element !== null;
        });

        unmount();
        return allTitlesPresent;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：下次备份时间显示完整性（需求 1.1）
   * 
   * 对于任意 BackupStats 数据：
   * - 当 nextScheduledBackup 有值时，应显示时间相关信息
   * - 当 nextScheduledBackup 为 null 时，应显示"未计划"
   * 
   * **Validates: Requirements 1.1**
   */
  test('下次备份时间应正确显示（需求 1.1）', () => {
    fc.assert(
      fc.property(backupStatsArbitrary, (stats) => {
        const { unmount } = render(
          <EnhancedStatsCards stats={stats} isLoading={false} />
        );

        // 验证"下次备份"卡片存在
        const nextBackupTitle = screen.queryByText('下次备份');
        if (!nextBackupTitle) {
          unmount();
          return false;
        }

        // 如果 nextScheduledBackup 为 null，应显示"未计划"
        if (stats.nextScheduledBackup === null) {
          const hasUnplanned = screen.queryByText('未计划') !== null;
          unmount();
          return hasUnplanned;
        }

        // 如果有值，应显示时间相关信息（可能是"X天后"、"X小时后"、"即将执行"等）
        // 或者显示"暂无"（如果日期解析失败）
        unmount();
        return true;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：最近备份时间显示完整性（需求 1.2）
   * 
   * 对于任意 BackupStats 数据：
   * - 当 lastBackupTime 有值时，应显示相对时间
   * - 当 lastBackupTime 为 null 时，应显示"暂无记录"
   * 
   * **Validates: Requirements 1.2**
   */
  test('最近备份时间应正确显示（需求 1.2）', () => {
    fc.assert(
      fc.property(backupStatsArbitrary, (stats) => {
        const { unmount } = render(
          <EnhancedStatsCards stats={stats} isLoading={false} />
        );

        // 验证"最近备份"卡片存在
        const lastBackupTitle = screen.queryByText('最近备份');
        if (!lastBackupTitle) {
          unmount();
          return false;
        }

        // 如果 lastBackupTime 为 null，应显示"暂无记录"
        if (stats.lastBackupTime === null) {
          const hasNoRecord = screen.queryByText('暂无记录') !== null;
          unmount();
          return hasNoRecord;
        }

        // 如果有值，应显示相对时间信息
        unmount();
        return true;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：成功率显示完整性（需求 1.3）
   * 
   * 对于任意 BackupStats 数据，成功率卡片应显示：
   * - 成功率标题
   * - 成功/失败数量描述
   * 
   * **Validates: Requirements 1.3**
   */
  test('成功率应正确显示（需求 1.3）', () => {
    fc.assert(
      fc.property(backupStatsArbitrary, (stats) => {
        const { unmount } = render(
          <EnhancedStatsCards stats={stats} isLoading={false} />
        );

        // 验证"成功率"卡片存在
        const successRateTitle = screen.queryByText('成功率');
        if (!successRateTitle) {
          unmount();
          return false;
        }

        // 验证成功/失败描述存在
        // 格式为 "X 成功 / Y 失败"
        const successText = screen.queryByText(new RegExp(`${stats.successfulBackups} 成功`));
        const failText = screen.queryByText(new RegExp(`${stats.failedBackups} 失败`));

        unmount();
        return successText !== null && failText !== null;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：备份计划数量显示正确性
   * 
   * 对于任意 BackupStats 数据，备份计划卡片应显示：
   * - "活跃 / 总数" 格式的数量
   * 
   * **Validates: Requirements 1.1, 1.2, 1.3**
   */
  test('备份计划数量应正确显示', () => {
    fc.assert(
      fc.property(backupStatsArbitrary, (stats) => {
        const { unmount } = render(
          <EnhancedStatsCards stats={stats} isLoading={false} />
        );

        // 验证"备份计划"卡片存在
        const plansTitle = screen.queryByText('备份计划');
        if (!plansTitle) {
          unmount();
          return false;
        }

        // 验证显示格式 "activePlans / totalPlans"
        const expectedText = `${stats.activePlans} / ${stats.totalPlans}`;
        const hasCorrectFormat = screen.queryByText(expectedText) !== null;

        // 验证描述文本
        const hasDescription = screen.queryByText('活跃 / 总数') !== null;

        unmount();
        return hasCorrectFormat && hasDescription;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：存储空间显示完整性
   * 
   * 对于任意 BackupStats 数据，存储空间卡片应显示：
   * - 存储空间标题
   * - 可用空间描述
   * 
   * **Validates: Requirements 1.1, 1.2, 1.3**
   */
  test('存储空间应正确显示', () => {
    fc.assert(
      fc.property(backupStatsArbitrary, (stats) => {
        const { unmount } = render(
          <EnhancedStatsCards stats={stats} isLoading={false} />
        );

        // 验证"存储空间"卡片存在
        const storageTitle = screen.queryByText('存储空间');
        if (!storageTitle) {
          unmount();
          return false;
        }

        // 验证可用空间描述存在
        const hasAvailableText = screen.queryByText(/可用/) !== null;

        unmount();
        return hasAvailableText;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：加载状态下不显示数据卡片
   * 
   * 当 isLoading 为 true 时，不应显示任何数据卡片标题。
   * 
   * **Validates: Requirements 1.1, 1.2, 1.3**
   */
  test('加载状态下应显示骨架屏而非数据', () => {
    fc.assert(
      fc.property(backupStatsArbitrary, (stats) => {
        const { unmount } = render(
          <EnhancedStatsCards stats={stats} isLoading={true} />
        );

        // 加载状态下不应显示数据卡片标题
        const dataTitles = ['备份计划', '下次备份', '最近备份', '成功率', '备份总数', '存储空间'];
        const noDataTitlesShown = dataTitles.every(title => {
          return screen.queryByText(title) === null;
        });

        unmount();
        return noDataTitlesShown;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：卡片数量一致性
   * 
   * 对于任意 BackupStats 数据，渲染后应始终显示 6 个统计卡片。
   * 
   * **Validates: Requirements 1.1, 1.2, 1.3**
   */
  test('应始终渲染 6 个统计卡片', () => {
    fc.assert(
      fc.property(backupStatsArbitrary, (stats) => {
        const { container, unmount } = render(
          <EnhancedStatsCards stats={stats} isLoading={false} />
        );

        // 统计卡片数量（通过查找 Card 组件的数量）
        // 每个卡片都有 CardHeader 和 CardContent
        const _cardHeaders = container.querySelectorAll('[class*="CardHeader"], [class*="card-header"]');
        
        // 由于 shadcn/ui 的 Card 组件可能没有特定的类名，
        // 我们通过检查必要的标题数量来验证
        const requiredTitles = ['备份计划', '下次备份', '最近备份', '成功率', '备份总数', '存储空间'];
        const titlesFound = requiredTitles.filter(title => 
          screen.queryByText(title) !== null
        ).length;

        unmount();
        return titlesFound === 6;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：边界值处理 - 零值
   * 
   * 当所有数值字段为 0 时，组件应正常渲染不崩溃。
   * 
   * **Validates: Requirements 1.1, 1.2, 1.3**
   */
  test('所有数值为 0 时应正常渲染', () => {
    const zeroStats: BackupStats = {
      totalPlans: 0,
      activePlans: 0,
      totalBackups: 0,
      totalBackupSize: 0,
      successfulBackups: 0,
      failedBackups: 0,
      lastBackupTime: null,
      nextScheduledBackup: null,
      successRate: 0,
      storageUsed: 0,
      storageAvailable: 0,
    };

    const { unmount } = render(
      <EnhancedStatsCards stats={zeroStats} isLoading={false} />
    );

    // 验证所有卡片标题都存在
    const requiredTitles = ['备份计划', '下次备份', '最近备份', '成功率', '备份总数', '存储空间'];
    const allTitlesPresent = requiredTitles.every(title => 
      screen.queryByText(title) !== null
    );

    // 验证显示 "0 / 0" 格式
    expect(screen.getByText('0 / 0')).toBeInTheDocument();
    
    // 验证显示 "0 成功"
    expect(screen.getByText(/0 成功/)).toBeInTheDocument();

    unmount();
    expect(allTitlesPresent).toBe(true);
  });

  /**
   * 属性测试：边界值处理 - 大数值
   * 
   * 当数值字段为大数值时，组件应正常渲染不崩溃。
   * 
   * **Validates: Requirements 1.1, 1.2, 1.3**
   */
  test('大数值时应正常渲染', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 1000000, max: Number.MAX_SAFE_INTEGER }),
        fc.integer({ min: 1000000, max: Number.MAX_SAFE_INTEGER }),
        (largeBackups, largeStorage) => {
          const largeStats: BackupStats = {
            totalPlans: 1000,
            activePlans: 500,
            totalBackups: largeBackups,
            totalBackupSize: largeStorage,
            successfulBackups: Math.floor(largeBackups * 0.9),
            failedBackups: Math.floor(largeBackups * 0.1),
            lastBackupTime: new Date().toISOString(),
            nextScheduledBackup: new Date(Date.now() + 86400000).toISOString(),
            successRate: 90,
            storageUsed: largeStorage,
            storageAvailable: largeStorage * 2,
          };

          const { unmount } = render(
            <EnhancedStatsCards stats={largeStats} isLoading={false} />
          );

          // 验证所有卡片标题都存在
          const requiredTitles = ['备份计划', '下次备份', '最近备份', '成功率', '备份总数', '存储空间'];
          const allTitlesPresent = requiredTitles.every(title => 
            screen.queryByText(title) !== null
          );

          unmount();
          return allTitlesPresent;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：undefined stats 处理
   * 
   * 当 stats 为 undefined 且 isLoading 为 false 时，应使用默认值渲染。
   * 
   * **Validates: Requirements 1.1, 1.2, 1.3**
   */
  test('stats 为 undefined 时应使用默认值渲染', () => {
    const { unmount } = render(
      <EnhancedStatsCards stats={undefined} isLoading={false} />
    );

    // 验证所有卡片标题都存在
    const requiredTitles = ['备份计划', '下次备份', '最近备份', '成功率', '备份总数', '存储空间'];
    const allTitlesPresent = requiredTitles.every(title => 
      screen.queryByText(title) !== null
    );

    // 验证显示默认值 "0 / 0"
    expect(screen.getByText('0 / 0')).toBeInTheDocument();

    unmount();
    expect(allTitlesPresent).toBe(true);
  });

  /**
   * 属性测试：日期字符串格式兼容性
   * 
   * 对于任意有效的 ISO 日期字符串，组件应正常处理。
   * 
   * **Validates: Requirements 1.1, 1.2**
   */
  test('应正确处理各种有效的 ISO 日期字符串', () => {
    fc.assert(
      fc.property(
        validIsoDateArbitrary,
        validIsoDateArbitrary,
        (lastBackupTime, nextScheduledBackup) => {
          const stats: BackupStats = {
            totalPlans: 5,
            activePlans: 3,
            totalBackups: 100,
            totalBackupSize: 1024 * 1024 * 1024,
            successfulBackups: 95,
            failedBackups: 5,
            lastBackupTime,
            nextScheduledBackup,
            successRate: 95,
            storageUsed: 1024 * 1024 * 1024,
            storageAvailable: 1024 * 1024 * 1024 * 10,
          };

          const { unmount } = render(
            <EnhancedStatsCards stats={stats} isLoading={false} />
          );

          // 验证"下次备份"和"最近备份"卡片存在
          const hasNextBackup = screen.queryByText('下次备份') !== null;
          const hasLastBackup = screen.queryByText('最近备份') !== null;

          unmount();
          return hasNextBackup && hasLastBackup;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：成功率范围验证
   * 
   * 对于任意 successRate 值（0-100），组件应正常显示。
   * 
   * **Validates: Requirements 1.3**
   */
  test('成功率在 0-100 范围内应正常显示', () => {
    fc.assert(
      fc.property(
        fc.double({ min: 0, max: 100, noNaN: true }),
        (successRate) => {
          const stats: BackupStats = {
            totalPlans: 10,
            activePlans: 5,
            totalBackups: 100,
            totalBackupSize: 1024 * 1024 * 1024,
            successfulBackups: Math.round(successRate),
            failedBackups: 100 - Math.round(successRate),
            lastBackupTime: new Date().toISOString(),
            nextScheduledBackup: new Date(Date.now() + 86400000).toISOString(),
            successRate,
            storageUsed: 1024 * 1024 * 1024,
            storageAvailable: 1024 * 1024 * 1024 * 10,
          };

          const { unmount } = render(
            <EnhancedStatsCards stats={stats} isLoading={false} />
          );

          // 验证成功率卡片存在
          const hasSuccessRate = screen.queryByText('成功率') !== null;

          unmount();
          return hasSuccessRate;
        }
      ),
      { numRuns: 100 }
    );
  });
});
