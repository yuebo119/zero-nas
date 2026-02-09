'use client';

/**
 * 安全事件列表组件
 * 
 * 显示安全事件列表，支持事件类型翻译和级别样式。
 * 
 * @see 需求 8.1 - 显示安全事件列表
 * @see 需求 8.2 - 为不同级别事件显示对应的图标和颜色标识
 * @see 需求 8.3 - 支持事件类型的中文显示
 * @see 需求 8.4 - 显示事件发生时间和相关 IP 地址
 */

import { useTranslations } from 'next-intl';
import { useFormatter } from 'next-intl';
import { AlertTriangle, CheckCircle, XCircle, Info } from 'lucide-react';
import { Badge } from '@/components/ui/badge';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { translateEventType, getLevelStyle } from '@/lib/security-utils';
import type { SecurityEvent, SecurityLevel } from '@/types/security';

/**
 * 组件属性接口
 */
interface SecurityEventListProps {
  /** 安全事件列表 */
  events: SecurityEvent[];
  /** 是否正在加载 */
  isLoading: boolean;
}

/**
 * 获取级别图标组件
 * 
 * @param level - 安全级别
 * @returns 图标组件
 * 
 * @see 需求 8.2 - 为不同级别事件显示对应的图标
 */
function getLevelIcon(level: SecurityLevel) {
  const levelStyle = getLevelStyle(level);
  
  switch (levelStyle.icon) {
    case 'error':
      return <XCircle className={`h-4 w-4 ${levelStyle.textColor}`} />;
    case 'warning':
      return <AlertTriangle className={`h-4 w-4 ${levelStyle.textColor}`} />;
    case 'info':
    default:
      return level === 'Low' 
        ? <CheckCircle className={`h-4 w-4 ${levelStyle.textColor}`} />
        : <Info className={`h-4 w-4 ${levelStyle.textColor}`} />;
  }
}

/**
 * 获取级别徽章
 * 
 * @param level - 安全级别
 * @param label - 级别标签文本
 * @returns 徽章组件
 * 
 * @see 需求 8.2 - 为不同级别事件显示对应的颜色标识
 */
function getLevelBadge(level: SecurityLevel, label: string) {
  switch (level) {
    case 'Critical':
      return <Badge variant="destructive">{label}</Badge>;
    case 'High':
      return <Badge className="bg-orange-500 hover:bg-orange-600">{label}</Badge>;
    case 'Medium':
      return <Badge className="bg-yellow-500 hover:bg-yellow-600">{label}</Badge>;
    default:
      return <Badge variant="secondary">{label}</Badge>;
  }
}

/**
 * 安全事件列表组件
 */
export function SecurityEventList({ events, isLoading }: SecurityEventListProps) {
  const t = useTranslations('security.events');
  const format = useFormatter();

  /**
   * 级别标签映射
   */
  const levelLabels: Record<SecurityLevel, string> = {
    Low: t('levels.low'),
    Medium: t('levels.medium'),
    High: t('levels.high'),
    Critical: t('levels.critical'),
  };

  // 加载状态
  if (isLoading) {
    return (
      <div className="space-y-4">
        {[1, 2, 3, 4, 5].map((i) => (
          <div key={i} className="h-12 bg-muted animate-pulse rounded-lg" />
        ))}
      </div>
    );
  }

  // 空状态
  if (events.length === 0) {
    return (
      <div className="text-center py-8 text-muted-foreground">
        <Info className="h-12 w-12 mx-auto mb-4 opacity-50" />
        <p>{t('noEvents')}</p>
      </div>
    );
  }

  return (
    <Table>
      <TableHeader>
        <TableRow>
          <TableHead className="w-8"></TableHead>
          <TableHead>{t('eventType')}</TableHead>
          <TableHead>{t('eventDescription')}</TableHead>
          <TableHead>{t('ipAddress')}</TableHead>
          <TableHead>{t('level')}</TableHead>
          <TableHead>{t('time')}</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {events.map((event) => (
          <TableRow key={event.id}>
            {/* 级别图标 */}
            <TableCell>{getLevelIcon(event.level)}</TableCell>
            
            {/* 事件类型 - 使用工具函数翻译 - 需求 8.3 */}
            <TableCell className="font-medium">
              {translateEventType(event.type)}
            </TableCell>
            
            {/* 描述 */}
            <TableCell 
              className="max-w-[200px] truncate" 
              title={event.description}
            >
              {event.description}
            </TableCell>
            
            {/* IP 地址 - 需求 8.4 */}
            <TableCell>
              {event.ipAddress ? (
                <code className="text-sm bg-muted px-1.5 py-0.5 rounded">
                  {event.ipAddress}
                </code>
              ) : (
                <span className="text-muted-foreground">-</span>
              )}
            </TableCell>
            
            {/* 级别徽章 */}
            <TableCell>{getLevelBadge(event.level, levelLabels[event.level])}</TableCell>
            
            {/* 时间 - 需求 8.4 */}
            <TableCell className="text-muted-foreground whitespace-nowrap">
              {format.dateTime(new Date(event.occurredAt), {
                year: 'numeric',
                month: '2-digit',
                day: '2-digit',
                hour: '2-digit',
                minute: '2-digit',
              })}
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  );
}
