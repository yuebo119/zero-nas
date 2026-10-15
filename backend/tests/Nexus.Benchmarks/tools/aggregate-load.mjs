/**
 * 负载测试结果聚合：对同一组别的多次重复取中位数。
 * 用法（在 raw JSON 所在目录执行）：
 *   node aggregate-load.mjs [globPattern]
 * 默认聚合当前目录下 r1-*.json / r2-*.json / r3-*.json，按 场景-并发 分组。
 * 输出每组 RPS/P50/P95/P99/错误/CPU 的中位数与 min~max 离散度。
 */
import { readdirSync, readFileSync } from 'node:fs';

const dir = process.argv[2] ?? '.';
const files = readdirSync(dir).filter(f => /^r\d\w*-.+-c\d+-rep\d+\.json$/.test(f));

const groups = new Map();
for (const f of files) {
  const m = f.match(/^(r\d\w*)-(.+)-c(\d+)-rep(\d+)\.json$/);
  if (!m) continue;
  const [, run, scenario, conc] = m;
  const d = JSON.parse(readFileSync(`${dir}/${f}`, 'utf8'));
  const key = `${run} ${scenario} c${conc}`;
  if (!groups.has(key)) groups.set(key, []);
  groups.get(key).push(d);
}

const median = a => { const s = [...a].sort((x, y) => x - y); return s[Math.floor(s.length / 2)]; };
const fmt = (v, d = 0) => Number.isFinite(v) ? v.toFixed(d) : 'n/a';

for (const [key, reps] of groups) {
  const rps = reps.map(r => r.rps);
  const p = k => median(reps.map(r => r.latencyMs[k]));
  const cpu = reps.map(r => typeof r.serverCpuPercent === 'number' ? r.serverCpuPercent : NaN).filter(v => !Number.isNaN(v));
  const errs = reps.reduce((s, r) => s + r.totalErrors, 0);
  console.log(
    `${key.padEnd(22)} RPS中位=${fmt(median(rps)).padStart(7)} (${fmt(Math.min(...rps))}~${fmt(Math.max(...rps))})` +
    `  P50=${fmt(p('p50'), 2)}ms  P95=${fmt(p('p95'), 2)}ms  P99=${fmt(p('p99'), 2)}ms` +
    `  错误=${errs}  CPU中位=${cpu.length ? fmt(median(cpu), 1) + '%' : 'n/a'}`
  );
}
