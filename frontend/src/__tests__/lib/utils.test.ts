/**
 * 存储大小格式化工具函数单元测试
 * 
 * 测试 formatStorageSize() 和 parseStorageSize() 函数
 * Requirements: 3.5 - 存储配额设置时，提供滑块和数字输入两种方式，并实时显示换算后的大小
 */

import { formatStorageSize, parseStorageSize } from '@/lib/utils';

describe('formatStorageSize', () => {
  describe('基本单位转换', () => {
    it('应该正确格式化 0 字节', () => {
      expect(formatStorageSize(0)).toBe('0 B');
    });

    it('应该正确格式化字节 (B)', () => {
      expect(formatStorageSize(1)).toBe('1 B');
      expect(formatStorageSize(512)).toBe('512 B');
      expect(formatStorageSize(1023)).toBe('1023 B');
    });

    it('应该正确格式化千字节 (KB)', () => {
      expect(formatStorageSize(1024)).toBe('1 KB');
      expect(formatStorageSize(1536)).toBe('1.5 KB');
      expect(formatStorageSize(2048)).toBe('2 KB');
    });

    it('应该正确格式化兆字节 (MB)', () => {
      expect(formatStorageSize(1024 * 1024)).toBe('1 MB');
      expect(formatStorageSize(1.5 * 1024 * 1024)).toBe('1.5 MB');
    });

    it('应该正确格式化吉字节 (GB)', () => {
      expect(formatStorageSize(1024 * 1024 * 1024)).toBe('1 GB');
      expect(formatStorageSize(1073741824)).toBe('1 GB');
    });

    it('应该正确格式化太字节 (TB)', () => {
      expect(formatStorageSize(1024 * 1024 * 1024 * 1024)).toBe('1 TB');
      expect(formatStorageSize(1099511627776)).toBe('1 TB');
    });
  });

  describe('小数位数控制', () => {
    it('应该支持自定义小数位数', () => {
      expect(formatStorageSize(1536, 1)).toBe('1.5 KB');
      expect(formatStorageSize(1536, 0)).toBe('2 KB');
      expect(formatStorageSize(1536, 3)).toBe('1.5 KB');
    });

    it('应该移除不必要的尾随零', () => {
      expect(formatStorageSize(1024, 2)).toBe('1 KB');
      expect(formatStorageSize(2048, 2)).toBe('2 KB');
    });
  });

  describe('边界情况', () => {
    it('应该处理非常大的数值', () => {
      // 超过 TB 的数值应该仍然使用 TB
      const largeValue = 10 * 1024 * 1024 * 1024 * 1024; // 10 TB
      expect(formatStorageSize(largeValue)).toBe('10 TB');
    });
  });
});

describe('parseStorageSize', () => {
  describe('基本单位解析', () => {
    it('应该正确解析字节 (B)', () => {
      expect(parseStorageSize('0 B')).toBe(0);
      expect(parseStorageSize('1 B')).toBe(1);
      expect(parseStorageSize('512 B')).toBe(512);
    });

    it('应该正确解析千字节 (KB)', () => {
      expect(parseStorageSize('1 KB')).toBe(1024);
      expect(parseStorageSize('1.5 KB')).toBe(1536);
      expect(parseStorageSize('2 KB')).toBe(2048);
    });

    it('应该正确解析兆字节 (MB)', () => {
      expect(parseStorageSize('1 MB')).toBe(1024 * 1024);
      expect(parseStorageSize('1.5 MB')).toBe(1.5 * 1024 * 1024);
    });

    it('应该正确解析吉字节 (GB)', () => {
      expect(parseStorageSize('1 GB')).toBe(1024 * 1024 * 1024);
      expect(parseStorageSize('1.5 GB')).toBe(1610612736);
    });

    it('应该正确解析太字节 (TB)', () => {
      expect(parseStorageSize('1 TB')).toBe(1024 * 1024 * 1024 * 1024);
      expect(parseStorageSize('1 TB')).toBe(1099511627776);
    });
  });

  describe('格式兼容性', () => {
    it('应该支持无空格格式', () => {
      expect(parseStorageSize('1KB')).toBe(1024);
      expect(parseStorageSize('1.5GB')).toBe(1610612736);
    });

    it('应该支持大小写不敏感', () => {
      expect(parseStorageSize('1 kb')).toBe(1024);
      expect(parseStorageSize('1 Kb')).toBe(1024);
      expect(parseStorageSize('1 KB')).toBe(1024);
      expect(parseStorageSize('1 gb')).toBe(1024 * 1024 * 1024);
    });

    it('应该处理首尾空格', () => {
      expect(parseStorageSize('  1 KB  ')).toBe(1024);
      expect(parseStorageSize('\t1 GB\n')).toBe(1024 * 1024 * 1024);
    });
  });

  describe('错误处理', () => {
    it('应该对空字符串抛出错误', () => {
      expect(() => parseStorageSize('')).toThrow('存储大小字符串不能为空');
      expect(() => parseStorageSize('   ')).toThrow('存储大小字符串不能为空');
    });

    it('应该对无效格式抛出错误', () => {
      expect(() => parseStorageSize('abc')).toThrow('无效的存储大小格式');
      expect(() => parseStorageSize('1')).toThrow('无效的存储大小格式');
      expect(() => parseStorageSize('KB')).toThrow('无效的存储大小格式');
    });

    it('应该对无效单位抛出错误', () => {
      expect(() => parseStorageSize('1 PB')).toThrow('无效的存储大小格式');
      expect(() => parseStorageSize('1 XB')).toThrow('无效的存储大小格式');
    });
  });
});

describe('formatStorageSize 和 parseStorageSize 往返一致性', () => {
  it('格式化后再解析应该得到原始值（精确值）', () => {
    const testValues = [0, 1024, 1536, 1024 * 1024, 1024 * 1024 * 1024];
    
    for (const bytes of testValues) {
      const formatted = formatStorageSize(bytes);
      const parsed = parseStorageSize(formatted);
      expect(parsed).toBe(bytes);
    }
  });

  it('格式化后再解析应该得到近似原始值（允许精度损失）', () => {
    const testValues = [1234, 12345, 123456, 1234567, 12345678];
    
    for (const bytes of testValues) {
      const formatted = formatStorageSize(bytes);
      const parsed = parseStorageSize(formatted);
      // 允许 1% 的精度损失
      const tolerance = Math.max(bytes * 0.01, 1);
      expect(Math.abs(parsed - bytes)).toBeLessThanOrEqual(tolerance);
    }
  });
});
