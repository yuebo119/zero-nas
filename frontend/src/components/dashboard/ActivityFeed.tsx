'use client';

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
 * 活动类型配置
 */
const activityConfig: Record<string, { icon: LucideIcon; label: string; color: string }> = {
  upload: { icon: Upload, label: '上传文件', color: 'text-blue-500 bg-blue-500/10' },
  download: { icon: Download, label: '下载文件', color: 'text-green-500 bg-green-500/10' },
  delete: { icon: Trash2, label: '删除文件', color: 'text-red-500 bg-red-500/10' },
  share: { icon: Share2, label: '分享文件', color: 'text-purple-500 bg-purple-500/10' },
  login: { icon: LogIn, label: '用户登录', color: 'text-cyan-500 bg-cyan-500/10' },
  logout: { icon: LogOut, label: '用户登出', color: 'text-gray-500 bg-gray-500/10' },
  create_folder: { icon: FolderPlus, label: '创建文件夹', color: 'text-yellow-500 bg-yellow-500/10' },
  rename: { icon: FileEdit, label: '重命名', color: 'text-orange-500 bg-orange-500/10' },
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
  return (
    <Card className={className}>
      <CardHeader>
        <CardTitle>最近活动</CardTitle>
        <CardDescription>系统操作记录</CardDescription>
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
            暂无活动记录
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
  const config = activityConfig[activity.type] || {
    icon: FileEdit,
    label: activity.type,
    color: 'text-gray-500 bg-gray-500/10',
  };
  const Icon = config.icon;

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
        <p className="text-sm font-medium">{config.label}</p>
        <p className="text-xs text-muted-foreground truncate">
          {activity.fileName || activity.description}
        </p>
      </div>
      <span className="text-xs text-muted-foreground whitespace-nowrap">
        {formatRelativeTime(activity.createdAt)}
      </span>
    </div>
  );
}

/**
 * 格式化相对时间
 */
function formatRelativeTime(dateString: string): string {
  const date = new Date(dateString);
  const now = new Date();
  const diffMs = now.getTime() - date.getTime();
  const diffSeconds = Math.floor(diffMs / 1000);
  const diffMinutes = Math.floor(diffSeconds / 60);
  const diffHours = Math.floor(diffMinutes / 60);
  const diffDays = Math.floor(diffHours / 24);

  if (diffSeconds < 60) return '刚刚';
  if (diffMinutes < 60) return `${diffMinutes} 分钟前`;
  if (diffHours < 24) return `${diffHours} 小时前`;
  if (diffDays < 7) return `${diffDays} 天前`;
  
  return date.toLocaleDateString('zh-CN');
}
