'use client';

/**
 * 审计日志列表组件
 * 显示审计日志列表，支持筛选和分页
 */

import { useTranslations } from 'next-intl';
import { useFormatter } from 'next-intl';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import {
  Tooltip,
  TooltipContent,
  TooltipProvider,
  TooltipTrigger,
} from '@/components/ui/tooltip';
import {
  ChevronLeft,
  ChevronRight,
  Eye,
  User,
  FileText,
  Settings,
  Share2,
  Shield,
  Activity,
} from 'lucide-react';
import type { AuditLog } from '@/types/audit';
import { formatResult, formatEntityType, getActionColor } from '@/hooks/useAudit';

interface AuditLogListProps {
  /** 日志列表 */
  logs: AuditLog[];
  /** 分页信息 */
  pagination: {
    page: number;
    pageSize: number;
    total: number;
    totalPages: number;
  };
  /** 页码变化回调 */
  onPageChange: (page: number) => void;
  /** 查看详情回调 */
  onViewDetails: (log: AuditLog) => void;
  /** 是否加载中 */
  isLoading?: boolean;
}

/**
 * 获取实体类型图标
 */
function getEntityIcon(entityType: string) {
  switch (entityType) {
    case 'User':
      return <User className="h-4 w-4" />;
    case 'File':
      return <FileText className="h-4 w-4" />;
    case 'ShareLink':
      return <Share2 className="h-4 w-4" />;
    case 'Setting':
    case 'System':
      return <Settings className="h-4 w-4" />;
    case 'AuditLog':
      return <Shield className="h-4 w-4" />;
    default:
      return <Activity className="h-4 w-4" />;
  }
}

export function AuditLogList({
  logs,
  pagination,
  onPageChange,
  onViewDetails,
  isLoading,
}: AuditLogListProps) {
  const t = useTranslations('audit.table');
  const tDetails = useTranslations('audit.details');
  const format = useFormatter();

  return (
    <div className="space-y-4">
      {/* 表格 */}
      <div className="rounded-md border">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead className="w-[180px]">{t('time')}</TableHead>
              <TableHead className="w-[120px]">{t('user')}</TableHead>
              <TableHead className="w-[150px]">{t('action')}</TableHead>
              <TableHead className="w-[100px]">{t('entityType')}</TableHead>
              <TableHead className="w-[120px]">{t('ipAddress')}</TableHead>
              <TableHead className="w-[80px]">{t('result')}</TableHead>
              <TableHead className="w-[80px] text-right">{t('operations')}</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {isLoading ? (
              <TableRow>
                <TableCell colSpan={7} className="h-24 text-center">
                  <div className="flex items-center justify-center">
                    <div className="h-6 w-6 animate-spin rounded-full border-2 border-primary border-t-transparent" />
                    <span className="ml-2">{t('loading')}</span>
                  </div>
                </TableCell>
              </TableRow>
            ) : logs.length === 0 ? (
              <TableRow>
                <TableCell colSpan={7} className="h-24 text-center text-muted-foreground">
                  {t('noData')}
                </TableCell>
              </TableRow>
            ) : (
              logs.map((log) => {
                const resultInfo = formatResult(log.result);
                return (
                  <TableRow key={log.id}>
                    <TableCell className="font-mono text-sm">
                      {format.dateTime(new Date(log.createdAt), {
                        year: 'numeric',
                        month: '2-digit',
                        day: '2-digit',
                        hour: '2-digit',
                        minute: '2-digit',
                        second: '2-digit',
                      })}
                    </TableCell>
                    <TableCell>
                      <TooltipProvider>
                        <Tooltip>
                          <TooltipTrigger asChild>
                            <span className="cursor-help truncate max-w-[100px] inline-block">
                              {log.username || log.userId?.slice(0, 8) || '-'}
                            </span>
                          </TooltipTrigger>
                          <TooltipContent>
                            <p>{tDetails('userId', { id: log.userId || '-' })}</p>
                            {log.username && <p>{tDetails('username', { name: log.username })}</p>}
                          </TooltipContent>
                        </Tooltip>
                      </TooltipProvider>
                    </TableCell>
                    <TableCell>
                      <span className={`font-medium ${getActionColor(log.action)}`}>
                        {log.actionDisplayName}
                      </span>
                    </TableCell>
                    <TableCell>
                      <div className="flex items-center gap-1.5">
                        {getEntityIcon(log.entityType)}
                        <span>{formatEntityType(log.entityType)}</span>
                      </div>
                    </TableCell>
                    <TableCell className="font-mono text-sm text-muted-foreground">
                      {log.ipAddress || '-'}
                    </TableCell>
                    <TableCell>
                      <Badge variant={resultInfo.variant}>
                        {resultInfo.label}
                      </Badge>
                    </TableCell>
                    <TableCell className="text-right">
                      <Button
                        variant="ghost"
                        size="icon"
                        onClick={() => onViewDetails(log)}
                      >
                        <Eye className="h-4 w-4" />
                      </Button>
                    </TableCell>
                  </TableRow>
                );
              })
            )}
          </TableBody>
        </Table>
      </div>

      {/* 分页 */}
      {pagination.totalPages > 1 && (
        <div className="flex items-center justify-between">
          <p className="text-sm text-muted-foreground">
            {t('totalRecords', {
              total: pagination.total,
              page: pagination.page,
              totalPages: pagination.totalPages,
            })}
          </p>
          <div className="flex items-center gap-2">
            <Button
              variant="outline"
              size="sm"
              onClick={() => onPageChange(pagination.page - 1)}
              disabled={pagination.page <= 1}
            >
              <ChevronLeft className="h-4 w-4" />
              {t('previousPage')}
            </Button>
            <Button
              variant="outline"
              size="sm"
              onClick={() => onPageChange(pagination.page + 1)}
              disabled={pagination.page >= pagination.totalPages}
            >
              {t('nextPage')}
              <ChevronRight className="h-4 w-4" />
            </Button>
          </div>
        </div>
      )}
    </div>
  );
}
