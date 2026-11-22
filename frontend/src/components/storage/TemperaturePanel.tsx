'use client';

import { useTranslations } from 'next-intl';
import { useStorageTemperature } from '@/hooks/useSnapshots';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Flame, ThermometerSun, Snowflake, Loader2, Database } from 'lucide-react';

function formatBytes(bytes: number): string {
  if (bytes <= 0) return '0 B';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return `${parseFloat((bytes / Math.pow(k, i)).toFixed(1))} ${sizes[i]}`;
}

/**
 * 存储冷热分布面板
 * Hot: 30 天内访问；Warm: 30-90 天；Cold: 90 天以上（从未访问按创建时间归桶）
 */
export function TemperaturePanel() {
  const t = useTranslations('storage.temperature');
  const { data, isLoading } = useStorageTemperature();

  if (isLoading) {
    return (
      <div className="flex items-center justify-center py-16">
        <Loader2 className="h-8 w-8 animate-spin text-muted-foreground" />
      </div>
    );
  }

  if (!data) {
    return (
      <div className="flex flex-col items-center justify-center py-16 text-muted-foreground">
        <Database className="h-12 w-12 mb-3 opacity-50" />
        <p className="text-sm">{t('empty')}</p>
      </div>
    );
  }

  const buckets = [
    {
      key: 'hot',
      label: t('hot'),
      hint: t('hotHint'),
      bucket: data.hot,
      icon: Flame,
      color: 'text-red-500',
      bg: 'bg-red-500/10',
    },
    {
      key: 'warm',
      label: t('warm'),
      hint: t('warmHint'),
      bucket: data.warm,
      icon: ThermometerSun,
      color: 'text-amber-500',
      bg: 'bg-amber-500/10',
    },
    {
      key: 'cold',
      label: t('cold'),
      hint: t('coldHint'),
      bucket: data.cold,
      icon: Snowflake,
      color: 'text-blue-500',
      bg: 'bg-blue-500/10',
    },
  ];

  return (
    <div className="space-y-4">
      <div>
        <p className="text-sm text-muted-foreground">{t('description')}</p>
        <p className="text-xs text-muted-foreground mt-1">{t('note')}</p>
      </div>

      <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
        {buckets.map(({ key, label, hint, bucket, icon: Icon, color, bg }) => (
          <Card key={key}>
            <CardHeader className="pb-2">
              <CardTitle className="flex items-center gap-2 text-sm font-medium">
                <span className={`p-1.5 rounded ${bg}`}>
                  <Icon className={`h-4 w-4 ${color}`} />
                </span>
                {label}
              </CardTitle>
            </CardHeader>
            <CardContent>
              <p className="text-2xl font-bold">{bucket.fileCount}</p>
              <p className="text-xs text-muted-foreground">{formatBytes(bucket.totalSize)}</p>
              <p className="text-xs text-muted-foreground mt-2">{hint}</p>
            </CardContent>
          </Card>
        ))}
      </div>

      <p className="text-sm text-muted-foreground">
        {t('total', { size: formatBytes(data.totalSize) })}
      </p>
    </div>
  );
}
