/**
 * 一次性诊断：抓取英文页面残留中文片段，用于定位 i18n 缺口。
 * 用法：AUDIT_USERNAME=admin AUDIT_PASSWORD=... node scripts/audit-locale-detail.mjs
 */
import { chromium } from '@playwright/test';

const username = process.env.AUDIT_USERNAME;
const password = process.env.AUDIT_PASSWORD;
if (!username || !password) {
  console.error('请先设置 AUDIT_USERNAME 与 AUDIT_PASSWORD 环境变量（本地开发默认账号见 README）');
  process.exit(1);
}

const PAGES = process.argv.slice(2).length
  ? process.argv.slice(2)
  : ['/scheduler', '/audit', '/files', '/dashboard', '/health', '/security'];

const browser = await chromium.launch({ channel: 'chrome' });
const ctx = await browser.newContext();
const page = await ctx.newPage();
await page.request.post('http://localhost:3200/api/v1/auth/login', {
  data: { username, password },
});
await ctx.addCookies([{ name: 'NEXT_LOCALE', value: 'en', domain: 'localhost', path: '/' }]);

for (const p of PAGES) {
  await page.goto('http://localhost:3200/en' + p, { waitUntil: 'networkidle', timeout: 45000 }).catch(() => {});
  await page.waitForTimeout(2500);
  const frags = await page.evaluate(() => {
    const root = document.querySelector('main') || document.body;
    if (!root) return [];
    const out = [];
    const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
    let node;
    while ((node = walker.nextNode())) {
      const text = node.textContent.trim();
      if (/[\u4e00-\u9fa5]/.test(text)) out.push(text.slice(0, 60));
    }
    return [...new Set(out)];
  });
  console.log('### ' + p + '  (' + frags.length + ')');
  console.log(JSON.stringify(frags.slice(0, 16), null, 1));
}

await browser.close();
