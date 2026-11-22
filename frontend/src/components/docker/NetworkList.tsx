'use client';

// 网络列表组件

import { useState } from 'react';
import { Plus, Trash2, Network, Loader2, Info } from 'lucide-react';
import { useTranslations, useLocale } from 'next-intl';
import { formatDateByLocale, formatDateTimeByLocale } from '@/lib/i18n-utils';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table';
import {
  AlertDialog, AlertDialogAction, AlertDialogCancel, AlertDialogContent,
  AlertDialogDescription, AlertDialogFooter, AlertDialogHeader, AlertDialogTitle,
} from '@/components/ui/alert-dialog';
import { useNetworks, useRemoveNetwork } from '@/hooks/useDocker';
import { toast } from 'sonner';
import { CreateNetworkDialog } from './CreateNetworkDialog';
import { NetworkDetailDialog } from './NetworkDetailDialog';
import { Pagination } from '@/components/common';
import type { DockerNetwork } from '@/types/docker';

// Docker 数据源（守护进程）本身不支持分页，列表为全量拉取后的客户端分页
const PAGE_SIZE = 20;

// 获取驱动类型徽章
function getDriverBadge(driver: string) {
  switch (driver) {
    case 'bridge': return <Badge className="bg-blue-500">bridge</Badge>;
    case 'host': return <Badge className="bg-green-500">host</Badge>;
    case 'overlay': return <Badge className="bg-purple-500">overlay</Badge>;
    case 'macvlan': return <Badge className="bg-orange-500">macvlan</Badge>;
    case 'none': return <Badge variant="secondary">none</Badge>;
    default: return <Badge variant="outline">{driver}</Badge>;
  }
}

// 格式化日期
function formatDate(dateString: string, locale: string): string {
  const date = new Date(dateString);
  return formatDateTimeByLocale(date, locale);
}

export function NetworkList() {
  const t = useTranslations('docker');
  const locale = useLocale();
  const { data: networks, isLoading, refetch } = useNetworks();
  const removeNetwork = useRemoveNetwork();
  const [createDialogOpen, setCreateDialogOpen] = useState(false);
  const [detailId, setDetailId] = useState<string | null>(null);
  const [deleteDialog, setDeleteDialog] = useState<{ open: boolean; id: string; name: string }>({ open: false, id: '', name: '' });
  const [page, setPage] = useState(1);

  const handleDelete = async () => {
    try {
      const result = await removeNetwork.mutateAsync(deleteDialog.id);
      if (result.success) { toast.success(t('network.deleted')); refetch(); }
      else { toast.error(t('network.deleteFailed'), { description: result.message }); }
    } catch { toast.error(t('network.deleteFailed')); }
    setDeleteDialog({ open: false, id: '', name: '' });
  };

  if (isLoading) {
    return (<div className="space-y-4">{[1, 2, 3].map((i) => (<div key={i} className="h-16 bg-muted animate-pulse rounded-lg" />))}</div>);
  }

  const networkList = networks ?? [];
  const totalPages = Math.ceil(networkList.length / PAGE_SIZE);
  const pagedNetworks = networkList.slice((page - 1) * PAGE_SIZE, page * PAGE_SIZE);

  return (
    <>
      <div className="flex items-center justify-between mb-4">
        <h3 className="text-lg font-medium">{t('network.title')}</h3>
        <Button onClick={() => setCreateDialogOpen(true)}><Plus className="h-4 w-4 mr-2" />{t('actions.createNetwork')}</Button>
      </div>
      {!networks || networks.length === 0 ? (
        <div className="text-center py-12 text-muted-foreground"><Network className="h-12 w-12 mx-auto mb-4 opacity-50" />{t('network.noNetworks')}</div>
      ) : (
        <Table>
          <TableHeader><TableRow>
            <TableHead>{t('network.name')}</TableHead><TableHead>{t('network.driver')}</TableHead>
            <TableHead>{t('network.scope')}</TableHead><TableHead>{t('network.containerCount')}</TableHead>
            <TableHead>{t('network.createdAt')}</TableHead><TableHead className="text-right">{t('network.operations')}</TableHead>
          </TableRow></TableHeader>
          <TableBody>
            {pagedNetworks.map((network) => (
              <TableRow key={network.id}>
                <TableCell><div><div className="font-medium">{network.name}</div><div className="text-xs text-muted-foreground">{network.id.slice(0, 12)}</div></div></TableCell>
                <TableCell>{getDriverBadge(network.driver)}</TableCell>
                <TableCell><Badge variant="outline">{network.scope}</Badge></TableCell>
                <TableCell><Badge variant={network.containerCount > 0 ? 'default' : 'secondary'}>{network.containerCount}</Badge></TableCell>
                <TableCell className="text-sm text-muted-foreground">{formatDate(network.created, locale)}</TableCell>
                <TableCell className="text-right">
                  <div className="flex items-center justify-end gap-1">
                    <Button variant="ghost" size="icon" onClick={() => setDetailId(network.id)} title={t('actions.detail')}>
                      <Info className="h-4 w-4" />
                    </Button>
                    <Button variant="ghost" size="icon" onClick={() => setDeleteDialog({ open: true, id: network.id, name: network.name })} title={t('actions.delete')} className="text-destructive hover:text-destructive" disabled={network.containerCount > 0 || ['bridge', 'host', 'none'].includes(network.name)}>
                      <Trash2 className="h-4 w-4" />
                    </Button>
                  </div>
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}
      {totalPages > 1 && (
        <Pagination
          page={page}
          totalPages={totalPages}
          total={networkList.length}
          onPageChange={setPage}
        />
      )}
      <CreateNetworkDialog open={createDialogOpen} onOpenChange={setCreateDialogOpen} onSuccess={() => refetch()} />
      <NetworkDetailDialog networkId={detailId} open={detailId !== null} onOpenChange={(open) => { if (!open) setDetailId(null); }} />
      <AlertDialog open={deleteDialog.open} onOpenChange={(open) => setDeleteDialog({ ...deleteDialog, open })}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>{t('network.confirmDelete')}</AlertDialogTitle>
            <AlertDialogDescription>{t('network.confirmDeleteDesc', { name: deleteDialog.name })}</AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>{t('actions.cancel')}</AlertDialogCancel>
            <AlertDialogAction onClick={handleDelete} className="bg-destructive text-destructive-foreground hover:bg-destructive/90" disabled={removeNetwork.isPending}>
              {removeNetwork.isPending && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}{t('actions.delete')}
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </>
  );
}