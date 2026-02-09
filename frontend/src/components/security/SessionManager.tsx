'use client';

/**
 * 会话管理组件
 * 
 * 显示当前所有活跃会话，支持终止单个会话或所有其他会话。
 * 
 * @see 需求 13.1 - 用户可以查看当前所有活跃会话
 * @see 需求 13.2 - 当前会话应有明显标识
 * @see 需求 13.3 - 用户可以终止单个会话
 * @see 需求 13.4 - 用户可以一键终止所有其他会话
 */

import { useState, useCallback, useMemo } from 'react';
import { useTranslations } from 'next-intl';
import { 
  Monitor, 
  Smartphone, 
  Tablet, 
  Globe, 
  Trash2, 
  LogOut, 
  Loader2,
  Shield,
  Clock,
  MapPin,
} from 'lucide-react';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import {
  AlertDialog,
  AlertDialogAction,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from '@/components/ui/alert-dialog';
import { Alert, AlertDescription } from '@/components/ui/alert';

/**
 * 会话信息接口
 */
interface Session {
  id: string;
  deviceType: 'desktop' | 'mobile' | 'tablet' | 'unknown';
  browser: string;
  os: string;
  ipAddress: string;
  location?: string;
  lastActive: string;
  isCurrent: boolean;
}

/**
 * 模拟会话数据（实际应从 API 获取）
 */
const mockSessions: Session[] = [
  {
    id: '1',
    deviceType: 'desktop',
    browser: 'Chrome 120',
    os: 'Windows 11',
    ipAddress: '192.168.1.100',
    location: '北京',
    lastActive: new Date().toISOString(),
    isCurrent: true,
  },
  {
    id: '2',
    deviceType: 'mobile',
    browser: 'Safari 17',
    os: 'iOS 17',
    ipAddress: '192.168.1.101',
    location: '上海',
    lastActive: new Date(Date.now() - 3600000).toISOString(),
    isCurrent: false,
  },
  {
    id: '3',
    deviceType: 'tablet',
    browser: 'Firefox 121',
    os: 'iPadOS 17',
    ipAddress: '192.168.1.102',
    location: '广州',
    lastActive: new Date(Date.now() - 86400000).toISOString(),
    isCurrent: false,
  },
];

/**
 * 获取设备图标
 */
function getDeviceIcon(deviceType: Session['deviceType']) {
  switch (deviceType) {
    case 'desktop':
      return Monitor;
    case 'mobile':
      return Smartphone;
    case 'tablet':
      return Tablet;
    default:
      return Globe;
  }
}

/**
 * 会话管理组件
 */
export function SessionManager() {
  const t = useTranslations('security.sessions');
  const tCommon = useTranslations('common.actions');

  // 状态管理
  const [sessions, setSessions] = useState<Session[]>(mockSessions);
  const [isLoading, setIsLoading] = useState(false);
  const [terminatingId, setTerminatingId] = useState<string | null>(null);
  const [terminateAllOpen, setTerminateAllOpen] = useState(false);
  const [terminateSingleOpen, setTerminateSingleOpen] = useState<Session | null>(null);

  // 计算其他会话数量
  const otherSessionsCount = useMemo(() => {
    return sessions.filter(s => !s.isCurrent).length;
  }, [sessions]);

  /**
   * 格式化最后活跃时间
   */
  const formatLastActive = useCallback((dateString: string): string => {
    const date = new Date(dateString);
    const now = new Date();
    const diffMs = now.getTime() - date.getTime();
    const diffMins = Math.floor(diffMs / 60000);
    const diffHours = Math.floor(diffMs / 3600000);
    const diffDays = Math.floor(diffMs / 86400000);

    if (diffMins < 1) return t('time.justNow');
    if (diffMins < 60) return t('time.minutesAgo', { count: diffMins });
    if (diffHours < 24) return t('time.hoursAgo', { count: diffHours });
    if (diffDays < 7) return t('time.daysAgo', { count: diffDays });
    return date.toLocaleDateString();
  }, [t]);

  /**
   * 终止单个会话
   * @see 需求 13.3 - 用户可以终止单个会话
   */
  const handleTerminateSession = useCallback(async (sessionId: string) => {
    setTerminatingId(sessionId);
    try {
      // 模拟 API 调用
      await new Promise(resolve => setTimeout(resolve, 500));
      setSessions(prev => prev.filter(s => s.id !== sessionId));
    } finally {
      setTerminatingId(null);
      setTerminateSingleOpen(null);
    }
  }, []);

  /**
   * 终止所有其他会话
   * @see 需求 13.4 - 用户可以一键终止所有其他会话
   */
  const handleTerminateAllOthers = useCallback(async () => {
    setIsLoading(true);
    try {
      // 模拟 API 调用
      await new Promise(resolve => setTimeout(resolve, 1000));
      setSessions(prev => prev.filter(s => s.isCurrent));
    } finally {
      setIsLoading(false);
      setTerminateAllOpen(false);
    }
  }, []);

  return (
    <>
      <Card>
        <CardHeader>
          <div className="flex items-center justify-between">
            <div>
              <CardTitle className="flex items-center gap-2">
                <Shield className="h-5 w-5" />
                {t('title')}
              </CardTitle>
              <CardDescription>
                {t('description')}
              </CardDescription>
            </div>
            {otherSessionsCount > 0 && (
              <Button
                variant="destructive"
                size="sm"
                onClick={() => setTerminateAllOpen(true)}
                disabled={isLoading}
                className="shrink-0"
              >
                {isLoading ? (
                  <Loader2 className="h-4 w-4 sm:mr-2 animate-spin" />
                ) : (
                  <LogOut className="h-4 w-4 sm:mr-2" />
                )}
                <span className="hidden sm:inline">{t('terminateAll')}</span>
                <span className="sm:hidden">{t('terminateAllShort')}</span>
              </Button>
            )}
          </div>
        </CardHeader>
        <CardContent>
          {sessions.length === 0 ? (
            <div className="text-center py-8 text-muted-foreground">
              <Globe className="h-12 w-12 mx-auto mb-4 opacity-50" />
              <p>{t('noSessions')}</p>
            </div>
          ) : (
            <div className="space-y-3 sm:space-y-4">
              {sessions.map((session) => {
                const DeviceIcon = getDeviceIcon(session.deviceType);
                const isTerminating = terminatingId === session.id;

                return (
                  <div
                    key={session.id}
                    className={`flex flex-col sm:flex-row sm:items-center justify-between p-3 sm:p-4 rounded-lg border gap-3 ${
                      session.isCurrent
                        ? 'border-primary bg-primary/5'
                        : 'border-border hover:bg-muted/50'
                    }`}
                  >
                    <div className="flex items-start sm:items-center gap-3 sm:gap-4">
                      <div className={`p-2 rounded-lg shrink-0 ${
                        session.isCurrent ? 'bg-primary/10' : 'bg-muted'
                      }`}>
                        <DeviceIcon className={`h-4 w-4 sm:h-5 sm:w-5 ${
                          session.isCurrent ? 'text-primary' : 'text-muted-foreground'
                        }`} />
                      </div>
                      <div className="min-w-0 flex-1">
                        <div className="flex items-center gap-2 flex-wrap">
                          <span className="font-medium text-sm sm:text-base truncate">
                            {session.browser} · {session.os}
                          </span>
                          {/* 需求 13.2 - 当前会话应有明显标识 */}
                          {session.isCurrent && (
                            <Badge variant="default" className="text-xs shrink-0">
                              {t('currentSession')}
                            </Badge>
                          )}
                        </div>
                        {/* 移动端：垂直排列信息 */}
                        <div className="flex flex-col sm:flex-row sm:items-center gap-1 sm:gap-4 text-xs sm:text-sm text-muted-foreground mt-1">
                          <span className="flex items-center gap-1">
                            <Globe className="h-3 w-3 shrink-0" />
                            <span className="truncate">{session.ipAddress}</span>
                          </span>
                          {session.location && (
                            <span className="flex items-center gap-1">
                              <MapPin className="h-3 w-3 shrink-0" />
                              {session.location}
                            </span>
                          )}
                          <span className="flex items-center gap-1">
                            <Clock className="h-3 w-3 shrink-0" />
                            {formatLastActive(session.lastActive)}
                          </span>
                        </div>
                      </div>
                    </div>
                    {!session.isCurrent && (
                      <Button
                        variant="ghost"
                        size="sm"
                        onClick={() => setTerminateSingleOpen(session)}
                        disabled={isTerminating}
                        className="text-destructive hover:text-destructive hover:bg-destructive/10 self-end sm:self-auto"
                        aria-label={t('terminateSession')}
                      >
                        {isTerminating ? (
                          <Loader2 className="h-4 w-4 animate-spin" />
                        ) : (
                          <>
                            <Trash2 className="h-4 w-4 sm:mr-2" />
                            <span className="hidden sm:inline">{t('terminate')}</span>
                          </>
                        )}
                      </Button>
                    )}
                  </div>
                );
              })}
            </div>
          )}

          {/* 安全提示 */}
          <Alert className="mt-6">
            <Shield className="h-4 w-4" />
            <AlertDescription>
              {t('securityTip')}
            </AlertDescription>
          </Alert>
        </CardContent>
      </Card>

      {/* 终止单个会话确认对话框 */}
      <AlertDialog
        open={!!terminateSingleOpen}
        onOpenChange={(open) => !open && setTerminateSingleOpen(null)}
      >
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>{t('terminateSessionTitle')}</AlertDialogTitle>
            <AlertDialogDescription asChild>
              <div>
                <span>{t('terminateSessionDesc')}</span>
                <div className="mt-2 p-3 bg-muted rounded-lg text-sm space-y-1">
                  <div><strong>{t('device')}</strong>{terminateSingleOpen?.browser} · {terminateSingleOpen?.os}</div>
                  <div><strong>{t('ip')}</strong>{terminateSingleOpen?.ipAddress}</div>
                  {terminateSingleOpen?.location && (
                    <div><strong>{t('location')}</strong>{terminateSingleOpen.location}</div>
                  )}
                </div>
              </div>
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>{tCommon('cancel')}</AlertDialogCancel>
            <AlertDialogAction
              onClick={() => terminateSingleOpen && handleTerminateSession(terminateSingleOpen.id)}
              className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
            >
              {t('terminateSession')}
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>

      {/* 终止所有其他会话确认对话框 */}
      <AlertDialog open={terminateAllOpen} onOpenChange={setTerminateAllOpen}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>{t('terminateAllTitle')}</AlertDialogTitle>
            <AlertDialogDescription>
              {t('terminateAllDesc', { count: otherSessionsCount })}
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>{tCommon('cancel')}</AlertDialogCancel>
            <AlertDialogAction
              onClick={handleTerminateAllOthers}
              className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
            >
              {t('terminateAllConfirm')}
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </>
  );
}
