'use client';

// 安全事件列表组件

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
import type { SecurityEvent, SecurityLevel, SecurityEventType } from '@/types/security';

interface SecurityEventListProps {
  events: SecurityEvent[];
  isLoading: boolean;
}

function getLevelIcon(level: SecurityLevel) {
  switch (level) {
    case 'Critical':
      return <XCircle className="h-4 w-4 text-red-500" />;
    case 'High':
      return <AlertTriangle className="h-4 w-4 text-orange-500" />;
    case 'Medium':
      return <Info className="h-4 w-4 text-yellow-500" />;
    default:
      return <CheckCircle className="h-4 w-4 text-green-500" />;
  }
}

function getLevelBadge(level: SecurityLevel) {
  switch (level) {
    case 'Critical':
      return <Badge variant="destructive">严重</Badge>;
    case 'High':
      return <Badge className="bg-orange-500">高</Badge>;
    case 'Medium':
      return <Badge className="bg-yellow-500">中</Badge>;
    default:
      return <Badge variant="secondary">低</Badge>;
  }
}

function getEventTypeText(type: SecurityEventType): string {
  const typeMap: Record<SecurityEventType, string> = {
    FailedLogin: '登录失败',
    SuccessfulLogin: '登录成功',
    PasswordChanged: '密码修改',
    TwoFactorEnabled: '启用两步验证',
    TwoFactorDisabled: '禁用两步验证',
    AccountLocked: '账户锁定',
    AccountUnlocked: '账户解锁',
    SuspiciousActivity: '可疑活动',
    IpBlocked: 'IP 阻止',
    SessionTerminated: '会话终止',
  };
  return typeMap[type] || type;
}

export function SecurityEventList({ events, isLoading }: SecurityEventListProps) {
  if (isLoading) {
    return (
      <div className="space-y-4">
        {[1, 2, 3, 4, 5].map((i) => (
          <div key={i} className="h-12 bg-muted animate-pulse rounded-lg" />
        ))}
      </div>
    );
  }

  if (events.length === 0) {
    return (
      <div className="text-center py-8 text-muted-foreground">
        <Info className="h-12 w-12 mx-auto mb-4 opacity-50" />
        <p>暂无安全事件</p>
      </div>
    );
  }

  return (
    <Table>
      <TableHeader>
        <TableRow>
          <TableHead className="w-8"></TableHead>
          <TableHead>事件类型</TableHead>
          <TableHead>描述</TableHead>
          <TableHead>IP 地址</TableHead>
          <TableHead>级别</TableHead>
          <TableHead>时间</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {events.map((event) => (
          <TableRow key={event.id}>
            <TableCell>{getLevelIcon(event.level)}</TableCell>
            <TableCell className="font-medium">{getEventTypeText(event.type)}</TableCell>
            <TableCell className="max-w-[200px] truncate" title={event.description}>
              {event.description}
            </TableCell>
            <TableCell>
              {event.ipAddress ? (
                <code className="text-sm">{event.ipAddress}</code>
              ) : (
                '-'
              )}
            </TableCell>
            <TableCell>{getLevelBadge(event.level)}</TableCell>
            <TableCell className="text-muted-foreground">
              {new Date(event.occurredAt).toLocaleString('zh-CN')}
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  );
}
