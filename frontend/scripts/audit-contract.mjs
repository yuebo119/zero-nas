/**
 * 一次性对账脚本：后端 MapGroup+Map* 路由 vs 前端 API 调用。
 * 输出两类：
 *   A. 前端调用但后端无匹配路由（真缺陷优先）
 *   B. 后端路由但前端零调用（功能缺口候选）
 * 用法：node scripts/audit-contract.mjs
 */
import fs from 'node:fs';
import path from 'node:path';

const ROOT = path.resolve(process.cwd(), '..');
const BACKEND = path.join(ROOT, 'backend/src/Nexus.API/Endpoints');
const FRONTEND = path.join(ROOT, 'frontend/src');

const HTTP_MAP = { Get: 'GET', Post: 'POST', Put: 'PUT', Delete: 'DELETE', Patch: 'PATCH' };

// ---------- 后端路由 ----------
const backendRoutes = [];
for (const file of fs.readdirSync(BACKEND).filter(f => f.endsWith('.cs'))) {
  const src = fs.readFileSync(path.join(BACKEND, file), 'utf8');
  // 收集所有 MapGroup 前缀（含变量名 -> 前缀）
  const groups = new Map();
  for (const m of src.matchAll(/(\w+)\s*=\s*(?:app|\w+)\.MapGroup\(\s*"([^"]+)"/g)) {
    groups.set(m[1], m[2]);
  }
  // 也处理链式 app.MapGroup 直接赋给变量的其他形态
  for (const m of src.matchAll(/var\s+(\w+)\s*=\s*app\.MapGroup\(\s*"([^"]+)"/g)) {
    groups.set(m[1], m[2]);
  }
  for (const m of src.matchAll(/var\s+(\w+)\s*=\s*app\.MapGroup\(\s*"([^"]+)"/g)) {
    groups.set(m[1], m[2]);
  }
  // Map{Verb}("/path" on a known group var
  const routeRe = /(\w+)\.Map(Get|Post|Put|Delete|Patch)\(\s*"([^"]*)"/g;
  for (const m of src.matchAll(routeRe)) {
    const [, groupVar, verb, rel] = m;
    const prefix = groups.get(groupVar) ?? '';
    const full = normalize(prefix + rel);
    backendRoutes.push({ method: HTTP_MAP[verb], path: full, file });
  }
  // 直接 app.MapPost("/api/v1/...")
  const appRe = /app\.Map(Get|Post|Put|Delete|Patch)\(\s*"([^"]+)"/g;
  for (const m of src.matchAll(appRe)) {
    backendRoutes.push({ method: HTTP_MAP[m[1]], path: normalize(m[2]), file });
  }
}

function normalize(p) {
  let s = '/' + p.split('/').filter(Boolean).join('/');
  s = s.replace(/^\/api\/v1(?=\/|$)/, '');   // 前端调用不带 /api/v1 前缀
  s = s.replace(/\{[^}]+\}/g, '§');          // 路由参数
  return s;
}

// ---------- 前端调用 ----------
const frontendCalls = [];
function walk(dir) {
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, e.name);
    if (e.isDirectory()) {
      if (e.name === '__tests__' || e.name === 'node_modules' || e.name.startsWith('.')) continue;
      walk(full);
    } else if (/\.(ts|tsx)$/.test(e.name) && !/\.test\.|\.spec\./.test(e.name)) {
      scanFrontend(full);
    }
  }
}
function scanFrontend(file) {
  const src = fs.readFileSync(file, 'utf8');
  // api.get<T>(`/x`) / api.post('/x') / get(`/x`) / post(`/x`) / del(`/x`) / put(`/x`)
  // 泛型参数可能是嵌套对象类型，用非贪婪平衡写法匹配一层嵌套
  const GENERIC = String.raw`(?:\s*<(?:[^<>]|<[^<>]*>)*>)?`;
  const re = new RegExp(
    String.raw`(?:\bapi\s*\.\s*(get|post|put|delete|patch)|(?<![.\w])(get|post|put|del|patch|delete))${GENERIC}\s*\(\s*([\`'"])([\s\S]*?)\3`,
    'g'
  );
  for (const m of src.matchAll(re)) {
    let verb = (m[1] ?? m[2]).toUpperCase();
    if (verb === 'DEL') verb = 'DELETE';
    let raw = m[4];
    if (!raw.startsWith('/')) continue;
    // 去掉查询串与模板表达式
    raw = raw.split('?')[0];
    raw = raw.replace(/\$\{[^}]*\}/g, '§');
    // 跳过非 API 路径（本地文件、图片）
    if (!/^\/(files|shares?|media|ai|storage|docker|downloads?|torrents?|backup|health|users|audit|scheduler|security|settings|system|permissions|quota|notifications|search|snapshots|remote-access|webauthn|auth|recycle)/.test(raw)) continue;
    frontendCalls.push({ method: verb, path: normalize(raw), file: path.relative(ROOT, file) });
  }
  // 常量基址 + 拼接：COMPOSE_API / TEMPLATE_API
  const consts = {};
  for (const m of src.matchAll(/(?:const|let)\s+(\w+)\s*=\s*['"`]([^'"`]*\/api\/v1[^'"`]*)['"`]/g)) {
    consts[m[1]] = m[2];
  }
  for (const [name, base] of Object.entries(consts)) {
    const useRe = new RegExp(`\\$\\{${name}\\}([^\\\`'"]*)`, 'g');
    for (const m of src.matchAll(useRe)) {
      let sub = m[1].split('?')[0].replace(/\$\{[^}]*\}/g, '§');
      frontendCalls.push({ method: 'ANY', path: normalize(base.replace(/^.*\/api\/v1/, '') + sub), file: path.relative(ROOT, file) });
    }
  }
}

walk(FRONTEND);

function matchRoute(call) {
  return backendRoutes.some(r => {
    if (call.method !== 'ANY' && r.method !== call.method) return false;
    const a = call.path.split('/').filter(Boolean);
    const b = r.path.split('/').filter(Boolean);
    if (a.length !== b.length) return false;
    return a.every((seg, i) => seg === '§' || b[i] === '§' || seg === b[i]);
  });
}
function matchAny(call) {
  return backendRoutes.filter(r => {
    const a = call.path.split('/').filter(Boolean);
    const b = r.path.split('/').filter(Boolean);
    if (a.length !== b.length) return false;
    return a.every((seg, i) => seg === '§' || b[i] === '§' || seg === b[i]);
  });
}

const unmatched = [];
const seen = new Set();
for (const c of frontendCalls) {
  const key = c.method + ' ' + c.path;
  if (seen.has(key)) continue;
  seen.add(key);
  if (!matchRoute(c)) {
    unmatched.push({ ...c, near: matchAny(c).map(r => r.method + ' ' + r.path) });
  }
}

// 后端零调用
const calledPaths = new Map();
for (const c of frontendCalls) {
  for (const r of matchAny({ ...c, method: 'ANY' })) {
    // 记录 method 精确性
    if (c.method === 'ANY' || c.method === r.method) calledPaths.set(r.method + ' ' + r.path, true);
  }
}
const uncalled = backendRoutes.filter(r => !calledPaths.has(r.method + ' ' + r.path));

console.log('后端路由:', backendRoutes.length, ' 前端调用:', new Set(frontendCalls.map(c => c.method + ' ' + c.path)).size);
console.log('\n=== A. 前端调用但后端无匹配 ===');
for (const u of unmatched) {
  console.log(`  ${u.method} ${u.path}   ${u.file}`);
  if (u.near.length) console.log(`      接近: ${u.near.join(' | ')}`);
}
console.log('\n=== B. 后端路由但前端零调用（' + uncalled.length + '）===');
for (const r of uncalled) console.log(`  ${r.method} ${r.path}   ${r.file}`);

fs.writeFileSync(path.join(process.cwd(), 'contract-audit.json'), JSON.stringify({ backendRoutes, frontendCalls, unmatched, uncalled }, null, 2));
