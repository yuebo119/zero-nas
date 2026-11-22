'use client';

// 卷详情对话框：展示挂载点、选项、标签、被哪些容器使用等 inspect 级信息

import { useTranslations, useLocale } from 'next-intl';
import { formatDateByLocale, formatDateTimeByLocale } from '@/lib/i18n-utils';
import { Loader2, HardDrive } from 'lucide-react';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Badge } from '@/components/ui/badge';
import { Separator } from '@/components/ui/separator';
import { useVolumeDetail } from '@/hooks/useDocker';

interface VolumeDetailDialogProps {
  volumeName: string | null;
  open: boolean;
  onOpenChange: (open: boolean) => void;
}

function Row({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div className="grid grid-cols-3 gap-2 py-1.5">
      <span className="text-sm text-muted-foreground">{label}</span>
      <div className="col-span-2 text-sm break-all">{children}</div>
    </div>
  );
}

export function VolumeDetailDialog({ volumeName, open, onOpenChange }: VolumeDetailDialogProps) {
  const t = useTranslations('docker');
  const locale = useLocale();
  const { data, isLoading, error } = useVolumeDetail(open && volumeName ? volumeName : '');

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-[600px] max-h-[80vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <HardDrive className="h-5 w-5" />
            {t('volume.detailTitle')}
          </DialogTitle>
          <DialogDescription>{data?.name ?? volumeName}</DialogDescription>
        </DialogHeader>

        {isLoading ? (
          <div className="flex items-center justify-center py-12">
            <Loader2 className="h-8 w-8 animate-spin text-muted-foreground" />
          </div>
        ) : error ? (
          <p className="py-12 text-center text-sm text-destructive">{t('volume.detailFailed')}</p>
        ) : data ? (
          <div className="space-y-1 py-2">
            <Row label={t('volume.name')}><span className="font-medium">{data.name}</span></Row>
            <Row label={t('volume.driver')}>{data.driver || 'local'}</Row>
            <Row label={t('volume.mountpoint')}><span className="font-mono text-xs">{data.mountpoint || '-'}</span></Row>
            <Row label={t('network.scope')}><Badge variant="outline">{data.scope || 'local'}</Badge></Row>
            <Row label={t('volume.createdAt')}>{formatDateTimeByLocale(data.created, locale)}</Row>

            <Separator className="my-2" />
            <p className="text-sm font-medium">
              {t('volume.usedBy')}（{data.usedByContainers?.length ?? 0}）
            </p>
            {!data.usedByContainers || data.usedByContainers.length === 0 ? (
              <p className="py-2 text-sm text-muted-foreground">{t('volume.notInUse')}</p>
            ) : (
              <div className="flex flex-wrap gap-1 py-1">
                {data.usedByContainers.map((c) => (
                  <Badge key={c} variant="outline" className="font-mono text-xs">{c.slice(0, 12)}</Badge>
                ))}
              </div>
            )}

            <Separator className="my-2" />
            <p className="text-sm font-medium">{t('volume.options')}</p>
            <div className="py-1">
              {data.options && Object.keys(data.options).length > 0 ? (
                <div className="flex flex-wrap gap-1">
                  {Object.entries(data.options).map(([k, v]) => (
                    <Badge key={k} variant="outline" className="font-mono text-xs">{k}={v}</Badge>
                  ))}
                </div>
              ) : (
                <span className="text-muted-foreground">-</span>
              )}
            </div>

            <Separator className="my-2" />
            <p className="text-sm font-medium">{t('network.labels')}</p>
            <div className="py-1">
              {data.labels && Object.keys(data.labels).length > 0 ? (
                <div className="flex flex-wrap gap-1">
                  {Object.entries(data.labels).map(([k, v]) => (
                    <Badge key={k} variant="outline" className="font-mono text-xs">{k}={v}</Badge>
                  ))}
                </div>
              ) : (
                <span className="text-muted-foreground">-</span>
              )}
            </div>
          </div>
        ) : null}
      </DialogContent>
    </Dialog>
  );
}
