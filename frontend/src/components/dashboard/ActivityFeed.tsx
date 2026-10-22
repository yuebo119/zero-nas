'use client';

import { useTranslations, useLocale } from 'next-intl';
import { formatDateByLocale, formatDateTimeByLocale } from '@/lib/i18n-utils';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { cn } from '@/lib/utils';
import {
  Upload,
  Download,
  Trash2,
  Share2,
  LogIn,
  LogOut,
  FolderPlus,
  FileEdit,
  LucideIcon,
} from 'lucide-react';
import type { ActivityItem } from '@/types/system';

/**
 * 活动流属性
 */
interface ActivityFeedProps {
  /** 活动列表 */
  activities: ActivityItem[];
  /** 是否加载中 */
  isLoading?: boolean;
  /** 自定义类名 */
  className?: string;
}

/**
 * 活动类型图标和颜色配置（不含翻译文本）
 */
const activityIconConfig: Record<string, { icon: LucideIcon; typeKey: string; color: string }> = {
  upload: { icon: Upload, typeKey: 'upload', color: 'text-blue-500 bg-blue-500/10' },
  file_uploaded: { icon: Upload, typeKey: 'upload', color: 'text-blue-500 bg-blue-500/10' },
  download: { icon: Download, typeKey: 'download', color: 'text-green-500 bg-green-500/10' },
  delete: { icon: Trash2, typeKey: 'delete', color: 'text-red-500 bg-red-500/10' },
  share: { icon: Share2, typeKey: 'share', color: 'text-purple-500 bg-purple-500/10' },
  login: { icon: LogIn, typeKey: 'login', color: 'text-cyan-500 bg-cyan-500/10' },
  logout: { icon: LogOut, typeKey: 'logout', color: 'text-gray-500 bg-gray-500/10' },
  create_folder: { icon: FolderPlus, typeKey: 'createFolder', color: 'text-yellow-500 bg-yellow-500/10' },
  folder_created: { icon: FolderPlus, typeKey: 'createFolder', color: 'text-yellow-500 bg-yellow-500/10' },
  rename: { icon: FileEdit, typeKey: 'rename', color: 'text-orange-500 bg-orange-500/10' },
};

/**
 * 活动流组件
 * 显示最近的系统活动
 */
export function ActivityFeed({
  activities,
  isLoading = false,
  className,
}: ActivityFeedProps) {
  const t = useTranslations('dashboard.activityFeed');

  return (
    <Card className={className}>
      <CardHeader>
        <CardTitle>{t('title')}</CardTitle>
        <CardDescription>{t('description')}</CardDescription>
      </CardHeader>
      <CardContent>
        {isLoading ? (
          <div className="space-y-4">
            {[1, 2, 3, 4, 5].map((i) => (
              <div key={i} className="flex items-start gap-3">
                <div className="w-8 h-8 rounded-full bg-muted animate-pulse" />
                <div className="flex-1 space-y-2">
                  <div className="h-4 w-24 bg-muted animate-pulse rounded" />
                  <div className="h-3 w-32 bg-muted animate-pulse rounded" />
                </div>
                <div className="h-3 w-16 bg-muted animate-pulse rounded" />
              </div>
            ))}
          </div>
        ) : activities.length === 0 ? (
          <div className="text-center py-8 text-muted-foreground">
            {t('noActivities')}
          </div>
        ) : (
          <div className="space-y-4">
            {activities.map((activity) => (
              <ActivityItemComponent key={activity.id} activity={activity} />
            ))}
          </div>
        )}
      </CardContent>
    </Card>
  );
}

/**
 * 活动项组件
 */
function ActivityItemComponent({ activity }: { activity: ActivityItem }) {
  const t = useTranslations('dashboard.activityFeed');
  const locale = useLocale();

  const config = activityIconConfig[activity.type] || {
    icon: FileEdit,
    typeKey: activity.type,
    color: 'text-gray-500 bg-gray-500/10',
  };
  const Icon = config.icon;

  // 从语言包获取活动类型标签
  const label = t(`types.${config.typeKey}` as Parameters<typeof t>[0]);

  return (
    <div className="flex items-start gap-3">
      <div
        className={cn(
          'w-8 h-8 rounded-full flex items-center justify-center flex-shrink-0',
          config.color
        )}
      >
        <Icon className="h-4 w-4" />
      </div>
      <div className="flex-1 min-w-0">
        <p className="text-sm font-medium">{label}</p>
        <p className="text-xs text-muted-foreground truncate">
          {activity.username ? `${activity.username} · ` : ''}
          {resolveActivityText(activity, t)}
        </p>
      </div>
      <span className="text-xs text-muted-foreground whitespace-nowrap">
        {formatRelativeTime(activity.timestamp, t, locale)}
      </span>
    </div>
  );
}

/**
 * 格式化相对时间（使用翻译函数）
 * 时间字段来自后端 DateTime，序列化为无时区 ISO 字符串（如 2026-10-11T19:15:34.9342464），
 * new Date 按本地时间解析；解析失败时返回绝对日期避免渲染 Invalid Date
 */
function formatRelativeTime(
  dateString: string,
  t: ReturnType<typeof useTranslations<'dashboard.activityFeed'>>,
  locale: string
): string {
  const date = new Date(dateString);
  if (Number.isNaN(date.getTime())) return '--';
  const now = new Date();
  const diffMs = now.getTime() - date.getTime();
  const diffSeconds = Math.floor(diffMs / 1000);
  const diffMinutes = Math.floor(diffSeconds / 60);
  const diffHours = Math.floor(diffMinutes / 60);
  const diffDays = Math.floor(diffHours / 24);

  if (diffSeconds < 60) return t('time.justNow');
  if (diffMinutes < 60) return t('time.minutesAgo', { count: diffMinutes });
  if (diffHours < 24) return t('time.hoursAgo', { count: diffHours });
  if (diffDays < 7) return t('time.daysAgo', { count: diffDays });
  
  return formatDateByLocale(date, locale);
}

/**
 * 活动描述本地化：后端返回中文整句 + 结构化的 fileName。
 * 已知类型用 fileName 按当前语言重组，未知类型回退后端原文。
 */
function resolveActivityText(
  activity: { type: string; description: string; fileName?: string | null },
  t: ReturnType<typeof useTranslations>
): string {
  if (!activity.fileName) return activity.description;

  // 命名空间已是 dashboard.activityFeed，不能再拼一层 activityFeed
  const key = `activityText.${activity.type}`;
  const template = t(key as Parameters<typeof t>[0], { name: activity.fileName });
  return template === key ? activity.description : template;
}
