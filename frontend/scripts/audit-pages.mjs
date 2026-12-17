/**
 * 一次性页面审计脚本：逐页抓取 console 错误与失败网络请求。
 * 用法：node scripts/audit-pages.mjs [baseUrl] [outFile]
 * 需要预先登录（用同一 browser context 复用 cookie）。
 */
import { chromium } from '@playwright/test';
import fs from 'node:fs';

const BASE = process.argv[2] ?? 'http://localhost:3200';
const OUT = process.argv[3] ?? 'audit-pages.json';

const PAGES = [
  '/dashboard', '/files', '/shares', '/media', '/ai-album', '/assistant', '/storage',
  '/docker', '/download', '/backup', '/health', '/users', '/audit',
  '/scheduler', '/security', '/settings', '/recycle-bin', '/access-denied',
];

const IGNORE_URL = [
  /\/_next\//, /hot-update/, /favicon/, /react-devtools/, /__nextjs/,
  /\/api\/v1\/notifications/,  // 未登录态下的 401 噪声，单独判定
];

const IGNORE_TEXT = [
  /Download the React DevTools/,
  /\[HMR\]/,
  /\[Fast Refresh\]/,
  /hydration/i,
];

function isNoise(text, url) {
  if (IGNORE_TEXT.some(r => r.test(text ?? ''))) return true;
  if (url && IGNORE_URL.some(r => r.test(url))) return true;
  return false;
}

const username = process.env.NEXUS_USER;
const password = process.env.NEXUS_PASS;
if (!username || !password) {
  console.error('请先设置 NEXUS_USER 与 NEXUS_PASS 环境变量（本地开发默认账号见 README）');
  process.exit(1);
}

const browser = await chromium.launch({
  channel: 'chrome',
});
const ctx = await browser.newContext();
const page = await ctx.newPage();

// 先登录
const login = await page.request.post(`${BASE}/api/v1/auth/login`, {
  data: { username, password },
});
console.log('login status:', login.status());

const results = [];
for (const path of PAGES) {
  const consoleErrors = [];
  const failedRequests = [];
  const onConsole = msg => {
    if (msg.type() !== 'error') return;
    const text = msg.text();
    if (isNoise(text, msg.location()?.url)) return;
    consoleErrors.push(text.slice(0, 300));
  };
  const onResponse = async res => {
    const s = res.status();
    if (s < 400) return;
    const url = res.url();
    if (isNoise('', url)) return;
    let body = '';
    try { body = (await res.text()).slice(0, 200); } catch { /* 无体 */ }
    failedRequests.push({ status: s, url, body });
  };
  const onPageError = err => {
    consoleErrors.push(`[pageerror] ${err.message}`.slice(0, 300));
  };

  page.on('console', onConsole);
  page.on('response', onResponse);
  page.on('pageerror', onPageError);

  const started = Date.now();
  let navError = null;
  try {
    await page.goto(BASE + path, { waitUntil: 'networkidle', timeout: 45000 });
  } catch (e) {
    navError = String(e.message).slice(0, 200);
  }
  const elapsed = Date.now() - started;

  // 等一轮渲染
  await page.waitForTimeout(1200);

  const title = await page.title();
  const mainText = (await page.locator('main').textContent().catch(() => '')) ?? '';
  const bodyText = (await page.textContent('body')) ?? '';
  const hasErrorState = /加载失败|出错了|无法加载|Something went wrong/.test(mainText.slice(0, 4000));
  const url = page.url();

  page.off('console', onConsole);
  page.off('response', onResponse);
  page.off('pageerror', onPageError);

  results.push({
    path, url, title, elapsed, navError,
    consoleErrors: [...new Set(consoleErrors)],
    failedRequests,
    hasErrorState,
    mainHead: mainText.replace(/\s+/g, ' ').slice(0, 500),
    bodyLen: bodyText.length,
  });
  console.log(`${path} -> ${url} (${elapsed}ms) console=${consoleErrors.length} failed=${failedRequests.length}${navError ? ' NAV-ERR' : ''}`);
}

fs.writeFileSync(OUT, JSON.stringify(results, null, 2));
await browser.close();
console.log(`\n写入 ${OUT}`);
