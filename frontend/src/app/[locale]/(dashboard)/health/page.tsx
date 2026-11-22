'use client';

/**
 * 健康检查仪表盘页面
 *
 * 功能：
 * - 展示所有组件的健康状态卡片（颜色编码：绿/黄/红）
 * - 状态变更 toast 通知（使用 sonner）
 * - 关键性能指标趋势图（CPU、内存、请求延迟，使用 Recharts）
 * - 30 秒自动刷新（通过 useHealth hook 的 TanStack Query refetchInterval）
 *
 * Validates: Requirements 5.1, 5.2, 5.3, 5.4
 */

import { useEffect, useRef, useMemo, useCallback, memo } from 'react';
import { useTranslations } from 'next-intl';
import {
  Activity,
  RefreshCw,
  CheckCircle2,
  AlertTriangle,
  XCircle,
  Database,
  Clock,
  HardDrive,
  Wifi,
  Brain,
  Cpu,
  MemoryStick,
  Timer,
} from 'lucide-react';
import {
  Area,
  AreaChart,
  CartesianGrid,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import { toast } from 'sonner';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Loading } from '@/components/common/Loading';
import { useHealth, getStatusColor } from '@/hooks/useHealth';
import type { HealthStatus, HealthCheckEntry, HealthCheckData } from '@/types/health';


// ============================================
// 常量定义
// ============================================

/** 组件名称到图标的映射 */
const COMPONENT_ICONS: Record<string, typeof Database> = {
  sqlite: Database,
  hangfire: Clock,
  signalr: Wifi,
  disk_space: HardDrive,
  ai_model: Brain,
};

/** 趋势图数据点最大数量 */
const MAX_TREND_POINTS = 20;

/** 模拟指标数据点类型 */
interface MetricDataPoint {
  time: string;
  cpu: number;
  memory: number;
  latency: number;
}

// ============================================
// 工具函数
// ============================================

/**
 * 获取健康状态对应的图标组件
 */
function getStatusIcon(status: HealthStatus) {
  switch (status) {
    case 'Healthy':
      return CheckCircle2;
    case 'Degraded':
      return AlertTriangle;
    case 'Unhealthy':
      return XCircle;
    default:
      return Activity;
  }
}

/**
 * 获取健康状态对应的 Tailwind CSS 类名
 */
function getStatusClasses(status: HealthStatus) {
  const color = getStatusColor(status);
  switch (color) {
    case 'green':
      return {
        bg: 'bg-green-50 dark:bg-green-950/30',
        border: 'border-green-200 dark:border-green-800',
        text: 'text-green-700 dark:text-green-400',
        icon: 'text-green-600 dark:text-green-400',
        badge: 'bg-green-100 text-green-800 dark:bg-green-900 dark:text-green-300',
        dot: 'bg-green-500',
      };
    case 'yellow':
      return {
        bg: 'bg-yellow-50 dark:bg-yellow-950/30',
        border: 'border-yellow-200 dark:border-yellow-800',
        text: 'text-yellow-700 dark:text-yellow-400',
        icon: 'text-yellow-600 dark:text-yellow-400',
        badge: 'bg-yellow-100 text-yellow-800 dark:bg-yellow-900 dark:text-yellow-300',
        dot: 'bg-yellow-500',
      };
    case 'red':
      return {
        bg: 'bg-red-50 dark:bg-red-950/30',
        border: 'border-red-200 dark:border-red-800',
        text: 'text-red-700 dark:text-red-400',
        icon: 'text-red-600 dark:text-red-400',
        badge: 'bg-red-100 text-red-800 dark:bg-red-900 dark:text-red-300',
        dot: 'bg-red-500',
      };
    default:
      return {
        bg: 'bg-muted',
        border: 'border-border',
        text: 'text-muted-foreground',
        icon: 'text-muted-foreground',
        badge: 'bg-muted text-muted-foreground',
        dot: 'bg-muted-foreground',
      };
  }
}

/**
 * 获取组件名称的翻译键
 * 将后端返回的组件名称映射到 i18n 键
 */
function getComponentTranslationKey(componentName: string): string {
  const normalized = componentName.toLowerCase().replace(/[\s-]/g, '_');
  const keyMap: Record<string, string> = {
    sqlite: 'sqlite',
    hangfire: 'hangfire',
    signalr: 'signalr',
    disk_space: 'disk_space',
    diskspace: 'disk_space',
    ai_model: 'ai_model',
    aimodel: 'ai_model',
    liveness: 'liveness',
  };
  return keyMap[normalized] || componentName;
}

/**
 * 健康检查描述本地化：后端返回的是中文文案，
 * 已知组件按当前语言翻译，未知组件回退原文。
 */
function resolveComponentDescription(
  translationKey: string,
  fallback: string,
  t: ReturnType<typeof useTranslations>
): string {
  const key = `componentDescriptions.${translationKey}`;
  const resolved = t(key as Parameters<typeof t>[0]);
  return resolved === key ? fallback : resolved;
}

/**
 * 从健康检查数据中提取性能指标
 * 从 entries 的 data 字段中读取 CPU、内存、延迟信息
 */
function extractMetrics(data: HealthCheckData | undefined): {
  cpu: number | null;
  memory: number | null;
  latency: number | null;
} {
  if (!data?.entries) {
    return { cpu: null, memory: null, latency: null };
  }

  let cpu: number | null = null;
  let memory: number | null = null;
  let latency: number | null = null;

  for (const entry of Object.values(data.entries)) {
    if (entry.data) {
      // 尝试从 data 字段中提取指标
      if (typeof entry.data.cpuUsage === 'number') cpu = entry.data.cpuUsage as number;
      if (typeof entry.data.memoryUsageMB === 'number') memory = entry.data.memoryUsageMB as number;
      if (typeof entry.data.requestLatencyMs === 'number') latency = entry.data.requestLatencyMs as number;
    }
  }

  // 如果健康检查数据中没有指标，从 totalDuration 估算延迟
  if (latency === null && data.totalDuration) {
    const match = data.totalDuration.match(/(\d+)\.?(\d*)/);
    if (match) {
      const seconds = parseFloat(`${match[1]}.${match[2] || '0'}`);
      latency = Math.round(seconds * 1000);
    }
  }

  return { cpu, memory, latency };
}


// ============================================
// 子组件
// ============================================

/**
 * 整体状态概览卡片
 */
const OverallStatusCard = memo(function OverallStatusCard({
  status,
  totalDuration,
}: {
  status: HealthStatus;
  totalDuration: string;
}) {
  const t = useTranslations('health');
  const classes = getStatusClasses(status);
  const StatusIcon = getStatusIcon(status);

  return (
    <Card className={`${classes.bg} ${classes.border} border-2`}>
      <CardContent className="flex items-center gap-4 p-6">
        <div className={`p-3 rounded-full ${classes.badge}`}>
          <StatusIcon className="h-8 w-8" />
        </div>
        <div className="flex-1">
          <p className="text-sm text-muted-foreground">{t('status.overall')}</p>
          <p className={`text-2xl font-bold ${classes.text}`}>
            {t(`status.${status.toLowerCase()}`)}
          </p>
        </div>
        <div className="text-right">
          <p className="text-xs text-muted-foreground">{t('totalDuration')}</p>
          <p className="text-sm font-mono">{totalDuration}</p>
        </div>
      </CardContent>
    </Card>
  );
});

/**
 * 单个组件健康状态卡片
 */
const ComponentCard = memo(function ComponentCard({
  name,
  entry,
}: {
  name: string;
  entry: HealthCheckEntry;
}) {
  const t = useTranslations('health');
  const classes = getStatusClasses(entry.status);
  const translationKey = getComponentTranslationKey(name);
  const IconComponent = COMPONENT_ICONS[translationKey] || Activity;

  return (
    <Card className={`${classes.border} border transition-all hover:shadow-md`}>
      <CardHeader className="pb-3">
        <div className="flex items-center justify-between">
          <div className="flex items-center gap-2">
            <IconComponent className={`h-5 w-5 ${classes.icon}`} />
            <CardTitle className="text-base">
              {t(`components.${translationKey}`)}
            </CardTitle>
          </div>
          <Badge className={`${classes.badge} border-0`}>
            <span className={`inline-block w-2 h-2 rounded-full mr-1.5 ${classes.dot}`} />
            {t(`status.${entry.status.toLowerCase()}`)}
          </Badge>
        </div>
      </CardHeader>
      <CardContent className="pt-0">
        {entry.description && (
          <p className="text-sm text-muted-foreground mb-2">{resolveComponentDescription(translationKey, entry.description, t)}</p>
        )}
        <div className="flex items-center justify-between text-xs text-muted-foreground">
          <span>{t('components.duration')}: {entry.duration}</span>
          {entry.data && Object.keys(entry.data).length > 0 && (
            <span className="font-mono">
              {Object.entries(entry.data)
                .slice(0, 2)
                .map(([k, v]) => `${k}: ${v}`)
                .join(' | ')}
            </span>
          )}
        </div>
      </CardContent>
    </Card>
  );
});

/**
 * 自定义 Recharts Tooltip 组件
 */
function MetricTooltip({
  active,
  payload,
  label,
}: {
  active?: boolean;
  payload?: Array<{ name: string; value: number; color: string }>;
  label?: string;
}) {
  const t = useTranslations('health.metrics');

  if (!active || !payload || !payload.length) return null;

  return (
    <div className="bg-popover border border-border rounded-md shadow-md p-3">
      <p className="text-xs text-muted-foreground mb-2">{label}</p>
      {payload.map((item) => (
        <div key={item.name} className="flex items-center gap-2 text-sm">
          <span
            className="inline-block w-2 h-2 rounded-full"
            style={{ backgroundColor: item.color }}
          />
          <span className="text-muted-foreground">
            {item.name === 'cpu' ? t('cpu') : item.name === 'memory' ? t('memory') : t('requestLatency')}:
          </span>
          <span className="font-medium">
            {item.value.toFixed(1)}
            {item.name === 'cpu' ? t('cpuUnit') : item.name === 'memory' ? t('memoryUnit') : t('latencyUnit')}
          </span>
        </div>
      ))}
    </div>
  );
}

/**
 * 性能指标趋势图组件
 */
const MetricsTrendChart = memo(function MetricsTrendChart({
  trendData,
}: {
  trendData: MetricDataPoint[];
}) {
  const t = useTranslations('health.metrics');

  if (trendData.length === 0) {
    return (
      <Card>
        <CardHeader>
          <CardTitle className="text-lg flex items-center gap-2">
            <Activity className="h-5 w-5" />
            {t('title')}
          </CardTitle>
        </CardHeader>
        <CardContent>
          <div className="flex flex-col items-center justify-center h-[250px] text-muted-foreground">
            <Activity className="h-8 w-8 mb-2 opacity-50" />
            <p className="text-sm">{t('noData')}</p>
          </div>
        </CardContent>
      </Card>
    );
  }

  return (
    <Card>
      <CardHeader className="pb-2">
        <div className="flex items-center justify-between">
          <CardTitle className="text-lg flex items-center gap-2">
            <Activity className="h-5 w-5" />
            {t('title')}
          </CardTitle>
          <div className="flex items-center gap-4 text-xs">
            <div className="flex items-center gap-1">
              <span className="inline-block w-3 h-0.5 rounded bg-blue-500" />
              <Cpu className="h-3 w-3 text-muted-foreground" />
              <span className="text-muted-foreground">{t('cpu')}</span>
            </div>
            <div className="flex items-center gap-1">
              <span className="inline-block w-3 h-0.5 rounded bg-emerald-500" />
              <MemoryStick className="h-3 w-3 text-muted-foreground" />
              <span className="text-muted-foreground">{t('memory')}</span>
            </div>
            <div className="flex items-center gap-1">
              <span className="inline-block w-3 h-0.5 rounded bg-amber-500" />
              <Timer className="h-3 w-3 text-muted-foreground" />
              <span className="text-muted-foreground">{t('requestLatency')}</span>
            </div>
          </div>
        </div>
      </CardHeader>
      <CardContent>
        <ResponsiveContainer width="100%" height={250}>
          <AreaChart
            data={trendData}
            margin={{ top: 10, right: 10, left: 0, bottom: 0 }}
          >
            <defs>
              <linearGradient id="cpuGradient" x1="0" y1="0" x2="0" y2="1">
                <stop offset="5%" stopColor="hsl(217, 91%, 60%)" stopOpacity={0.3} />
                <stop offset="95%" stopColor="hsl(217, 91%, 60%)" stopOpacity={0} />
              </linearGradient>
              <linearGradient id="memoryGradient" x1="0" y1="0" x2="0" y2="1">
                <stop offset="5%" stopColor="hsl(160, 84%, 39%)" stopOpacity={0.3} />
                <stop offset="95%" stopColor="hsl(160, 84%, 39%)" stopOpacity={0} />
              </linearGradient>
              <linearGradient id="latencyGradient" x1="0" y1="0" x2="0" y2="1">
                <stop offset="5%" stopColor="hsl(38, 92%, 50%)" stopOpacity={0.3} />
                <stop offset="95%" stopColor="hsl(38, 92%, 50%)" stopOpacity={0} />
              </linearGradient>
            </defs>
            <CartesianGrid
              strokeDasharray="3 3"
              stroke="hsl(var(--border))"
              vertical={false}
            />
            <XAxis
              dataKey="time"
              tick={{ fontSize: 11, fill: 'hsl(var(--muted-foreground))' }}
              tickLine={false}
              axisLine={false}
              interval="preserveStartEnd"
            />
            <YAxis
              tick={{ fontSize: 11, fill: 'hsl(var(--muted-foreground))' }}
              tickLine={false}
              axisLine={false}
              width={40}
            />
            <Tooltip content={<MetricTooltip />} />
            <Area
              type="monotone"
              dataKey="cpu"
              name="cpu"
              stroke="hsl(217, 91%, 60%)"
              strokeWidth={2}
              fill="url(#cpuGradient)"
            />
            <Area
              type="monotone"
              dataKey="memory"
              name="memory"
              stroke="hsl(160, 84%, 39%)"
              strokeWidth={2}
              fill="url(#memoryGradient)"
            />
            <Area
              type="monotone"
              dataKey="latency"
              name="latency"
              stroke="hsl(38, 92%, 50%)"
              strokeWidth={2}
              fill="url(#latencyGradient)"
            />
          </AreaChart>
        </ResponsiveContainer>
      </CardContent>
    </Card>
  );
});


// ============================================
// 主页面组件
// ============================================

/**
 * 健康检查仪表盘页面
 */
export default function HealthPage() {
  const t = useTranslations('health');
  const tc = useTranslations('common.actions');

  // 使用健康检查 Hook（30 秒自动刷新）
  const {
    data: healthData,
    isLoading,
    error,
    statusChanges,
    refetch,
    isFetching,
  } = useHealth();

  // 趋势数据累积（使用 ref 避免重渲染）
  const trendDataRef = useRef<MetricDataPoint[]>([]);

  // 记录是否已处理过状态变更通知（避免重复 toast）
  const processedChangesRef = useRef<string>('');

  // 从健康检查数据中提取指标并累积趋势数据
  useEffect(() => {
    if (!healthData) return;

    const metrics = extractMetrics(healthData);
    const now = new Date();
    const timeStr = `${now.getHours().toString().padStart(2, '0')}:${now.getMinutes().toString().padStart(2, '0')}:${now.getSeconds().toString().padStart(2, '0')}`;

    const point: MetricDataPoint = {
      time: timeStr,
      cpu: metrics.cpu ?? 0,
      memory: metrics.memory ?? 0,
      latency: metrics.latency ?? 0,
    };

    trendDataRef.current = [
      ...trendDataRef.current.slice(-(MAX_TREND_POINTS - 1)),
      point,
    ];
  }, [healthData]);

  // 状态变更 toast 通知
  // Validates: Requirements 5.3
  useEffect(() => {
    if (statusChanges.length === 0) return;

    // 生成变更指纹，避免重复通知
    const fingerprint = statusChanges
      .map((c) => `${c.component}:${c.previousStatus}->${c.currentStatus}`)
      .join('|');

    if (fingerprint === processedChangesRef.current) return;
    processedChangesRef.current = fingerprint;

    for (const change of statusChanges) {
      const componentKey = getComponentTranslationKey(change.component);
      const componentName = t(`components.${componentKey}`);

      if (change.currentStatus === 'Unhealthy') {
        toast.error(
          t('notifications.statusUnhealthy', { component: componentName }),
          {
            description: t('notifications.unhealthyDesc', {
              from: t(`status.${change.previousStatus.toLowerCase()}`),
              to: t(`status.${change.currentStatus.toLowerCase()}`),
            }),
            duration: 8000,
          }
        );
      } else if (change.currentStatus === 'Degraded') {
        toast.warning(
          t('notifications.statusDegraded', { component: componentName }),
          {
            description: t('notifications.degradedDesc', {
              from: t(`status.${change.previousStatus.toLowerCase()}`),
              to: t(`status.${change.currentStatus.toLowerCase()}`),
            }),
            duration: 6000,
          }
        );
      }
    }
  }, [statusChanges, t]);

  // 趋势数据 memo（每次 healthData 变化时更新）
  const trendData = useMemo(() => {
    // 触发依赖更新
    if (healthData) {
      return [...trendDataRef.current];
    }
    return [];
  }, [healthData]);

  // 手动刷新回调
  const handleRefresh = useCallback(() => {
    refetch();
  }, [refetch]);

  // 加载状态
  if (isLoading) {
    return (
      <div className="flex flex-col gap-6">
        <div className="flex items-center justify-between">
          <h1 className="text-2xl font-bold flex items-center gap-2">
            <Activity className="h-6 w-6" />
            {t('title')}
          </h1>
        </div>
        <Loading text={t('loading')} />
      </div>
    );
  }

  // 错误状态
  if (error) {
    return (
      <div className="flex flex-col gap-6">
        <div className="flex items-center justify-between">
          <h1 className="text-2xl font-bold flex items-center gap-2">
            <Activity className="h-6 w-6" />
            {t('title')}
          </h1>
        </div>
        <Card>
          <CardContent className="p-6">
            <p className="text-destructive">{t('loadFailed', { message: error.message })}</p>
            <Button variant="outline" className="mt-4" onClick={handleRefresh}>
              <RefreshCw className="h-4 w-4 mr-2" />
              {t('actions.retry')}
            </Button>
          </CardContent>
        </Card>
      </div>
    );
  }

  // 组件条目列表
  const entries = healthData?.entries
    ? Object.entries(healthData.entries)
    : [];

  return (
    <div className="flex flex-col gap-6">
      {/* 页面标题 */}
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-bold flex items-center gap-2">
            <Activity className="h-6 w-6" />
            {t('title')}
          </h1>
          <p className="text-sm text-muted-foreground mt-1">
            {t('description')}
          </p>
        </div>
        <div className="flex items-center gap-2">
          <span className="text-xs text-muted-foreground hidden sm:inline">
            {t('autoRefresh')}
          </span>
          <Button
            variant="outline"
            size="sm"
            onClick={handleRefresh}
            disabled={isFetching}
          >
            <RefreshCw className={`h-4 w-4 mr-2 ${isFetching ? 'animate-spin' : ''}`} />
            {tc('refresh')}
          </Button>
        </div>
      </div>

      {/* 整体状态概览 */}
      {healthData && (
        <OverallStatusCard
          status={healthData.status}
          totalDuration={healthData.totalDuration}
        />
      )}

      {/* 组件健康状态卡片网格 */}
      {entries.length > 0 && (
        <div>
          <h2 className="text-lg font-semibold mb-3 flex items-center gap-2">
            {t('components.title')}
          </h2>
          <div className="grid gap-4 md:grid-cols-2 lg:grid-cols-3">
            {entries.map(([name, entry]) => (
              <ComponentCard key={name} name={name} entry={entry} />
            ))}
          </div>
        </div>
      )}

      {/* 性能指标趋势图 */}
      <MetricsTrendChart trendData={trendData} />
    </div>
  );
}
