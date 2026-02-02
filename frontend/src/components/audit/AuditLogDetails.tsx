'use client';

/**
 * 审计日志详情组件
 * 显示单条审计日志的详细信息
 */

import { format } from 'date-fns';
import { zhCN } from 'date-fns/locale';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Badge } from '@/components/ui/badge';
import { Separator } from '@/components/ui/separator';
import { ScrollArea } from '@/components/ui/scroll-area';
import {
  User,
  Clock,
  Globe,
  Monitor,
  FileText,
  Activity,
  CheckCircle,
  XCircle,
} from 'lucide-react';
import type { AuditLog } from '@/types/audit';
import { formatResult, formatEntityType, getActionColor } from '@/hooks/useAudit';

interface AuditLogDetailsProps {
  /** 审计日志 */
  log: AuditLog | null;
  /** 是否打开 */
  open: boolean;
  /** 关闭回调 */
  onClose: () => void;
}

export function AuditLogDetails({ log, open, onClose }: AuditLogDetailsProps) {
  if (!log) return null;

  const resultInfo = formatResult(log.result);

  return (
    <Dialog open={open} onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="max-w-2xl">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <Activity className="h-5 w-5" />
            审计日志详情
          </DialogTitle>
          <DialogDescription>
            日志 ID: {log.id}
          </DialogDescription>
        </DialogHeader>

        <ScrollArea className="max-h-[60vh]">
          <div className="space-y-6 pr-4">
            {/* 基本信息 */}
            <div className="grid grid-cols-2 gap-4">
              {/* 操作类型 */}
              <div className="space-y-1">
                <p className="text-sm text-muted-foreground">操作类型</p>
                <p className={`font-medium ${getActionColor(log.action)}`}>
                  {log.actionDisplayName}
                </p>
                <p className="text-xs text-muted-foreground font-mono">
                  {log.action}
                </p>
              </div>

              {/* 操作结果 */}
              <div className="space-y-1">
                <p className="text-sm text-muted-foreground">操作结果</p>
                <div className="flex items-center gap-2">
                  {log.result === 'success' ? (
                    <CheckCircle className="h-5 w-5 text-green-500" />
                  ) : (
                    <XCircle className="h-5 w-5 text-red-500" />
                  )}
                  <Badge variant={resultInfo.variant}>
                    {resultInfo.label}
                  </Badge>
                </div>
              </div>

              {/* 操作时间 */}
              <div className="space-y-1">
                <p className="text-sm text-muted-foreground flex items-center gap-1">
                  <Clock className="h-3.5 w-3.5" />
                  操作时间
                </p>
                <p className="font-mono">
                  {format(new Date(log.createdAt), 'yyyy-MM-dd HH:mm:ss', { locale: zhCN })}
                </p>
              </div>

              {/* 操作用户 */}
              <div className="space-y-1">
                <p className="text-sm text-muted-foreground flex items-center gap-1">
                  <User className="h-3.5 w-3.5" />
                  操作用户
                </p>
                <p>{log.username || '未知用户'}</p>
                <p className="text-xs text-muted-foreground font-mono">
                  {log.userId}
                </p>
              </div>
            </div>

            <Separator />

            {/* 操作对象 */}
            <div className="space-y-2">
              <p className="text-sm font-medium flex items-center gap-1">
                <FileText className="h-4 w-4" />
                操作对象
              </p>
              <div className="grid grid-cols-2 gap-4 pl-5">
                <div className="space-y-1">
                  <p className="text-sm text-muted-foreground">对象类型</p>
                  <p>{formatEntityType(log.entityType)}</p>
                </div>
                <div className="space-y-1">
                  <p className="text-sm text-muted-foreground">对象 ID</p>
                  <p className="font-mono text-sm">{log.entityId || '-'}</p>
                </div>
              </div>
            </div>

            <Separator />

            {/* 客户端信息 */}
            <div className="space-y-2">
              <p className="text-sm font-medium flex items-center gap-1">
                <Globe className="h-4 w-4" />
                客户端信息
              </p>
              <div className="grid grid-cols-1 gap-4 pl-5">
                <div className="space-y-1">
                  <p className="text-sm text-muted-foreground">IP 地址</p>
                  <p className="font-mono">{log.ipAddress || '-'}</p>
                </div>
                <div className="space-y-1">
                  <p className="text-sm text-muted-foreground flex items-center gap-1">
                    <Monitor className="h-3.5 w-3.5" />
                    User-Agent
                  </p>
                  <p className="text-sm text-muted-foreground break-all">
                    {log.userAgent || '-'}
                  </p>
                </div>
              </div>
            </div>

            {/* 操作详情 */}
            {log.details && Object.keys(log.details).length > 0 && (
              <>
                <Separator />
                <div className="space-y-2">
                  <p className="text-sm font-medium">操作详情</p>
                  <div className="rounded-md bg-muted p-4">
                    <pre className="text-sm whitespace-pre-wrap break-all">
                      {JSON.stringify(log.details, null, 2)}
                    </pre>
                  </div>
                </div>
              </>
            )}
          </div>
        </ScrollArea>
      </DialogContent>
    </Dialog>
  );
}

