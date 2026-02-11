/**
 * useTerminalHub 指数退避算法属性测试
 * 使用 fast-check 验证 calculateRetryDelay 的正确性属性
 *
 * **Feature: container-terminal, Property 9: 指数退避算法正确性**
 * **Validates: Requirements 5.3**
 */
import * as fc from 'fast-check';
import { calculateRetryDelay } from '@/hooks/useTerminalHub';

/** 初始重连延迟（毫秒） */
const INITIAL_RETRY_DELAY = 3000;

/** 最大重连延迟（毫秒） */
const MAX_RETRY_DELAY = 30000;

describe('Property 9: 指数退避算法正确性', () => {
  /**
   * Property 9a: 延迟值始终在 [3000, 30000] 范围内
   * 对于任意非负重试次数，计算的延迟值必须在有效范围内
   * **Validates: Requirements 5.3**
   */
  it('延迟值始终在 [INITIAL_RETRY_DELAY, MAX_RETRY_DELAY] 范围内', () => {
    fc.assert(
      fc.property(
        // 生成 0 到 100 的非负整数作为重试次数
        fc.nat({ max: 100 }),
        (retryCount) => {
          const delay = calculateRetryDelay(retryCount);
          return delay >= INITIAL_RETRY_DELAY && delay <= MAX_RETRY_DELAY;
        },
      ),
      { numRuns: 200 },
    );
  });

  /**
   * Property 9b: 延迟值等于 min(3000 * 2^n, 30000)
   * 对于任意非负重试次数，计算结果必须与公式一致
   * **Validates: Requirements 5.3**
   */
  it('延迟值等于 min(3000 * 2^retryCount, 30000)', () => {
    fc.assert(
      fc.property(
        // 限制在合理范围内避免浮点溢出（2^50 已远超 MAX_RETRY_DELAY）
        fc.nat({ max: 50 }),
        (retryCount) => {
          const delay = calculateRetryDelay(retryCount);
          const expected = Math.min(
            INITIAL_RETRY_DELAY * Math.pow(2, retryCount),
            MAX_RETRY_DELAY,
          );
          return delay === expected;
        },
      ),
      { numRuns: 200 },
    );
  });

  /**
   * Property 9c: 延迟值随重试次数单调递增（直到达到上限）
   * 对于任意两个重试次数 a < b，delay(a) <= delay(b)
   * **Validates: Requirements 5.3**
   */
  it('延迟值随重试次数单调递增（直到达到上限）', () => {
    fc.assert(
      fc.property(
        fc.nat({ max: 50 }),
        fc.nat({ max: 50 }),
        (a, b) => {
          // 确保 a <= b
          const smaller = Math.min(a, b);
          const larger = Math.max(a, b);
          const delaySmaller = calculateRetryDelay(smaller);
          const delayLarger = calculateRetryDelay(larger);
          return delaySmaller <= delayLarger;
        },
      ),
      { numRuns: 200 },
    );
  });

  /**
   * Property 9d: 达到上限后延迟值恒定为 MAX_RETRY_DELAY
   * 当 3000 * 2^n >= 30000 时（即 n >= 4，因为 3000 * 2^4 = 48000 > 30000，
   * 实际 n >= ceil(log2(30000/3000)) = ceil(log2(10)) ≈ 4），延迟值应恒为 30000
   * **Validates: Requirements 5.3**
   */
  it('重试次数足够大时延迟值恒定为 MAX_RETRY_DELAY', () => {
    fc.assert(
      fc.property(
        // 生成 4 到 100 的整数（n >= 4 时 3000 * 2^4 = 48000 > 30000）
        fc.integer({ min: 4, max: 100 }),
        (retryCount) => {
          const delay = calculateRetryDelay(retryCount);
          return delay === MAX_RETRY_DELAY;
        },
      ),
      { numRuns: 200 },
    );
  });
});
