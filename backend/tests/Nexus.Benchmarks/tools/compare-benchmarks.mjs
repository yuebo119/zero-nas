/**
 * 三态基准对比：R1（net10+SqlSugar）/ R2（net11+SqlSugar）/ R3（net11+PalORM）。
 * 用法（在 raw JSON/CSV 所在目录执行）：
 *   node compare-benchmarks.mjs [目录]
 * 输入约定：
 *   负载 JSON: <run>-<scenario>-c<conc>-rep<n>.json，run ∈ r1/r1b/r2/r3
 *   微基准 CSV: <run>-<Read|Write>Benchmarks-report.csv
 * 输出：负载各组中位数对比表与微基准 Mean 对比表（含相对变化百分比）。
 * 注意：R1 有两份微基准数据，r1-* 为 BDN 0.15.2 采集，r1b-* 为与 R2/R3 同引擎
 * （BDN 0.16.0-preview.2）重采；对比只用 r1b-*，r1-* 仅作历史留档。
 */
import { readdirSync, readFileSync } from 'node:fs';

const dir = process.argv[2] ?? '.';
const median = a => { const s = [...a].sort((x, y) => x - y); return s[Math.floor(s.length / 2)]; };
const pct = (base, cur) => base === 0 || !Number.isFinite(base) ? 'n/a' : `${cur >= base ? '+' : ''}${((cur - base) / base * 100).toFixed(1)}%`;

// ---------- 负载 ----------
const loadFiles = readdirSync(dir).filter(f => /^(r1|r1b|r2|r3)-.+-c\d+-rep\d+\.json$/.test(f));
const loadGroups = new Map();
for (const f of loadFiles) {
  const m = f.match(/^(r\d\w*)-(.+)-c(\d+)-rep(\d+)\.json$/);
  const [, run, scenario, conc] = m;
  const key = `${run} ${scenario} c${conc}`;
  if (!loadGroups.has(key)) loadGroups.set(key, []);
  loadGroups.get(key).push(JSON.parse(readFileSync(`${dir}/${f}`, 'utf8')));
}

function loadStats(reps) {
  return {
    rps: median(reps.map(r => r.rps)),
    p50: median(reps.map(r => r.latencyMs.p50)),
    p95: median(reps.map(r => r.latencyMs.p95)),
    p99: median(reps.map(r => r.latencyMs.p99)),
    errors: reps.reduce((s, r) => s + r.totalErrors, 0),
  };
}

const loadByScenario = new Map();
for (const [key, reps] of loadGroups) {
  const [, scenario] = key.split(' ');
  if (!loadByScenario.has(scenario)) loadByScenario.set(scenario, new Map());
  loadByScenario.get(scenario).set(key.split(' ')[0], loadStats(reps));
}

console.log('=== 负载对比（各组 3 次重复取中位数）===');
console.log('场景'.padEnd(16) + '指标'.padEnd(8) + 'R1'.padStart(12) + 'R2'.padStart(12) + 'R3'.padStart(12) + '   R2vsR1'.padStart(10) + '   R3vsR2'.padStart(10) + '   R3vsR1'.padStart(10));
for (const [scenario, runs] of loadByScenario) {
  for (const metric of ['rps', 'p50', 'p95', 'p99']) {
    const r1 = runs.get('r1b') ?? runs.get('r1');
    const r2 = runs.get('r2');
    const r3 = runs.get('r3');
    const fmt = v => v === undefined ? 'n/a' : (metric === 'rps' ? v.toFixed(0) : `${v.toFixed(2)}ms`);
    console.log(
      scenario.padEnd(16) + metric.padEnd(8) +
      fmt(r1?.[metric]).padStart(12) + fmt(r2?.[metric]).padStart(12) + fmt(r3?.[metric]).padStart(12) +
      (r1 && r2 ? pct(r1[metric], r2[metric]).padStart(10) : 'n/a'.padStart(10)) +
      (r2 && r3 ? pct(r2[metric], r3[metric]).padStart(10) : 'n/a'.padStart(10)) +
      (r1 && r3 ? pct(r1[metric], r3[metric]).padStart(10) : 'n/a'.padStart(10))
    );
  }
}

// ---------- 微基准 ----------
function parseCsv(text) {
  const rows = []; let row = [], cur = '', inQ = false;
  for (let i = 0; i < text.length; i++) {
    const c = text[i];
    if (inQ) { if (c === '"') { if (text[i + 1] === '"') { cur += '"'; i++; } else inQ = false; } else cur += c; }
    else if (c === '"') inQ = true;
    else if (c === ',') { row.push(cur); cur = ''; }
    else if (c === '\n') { row.push(cur); rows.push(row); row = []; cur = ''; }
    else if (c !== '\r') cur += c;
  }
  if (cur || row.length) { row.push(cur); rows.push(row); }
  return rows;
}

const unitToUs = v => {
  const m = /^([\d.,]+)\s*(us|μs|ms|ns|s)$/.exec(v.trim());
  if (!m) return NaN;
  const n = parseFloat(m[1].replace(/,/g, ''));
  return { us: 1, 'μs': 1, ms: 1000, ns: 0.001, s: 1e6 }[m[2]] * n;
};

const micro = new Map(); // method -> run -> mean(us)
for (const f of readdirSync(dir).filter(f => /^(r1b|r2|r3)-(Read|Write)Benchmarks-report\.csv$/.test(f))) {
  const run = f.slice(0, f.indexOf('-'));
  const rows = parseCsv(readFileSync(`${dir}/${f}`, 'utf8'));
  const hdr = rows[0];
  const iM = hdr.indexOf('Mean'), iA = hdr.indexOf('Allocated');
  for (const r of rows.slice(1)) {
    if (!r[0] || r[0] === 'Method') continue;
    if (!micro.has(r[0])) micro.set(r[0], {});
    micro.get(r[0])[run] = { mean: unitToUs(r[iM] ?? ''), alloc: r[iA] ?? '' };
  }
}

console.log('\n=== 微基准对比（Mean，单位 us）===');
console.log('基准'.padEnd(30) + 'R1'.padStart(12) + 'R2'.padStart(12) + 'R3'.padStart(12) + '   R2vsR1'.padStart(10) + '   R3vsR2'.padStart(10) + '   R3vsR1'.padStart(10));
for (const [method, runs] of micro) {
  const r1 = runs.r1b, r2 = runs.r2, r3 = runs.r3;
  const fmt = v => v === undefined ? 'n/a' : (v.mean >= 1000 ? `${(v.mean / 1000).toFixed(2)}ms` : `${v.mean.toFixed(1)}us`);
  console.log(
    method.padEnd(30) +
    fmt(r1).padStart(12) + fmt(r2).padStart(12) + fmt(r3).padStart(12) +
    (r1 && r2 ? pct(r1.mean, r2.mean).padStart(10) : 'n/a'.padStart(10)) +
    (r2 && r3 ? pct(r2.mean, r3.mean).padStart(10) : 'n/a'.padStart(10)) +
    (r1 && r3 ? pct(r1.mean, r3.mean).padStart(10) : 'n/a'.padStart(10))
  );
}
