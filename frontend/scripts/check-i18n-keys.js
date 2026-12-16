// i18n 静态校验：中英键集合一致 + 页面 t() 键全部可解析
const fs = require('fs');
const path = require('path');

const messagesDir = path.join(__dirname, '..', 'messages');

function flatten(obj, prefix = '') {
  const keys = [];
  for (const [k, v] of Object.entries(obj)) {
    const key = prefix ? `${prefix}.${k}` : k;
    if (v && typeof v === 'object' && !Array.isArray(v)) {
      keys.push(...flatten(v, key));
    } else {
      keys.push(key);
    }
  }
  return keys;
}

let failures = 0;

// 1. 中英键集合一致
const locales = fs.readdirSync(messagesDir);
for (const loc of locales) {
  const files = fs.readdirSync(path.join(messagesDir, loc)).filter((f) => f.endsWith('.json'));
  for (const file of files) {
    const zhPath = path.join(messagesDir, 'zh-CN', file);
    const locPath = path.join(messagesDir, loc, file);
    if (!fs.existsSync(zhPath) || !fs.existsSync(locPath)) continue;
    const zhKeys = new Set(flatten(JSON.parse(fs.readFileSync(zhPath, 'utf8'))));
    const locKeys = new Set(flatten(JSON.parse(fs.readFileSync(locPath, 'utf8'))));
    for (const k of zhKeys) if (!locKeys.has(k)) { console.log(`MISSING in ${loc}/${file}: ${k}`); failures++; }
    for (const k of locKeys) if (!zhKeys.has(k)) { console.log(`EXTRA in ${loc}/${file}: ${k}`); failures++; }
  }
}

// 2. 页面 t() 键可解析
// extraNamespaces：页面里通过参数透传的其他命名空间翻译器（如 formatTimeAgo(date, tc)）
const pages = [
  { file: 'src/app/[locale]/(dashboard)/shares/page.tsx', ns: 'share' },
  { file: 'src/app/[locale]/(dashboard)/recycle-bin/page.tsx', ns: 'recycleBin', extraNamespaces: ['common'] },
  { file: 'src/app/[locale]/s/[token]/page.tsx', ns: 'share' },
  { file: 'src/app/[locale]/(dashboard)/scheduler/page.tsx', ns: 'scheduler' },
  { file: 'src/app/[locale]/(dashboard)/audit/page.tsx', ns: 'audit' },
  { file: 'src/app/[locale]/(dashboard)/docker/page.tsx', ns: 'docker' },
  { file: 'src/app/[locale]/(dashboard)/assistant/page.tsx', ns: 'assistant' },
  { file: 'src/app/[locale]/(dashboard)/access-denied/page.tsx', ns: 'common', keyPrefix: 'accessDenied' },
  { file: 'src/app/[locale]/offline/page.tsx', ns: 'common', keyPrefix: 'offline' },
];

for (const { file, ns, extraNamespaces = [], keyPrefix } of pages) {
  const p = path.join(__dirname, '..', file);
  if (!fs.existsSync(p)) { console.log(`PAGE NOT FOUND: ${file}`); failures++; continue; }
  const msgPath = path.join(messagesDir, 'zh-CN', `${ns}.json`);
  if (!fs.existsSync(msgPath)) { console.log(`SKIP (no message file yet): ${ns}`); continue; }
  const src = fs.readFileSync(p, 'utf8');
  let msg = JSON.parse(fs.readFileSync(msgPath, 'utf8'));
  if (keyPrefix) {
    // 页面用 t('title') 形式，实际键在 common.<prefix>.title 下
    msg = msg[keyPrefix];
    if (!msg) { console.log(`SKIP (no ${keyPrefix} in ${ns})`); continue; }
  }
  const keys = new Set(flatten(msg));
  const extraKeys = new Set();
  for (const extra of extraNamespaces) {
    const extraPath = path.join(messagesDir, 'zh-CN', `${extra}.json`);
    if (fs.existsSync(extraPath)) {
      for (const k of flatten(JSON.parse(fs.readFileSync(extraPath, 'utf8')))) extraKeys.add(k);
    }
  }

  // 组节点判定：动态键 t(`status.${x}`) 的前缀是组名（有子键），展开后的叶子键才需逐个存在
  function isGroup(prefix) {
    let node = msg;
    for (const seg of prefix.split('.')) {
      if (node && typeof node === 'object' && seg in node) node = node[seg];
      else return false;
    }
    return node && typeof node === 'object' && !Array.isArray(node);
  }

  const staticKeys = [...src.matchAll(/\bt\(\s*'([^']+)'/g)].map((m) => m[1]);
  const dynamicPrefixes = [...src.matchAll(/\bt\(\s*`([^`]+)`/g)].map((m) => m[1]);

  for (const k of staticKeys) {
    if (k.includes('${')) continue;
    if (!keys.has(k) && !extraKeys.has(k)) { console.log(`UNRESOLVED in ${file}: t('${k}')`); failures++; }
  }
  for (const d of dynamicPrefixes) {
    const before = d.split('${')[0].replace(/\.$/, '');
    if (before && !keys.has(before) && !isGroup(before)) {
      console.log(`UNRESOLVED PREFIX in ${file}: t(\`${d}\`) -> '${before}'`);
      failures++;
    }
  }
}

if (failures === 0) {
  console.log('I18N_CHECK_PASS');
} else {
  console.log(`I18N_CHECK_FAIL: ${failures} problems`);
  process.exit(1);
}
