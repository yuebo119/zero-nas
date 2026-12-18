import { resolveLocalePrefix } from '@/i18n/routing';

/**
 * 静态导出路由前缀策略：standalone（Docker 分离部署）保持 as-needed，
 * 静态导出（单文件 exe 后端托管）必须 always 以便预生成带语言前缀页面。
 */
describe('静态导出路由前缀策略', () => {
  it('standalone 模式保持 as-needed', () => {
    expect(resolveLocalePrefix(false)).toBe('as-needed');
  });

  it('静态导出模式使用 always', () => {
    expect(resolveLocalePrefix(true)).toBe('always');
  });
});
