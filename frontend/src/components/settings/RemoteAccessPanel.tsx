'use client';

import { useEffect, useState } from 'react';
import { useTranslations } from 'next-intl';
import {
  useRemoteAccessStatus,
  useSaveRemoteAccessConfig,
  useStartRemoteAccess,
  useStopRemoteAccess,
  type RemoteAccessConfig,
} from '@/hooks/useRemoteAccess';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Badge } from '@/components/ui/badge';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Globe, Play, Square, Loader2, Save, AlertCircle } from 'lucide-react';

const EMPTY_CONFIG: RemoteAccessConfig = {
  serverAddr: '',
  serverPort: 7000,
  token: '',
  localPort: 5000,
  remotePort: 5000,
  frpcPath: 'frpc',
};

/**
 * 外网访问配置面板（frpc 反向代理）
 * 无公网 IP 场景下把本机服务映射到有公网 IP 的 frps 服务器
 */
export function RemoteAccessPanel() {
  const t = useTranslations('settings.remoteAccess');
  const { data: status, isLoading } = useRemoteAccessStatus();
  const saveConfig = useSaveRemoteAccessConfig();
  const start = useStartRemoteAccess();
  const stop = useStopRemoteAccess();

  const [form, setForm] = useState<RemoteAccessConfig>(EMPTY_CONFIG);
  const [saved, setSaved] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // 首次加载已有配置时回填表单
  useEffect(() => {
    if (status?.config) {
      setForm({ ...EMPTY_CONFIG, ...status.config });
    }
  }, [status?.config]);

  const update = <K extends keyof RemoteAccessConfig>(key: K, value: RemoteAccessConfig[K]) => {
    setForm((prev) => ({ ...prev, [key]: value }));
    setSaved(false);
  };

  const handleSave = async () => {
    setError(null);
    try {
      await saveConfig.mutateAsync(form);
      setSaved(true);
    } catch (err) {
      setError(err instanceof Error ? err.message : t('saveFailed'));
    }
  };

  const handleStart = async () => {
    setError(null);
    try {
      await start.mutateAsync();
    } catch (err) {
      setError(err instanceof Error ? err.message : t('startFailed'));
    }
  };

  const handleStop = async () => {
    setError(null);
    try {
      await stop.mutateAsync();
    } catch (err) {
      setError(err instanceof Error ? err.message : t('stopFailed'));
    }
  };

  if (isLoading) {
    return (
      <div className="flex items-center justify-center py-12">
        <Loader2 className="h-6 w-6 animate-spin text-muted-foreground" />
      </div>
    );
  }

  return (
    <div className="space-y-4">
      <Card>
        <CardHeader>
          <div className="flex items-center justify-between">
            <div>
              <CardTitle className="flex items-center gap-2 text-base">
                <Globe className="h-4 w-4" />
                {t('title')}
              </CardTitle>
              <CardDescription>{t('description')}</CardDescription>
            </div>
            <Badge variant={status?.running ? 'default' : 'secondary'}>
              {status?.running ? t('statusRunning') : t('statusStopped')}
            </Badge>
          </div>
        </CardHeader>
        <CardContent className="space-y-4">
          <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
            <div>
              <label className="text-sm font-medium">{t('serverAddr')}</label>
              <Input
                value={form.serverAddr}
                onChange={(e) => update('serverAddr', e.target.value)}
                placeholder="frp.example.com"
              />
            </div>
            <div>
              <label className="text-sm font-medium">{t('serverPort')}</label>
              <Input
                type="number"
                value={form.serverPort}
                onChange={(e) => update('serverPort', Number(e.target.value) || 7000)}
              />
            </div>
            <div>
              <label className="text-sm font-medium">{t('token')}</label>
              <Input
                type="password"
                value={form.token}
                onChange={(e) => update('token', e.target.value)}
                placeholder={t('tokenPlaceholder')}
              />
            </div>
            <div>
              <label className="text-sm font-medium">{t('frpcPath')}</label>
              <Input
                value={form.frpcPath}
                onChange={(e) => update('frpcPath', e.target.value)}
                placeholder="frpc"
              />
            </div>
            <div>
              <label className="text-sm font-medium">{t('localPort')}</label>
              <Input
                type="number"
                value={form.localPort}
                onChange={(e) => update('localPort', Number(e.target.value) || 5000)}
              />
            </div>
            <div>
              <label className="text-sm font-medium">{t('remotePort')}</label>
              <Input
                type="number"
                value={form.remotePort}
                onChange={(e) => update('remotePort', Number(e.target.value) || 5000)}
              />
            </div>
          </div>

          {status?.configPath && (
            <p className="text-xs text-muted-foreground">
              {t('configPath')}: <code>{status.configPath}</code>
            </p>
          )}

          {(error || status?.lastError) && (
            <div className="flex items-start gap-2 text-sm text-destructive">
              <AlertCircle className="h-4 w-4 mt-0.5 shrink-0" />
              <span>{error ?? status?.lastError}</span>
            </div>
          )}

          <div className="flex items-center gap-2">
            <Button onClick={handleSave} disabled={saveConfig.isPending}>
              {saveConfig.isPending ? (
                <Loader2 className="h-4 w-4 mr-1 animate-spin" />
              ) : (
                <Save className="h-4 w-4 mr-1" />
              )}
              {t('save')}
            </Button>
            {saved && <span className="text-sm text-green-600">{t('saved')}</span>}

            <div className="flex-1" />

            {status?.running ? (
              <Button variant="outline" onClick={handleStop} disabled={stop.isPending}>
                {stop.isPending ? (
                  <Loader2 className="h-4 w-4 mr-1 animate-spin" />
                ) : (
                  <Square className="h-4 w-4 mr-1" />
                )}
                {t('stop')}
              </Button>
            ) : (
              <Button onClick={handleStart} disabled={start.isPending || !status?.configured}>
                {start.isPending ? (
                  <Loader2 className="h-4 w-4 mr-1 animate-spin" />
                ) : (
                  <Play className="h-4 w-4 mr-1" />
                )}
                {t('start')}
              </Button>
            )}
          </div>

          <p className="text-xs text-muted-foreground">{t('prerequisite')}</p>
        </CardContent>
      </Card>
    </div>
  );
}
