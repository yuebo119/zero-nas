import { hasLocale } from 'next-intl';
import { getRequestConfig } from 'next-intl/server';
import { routing } from './routing';

/**
 * next-intl 请求配置
 *
 * 在每个请求中根据检测到的 locale 加载对应的消息文件。
 * 如果请求的 locale 不在支持列表中，则回退到默认 locale。
 *
 * 所有命名空间的消息文件会被合并为一个扁平对象传递给 NextIntlClientProvider。
 * 消息文件路径: frontend/messages/{locale}/*.json
 *
 * 命名空间列表:
 * - common: 通用文本（导航、按钮、状态、应用名称）
 * - auth: 登录、注册页面文本
 * - files: 文件管理页面文本
 * - settings: 系统设置页面文本
 * - media: 媒体管理页面文本
 * - ai: AI 相册页面文本
 * - assistant: AI 助手（知识库问答）页面文本
 * - dashboard: 仪表盘页面文本
 * - errors: 错误消息
 * - docker: Docker 管理页面文本
 * - users: 用户管理页面文本
 * - share: 分享功能页面文本
 * - storage: 存储管理页面文本
 * - backup: 备份恢复页面文本
 * - download: 下载中心页面文本
 * - audit: 审计日志页面文本
 * - security: 安全中心页面文本
 * - recycleBin: 回收站页面文本
 * - health: 健康检查页面文本
 * - scheduler: 计划任务页面文本
 */
export default getRequestConfig(async ({ requestLocale }) => {
  // 获取请求中检测到的 locale（由 middleware 或路由参数提供）
  const requested = await requestLocale;

  // 验证 locale 是否在支持列表中，不支持则回退到默认 locale
  const locale = hasLocale(routing.locales, requested)
    ? requested
    : routing.defaultLocale;

  // 并行加载所有命名空间的消息文件
  const [
    common,
    auth,
    files,
    settings,
    media,
    ai,
    assistant,
    dashboard,
    errors,
    docker,
    users,
    share,
    storage,
    backup,
    download,
    audit,
    security,
    recycleBin,
    health,
    scheduler,
  ] = await Promise.all([
    import(`../../messages/${locale}/common.json`),
    import(`../../messages/${locale}/auth.json`),
    import(`../../messages/${locale}/files.json`),
    import(`../../messages/${locale}/settings.json`),
    import(`../../messages/${locale}/media.json`),
    import(`../../messages/${locale}/ai.json`),
    import(`../../messages/${locale}/assistant.json`),
    import(`../../messages/${locale}/dashboard.json`),
    import(`../../messages/${locale}/errors.json`),
    import(`../../messages/${locale}/docker.json`),
    import(`../../messages/${locale}/users.json`),
    import(`../../messages/${locale}/share.json`),
    import(`../../messages/${locale}/storage.json`),
    import(`../../messages/${locale}/backup.json`),
    import(`../../messages/${locale}/download.json`),
    import(`../../messages/${locale}/audit.json`),
    import(`../../messages/${locale}/security.json`),
    import(`../../messages/${locale}/recycleBin.json`),
    import(`../../messages/${locale}/health.json`),
    import(`../../messages/${locale}/scheduler.json`),
  ]);

  return {
    locale,
    messages: {
      common: common.default,
      auth: auth.default,
      files: files.default,
      settings: settings.default,
      media: media.default,
      ai: ai.default,
      assistant: assistant.default,
      dashboard: dashboard.default,
      errors: errors.default,
      docker: docker.default,
      users: users.default,
      share: share.default,
      storage: storage.default,
      backup: backup.default,
      download: download.default,
      audit: audit.default,
      security: security.default,
      recycleBin: recycleBin.default,
      health: health.default,
      scheduler: scheduler.default,
    },
  };
});
