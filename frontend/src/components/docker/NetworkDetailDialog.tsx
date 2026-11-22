'use client';

// 网络详情对话框：展示 IPAM、接入容器、标签等 inspect 级信息

import { useTranslations, useLocale } from 'next-intl';
import { formatDateByLocale, formatDateTimeByLocale } from '@/lib/i18n-utils';
import { Loader2, Network as NetworkIcon } from 'lucide-react';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Badge } from '@/components/ui/badge';
import { Separator } from '@/components/ui/separator';
import { useNetworkDetail } from '@/hooks/useDocker';

interface NetworkDetailDialogProps {
  networkId: string | null;
  open: boolean;
  onOpenChange: (open: boolean) => void;
}

/** 标签渲染：无标签时显示占位 */
function Labels({ labels }: { labels: Record<string, string> }) {
  const entries = Object.entries(labels);
  if (entries.length === 0) return <span className="text-muted-foreground">-</span>;
  return (
    <div className="flex flex-wrap gap-1">
      {entries.map(([k, v]) => (
        <Badge key={k} variant="outline" className="font-mono text-xs">
          {k}={v}
        </Badge>
      ))}
    </div>
  );
}

function Row({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div className="grid grid-cols-3 gap-2 py-1.5">
      <span className="text-sm text-muted-foreground">{label}</span>
      <div className="col-span-2 text-sm break-all">{children}</div>
    </div>
  );
}

export function NetworkDetailDialog({ networkId, open, onOpenChange }: NetworkDetailDialogProps) {
  const t = useTranslations('docker');
  const locale = useLocale();
  const { data, isLoading, error } = useNetworkDetail(open && networkId ? networkId : '');

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-[600px] max-h-[80vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <NetworkIcon className="h-5 w-5" />
            {t('network.detailTitle')}
          </DialogTitle>
          <DialogDescription>{data?.name ?? networkId}</DialogDescription>
        </DialogHeader>

        {isLoading ? (
          <div className="flex items-center justify-center py-12">
            <Loader2 className="h-8 w-8 animate-spin text-muted-foreground" />
          </div>
        ) : error ? (
          <p className="py-12 text-center text-sm text-destructive">{t('network.detailFailed')}</p>
        ) : data ? (
          <div className="space-y-1 py-2">
            <Row label={t('network.name')}><span className="font-medium">{data.name}</span></Row>
            <Row label="ID"><span className="font-mono text-xs">{data.id}</span></Row>
            <Row label={t('network.driver')}>{getDriverLabel(data.driver)}</Row>
            <Row label={t('network.scope')}><Badge variant="outline">{data.scope}</Badge></Row>
            <Row label={t('network.internal')}>{data.internal ? t('common.yes') : t('common.no')}</Row>
            <Row label={t('network.attachable')}>{data.attachable ? t('common.yes') : t('common.no')}</Row>
            <Row label={t('network.createdAt')}>{formatDateTimeByLocale(data.created, locale)}</Row>

            <Separator className="my-2" />
            <p className="text-sm font-medium">{t('network.ipam')}</p>
            <Row label={t('network.ipamDriver')}>{data.ipam?.driver || '-'}</Row>
            <Row label={t('network.subnets')}>
              {data.ipam?.config?.length ? (
                <div className="space-y-1">
                  {data.ipam.config.map((c, i) => (
                    <div key={i} className="font-mono text-xs">
                      {c.subnet || '-'}
                      {c.gateway ? ` · ${t('network.gateway')} ${c.gateway}` : ''}
                    </div>
                  ))}
                </div>
              ) : (
                <span className="text-muted-foreground">-</span>
              )}
            </Row>

            <Separator className="my-2" />
            <p className="text-sm font-medium">
              {t('network.connectedContainers')}（{Object.keys(data.containers ?? {}).length}）
            </p>
            {Object.keys(data.containers ?? {}).length === 0 ? (
              <p className="py-2 text-sm text-muted-foreground">{t('network.noContainers')}</p>
            ) : (
              <div className="space-y-2">
                {Object.entries(data.containers).map(([id, endpoint]) => (
                  <div key={id} className="rounded-md border p-2 text-xs space-y-0.5">
                    <div className="font-medium">{endpoint.name || id.slice(0, 12)}</div>
                    <div className="text-muted-foreground font-mono">
                      IPv4: {endpoint.ipv4Address || '-'} · IPv6: {endpoint.ipv6Address || '-'}
                    </div>
                    <div className="text-muted-foreground font-mono">MAC: {endpoint.macAddress || '-'}</div>
                  </div>
                ))}
              </div>
            )}

            <Separator className="my-2" />
            <p className="text-sm font-medium">{t('network.labels')}</p>
            <div className="py-1"><Labels labels={data.labels ?? {}} /></div>
          </div>
        ) : null}
      </DialogContent>
    </Dialog>
  );
}

function getDriverLabel(driver: string): string {
  return driver;
}
