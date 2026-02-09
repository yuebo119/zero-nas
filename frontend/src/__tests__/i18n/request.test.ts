/**
 * i18n 请求配置单元测试
 *
 * 验证 request.ts 正确导出了 getRequestConfig 配置。
 * Requirements: 1.1, 1.2
 */
import requestConfig from '@/i18n/request';

describe('i18n request 配置', () => {
  it('应导出默认配置函数', () => {
    expect(requestConfig).toBeDefined();
  });
});
