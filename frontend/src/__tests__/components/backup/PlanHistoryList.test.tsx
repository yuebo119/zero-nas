/**
 * PlanHistoryList 组件单元测试
 * 
 * 测试计划历史记录列表组件的功能：
 * - 历史记录显示（需求 2.3）
 * - 最多显示 5 条记录（属性 3）
 * - 按时间倒序排列（属性 3）
 * - 状态、时间、大小等信息显示
 * 
 * Feature: backup-restore-enhancement
 * **Validates: Requirements 2.3**
 */

import { render, screen } from '@testing-library/react';
import '@testing-library/jest-dom';
import {
  PlanHistoryList,
  processHistoryRecords,
  MAX_HISTORY_COUNT,
} from '@/components/backup/PlanHistoryList';
import type { BackupHistory } from '@/types/backup';

// ============================================================================
// 测试数据
// ============================================================================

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

/**
 * 创建多条历史记录
 * 
 * @param count - 记录数量
 * @param baseTime - 基准时间（ISO 字符串）
 * @returns 历史记录数组
 */
function createMockHistoryList(count: number, baseTime: string = '2024-01-15T00:00:00Z'): BackupHistory[] {
  const base = new Date(baseTime).getTime();
  return Array.from({ length: count }, (_, index) => {
    const startTime = new Date(base + index * 3600000).toISOString(); // 每条间隔 1 小时
    const endTime = new Date(base + index * 3600000 + 900000).toISOString(); // 15 分钟后结束
    return createMockHistory({
      id: `history-${index + 1}`,
      startTime,
      endTime,
    });
  });
}

// ============================================================================
// 测试套件
// ============================================================================

describe('PlanHistoryList 组件', () => {
  describe('基本渲染', () => {
    test('应正确渲染历史记录列表', () => {
      const history = createMockHistoryList(3);
      
      render(<PlanHistoryList history={history} />);
      
      expect(screen.getByText('最近执行历史')).toBeInTheDocument();
      expect(screen.getByText(/显示最近 3 条记录/)).toBeInTheDocument();
    });

    test('当历史记录为空时应显示空状态', () => {
      render(<PlanHistoryList history={[]} />);
      
      expect(screen.getByText('暂无执行历史')).toBeInTheDocument();
      expect(screen.getByText('该计划尚未执行过备份任务')).toBeInTheDocument();
    });

    test('当正在加载时应显示加载状态', () => {
      render(<PlanHistoryList history={[]} isLoading={true} />);
      
      expect(screen.getByText('加载历史记录...')).toBeInTheDocument();
    });
  });

  describe('历史记录数量限制（属性 3）', () => {
    test('当历史记录超过 5 条时应只显示最近 5 条', () => {
      const history = createMockHistoryList(10);
      
      render(<PlanHistoryList history={history} />);
      
      expect(screen.getByText(/显示最近 5 条记录/)).toBeInTheDocument();
    });

    test('当历史记录少于 5 条时应显示全部', () => {
      const history = createMockHistoryList(3);
      
      render(<PlanHistoryList history={history} />);
      
      expect(screen.getByText(/显示最近 3 条记录/)).toBeInTheDocument();
    });

    test('MAX_HISTORY_COUNT 应为 5', () => {
      expect(MAX_HISTORY_COUNT).toBe(5);
    });
  });

  describe('状态显示', () => {
    test('应正确显示成功状态', () => {
      const history = [createMockHistory({ status: 'Completed' })];
      
      render(<PlanHistoryList history={history} />);
      
      expect(screen.getByText('成功')).toBeInTheDocument();
    });

    test('应正确显示失败状态', () => {
      const history = [createMockHistory({ status: 'Failed' })];
      
      render(<PlanHistoryList history={history} />);
      
      expect(screen.getByText('失败')).toBeInTheDocument();
    });

    test('应正确显示运行中状态', () => {
      const history = [createMockHistory({ status: 'Running', endTime: null })];
      
      render(<PlanHistoryList history={history} />);
      
      expect(screen.getByText('运行中')).toBeInTheDocument();
    });

    test('应正确显示等待中状态', () => {
      const history = [createMockHistory({ status: 'Pending' })];
      
      render(<PlanHistoryList history={history} />);
      
      expect(screen.getByText('等待中')).toBeInTheDocument();
    });

    test('应正确显示已取消状态', () => {
      const history = [createMockHistory({ status: 'Cancelled' })];
      
      render(<PlanHistoryList history={history} />);
      
      expect(screen.getByText('已取消')).toBeInTheDocument();
    });
  });

  describe('详细信息显示', () => {
    test('应显示文件数量', () => {
      const history = [createMockHistory({ fileCount: 2500 })];
      
      render(<PlanHistoryList history={history} />);
      
      expect(screen.getByText(/2,500 个文件/)).toBeInTheDocument();
    });

    test('应显示备份大小', () => {
      const history = [createMockHistory({ totalSize: 1024 * 1024 * 500 })]; // 500 MB
      
      render(<PlanHistoryList history={history} />);
      
      expect(screen.getByText(/500 MB/)).toBeInTheDocument();
    });

    test('应显示警告数量（当有警告时）', () => {
      const history = [createMockHistory({ warningCount: 5 })];
      
      render(<PlanHistoryList history={history} />);
      
      expect(screen.getByText('5')).toBeInTheDocument();
    });

    test('应显示错误数量（当有错误时）', () => {
      const history = [createMockHistory({ errorCount: 3 })];
      
      render(<PlanHistoryList history={history} />);
      
      expect(screen.getByText('3')).toBeInTheDocument();
    });

    test('应显示错误信息（当有错误消息时）', () => {
      const errorMessage = '磁盘空间不足，备份失败';
      const history = [createMockHistory({ 
        status: 'Failed',
        errorMessage,
      })];
      
      render(<PlanHistoryList history={history} />);
      
      expect(screen.getByText(errorMessage)).toBeInTheDocument();
    });

    test('当没有错误消息时不应显示错误区域', () => {
      const history = [createMockHistory({ errorMessage: null })];
      
      render(<PlanHistoryList history={history} />);
      
      expect(screen.queryByText(/磁盘空间不足/)).not.toBeInTheDocument();
    });
  });

  describe('自定义类名', () => {
    test('应支持自定义 className', () => {
      const history = createMockHistoryList(2);
      const { container } = render(
        <PlanHistoryList history={history} className="custom-history-class" />
      );
      
      const element = container.querySelector('.custom-history-class');
      expect(element).toBeInTheDocument();
    });
  });
});

// ============================================================================
// processHistoryRecords 函数测试
// ============================================================================

describe('processHistoryRecords 函数', () => {
  describe('数量限制', () => {
    test('当记录数超过 5 条时应返回最近 5 条', () => {
      const history = createMockHistoryList(10);
      
      const result = processHistoryRecords(history);
      
      expect(result).toHaveLength(5);
    });

    test('当记录数少于 5 条时应返回全部', () => {
      const history = createMockHistoryList(3);
      
      const result = processHistoryRecords(history);
      
      expect(result).toHaveLength(3);
    });

    test('当记录数为 0 时应返回空数组', () => {
      const result = processHistoryRecords([]);
      
      expect(result).toHaveLength(0);
    });

    test('当记录数正好为 5 条时应返回全部', () => {
      const history = createMockHistoryList(5);
      
      const result = processHistoryRecords(history);
      
      expect(result).toHaveLength(5);
    });
  });

  describe('时间排序（属性 3）', () => {
    test('应按时间倒序排列（最新的在前）', () => {
      const history = [
        createMockHistory({ id: 'old', startTime: '2024-01-01T00:00:00Z' }),
        createMockHistory({ id: 'newest', startTime: '2024-01-15T00:00:00Z' }),
        createMockHistory({ id: 'middle', startTime: '2024-01-10T00:00:00Z' }),
      ];
      
      const result = processHistoryRecords(history);
      
      expect(result[0].id).toBe('newest');
      expect(result[1].id).toBe('middle');
      expect(result[2].id).toBe('old');
    });

    test('当有多条记录时应返回最新的 5 条', () => {
      // 创建 10 条记录，时间从旧到新
      const history = Array.from({ length: 10 }, (_, index) => {
        const startTime = new Date(2024, 0, index + 1).toISOString();
        return createMockHistory({
          id: `history-${index + 1}`,
          startTime,
        });
      });
      
      const result = processHistoryRecords(history);
      
      // 应该返回最新的 5 条（index 5-9，即 history-6 到 history-10）
      expect(result).toHaveLength(5);
      expect(result[0].id).toBe('history-10'); // 最新
      expect(result[4].id).toBe('history-6');  // 第 5 新
    });

    test('不应修改原始数组', () => {
      const history = [
        createMockHistory({ id: 'a', startTime: '2024-01-01T00:00:00Z' }),
        createMockHistory({ id: 'b', startTime: '2024-01-15T00:00:00Z' }),
      ];
      const originalFirstId = history[0].id;
      
      processHistoryRecords(history);
      
      expect(history[0].id).toBe(originalFirstId);
    });
  });

  describe('边界情况', () => {
    test('应正确处理相同时间的记录', () => {
      const sameTime = '2024-01-15T00:00:00Z';
      const history = [
        createMockHistory({ id: 'a', startTime: sameTime }),
        createMockHistory({ id: 'b', startTime: sameTime }),
        createMockHistory({ id: 'c', startTime: sameTime }),
      ];
      
      const result = processHistoryRecords(history);
      
      expect(result).toHaveLength(3);
    });

    test('应正确处理单条记录', () => {
      const history = [createMockHistory({ id: 'single' })];
      
      const result = processHistoryRecords(history);
      
      expect(result).toHaveLength(1);
      expect(result[0].id).toBe('single');
    });
  });
});
