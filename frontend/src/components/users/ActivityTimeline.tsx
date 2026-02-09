'use client';

import { useTranslations } from 'next-intl';
import { motion } from 'framer-motion';
import {
  LogIn,
  LogOut,
  Upload,
  Download,
  Trash2,
  Edit,
  Share2,
  AlertTriangle,
  Activity,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { cn } from '@/lib/utils';
import type { ActivityLogItem } from '@/types/user';

/**
 * 活动时间线组件 Props
 */
interface ActivityTimelineProps {
  /** 活动记录列表 */
  activities: ActivityLogItem[];
  /** 是否加载中 */
  isLoading?: boolean;
  /** 是否有更多 */
  hasMore?: boolean;
  /** 加载更多回调 */
  onLoadMore?: () => void;
  /** 自定义类名 */
  className?: string;
}

/**
 * 获取活动图标
 */
function getActivityIcon(action: string) {
  const iconMap: Record<string, React.ReactNode> = {
    login: <LogIn className="h-4 w-4" />,
    logout: <LogOut className="h-4 w-4" />,
    upload: <Upload className="h-4 w-4" />,
    download: <Download className="h-4 w-4" />,
    delete: <Trash2 className="h-4 w-4" />,
    edit: <Edit className="h-4 w-4" />,
    share: <Share2 className="h-4 w-4" />,
    failed_login: <AlertTriangle className="h-4 w-4" />,
  };
  return iconMap[action.toLowerCase()] || <Activity className="h-4 w-4" />;
}

/**
 * 检查是否为异常活动
 */
function isAbnormalActivity(activity: ActivityLogItem): boolean {
  return activity.action.toLowerCase().includes('failed');
}

/**
 * 活动项动画变体
 */
const itemVariants = {
  hidden: { opacity: 0, x: -20 },
  visible: {
    opacity: 1,
    x: 0,
    transition: { duration: 0.2 },
  },
};

/**
 * 活动时间线组件
 * 
 * 支持无限滚动加载，标记异常登录
 * 
 * Requirements: 5.1, 5.2, 5.3, 5.5
 */
export function ActivityTimeline({
  activities,
  isLoading = false,
  hasMore = false,
  onLoadMore,
  className,
}: ActivityTimelineProps) {
  const t = useTranslations('users');

  /**
   * 获取活动描述（使用翻译）
   */
  const getActivityDescription = (activity: ActivityLogItem): string => {
    const actionKey = activity.action.toLowerCase().replace('_', '');
    const keyMap: Record<string, string> = {
      login: 'activity.login',
      logout: 'activity.logout',
      upload: 'activity.upload',
      download: 'activity.download',
      delete: 'activity.delete',
      edit: 'activity.edit',
      share: 'activity.share',
      failed_login: 'activity.failedLogin',
      failedlogin: 'activity.failedLogin',
    };
    const key = keyMap[activity.action.toLowerCase()] || keyMap[actionKey];
    return key ? t(key) : activity.action;
  };

  /**
   * 格式化时间（使用翻译）
   */
  const formatTime = (dateString: string): string => {
    const date = new Date(dateString);
    const now = new Date();
    const diff = now.getTime() - date.getTime();
    
    if (diff < 60 * 1000) {
      return t('activity.justNow');
    }
    if (diff < 60 * 60 * 1000) {
      return t('activity.minutesAgo', { count: Math.floor(diff / (60 * 1000)) });
    }
    if (diff < 24 * 60 * 60 * 1000) {
      return t('activity.hoursAgo', { count: Math.floor(diff / (60 * 60 * 1000)) });
    }
    if (diff < 7 * 24 * 60 * 60 * 1000) {
      return t('activity.daysAgo', { count: Math.floor(diff / (24 * 60 * 60 * 1000)) });
    }
    return date.toLocaleDateString();
  };

  // 空状态
  if (!isLoading && activities.length === 0) {
    return (
      <div className={cn('text-center py-8', className)}>
        <Activity className="h-8 w-8 mx-auto text-muted-foreground mb-2" />
        <p className="text-sm text-muted-foreground">{t('activity.noRecords')}</p>
      </div>
    );
  }

  return (
    <div className={cn('space-y-4', className)}>
      {/* 活动列表 */}
      <div className="relative">
        {/* 时间线 */}
        <div className="absolute left-4 top-0 bottom-0 w-px bg-border" />

        {/* 活动项 */}
        <div className="space-y-4">
          {activities.map((activity, index) => {
            const isAbnormal = isAbnormalActivity(activity);
            return (
              <motion.div
                key={activity.id}
                variants={itemVariants}
                initial="hidden"
                animate="visible"
                transition={{ delay: index * 0.05 }}
                className="relative pl-10"
              >
                {/* 图标 */}
                <div
                  className={cn(
                    'absolute left-0 w-8 h-8 rounded-full flex items-center justify-center',
                    'bg-background border-2',
                    isAbnormal
                      ? 'border-destructive text-destructive'
                      : 'border-muted text-muted-foreground'
                  )}
                >
                  {getActivityIcon(activity.action)}
                </div>

                {/* 内容 */}
                <div
                  className={cn(
                    'p-3 rounded-lg',
                    isAbnormal ? 'bg-destructive/5' : 'bg-muted/50'
                  )}
                >
                  <div className="flex items-center justify-between">
                    <span
                      className={cn(
                        'text-sm font-medium',
                        isAbnormal && 'text-destructive'
                      )}
                    >
                      {getActivityDescription(activity)}
                    </span>
                    <span className="text-xs text-muted-foreground">
                      {formatTime(activity.createdAt)}
                    </span>
                  </div>
                  {activity.details && (
                    <p className="text-xs text-muted-foreground mt-1">
                      {activity.details}
                    </p>
                  )}
                  {activity.ipAddress && (
                    <p className="text-xs text-muted-foreground mt-1">
                      IP: {activity.ipAddress}
                    </p>
                  )}
                </div>
              </motion.div>
            );
          })}
        </div>
      </div>

      {/* 加载中骨架屏 */}
      {isLoading && (
        <div className="space-y-4">
          {Array.from({ length: 3 }).map((_, index) => (
            <div key={index} className="relative pl-10">
              <Skeleton className="absolute left-0 w-8 h-8 rounded-full" />
              <Skeleton className="h-16 rounded-lg" />
            </div>
          ))}
        </div>
      )}

      {/* 加载更多按钮 */}
      {hasMore && !isLoading && onLoadMore && (
        <div className="text-center">
          <Button variant="ghost" size="sm" onClick={onLoadMore}>
            {t('activity.loadMore')}
          </Button>
        </div>
      )}
    </div>
  );
}
