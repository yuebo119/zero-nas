'use client';

/**
 * ComposeServiceLogs 组件
 *
 * 实时日志查看器，支持：
 * - 服务选择器（多选，同时查看多个服务日志）
 * - 实时日志流（通过 SignalR useComposeLogs hook）
 * - ANSI 颜色代码渲染（使用 ansi-to-html 库）
 * - 自动滚动/暂停滚动切换
 * - 清除日志
 *
 * Requirements: 4.2, 4.3, 9.1, 9.4, 9.5, 9.6
 */

import {
  useState,
  useEffect,
  useRef,
  useCallback,
  useMemo,
  memo,
} from 'react';
import AnsiToHtml from 'ansi-to-html';
import { useTranslations } from 'next-intl';
import { motion } from 'framer-motion';
import {
  ScrollText,
  Trash2,
  ArrowDownToLine,
  Pause,
  Play,
  Wifi,
  WifiOff,
  ChevronDown,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Checkbox } from '@/components/ui/checkbox';
import { Separator } from '@/components/ui/separator';
import {
  Tooltip,
  TooltipContent,
  TooltipProvider,
  TooltipTrigger,
} from '@/components/ui/tooltip';
import { cn } from '@/lib/utils';
import {
  useComposeHub,
  useComposeServiceLogs as useComposeServiceLogsStream,
} from '@/hooks/useComposeLogs';
import { useComposeServiceLogs as useComposeServiceLogsHistory } from '@/hooks/useCompose';
import type { ComposeService, ComposeLogEntry } from '@/types/compose';

// ============================================
// 常量定义
// ============================================

/** 淡入动画配置 */
const FADE_IN = {
  initial: { opacity: 0, y: 6 },
  animate: { opacity: 1, y: 0 },
  transition: { duration: 0.2 },
} as const;

/** 服务名称颜色映射（循环使用） */
const SERVICE_COLORS = [
  'text-blue-500',
  'text-green-500',
  'text-yellow-500',
  'text-purple-500',
  'text-pink-500',
  'text-cyan-500',
  'text-orange-500',
  'text-teal-500',
] as const;

/** 服务名称背景颜色映射（用于 Badge） */
const SERVICE_BADGE_COLORS = [
  'bg-blue-500/15 text-blue-700 dark:text-blue-400 border-blue-500/20',
  'bg-green-500/15 text-green-700 dark:text-green-400 border-green-500/20',
  'bg-yellow-500/15 text-yellow-700 dark:text-yellow-400 border-yellow-500/20',
  'bg-purple-500/15 text-purple-700 dark:text-purple-400 border-purple-500/20',
  'bg-pink-500/15 text-pink-700 dark:text-pink-400 border-pink-500/20',
  'bg-cyan-500/15 text-cyan-700 dark:text-cyan-400 border-cyan-500/20',
  'bg-orange-500/15 text-orange-700 dark:text-orange-400 border-orange-500/20',
  'bg-teal-500/15 text-teal-700 dark:text-teal-400 border-teal-500/20',
] as const;

/** 日志容器最大行数（前端显示限制） */
const MAX_DISPLAY_LINES = 5000;

/** 滚动检测阈值（距底部多少像素内视为"在底部"） */
const SCROLL_THRESHOLD = 50;

// ============================================
// ANSI 解析辅助函数（导出供 PBT 测试使用）
// ============================================

/** ANSI 转义序列正则表达式 */
const ANSI_REGEX = /\x1b\[[0-9;]*m|\x1b\[\d*[A-HJKSTfn]|\x1b\[\d*;\d*[Hf]|\x1b\[\??\d*[hlp]|\x1b\[\d*[ABCD]|\x1b\[[\d;]*[su]|\x1b\(\w|\x08+|\x1b\[\d?[JK]/g;

/**
 * 创建 AnsiToHtml 转换器实例
 * escapeXML=true 防止 XSS 攻击，确保 HTML 实体被正确转义
 */
const ansiConverter = new AnsiToHtml({
  fg: '#d4d4d4',
  bg: 'transparent',
  newline: false,
  escapeXML: true,
  stream: false,
});

/**
 * 将包含 ANSI 转义序列的文本转换为 HTML
 * 使用 ansi-to-html 库进行转换，escapeXML=true 确保 XSS 安全
 *
 * @param text - 包含 ANSI 转义序列的原始文本
 * @returns 转换后的 HTML 字符串
 */
export function parseAnsiToHtml(text: string): string {
  if (!text) return '';
  try {
    return ansiConverter.toHtml(text);
  } catch {
    // 转换失败时返回转义后的原始文本
    return escapeHtml(text);
  }
}

/**
 * 从包含 ANSI 转义序列的文本中提取纯文本内容
 * 移除所有 ANSI 转义序列，保留可读文本
 *
 * @param text - 包含 ANSI 转义序列的原始文本
 * @returns 去除 ANSI 转义序列后的纯文本
 */
export function stripAnsiCodes(text: string): string {
  if (!text) return '';
  return text.replace(ANSI_REGEX, '');
}

/**
 * HTML 实体转义（用于 ANSI 转换失败时的降级处理）
 */
function escapeHtml(text: string): string {
  return text
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#039;');
}

// ============================================
// 辅助函数
// ============================================

/**
 * 根据服务名称获取对应的颜色索引（确定性映射）
 */
function getServiceColorIndex(serviceName: string, serviceNames: string[]): number {
  const index = serviceNames.indexOf(serviceName);
  return index >= 0 ? index % SERVICE_COLORS.length : 0;
}

/**
 * 格式化时间戳为 HH:mm:ss.SSS 格式
 */
function formatTimestamp(timestamp: string): string {
  try {
    const date = new Date(timestamp);
    if (isNaN(date.getTime())) return '';
    const hours = date.getHours().toString().padStart(2, '0');
    const minutes = date.getMinutes().toString().padStart(2, '0');
    const seconds = date.getSeconds().toString().padStart(2, '0');
    const ms = date.getMilliseconds().toString().padStart(3, '0');
    return `${hours}:${minutes}:${seconds}.${ms}`;
  } catch {
    return '';
  }
}

/**
 * 获取服务状态对应的 Badge 样式
 */
function getServiceStatusStyle(status: ComposeService['status']): string {
  switch (status) {
    case 'running':
      return 'bg-green-500/15 text-green-700 dark:text-green-400 border-green-500/20';
    case 'stopped':
      return 'bg-gray-500/15 text-gray-700 dark:text-gray-400 border-gray-500/20';
    case 'error':
      return 'bg-red-500/15 text-red-700 dark:text-red-400 border-red-500/20';
    default:
      return '';
  }
}

/**
 * 获取服务状态中文标签
 */
function getServiceStatusLabel(status: ComposeService['status'], t: ReturnType<typeof useTranslations>): string {
  switch (status) {
    case 'running':
      return t('composeStatus.running');
    case 'stopped':
      return t('composeStatus.stopped');
    case 'error':
      return t('composeStatus.error');
    default:
      return t('composeStatus.unknown');
  }
}

// ============================================
// 组件 Props 接口
// ============================================

export interface ComposeServiceLogsProps {
  /** 项目 ID */
  projectId: string;
  /** 项目中的服务列表 */
  services: ComposeService[];
  /** 初始选中的服务（打开面板时预订阅，如行内「查看日志」带入的单个服务） */
  initialSelectedServices?: string[];
  /** 自定义类名 */
  className?: string;
}

// ============================================
// 子组件：服务选择器
// ============================================

interface ServiceSelectorProps {
  /** 可选的服务列表 */
  services: ComposeService[];
  /** 当前选中的服务名称集合 */
  selectedServices: Set<string>;
  /** 所有服务名称列表（用于颜色映射） */
  allServiceNames: string[];
  /** 切换服务选中状态回调 */
  onToggleService: (serviceName: string) => void;
}

/** 服务选择器：使用 Checkbox 允许多选服务 */
const ServiceSelector = memo(function ServiceSelector({
  services,
  selectedServices,
  allServiceNames,
  onToggleService,
}: ServiceSelectorProps) {
  const t = useTranslations('docker');
  return (
    <div className="flex flex-wrap items-center gap-3">
      {services.map((service) => {
        const colorIndex = getServiceColorIndex(service.name, allServiceNames);
        const isSelected = selectedServices.has(service.name);
        const badgeColor = SERVICE_BADGE_COLORS[colorIndex];

        return (
          <label
            key={service.name}
            className={cn(
              'flex items-center gap-2 px-3 py-1.5 rounded-md border cursor-pointer transition-colors',
              isSelected
                ? 'border-primary/40 bg-primary/5'
                : 'border-border hover:border-primary/20 hover:bg-muted/50',
            )}
          >
            <Checkbox
              checked={isSelected}
              onCheckedChange={() => onToggleService(service.name)}
              className="h-3.5 w-3.5"
            />
            <span className="text-sm font-medium">{service.name}</span>
            <Badge
              variant="outline"
              className={cn('text-[10px] px-1.5 py-0', getServiceStatusStyle(service.status))}
            >
              {getServiceStatusLabel(service.status, t)}
            </Badge>
            {isSelected && (
              <span
                className={cn(
                  'inline-block w-2 h-2 rounded-full',
                  badgeColor.split(' ')[0], // 取背景色部分
                )}
                style={{
                  backgroundColor: `hsl(var(--${SERVICE_COLORS[colorIndex].replace('text-', '').replace('-500', '')}-500))`,
                }}
              />
            )}
          </label>
        );
      })}
    </div>
  );
});

// ============================================
// 子组件：工具栏
// ============================================

interface LogToolbarProps {
  /** t('composeLogs.connected')的服务数量 */
  connectedCount: number;
  /** 是否自动滚动 */
  isAutoScroll: boolean;
  /** 是否t('composeLogs.connected') SignalR */
  isConnected: boolean;
  /** 日志总行数 */
  logCount: number;
  /** 清除日志回调 */
  onClearLogs: () => void;
  /** 滚动到底部回调 */
  onScrollToBottom: () => void;
}

/** 日志工具栏：显示连接状态、自动滚动指示器、清除按钮 */
const LogToolbar = memo(function LogToolbar({
  connectedCount,
  isAutoScroll,
  isConnected,
  logCount,
  onClearLogs,
  onScrollToBottom,
}: LogToolbarProps) {
  const t = useTranslations('docker');
  return (
    <div className="flex items-center justify-between px-3 py-2 border-b bg-muted/30">
      {/* 左侧：连接状态和服务数量 */}
      <div className="flex items-center gap-3">
        <TooltipProvider delayDuration={300}>
          <Tooltip>
            <TooltipTrigger asChild>
              <div className="flex items-center gap-1.5">
                {isConnected ? (
                  <Wifi className="h-3.5 w-3.5 text-green-500" />
                ) : (
                  <WifiOff className="h-3.5 w-3.5 text-muted-foreground" />
                )}
                <span className="text-xs text-muted-foreground">
                  {isConnected ? t('composeLogs.connected') : t('composeLogs.disconnected')}
                </span>
              </div>
            </TooltipTrigger>
            <TooltipContent>
              {isConnected ? 'SignalR 实时连接已建立' : 'SignalR 连接未建立'}
            </TooltipContent>
          </Tooltip>
        </TooltipProvider>

        <Separator orientation="vertical" className="h-4" />

        <span className="text-xs text-muted-foreground">
          已订阅 <span className="font-medium text-foreground">{connectedCount}</span> 个服务
        </span>

        <Separator orientation="vertical" className="h-4" />

        <span className="text-xs text-muted-foreground">
          <span className="font-medium text-foreground">{logCount}</span> 行日志
        </span>
      </div>

      {/* 右侧：操作按钮 */}
      <div className="flex items-center gap-2">
        {/* 自动滚动状态指示 */}
        <TooltipProvider delayDuration={300}>
          <Tooltip>
            <TooltipTrigger asChild>
              <div className="flex items-center gap-1 text-xs text-muted-foreground">
                {isAutoScroll ? (
                  <Play className="h-3 w-3 text-green-500" />
                ) : (
                  <Pause className="h-3 w-3 text-yellow-500" />
                )}
                <span>{isAutoScroll ? '自动滚动' : '已暂停'}</span>
              </div>
            </TooltipTrigger>
            <TooltipContent>
              {isAutoScroll
                ? t('composeLogs.autoScrollOn')
                : t('composeLogs.autoScrollPaused')}
            </TooltipContent>
          </Tooltip>
        </TooltipProvider>

        {/* 滚动到底部按钮 */}
        {!isAutoScroll && (
          <TooltipProvider delayDuration={300}>
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="icon"
                  className="h-7 w-7"
                  onClick={onScrollToBottom}
                >
                  <ArrowDownToLine className="h-3.5 w-3.5" />
                </Button>
              </TooltipTrigger>
              <TooltipContent>{t('composeLogs.scrollToBottom')}</TooltipContent>
            </Tooltip>
          </TooltipProvider>
        )}

        {/* 清除日志按钮 */}
        <TooltipProvider delayDuration={300}>
          <Tooltip>
            <TooltipTrigger asChild>
              <Button
                variant="ghost"
                size="icon"
                className="h-7 w-7"
                onClick={onClearLogs}
                disabled={logCount === 0}
              >
                <Trash2 className="h-3.5 w-3.5" />
              </Button>
            </TooltipTrigger>
            <TooltipContent>{t('composeLogs.clearLogs')}</TooltipContent>
          </Tooltip>
        </TooltipProvider>
      </div>
    </div>
  );
});

// ============================================
// 子组件：单条日志行
// ============================================

interface LogLineProps {
  /** 日志条目 */
  entry: ComposeLogEntry;
  /** 服务名称颜色 CSS 类 */
  serviceColorClass: string;
  /** 服务名称 Badge 颜色 CSS 类 */
  serviceBadgeColorClass: string;
}

/** 单条日志行：时间戳 + 服务名称标签 + ANSI 渲染后的日志内容 */
const LogLine = memo(function LogLine({
  entry,
  serviceColorClass: _serviceColorClass,
  serviceBadgeColorClass,
}: LogLineProps) {
  /** 将 ANSI 转义序列转换为 HTML */
  const htmlContent = useMemo(() => parseAnsiToHtml(entry.line), [entry.line]);

  /** 格式化时间戳 */
  const formattedTime = useMemo(
    () => formatTimestamp(entry.timestamp),
    [entry.timestamp],
  );

  return (
    <div className="flex items-start gap-2 px-3 py-0.5 hover:bg-muted/20 group leading-5">
      {/* 时间戳 */}
      {formattedTime && (
        <span className="text-[11px] text-muted-foreground/60 font-mono shrink-0 pt-[1px] select-none">
          {formattedTime}
        </span>
      )}

      {/* 服务名称标签 */}
      <Badge
        variant="outline"
        className={cn(
          'text-[10px] px-1.5 py-0 shrink-0 font-mono mt-[1px]',
          serviceBadgeColorClass,
        )}
      >
        {entry.serviceName}
      </Badge>

      {/* 日志内容（ANSI 渲染） */}
      <span
        className="text-xs font-mono break-all flex-1 whitespace-pre-wrap"
        dangerouslySetInnerHTML={{ __html: htmlContent }}
      />
    </div>
  );
});

// ============================================
// 子组件：空状态
// ============================================

/** 未选择任何服务时的空状态提示 */
const EmptyState = memo(function EmptyState() {
  const t = useTranslations('docker');
  return (
    <motion.div
      {...FADE_IN}
      className="flex flex-col items-center justify-center py-16 text-center"
    >
      <div className="rounded-full bg-muted p-4 mb-4">
        <ScrollText className="h-8 w-8 text-muted-foreground" />
      </div>
      <h3 className="text-sm font-medium mb-1">{t('composeLogs.noServiceSelected')}</h3>
      <p className="text-xs text-muted-foreground max-w-xs">
        请在上方选择一个或多个服务以查看实时日志流。
        选中服务后将自动订阅该服务的日志推送。
      </p>
    </motion.div>
  );
});

/** 已选择服务但暂无日志时的提示 */
const NoLogsState = memo(function NoLogsState() {
  return (
    <div className="flex flex-col items-center justify-center py-12 text-center">
      <ScrollText className="h-6 w-6 text-muted-foreground mb-2" />
      <p className="text-xs text-muted-foreground">
        等待日志输出...
      </p>
    </div>
  );
});

// ============================================
// 自定义 Hook：多服务日志聚合
// ============================================

/**
 * 聚合多个服务的实时日志流
 * 管理多个服务的订阅/取消订阅，合并日志到统一列表
 */
function useAggregatedLogs(
  projectId: string,
  selectedServices: Set<string>,
) {
  /** SignalR Hub 连接 */
  const hub = useComposeHub({ autoConnect: true, showToasts: false });

  /** 聚合的日志列表 */
  const [aggregatedLogs, setAggregatedLogs] = useState<ComposeLogEntry[]>([]);

  /** 已订阅的服务集合引用（用于追踪变化） */
  const subscribedRef = useRef<Set<string>>(new Set());

  /**
   * 处理新日志条目的回调
   * 将新日志追加到聚合列表，超过最大行数时裁剪
   */
  const handleLogEntry = useCallback((entry: ComposeLogEntry) => {
    setAggregatedLogs((prev) => {
      const updated = [...prev, entry];
      if (updated.length > MAX_DISPLAY_LINES) {
        return updated.slice(updated.length - MAX_DISPLAY_LINES);
      }
      return updated;
    });
  }, []);

  /**
   * 管理服务订阅：当 selectedServices 变化时，
   * 订阅新增的服务，取消订阅移除的服务
   */
  useEffect(() => {
    if (!hub.isConnected) return;

    const connection = hub.getConnection();
    if (!connection) return;

    const currentSubscribed = subscribedRef.current;
    const toSubscribe = new Set<string>();
    const toUnsubscribe = new Set<string>();

    // 计算需要新订阅的服务
    selectedServices.forEach((name) => {
      if (!currentSubscribed.has(name)) {
        toSubscribe.add(name);
      }
    });

    // 计算需要取消订阅的服务
    currentSubscribed.forEach((name) => {
      if (!selectedServices.has(name)) {
        toUnsubscribe.add(name);
      }
    });

    // 执行取消订阅
    toUnsubscribe.forEach((name) => {
      hub.unsubscribeFromServiceLogs(projectId, name).catch(console.error);
      currentSubscribed.delete(name);
    });

    // 执行新订阅
    toSubscribe.forEach((name) => {
      hub.subscribeToServiceLogs(projectId, name).catch(console.error);
      currentSubscribed.add(name);
    });

    // 注册/更新日志事件处理器
    const handleLog = (entry: ComposeLogEntry) => {
      if (entry.projectId === projectId && selectedServices.has(entry.serviceName)) {
        handleLogEntry(entry);
      }
    };

    // 先移除旧的处理器再注册新的，避免重复
    connection.off('OnServiceLog');
    connection.on('OnServiceLog', handleLog);

    return () => {
      connection.off('OnServiceLog', handleLog);
    };
  }, [projectId, selectedServices, hub.isConnected, hub, handleLogEntry]);

  // 组件卸载时清理所有订阅
  useEffect(() => {
    return () => {
      // 卸载时退订"此刻"已订阅的集合即可，后续重新订阅由上面的 effect 负责
      // eslint-disable-next-line react-hooks/exhaustive-deps
      const currentSubscribed = subscribedRef.current;
      currentSubscribed.forEach((name) => {
        hub.unsubscribeFromServiceLogs(projectId, name).catch(console.error);
      });
      currentSubscribed.clear();
    };
  }, [hub, projectId]);

  /** 清空聚合日志 */
  const clearLogs = useCallback(() => {
    setAggregatedLogs([]);
  }, []);

  return {
    logs: aggregatedLogs,
    isConnected: hub.isConnected,
    clearLogs,
  };
}

// ============================================
// 自定义 Hook：自动滚动控制
// ============================================

/**
 * 管理日志容器的自动滚动行为
 *
 * - 默认开启自动滚动
 * - 用户手动向上滚动时自动暂停
 * - 提供滚动到底部的方法
 */
function useAutoScroll(logCount: number) {
  /** 日志容器 DOM 引用 */
  const containerRef = useRef<HTMLDivElement>(null);

  /** 是否启用自动滚动 */
  const [isAutoScroll, setIsAutoScroll] = useState(true);

  /** 上一次日志数量（用于检测新日志到达） */
  const prevLogCountRef = useRef(logCount);

  /**
   * 滚动事件处理：检测用户是否手动向上滚动
   * 如果滚动位置距离底部超过阈值，暂停自动滚动
   */
  const handleScroll = useCallback(() => {
    const container = containerRef.current;
    if (!container) return;

    const { scrollTop, scrollHeight, clientHeight } = container;
    const distanceFromBottom = scrollHeight - scrollTop - clientHeight;

    // 距离底部超过阈值 -> 用户手动向上滚动 -> 暂停自动滚动
    if (distanceFromBottom > SCROLL_THRESHOLD) {
      setIsAutoScroll(false);
    } else {
      setIsAutoScroll(true);
    }
  }, []);

  /**
   * 滚动到底部
   */
  const scrollToBottom = useCallback(() => {
    const container = containerRef.current;
    if (container) {
      container.scrollTop = container.scrollHeight;
      setIsAutoScroll(true);
    }
  }, []);

  /**
   * 当有新日志到达且自动滚动开启时，自动滚动到底部
   */
  useEffect(() => {
    if (logCount > prevLogCountRef.current && isAutoScroll) {
      // 使用 requestAnimationFrame 确保 DOM 已更新
      requestAnimationFrame(() => {
        const container = containerRef.current;
        if (container) {
          container.scrollTop = container.scrollHeight;
        }
      });
    }
    prevLogCountRef.current = logCount;
  }, [logCount, isAutoScroll]);

  return {
    containerRef,
    isAutoScroll,
    handleScroll,
    scrollToBottom,
  };
}

// ============================================
// 主组件：ComposeServiceLogs
// ============================================

/**
 * Compose 服务日志查看器
 *
 * 功能：
 * 1. 服务选择器 - 使用 Checkbox 多选服务，选中后自动订阅实时日志流
 * 2. 日志显示区域 - monospace 字体，ANSI 颜色渲染，不同服务不同颜色标签
 * 3. 自动滚动控制 - 默认自动滚动，手动向上滚动时暂停，可恢复
 * 4. 工具栏 - 连接状态、已订阅服务数、日志行数、清除按钮
 *
 * Requirements: 4.2, 4.3, 9.1, 9.4, 9.5, 9.6
 */
export function ComposeServiceLogs({
  projectId,
  services,
  initialSelectedServices,
  className,
}: ComposeServiceLogsProps) {
  const t = useTranslations('docker');
  // ---- 状态管理 ----

  /** 当前选中的服务名称集合（初始选中由外部预选驱动） */
  const [selectedServices, setSelectedServices] = useState<Set<string>>(
    () => new Set(initialSelectedServices ?? []),
  );

  /** 所有服务名称列表（用于确定性颜色映射） */
  const allServiceNames = useMemo(
    () => services.map((s) => s.name),
    [services],
  );

  // ---- 日志聚合 ----
  const { logs, isConnected, clearLogs } = useAggregatedLogs(
    projectId,
    selectedServices,
  );

  // ---- 自动滚动 ----
  const { containerRef, isAutoScroll, handleScroll, scrollToBottom } =
    useAutoScroll(logs.length);

  // ---- 回调函数 ----

  /**
   * 切换服务选中状态
   * 选中 -> 自动订阅日志流
   * 取消选中 -> 自动取消订阅
   */
  const handleToggleService = useCallback((serviceName: string) => {
    setSelectedServices((prev) => {
      const next = new Set(prev);
      if (next.has(serviceName)) {
        next.delete(serviceName);
      } else {
        next.add(serviceName);
      }
      return next;
    });
  }, []);

  /** 清除所有日志 */
  const handleClearLogs = useCallback(() => {
    clearLogs();
  }, [clearLogs]);

  // ---- 计算日志行的颜色映射 ----
  const getLogLineColors = useCallback(
    (serviceName: string) => {
      const colorIndex = getServiceColorIndex(serviceName, allServiceNames);
      return {
        colorClass: SERVICE_COLORS[colorIndex],
        badgeColorClass: SERVICE_BADGE_COLORS[colorIndex],
      };
    },
    [allServiceNames],
  );

  // ---- 无服务时的空状态 ----
  if (services.length === 0) {
    return (
      <div className={cn('rounded-md border', className)}>
        <EmptyState />
      </div>
    );
  }

  return (
    <motion.div {...FADE_IN} className={cn('rounded-md border flex flex-col', className)}>
      {/* 服务选择器区域 */}
      <div className="px-4 py-3 border-b bg-muted/10">
        <div className="flex items-center gap-2 mb-2">
          <ScrollText className="h-4 w-4 text-muted-foreground" />
          <span className="text-sm font-medium">{t('composeLogs.selectService')}</span>
          <span className="text-xs text-muted-foreground">
            （选中服务后自动订阅实时日志流）
          </span>
        </div>
        <ServiceSelector
          services={services}
          selectedServices={selectedServices}
          allServiceNames={allServiceNames}
          onToggleService={handleToggleService}
        />
      </div>

      {/* 工具栏 */}
      <LogToolbar
        connectedCount={selectedServices.size}
        isAutoScroll={isAutoScroll}
        isConnected={isConnected}
        logCount={logs.length}
        onClearLogs={handleClearLogs}
        onScrollToBottom={scrollToBottom}
      />

      {/* 日志显示区域 */}
      {selectedServices.size === 0 ? (
        <EmptyState />
      ) : logs.length === 0 ? (
        <NoLogsState />
      ) : (
        <div className="relative flex-1 min-h-0">
          <div
            ref={containerRef}
            onScroll={handleScroll}
            className="h-[400px] overflow-y-auto bg-background/50 font-mono text-xs"
          >
            {logs.map((entry, index) => {
              const { colorClass, badgeColorClass } = getLogLineColors(entry.serviceName);
              return (
                <LogLine
                  key={`${entry.serviceName}-${entry.timestamp}-${index}`}
                  entry={entry}
                  serviceColorClass={colorClass}
                  serviceBadgeColorClass={badgeColorClass}
                />
              );
            })}
          </div>

          {/* 浮动的"滚动到底部"按钮（仅在非自动滚动时显示） */}
          {!isAutoScroll && (
            <motion.div
              initial={{ opacity: 0, y: 10 }}
              animate={{ opacity: 1, y: 0 }}
              exit={{ opacity: 0, y: 10 }}
              className="absolute bottom-4 right-4"
            >
              <Button
                variant="secondary"
                size="sm"
                className="shadow-md gap-1.5"
                onClick={scrollToBottom}
              >
                <ChevronDown className="h-3.5 w-3.5" />
                滚动到底部
              </Button>
            </motion.div>
          )}
        </div>
      )}
    </motion.div>
  );
}
