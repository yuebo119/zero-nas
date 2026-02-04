'use client';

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
 * 获取活动描述
 */
function getActivityDescription(activity: ActivityLogItem): string {
  const actionMap: Record<string, string> = {
    login: '登录系统',
    logout: '退出系统',
    upload: '上传文件',
    download: '下载文件',
    delete: '删除文件',
    edit: '编辑文件',
    share: '分享文件',
    failed_login: '登录失败',
  };
  return actionMap[activity.action.toLowerCase()] || activity.action;
}

/**
 * 检查是否为异常活动
 */
function isAbnormalActivity(activity: ActivityLogItem): boolean {
  return activity.action.toLowerCase().includes('failed');
}

/**
 * 格式化时间
 */
function formatTime(dateString: string): string {
  const date = new Date(dateString);
  const now = new Date();
  const diff = now.getTime() - date.getTime();
  
  // 小于 1 分钟
  if (diff < 60 * 1000) {
    return '刚刚';
  }
  // 小于 1 小时
  if (diff < 60 * 60 * 1000) {
    return `${Math.floor(diff / (60 * 1000))} 分钟前`;
  }
  // 小于 24 小时
  if (diff < 24 * 60 * 60 * 1000) {
    return `${Math.floor(diff / (60 * 60 * 1000))} 小时前`;
  }
  // 小于 7 天
  if (diff < 7 * 24 * 60 * 60 * 1000) {
    return `${Math.floor(diff / (24 * 60 * 60 * 1000))} 天前`;
  }
  // 其他
  return date.toLocaleDateString('zh-CN');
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
  // 空状态
  if (!isLoading && activities.length === 0) {
    return (
      <div className={cn('text-center py-8', className)}>
        <Activity className="h-8 w-8 mx-auto text-muted-foreground mb-2" />
        <p className="text-sm text-muted-foreground">暂无活动记录</p>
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
            加载更多
          </Button>
        </div>
      )}
    </div>
  );
}
