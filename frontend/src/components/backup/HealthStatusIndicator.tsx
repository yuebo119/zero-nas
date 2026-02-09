'use client';

import { useState, useCallback } from 'react';
import { motion, AnimatePresence } from 'framer-motion';
import { 
  CheckCircle2, 
  AlertTriangle, 
  XCircle, 
  RefreshCw,
  ChevronDown,
  ChevronUp,
  HardDrive,
  Clock,
  AlertOctagon,
  FolderCheck,
  Lightbulb
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { Tooltip, TooltipContent, TooltipProvider, TooltipTrigger } from '@/components/ui/tooltip';
import { Collapsible, CollapsibleContent, CollapsibleTrigger } from '@/components/ui/collapsible';
import { useTranslations } from 'next-intl';
import { cn } from '@/lib/utils';
import type { HealthStatus, HealthCheck } from '@/types/backup';

/**
 * 健康状态指示器组件属性
 * 需求: 7.1, 7.5, 7.6
 */
interface HealthStatusIndicatorProps {
  /** 健康状态数据 */
  healthStatus?: HealthStatus;
  /** 是否正在加载 */
  isLoading?: boolean;
  /** 刷新回调 */
  onRefresh?: () => void;
  /** 是否正在刷新 */
  isRefreshing?: boolean;
  /** 是否显示详情 */
  showDetails?: boolean;
  /** 紧凑模式 */
  compact?: boolean;
  /** 自定义类名 */
  className?: string;
}

/**
 * 获取状态图标
 */
const getStatusIcon = (status: string, size: number = 16) => {
  switch (status) {
    case 'healthy':
    case 'pass':
      return <CheckCircle2 size={size} className="text-green-500" />;
    case 'warning':
      return <AlertTriangle size={size} className="text-yellow-500" />;
    case 'error':
    case 'fail':
      return <XCircle size={size} className="text-red-500" />;
    default:
      return <CheckCircle2 size={size} className="text-muted-foreground" />;
  }
};

/**
 * 获取检查项图标
 */
const getCheckIcon = (name: string) => {
  if (name.includes('存储')) return <HardDrive size={16} />;
  if (name.includes('超时')) return <Clock size={16} />;
  if (name.includes('失败')) return <AlertOctagon size={16} />;
  if (name.includes('可访问')) return <FolderCheck size={16} />;
  return <CheckCircle2 size={16} />;
};

/**
 * 获取状态颜色类名
 */
const getStatusColorClass = (status: string) => {
  switch (status) {
    case 'healthy':
    case 'pass':
      return 'bg-green-500/10 text-green-500 border-green-500/20';
    case 'warning':
      return 'bg-yellow-500/10 text-yellow-500 border-yellow-500/20';
    case 'error':
    case 'fail':
      return 'bg-red-500/10 text-red-500 border-red-500/20';
    default:
      return 'bg-muted text-muted-foreground';
  }
};

/**
 * 获取状态文本（使用翻译键）
 */
const getStatusTextKey = (status: string): string => {
  switch (status) {
    case 'healthy': return 'healthIndicator.healthy';
    case 'warning': return 'healthIndicator.warning';
    case 'error': return 'healthIndicator.error';
    case 'pass': return 'healthIndicator.pass';
    case 'fail': return 'healthIndicator.fail';
    default: return status;
  }
};

/**
 * 健康检查项组件
 */
const HealthCheckItem = ({ check }: { check: HealthCheck }) => {
  const [isExpanded, setIsExpanded] = useState(false);
  const hasSuggestion = !!check.suggestion;

  return (
    <motion.div
      initial={{ opacity: 0, y: -10 }}
      animate={{ opacity: 1, y: 0 }}
      className={cn(
        'rounded-lg border p-3 transition-colors',
        getStatusColorClass(check.status)
      )}
    >
      <div className="flex items-start justify-between gap-2">
        <div className="flex items-start gap-2 flex-1 min-w-0">
          <div className="mt-0.5">
            {getCheckIcon(check.name)}
          </div>
          <div className="flex-1 min-w-0">
            <div className="flex items-center gap-2">
              <span className="font-medium text-sm">{check.name}</span>
              {getStatusIcon(check.status, 14)}
            </div>
            <p className="text-xs text-muted-foreground mt-0.5 break-words">
              {check.message}
            </p>
          </div>
        </div>
        
        {hasSuggestion && (
          <Button
            variant="ghost"
            size="sm"
            className="h-6 w-6 p-0 shrink-0"
            onClick={() => setIsExpanded(!isExpanded)}
          >
            {isExpanded ? <ChevronUp size={14} /> : <ChevronDown size={14} />}
          </Button>
        )}
      </div>
      
      <AnimatePresence>
        {isExpanded && check.suggestion && (
          <motion.div
            initial={{ height: 0, opacity: 0 }}
            animate={{ height: 'auto', opacity: 1 }}
            exit={{ height: 0, opacity: 0 }}
            transition={{ duration: 0.2 }}
            className="overflow-hidden"
          >
            <div className="mt-2 pt-2 border-t border-current/10 flex items-start gap-2">
              <Lightbulb size={14} className="mt-0.5 shrink-0" />
              <p className="text-xs">{check.suggestion}</p>
            </div>
          </motion.div>
        )}
      </AnimatePresence>
    </motion.div>
  );
};


/**
 * 健康状态指示器组件
 * 显示备份系统的整体健康状态和各项检查结果
 * 需求: 7.1, 7.5, 7.6
 */
export function HealthStatusIndicator({
  healthStatus,
  isLoading = false,
  onRefresh,
  isRefreshing = false,
  showDetails = true,
  compact = false,
  className
}: HealthStatusIndicatorProps) {
  const [isOpen, setIsOpen] = useState(false);
  const t = useTranslations('backup');

  // 辅助函数：获取翻译后的状态文本
  const getStatusText = (status: string) => {
    const key = getStatusTextKey(status);
    // 如果 key 是原始 status（未匹配到翻译键），直接返回
    if (key === status) return status;
    return t(key);
  };

  // 处理刷新
  const handleRefresh = useCallback(() => {
    onRefresh?.();
  }, [onRefresh]);

  // 加载状态
  if (isLoading && !healthStatus) {
    return (
      <Card className={cn('animate-pulse', className)}>
        <CardHeader className="pb-2">
          <div className="h-5 w-32 bg-muted rounded" />
        </CardHeader>
        <CardContent>
          <div className="space-y-2">
            <div className="h-4 w-full bg-muted rounded" />
            <div className="h-4 w-3/4 bg-muted rounded" />
          </div>
        </CardContent>
      </Card>
    );
  }

  // 无数据状态
  if (!healthStatus) {
    return (
      <Card className={className}>
        <CardContent className="py-4">
          <div className="flex items-center justify-between">
            <span className="text-sm text-muted-foreground">
              {t('healthIndicator.noData')}
            </span>
            {onRefresh && (
              <Button
                variant="ghost"
                size="sm"
                onClick={handleRefresh}
                disabled={isRefreshing}
              >
                <RefreshCw size={14} className={cn(isRefreshing && 'animate-spin')} />
                <span className="ml-1">{t('healthIndicator.check')}</span>
              </Button>
            )}
          </div>
        </CardContent>
      </Card>
    );
  }

  const { overall, checks, lastCheckTime } = healthStatus;

  // 紧凑模式 - 只显示状态徽章
  if (compact) {
    return (
      <TooltipProvider>
        <Tooltip>
          <TooltipTrigger asChild>
            <Button
              variant="ghost"
              size="sm"
              className={cn(
                'gap-1.5 h-8',
                getStatusColorClass(overall),
                className
              )}
              onClick={handleRefresh}
              disabled={isRefreshing}
            >
              {isRefreshing ? (
                <RefreshCw size={14} className="animate-spin" />
              ) : (
                getStatusIcon(overall, 14)
              )}
              <span className="text-xs font-medium">
                {getStatusText(overall)}
              </span>
            </Button>
          </TooltipTrigger>
          <TooltipContent side="bottom" className="max-w-xs">
            <div className="space-y-1">
              <p className="font-medium">{t('healthIndicator.backupHealth')}</p>
              <p className="text-xs text-muted-foreground">
                {t('healthIndicator.passCount', { count: checks.filter(c => c.status === 'pass').length })} | 
                {t('healthIndicator.warningCount', { count: checks.filter(c => c.status === 'warning').length })} | 
                {t('healthIndicator.failCount', { count: checks.filter(c => c.status === 'fail').length })}
              </p>
              <p className="text-xs text-muted-foreground">
                {t('healthIndicator.lastCheck', { time: new Date(lastCheckTime).toLocaleString() })}
              </p>
            </div>
          </TooltipContent>
        </Tooltip>
      </TooltipProvider>
    );
  }

  // 完整模式
  return (
    <Card className={className}>
      <Collapsible open={isOpen} onOpenChange={setIsOpen}>
        <CardHeader className="pb-2">
          <div className="flex items-center justify-between">
            <CardTitle className="text-base flex items-center gap-2">
              {getStatusIcon(overall, 20)}
              <span>{t('healthIndicator.title')}</span>
              <Badge 
                variant="outline" 
                className={cn('ml-1', getStatusColorClass(overall))}
              >
                {getStatusText(overall)}
              </Badge>
            </CardTitle>
            
            <div className="flex items-center gap-1">
              {onRefresh && (
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={handleRefresh}
                  disabled={isRefreshing}
                  className="h-8 w-8 p-0"
                >
                  <RefreshCw 
                    size={14} 
                    className={cn(isRefreshing && 'animate-spin')} 
                  />
                </Button>
              )}
              
              {showDetails && checks.length > 0 && (
                <CollapsibleTrigger asChild>
                  <Button variant="ghost" size="sm" className="h-8 w-8 p-0">
                    {isOpen ? <ChevronUp size={14} /> : <ChevronDown size={14} />}
                  </Button>
                </CollapsibleTrigger>
              )}
            </div>
          </div>
          
          {/* 摘要信息 */}
          <div className="flex items-center gap-4 text-xs text-muted-foreground mt-1">
            <span className="flex items-center gap-1">
              <CheckCircle2 size={12} className="text-green-500" />
              {t('healthIndicator.passCount', { count: checks.filter(c => c.status === 'pass').length })}
            </span>
            <span className="flex items-center gap-1">
              <AlertTriangle size={12} className="text-yellow-500" />
              {t('healthIndicator.warningCount', { count: checks.filter(c => c.status === 'warning').length })}
            </span>
            <span className="flex items-center gap-1">
              <XCircle size={12} className="text-red-500" />
              {t('healthIndicator.failCount', { count: checks.filter(c => c.status === 'fail').length })}
            </span>
            <span className="ml-auto">
              {t('healthIndicator.lastCheck', { time: new Date(lastCheckTime).toLocaleTimeString() })}
            </span>
          </div>
        </CardHeader>
        
        {showDetails && (
          <CollapsibleContent>
            <CardContent className="pt-2">
              <motion.div
                initial={{ opacity: 0 }}
                animate={{ opacity: 1 }}
                className="space-y-2"
              >
                {checks.map((check, index) => (
                  <HealthCheckItem key={`${check.name}-${index}`} check={check} />
                ))}
              </motion.div>
            </CardContent>
          </CollapsibleContent>
        )}
      </Collapsible>
    </Card>
  );
}

export default HealthStatusIndicator;
