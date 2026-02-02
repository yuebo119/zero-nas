'use client';

/**
 * 审计日志列表组件
 * 显示审计日志列表，支持筛选和分页
 */

// useState 已移除，未使用
import { format } from 'date-fns';
import { zhCN } from 'date-fns/locale';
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
  return (
    <div className="space-y-4">
      {/* 表格 */}
      <div className="rounded-md border">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead className="w-[180px]">时间</TableHead>
              <TableHead className="w-[120px]">用户</TableHead>
              <TableHead className="w-[150px]">操作</TableHead>
              <TableHead className="w-[100px]">对象类型</TableHead>
              <TableHead className="w-[120px]">IP 地址</TableHead>
              <TableHead className="w-[80px]">结果</TableHead>
              <TableHead className="w-[80px] text-right">操作</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {isLoading ? (
              <TableRow>
                <TableCell colSpan={7} className="h-24 text-center">
                  <div className="flex items-center justify-center">
                    <div className="h-6 w-6 animate-spin rounded-full border-2 border-primary border-t-transparent" />
                    <span className="ml-2">加载中...</span>
                  </div>
                </TableCell>
              </TableRow>
            ) : logs.length === 0 ? (
              <TableRow>
                <TableCell colSpan={7} className="h-24 text-center text-muted-foreground">
                  暂无审计日志
                </TableCell>
              </TableRow>
            ) : (
              logs.map((log) => {
                const resultInfo = formatResult(log.result);
                return (
                  <TableRow key={log.id}>
                    <TableCell className="font-mono text-sm">
                      {format(new Date(log.createdAt), 'yyyy-MM-dd HH:mm:ss', { locale: zhCN })}
                    </TableCell>
                    <TableCell>
                      <TooltipProvider>
                        <Tooltip>
                          <TooltipTrigger asChild>
                            <span className="cursor-help truncate max-w-[100px] inline-block">
                              {log.username || log.userId.slice(0, 8)}
                            </span>
                          </TooltipTrigger>
                          <TooltipContent>
                            <p>用户 ID: {log.userId}</p>
                            {log.username && <p>用户名: {log.username}</p>}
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
            共 {pagination.total} 条记录，第 {pagination.page} / {pagination.totalPages} 页
          </p>
          <div className="flex items-center gap-2">
            <Button
              variant="outline"
              size="sm"
              onClick={() => onPageChange(pagination.page - 1)}
              disabled={pagination.page <= 1}
            >
              <ChevronLeft className="h-4 w-4" />
              上一页
            </Button>
            <Button
              variant="outline"
              size="sm"
              onClick={() => onPageChange(pagination.page + 1)}
              disabled={pagination.page >= pagination.totalPages}
            >
              下一页
              <ChevronRight className="h-4 w-4" />
            </Button>
          </div>
        </div>
      )}
    </div>
  );
}

