/**
 * cron 表达式的人类可读格式化（按当前语言）。
 *
 * 后端 RecurringJobResponse.CronDescription 是中文兜底；这里覆盖常见模式，
 * 让英文界面不露中文。解析不了的模式回退后端字符串。
 */

type Translator = (key: string, values?: Record<string, string | number>) => string;

export function formatCronHuman(cron: string, fallback: string, t: Translator): string {
  if (!cron) return fallback;

  const parts = cron.trim().split(/\s+/);
  if (parts.length < 5) return fallback;

  const [min, hour, dom, mon, dow] = parts;

  if (min === '*' && hour === '*') return t('cronHuman.everyMinute');

  if (min.startsWith('*/')) {
    const n = min.slice(2);
    return hour === '*' ? t('cronHuman.everyNMinutes', { n }) : fallback;
  }

  if (hour.startsWith('*/')) {
    return t('cronHuman.everyNHours', { n: hour.slice(2), m: min });
  }

  if (dom === '*' && mon === '*' && dow === '*') {
    if (hour === '*') return t('cronHuman.hourlyAt', { m: min });
    const time = `${hour}:${min.padStart(2, '0')}`;
    return t('cronHuman.dailyAt', { time });
  }

  return fallback;
}
