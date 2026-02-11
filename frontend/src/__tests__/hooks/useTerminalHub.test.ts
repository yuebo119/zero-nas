/**
 * useTerminalHub 单元测试
 * 测试导出的纯函数：calculateRetryDelay、uint8ArrayToBase64、base64ToUint8Array
 *
 * **Validates: Requirements 2.3, 5.1, 5.2, 5.3**
 */
import {
  calculateRetryDelay,
  uint8ArrayToBase64,
  base64ToUint8Array,
} from '@/hooks/useTerminalHub';

// ============================================
// calculateRetryDelay 单元测试
// ============================================

describe('calculateRetryDelay', () => {
  /**
   * 测试：具体重试次数对应的延迟值
   * Validates: Requirements 5.3
   */
  it('retryCount=0 时返回 3000ms（初始延迟）', () => {
    expect(calculateRetryDelay(0)).toBe(3000);
  });

  it('retryCount=1 时返回 6000ms', () => {
    expect(calculateRetryDelay(1)).toBe(6000);
  });

  it('retryCount=2 时返回 12000ms', () => {
    expect(calculateRetryDelay(2)).toBe(12000);
  });

  it('retryCount=3 时返回 24000ms', () => {
    expect(calculateRetryDelay(3)).toBe(24000);
  });

  it('retryCount=4 时返回 30000ms（达到上限，3000*16=48000 被截断）', () => {
    expect(calculateRetryDelay(4)).toBe(30000);
  });

  it('retryCount=10 时返回 30000ms（远超上限）', () => {
    expect(calculateRetryDelay(10)).toBe(30000);
  });

  it('retryCount=100 时返回 30000ms（极大值）', () => {
    expect(calculateRetryDelay(100)).toBe(30000);
  });
});

// ============================================
// uint8ArrayToBase64 单元测试
// ============================================

describe('uint8ArrayToBase64', () => {
  /**
   * 测试：空数组编码
   * Validates: Requirements 2.3
   */
  it('空 Uint8Array 应编码为空字符串', () => {
    const data = new Uint8Array([]);
    expect(uint8ArrayToBase64(data)).toBe('');
  });

  /**
   * 测试：单字节编码
   */
  it('单字节应正确编码', () => {
    // ASCII 'A' = 65，Base64 编码为 'QQ=='
    const data = new Uint8Array([65]);
    expect(uint8ArrayToBase64(data)).toBe('QQ==');
  });

  /**
   * 测试：ASCII 字符串编码
   */
  it('ASCII 字符串 "Hello" 应正确编码', () => {
    // "Hello" = [72, 101, 108, 108, 111]
    const data = new Uint8Array([72, 101, 108, 108, 111]);
    expect(uint8ArrayToBase64(data)).toBe('SGVsbG8=');
  });

  /**
   * 测试：二进制数据编码（包含 0x00 和 0xFF）
   */
  it('包含 0x00 和 0xFF 的二进制数据应正确编码', () => {
    const data = new Uint8Array([0, 255, 128, 1]);
    const base64 = uint8ArrayToBase64(data);
    // 验证可以解码回来
    const decoded = base64ToUint8Array(base64);
    expect(decoded).toEqual(data);
  });

  /**
   * 测试：所有字节值（0-255）编码
   */
  it('所有字节值 0-255 应正确编码', () => {
    const data = new Uint8Array(256);
    for (let i = 0; i < 256; i++) {
      data[i] = i;
    }
    const base64 = uint8ArrayToBase64(data);
    const decoded = base64ToUint8Array(base64);
    expect(decoded).toEqual(data);
  });
});

// ============================================
// base64ToUint8Array 单元测试
// ============================================

describe('base64ToUint8Array', () => {
  /**
   * 测试：空字符串解码
   * Validates: Requirements 2.3
   */
  it('空字符串应解码为空 Uint8Array', () => {
    const result = base64ToUint8Array('');
    expect(result).toEqual(new Uint8Array([]));
  });

  /**
   * 测试：单字节解码
   */
  it('Base64 "QQ==" 应解码为 [65]（ASCII "A"）', () => {
    const result = base64ToUint8Array('QQ==');
    expect(result).toEqual(new Uint8Array([65]));
  });

  /**
   * 测试：ASCII 字符串解码
   */
  it('Base64 "SGVsbG8=" 应解码为 "Hello" 的字节序列', () => {
    const result = base64ToUint8Array('SGVsbG8=');
    // "Hello" = [72, 101, 108, 108, 111]
    expect(result).toEqual(new Uint8Array([72, 101, 108, 108, 111]));
  });

  /**
   * 测试：无效 Base64 应抛出错误
   */
  it('无效 Base64 字符串应抛出错误', () => {
    expect(() => base64ToUint8Array('!!!invalid!!!')).toThrow();
  });
});

// ============================================
// Base64 Round-Trip 单元测试
// ============================================

describe('Base64 编解码 Round-Trip', () => {
  /**
   * 测试：编码后解码应得到原始数据
   * Validates: Requirements 2.3
   */
  it('编码后解码应得到原始数据', () => {
    const original = new Uint8Array([72, 101, 108, 108, 111, 32, 87, 111, 114, 108, 100]);
    const encoded = uint8ArrayToBase64(original);
    const decoded = base64ToUint8Array(encoded);
    expect(decoded).toEqual(original);
  });

  /**
   * 测试：ANSI 转义序列的 Round-Trip
   * 终端数据经常包含 ANSI 转义序列
   */
  it('ANSI 转义序列数据应正确 Round-Trip', () => {
    // ESC[31m (红色文本) + "Error" + ESC[0m (重置)
    const ansiData = new Uint8Array([27, 91, 51, 49, 109, 69, 114, 114, 111, 114, 27, 91, 48, 109]);
    const encoded = uint8ArrayToBase64(ansiData);
    const decoded = base64ToUint8Array(encoded);
    expect(decoded).toEqual(ansiData);
  });

  /**
   * 测试：大块数据的 Round-Trip
   */
  it('大块数据（4KB）应正确 Round-Trip', () => {
    const size = 4096;
    const original = new Uint8Array(size);
    for (let i = 0; i < size; i++) {
      original[i] = i % 256;
    }
    const encoded = uint8ArrayToBase64(original);
    const decoded = base64ToUint8Array(encoded);
    expect(decoded).toEqual(original);
  });
});
