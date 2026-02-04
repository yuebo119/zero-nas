'use client';

// 网络列表组件

import { useState } from 'react';
import { Plus, Trash2, Network, Loader2 } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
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
import { useNetworks, useRemoveNetwork } from '@/hooks/useDocker';
import { toast } from 'sonner';
import { CreateNetworkDialog } from './CreateNetworkDialog';
import type { DockerNetwork } from '@/types/docker';

// 获取驱动类型徽章
function getDriverBadge(driver: string) {
  switch (driver) {
    case 'bridge':
      return <Badge className="bg-blue-500">bridge</Badge>;
    case 'host':
      return <Badge className="bg-green-500">host</Badge>;
    case 'overlay':
      return <Badge className="bg-purple-500">overlay</Badge>;
    case 'macvlan':
      return <Badge className="bg-orange-500">macvlan</Badge>;
    case 'none':
      return <Badge variant="secondary">none</Badge>;
    default:
      return <Badge variant="outline">{driver}</Badge>;
  }
}

// 格式化日期
function formatDate(dateString: string): string {
  const date = new Date(dateString);
  return date.toLocaleString('zh-CN', {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
  });
}

export function NetworkList() {
  const { data: networks, isLoading, refetch } = useNetworks();
  const removeNetwork = useRemoveNetwork();
  const [createDialogOpen, setCreateDialogOpen] = useState(false);
  const [deleteDialog, setDeleteDialog] = useState<{ open: boolean; id: string; name: string }>({
    open: false,
    id: '',
    name: '',
  });

  const handleDelete = async () => {
    try {
      const result = await removeNetwork.mutateAsync(deleteDialog.id);
      if (result.success) {
        toast.success('网络已删除');
        refetch();
      } else {
        toast.error('删除失败', { description: result.message });
      }
    } catch (error) {
      toast.error('删除失败');
    }
    setDeleteDialog({ open: false, id: '', name: '' });
  };

  if (isLoading) {
    return (
      <div className="space-y-4">
        {[1, 2, 3].map((i) => (
          <div key={i} className="h-16 bg-muted animate-pulse rounded-lg" />
        ))}
      </div>
    );
  }

  return (
    <>
      <div className="flex items-center justify-between mb-4">
        <h3 className="text-lg font-medium">Docker 网络</h3>
        <Button onClick={() => setCreateDialogOpen(true)}>
          <Plus className="h-4 w-4 mr-2" />
          创建网络
        </Button>
      </div>

      {!networks || networks.length === 0 ? (
        <div className="text-center py-12 text-muted-foreground">
          <Network className="h-12 w-12 mx-auto mb-4 opacity-50" />
          暂无网络
        </div>
      ) : (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>名称</TableHead>
              <TableHead>驱动</TableHead>
              <TableHead>作用域</TableHead>
              <TableHead>容器数</TableHead>
              <TableHead>创建时间</TableHead>
              <TableHead className="text-right">操作</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {networks.map((network) => (
              <TableRow key={network.id}>
                <TableCell>
                  <div>
                    <div className="font-medium">{network.name}</div>
                    <div className="text-xs text-muted-foreground">{network.id.slice(0, 12)}</div>
                  </div>
                </TableCell>
                <TableCell>{getDriverBadge(network.driver)}</TableCell>
                <TableCell>
                  <Badge variant="outline">{network.scope}</Badge>
                </TableCell>
                <TableCell>
                  <Badge variant={network.containerCount > 0 ? 'default' : 'secondary'}>
                    {network.containerCount}
                  </Badge>
                </TableCell>
                <TableCell className="text-sm text-muted-foreground">
                  {formatDate(network.created)}
                </TableCell>
                <TableCell className="text-right">
                  <Button
                    variant="ghost"
                    size="icon"
                    onClick={() =>
                      setDeleteDialog({ open: true, id: network.id, name: network.name })
                    }
                    title="删除"
                    className="text-destructive hover:text-destructive"
                    disabled={network.containerCount > 0 || ['bridge', 'host', 'none'].includes(network.name)}
                  >
                    <Trash2 className="h-4 w-4" />
                  </Button>
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}

      <CreateNetworkDialog
        open={createDialogOpen}
        onOpenChange={setCreateDialogOpen}
        onSuccess={() => refetch()}
      />

      <AlertDialog
        open={deleteDialog.open}
        onOpenChange={(open) => setDeleteDialog({ ...deleteDialog, open })}
      >
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>确认删除网络</AlertDialogTitle>
            <AlertDialogDescription>
              确定要删除网络 &ldquo;{deleteDialog.name}&rdquo; 吗？此操作不可撤销。
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>取消</AlertDialogCancel>
            <AlertDialogAction
              onClick={handleDelete}
              className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
              disabled={removeNetwork.isPending}
            >
              {removeNetwork.isPending && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
              删除
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </>
  );
}
