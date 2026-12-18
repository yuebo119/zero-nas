/**
 * 静态导出构建：生成 out/（纯静态 HTML/CSS/JS），供后端单文件 exe 内嵌托管。
 * 通过 NEXT_PUBLIC_STATIC_EXPORT=true 切换 next.config.ts 的 output=export、
 * next-intl localePrefix=always 与同源 API/SignalR 地址。
 */
const { spawnSync } = require('child_process');
const nextBin = require.resolve('next/dist/bin/next');

const result = spawnSync(process.execPath, [nextBin, 'build'], {
  stdio: 'inherit',
  env: { ...process.env, NEXT_PUBLIC_STATIC_EXPORT: 'true' },
});

process.exit(result.status ?? 1);
