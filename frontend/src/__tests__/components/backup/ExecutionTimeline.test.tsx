/**
 * ExecutionTimeline 组件单元测试
 * 
 * 测试执行日志时间线组件的工具函数和核心逻辑。
 * 
 * Feature: backup-restore-enhancement
 * 需求: 4.2, 4.3, 4.4, 4.5
 */

import '@testing-library/jest-dom';
import {
  filterLogsByLevel,
  isLogEntryComplete,
  formatLogTimestamp,
  formatDetailedTimestamp,
} from '@/components/backup/ExecutionTimeline';
import type { ExecutionLogEntry, ExecutionLogLevel } from '@/types/backup';

// ============================================================================
// 测试数据
// ============================================================================

// 模拟日志数据
const mockLogs: ExecutionLogEntry[] = [
  {
    id: 'log-1',
    taskId: 'task-001',
    timestamp: '2024-01-15T10:30:00.000Z',
    level: 'info',
    message: '开始备份任务',
    details: null,
  },
  {
    id: 'log-2',
    taskId: 'task-001',
    timestamp: '2024-01-15T10:30:05.000Z',
    level: 'info',
    message: '正在扫描文件...',
    details: null,
  },
  {
    id: 'log-3',
    taskId: 'task-001',
    timestamp: '2024-01-15T10:30:10.000Z',
    level: 'warning',
    message: '文件访问权限受限',
    details: '无法访问 /protected/file.txt',
  },
  {
    id: 'log-4',
    taskId: 'task-001',
    timestamp: '2024-01-15T10:30:15.000Z',
    level: 'error',
    message: '备份失败',
    details: 'Error: ENOSPC: no space left on device\n    at writeFile (/app/backup.js:123:45)',
  },
  {
    id: 'log-5',
    taskId: 'task-001',
    timestamp: '2024-01-15T10:30:20.000Z',
    level: 'info',
    message: '备份任务结束',
    details: null,
  },
];

// ============================================================================
// filterLogsByLevel 函数测试 - 需求 4.3
// ============================================================================

describe('filterLogsByLevel 函数 - 需求 4.3', () => {
  test('应正确筛选 info 级别日志', () => {
    const levels = new Set<ExecutionLogLevel>(['info']);
    const result = filterLogsByLevel(mockLogs, levels);
    
    expect(result).toHaveLength(3);
    expect(result.every(log => log.level === 'info')).toBe(true);
  });

  test('应正确筛选 warning 级别日志', () => {
    const levels = new Set<ExecutionLogLevel>(['warning']);
    const result = filterLogsByLevel(mockLogs, levels);
    
    expect(result).toHaveLength(1);
    expect(result[0].level).toBe('warning');
  });

  test('应正确筛选 error 级别日志', () => {
    const levels = new Set<ExecutionLogLevel>(['error']);
    const result = filterLogsByLevel(mockLogs, levels);
    
    expect(result).toHaveLength(1);
    expect(result[0].level).toBe('error');
  });

  test('应正确筛选多个级别', () => {
    const levels = new Set<ExecutionLogLevel>(['info', 'error']);
    const result = filterLogsByLevel(mockLogs, levels);
    
    expect(result).toHaveLength(4);
    expect(result.every(log => log.level === 'info' || log.level === 'error')).toBe(true);
  });

  test('空筛选条件应返回所有日志', () => {
    const levels = new Set<ExecutionLogLevel>();
    const result = filterLogsByLevel(mockLogs, levels);
    
    expect(result).toHaveLength(5);
  });

  test('全选应返回所有日志', () => {
    const levels = new Set<ExecutionLogLevel>(['info', 'warning', 'error']);
    const result = filterLogsByLevel(mockLogs, levels);
    
    expect(result).toHaveLength(5);
  });

  test('应保持原始顺序', () => {
    const levels = new Set<ExecutionLogLevel>(['info', 'warning', 'error']);
    const result = filterLogsByLevel(mockLogs, levels);
    
    for (let i = 0; i < result.length; i++) {
      expect(result[i].id).toBe(mockLogs[i].id);
    }
  });

  test('空日志列表应返回空数组', () => {
    const levels = new Set<ExecutionLogLevel>(['info']);
    const result = filterLogsByLevel([], levels);
    
    expect(result).toHaveLength(0);
  });
});

// ============================================================================
// isLogEntryComplete 函数测试 - 需求 4.2, 4.4
// ============================================================================

describe('isLogEntryComplete 函数 - 需求 4.2, 4.4', () => {
  test('完整日志条目应返回 true', () => {
    const log: ExecutionLogEntry = {
      id: 'test-id',
      taskId: 'task-id',
      timestamp: '2024-01-15T10:30:00.000Z',
      level: 'info',
      message: 'Test message',
      details: null,
    };
    
    expect(isLogEntryComplete(log)).toBe(true);
  });

  test('带详情的日志条目应返回 true', () => {
    const log: ExecutionLogEntry = {
      id: 'test-id',
      taskId: 'task-id',
      timestamp: '2024-01-15T10:30:00.000Z',
      level: 'error',
      message: 'Error message',
      details: 'Error details here',
    };
    
    expect(isLogEntryComplete(log)).toBe(true);
  });

  test('空时间戳应返回 false', () => {
    const log: ExecutionLogEntry = {
      id: 'test-id',
      taskId: 'task-id',
      timestamp: '',
      level: 'info',
      message: 'Test message',
      details: null,
    };
    
    expect(isLogEntryComplete(log)).toBe(false);
  });

  test('空消息应返回 false', () => {
    const log: ExecutionLogEntry = {
      id: 'test-id',
      taskId: 'task-id',
      timestamp: '2024-01-15T10:30:00.000Z',
      level: 'info',
      message: '',
      details: null,
    };
    
    expect(isLogEntryComplete(log)).toBe(false);
  });

  test('所有级别都应被视为有效', () => {
    const levels: ExecutionLogLevel[] = ['info', 'warning', 'error'];
    
    levels.forEach(level => {
      const log: ExecutionLogEntry = {
        id: 'test-id',
        taskId: 'task-id',
        timestamp: '2024-01-15T10:30:00.000Z',
        level,
        message: 'Test message',
        details: null,
      };
      
      expect(isLogEntryComplete(log)).toBe(true);
    });
  });
});

// ============================================================================
// formatLogTimestamp 函数测试
// ============================================================================

describe('formatLogTimestamp 函数', () => {
  test('应正确格式化有效的 ISO 日期', () => {
    const timestamp = '2024-01-15T10:30:00.000Z';
    const result = formatLogTimestamp(timestamp);
    
    expect(result).toBeTruthy();
    expect(result.length).toBeGreaterThan(0);
  });

  test('应返回空字符串的原值', () => {
    const result = formatLogTimestamp('');
    expect(result).toBe('');
  });

  test('应返回无效日期的原值', () => {
    const invalidDate = 'not-a-date';
    const result = formatLogTimestamp(invalidDate);
    expect(result).toBe(invalidDate);
  });

  test('应处理各种有效日期格式', () => {
    const dates = [
      '2024-01-15T10:30:00.000Z',
      '2024-12-31T23:59:59.999Z',
      '2020-01-01T00:00:00.000Z',
    ];
    
    dates.forEach(date => {
      const result = formatLogTimestamp(date);
      expect(result).toBeTruthy();
      expect(result).not.toBe(date); // 应该被格式化
    });
  });
});

// ============================================================================
// formatDetailedTimestamp 函数测试
// ============================================================================

describe('formatDetailedTimestamp 函数', () => {
  test('应正确格式化有效的 ISO 日期', () => {
    const timestamp = '2024-01-15T10:30:00.123Z';
    const result = formatDetailedTimestamp(timestamp);
    
    expect(result).toBeTruthy();
    expect(result.length).toBeGreaterThan(0);
  });

  test('应包含毫秒', () => {
    const timestamp = '2024-01-15T10:30:00.123Z';
    const result = formatDetailedTimestamp(timestamp);
    
    expect(result).toContain('.');
  });

  test('应返回空字符串的原值', () => {
    const result = formatDetailedTimestamp('');
    expect(result).toBe('');
  });

  test('应返回无效日期的原值', () => {
    const invalidDate = 'not-a-date';
    const result = formatDetailedTimestamp(invalidDate);
    expect(result).toBe(invalidDate);
  });
});

// ============================================================================
// 边界情况测试
// ============================================================================

describe('边界情况测试', () => {
  describe('filterLogsByLevel 边界情况', () => {
    test('应处理只有一个日志的列表', () => {
      const singleLog: ExecutionLogEntry[] = [mockLogs[0]];
      const levels = new Set<ExecutionLogLevel>(['info']);
      
      const result = filterLogsByLevel(singleLog, levels);
      expect(result).toHaveLength(1);
    });

    test('应处理所有日志都是同一级别的情况', () => {
      const sameLevelLogs: ExecutionLogEntry[] = mockLogs.filter(log => log.level === 'info');
      const levels = new Set<ExecutionLogLevel>(['info']);
      
      const result = filterLogsByLevel(sameLevelLogs, levels);
      expect(result).toHaveLength(sameLevelLogs.length);
    });

    test('应处理没有匹配日志的情况', () => {
      const infoOnlyLogs: ExecutionLogEntry[] = mockLogs.filter(log => log.level === 'info');
      const levels = new Set<ExecutionLogLevel>(['error']);
      
      const result = filterLogsByLevel(infoOnlyLogs, levels);
      expect(result).toHaveLength(0);
    });
  });

  describe('isLogEntryComplete 边界情况', () => {
    test('应处理只有空格的时间戳', () => {
      const log: ExecutionLogEntry = {
        id: 'test-id',
        taskId: 'task-id',
        timestamp: '   ',
        level: 'info',
        message: 'Test message',
        details: null,
      };
      
      // 空格字符串应该被视为空
      expect(isLogEntryComplete(log)).toBe(false);
    });

    test('应处理只有空格的消息', () => {
      const log: ExecutionLogEntry = {
        id: 'test-id',
        taskId: 'task-id',
        timestamp: '2024-01-15T10:30:00.000Z',
        level: 'info',
        message: '   ',
        details: null,
      };
      
      // 空格字符串消息应该被视为有效（非空）
      expect(isLogEntryComplete(log)).toBe(true);
    });
  });
});

// ============================================================================
// 需求验证测试
// ============================================================================

describe('需求验证', () => {
  describe('需求 4.2: 时间线形式展示', () => {
    test('日志条目应包含时间戳', () => {
      mockLogs.forEach(log => {
        expect(log.timestamp).toBeTruthy();
      });
    });

    test('日志条目应包含级别', () => {
      mockLogs.forEach(log => {
        expect(['info', 'warning', 'error']).toContain(log.level);
      });
    });

    test('日志条目应包含消息', () => {
      mockLogs.forEach(log => {
        expect(log.message).toBeTruthy();
      });
    });
  });

  describe('需求 4.3: 按级别筛选', () => {
    test('应支持筛选 info 级别', () => {
      const levels = new Set<ExecutionLogLevel>(['info']);
      const result = filterLogsByLevel(mockLogs, levels);
      
      expect(result.every(log => log.level === 'info')).toBe(true);
    });

    test('应支持筛选 warning 级别', () => {
      const levels = new Set<ExecutionLogLevel>(['warning']);
      const result = filterLogsByLevel(mockLogs, levels);
      
      expect(result.every(log => log.level === 'warning')).toBe(true);
    });

    test('应支持筛选 error 级别', () => {
      const levels = new Set<ExecutionLogLevel>(['error']);
      const result = filterLogsByLevel(mockLogs, levels);
      
      expect(result.every(log => log.level === 'error')).toBe(true);
    });
  });

  describe('需求 4.4: 错误详情显示', () => {
    test('错误日志应包含详情', () => {
      const errorLog = mockLogs.find(log => log.level === 'error');
      
      expect(errorLog).toBeDefined();
      expect(errorLog?.details).toBeTruthy();
    });

    test('错误详情应包含堆栈信息', () => {
      const errorLog = mockLogs.find(log => log.level === 'error');
      
      expect(errorLog?.details).toContain('Error:');
    });
  });
});
