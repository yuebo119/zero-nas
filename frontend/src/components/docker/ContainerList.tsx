'use client';

// 容器列表组件

import { useState, useMemo, useEffect } from 'react';
import { Play, Square, RotateCcw, Trash2, Terminal, ChevronDown, ChevronRight, Search, Filter, Loader2 } from 'lucide-react';
import { useTranslations } from 'next-intl';
import { Button } from '@/components/ui/button';
import { formatStorageSize } from '@/lib/utils';
import { Badge } from '@/components/ui/badge';
import { Progress } from '@/components/ui/progress';
import { Input } from '@/components/ui/input';
import { Checkbox } from '@/components/ui/checkbox';
import {
  Table, TableBody, TableCell, TableHead, TableHeader, TableRow,
} from '@/components/ui/table';
import {
  AlertDialog, AlertDialogAction, AlertDialogCancel, AlertDialogContent,
  AlertDialogDescription, AlertDialogFooter, AlertDialogHeader, AlertDialogTitle,
} from '@/components/ui/alert-dialog';
import {
  Select, SelectContent, SelectItem, SelectTrigger, SelectValue,
} from '@/components/ui/select';
import { Pagination } from '@/components/common';
import { ContainerDetailPanel } from './ContainerDetailPanel';
import { useBatchContainerOperation } from '@/hooks/useDocker';
import { toast } from 'sonner';
import type { Container } from '@/types/docker';

// Docker 数据源（守护进程）本身不支持分页，列表为全量拉取后的客户端分页
const PAGE_SIZE = 20;

interface ContainerListProps {
  containers: Container[];
  isLoading: boolean;
  onStart: (id: string) => void;
  onStop: (id: string) => void;
  onRestart: (id: string) => void;
  onRemove: (id: string, force: boolean) => void;
  onViewLogs: (id: string) => void;
}

// 格式化字节大小


export function ContainerList({
  containers, isLoading, onStart, onStop, onRestart, onRemove, onViewLogs,
}: ContainerListProps) {
  const t = useTranslations('docker');
  const [deleteDialog, setDeleteDialog] = useState<{ open: boolean; id: string; name: string }>({
    open: false, id: '', name: '',
  });
  const [expandedContainers, setExpandedContainers] = useState<Set<string>>(new Set());
  const [searchTerm, setSearchTerm] = useState('');
  const [statusFilter, setStatusFilter] = useState<string>('all');
  const [selectedContainers, setSelectedContainers] = useState<Set<string>>(new Set());
  const batchOperation = useBatchContainerOperation();

  // 获取状态徽章样式
  function getStatusBadge(state: string) {
    switch (state) {
      case 'running':
        return <Badge className="bg-green-500">{t('container.statusRunning')}</Badge>;
      case 'paused':
        return <Badge className="bg-yellow-500">{t('container.statusPaused')}</Badge>;
      case 'exited':
      case 'created':
        return <Badge variant="secondary">{t('container.statusStopped')}</Badge>;
      default:
        return <Badge variant="outline">{state}</Badge>;
    }
  }

  // 筛选容器
  const filteredContainers = useMemo(() => {
    return containers.filter(container => {
      const matchesSearch = searchTerm === '' ||
        container.name.toLowerCase().includes(searchTerm.toLowerCase()) ||
        container.image.toLowerCase().includes(searchTerm.toLowerCase()) ||
        container.id.toLowerCase().includes(searchTerm.toLowerCase());
      const matchesStatus = statusFilter === 'all' || container.state === statusFilter;
      return matchesSearch && matchesStatus;
    });
  }, [containers, searchTerm, statusFilter]);

  // 客户端分页：先筛选后分页，筛选条件变化时回到第一页
  const [page, setPage] = useState(1);
  useEffect(() => {
    setPage(1);
  }, [searchTerm, statusFilter]);

  const totalPages = Math.ceil(filteredContainers.length / PAGE_SIZE);
  const pagedContainers = useMemo(() => {
    const start = (page - 1) * PAGE_SIZE;
    return filteredContainers.slice(start, start + PAGE_SIZE);
  }, [filteredContainers, page]);

  const toggleExpanded = (containerId: string) => {
    setExpandedContainers(prev => {
      const next = new Set(prev);
      if (next.has(containerId)) { next.delete(containerId); } else { next.add(containerId); }
      return next;
    });
  };

  const toggleSelectContainer = (containerId: string) => {
    setSelectedContainers(prev => {
      const next = new Set(prev);
      if (next.has(containerId)) { next.delete(containerId); } else { next.add(containerId); }
      return next;
    });
  };

  const toggleSelectAll = () => {
    if (selectedContainers.size === filteredContainers.length) {
      setSelectedContainers(new Set());
    } else {
      setSelectedContainers(new Set(filteredContainers.map(c => c.id)));
    }
  };

  const handleBatchOperation = async (operation: 'start' | 'stop' | 'restart' | 'remove') => {
    if (selectedContainers.size === 0) return;
    try {
      const result = await batchOperation.mutateAsync({
        containerIds: Array.from(selectedContainers),
        operation,
      });
      if (result.success) {
        const opKey = operation === 'start' ? 'batchStart' : operation === 'stop' ? 'batchStop' : operation === 'restart' ? 'batchRestart' : 'batchRemove';
        toast.success(t('container.batchSuccess', { operation: t(`container.${opKey}`) }), {
          description: t('container.batchResult', { success: String(result.successCount), failed: String(result.failedCount) }),
        });
        setSelectedContainers(new Set());
      } else {
        toast.error(t('container.batchFailed'), { description: result.results.filter(r => !r.success).map(r => r.message).join(', ') });
      }
    } catch {
      toast.error(t('container.batchFailed'));
    }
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

  if (containers.length === 0) {
    return <div className="text-center py-12 text-muted-foreground">{t('container.noContainers')}</div>;
  }

  return (
    <>
      {/* 搜索和筛选工具栏 */}
      <div className="flex flex-col sm:flex-row items-start sm:items-center gap-4 mb-4">
        <div className="relative flex-1 w-full sm:max-w-xs">
          <Search className="absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
          <Input placeholder={t('container.searchPlaceholder')} value={searchTerm} onChange={(e) => setSearchTerm(e.target.value)} className="pl-10" />
        </div>
        <Select value={statusFilter} onValueChange={setStatusFilter}>
          <SelectTrigger className="w-full sm:w-[140px]">
            <Filter className="h-4 w-4 mr-2" />
            <SelectValue placeholder={t('container.statusFilter')} />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value="all">{t('container.allStatus')}</SelectItem>
            <SelectItem value="running">{t('container.statusRunning')}</SelectItem>
            <SelectItem value="paused">{t('container.statusPaused')}</SelectItem>
            <SelectItem value="exited">{t('container.statusStopped')}</SelectItem>
            <SelectItem value="created">{t('container.statusCreated')}</SelectItem>
          </SelectContent>
        </Select>
        
        {/* 批量操作工具栏 */}
        {selectedContainers.size > 0 && (
          <div className="flex items-center gap-2 ml-auto">
            <span className="text-sm text-muted-foreground">
              {t('container.selected', { count: selectedContainers.size })}
            </span>
            <Button variant="outline" size="sm" onClick={() => handleBatchOperation('start')} disabled={batchOperation.isPending}>
              <Play className="h-4 w-4 mr-1" />{t('container.batchStart')}
            </Button>
            <Button variant="outline" size="sm" onClick={() => handleBatchOperation('stop')} disabled={batchOperation.isPending}>
              <Square className="h-4 w-4 mr-1" />{t('container.batchStop')}
            </Button>
            <Button variant="outline" size="sm" onClick={() => handleBatchOperation('restart')} disabled={batchOperation.isPending}>
              <RotateCcw className="h-4 w-4 mr-1" />{t('container.batchRestart')}
            </Button>
            <Button variant="outline" size="sm" onClick={() => handleBatchOperation('remove')} disabled={batchOperation.isPending} className="text-destructive hover:text-destructive">
              <Trash2 className="h-4 w-4 mr-1" />{t('container.batchRemove')}
            </Button>
            {batchOperation.isPending && <Loader2 className="h-4 w-4 animate-spin" />}
          </div>
        )}
      </div>

      {filteredContainers.length === 0 ? (
        <div className="text-center py-12 text-muted-foreground">{t('container.noMatch')}</div>
      ) : (
        <Table>
        <TableHeader>
          <TableRow>
            <TableHead className="w-[40px]">
              <Checkbox checked={selectedContainers.size === filteredContainers.length && filteredContainers.length > 0} onCheckedChange={toggleSelectAll} />
            </TableHead>
            <TableHead>{t('container.name')}</TableHead>
            <TableHead>{t('container.image')}</TableHead>
            <TableHead>{t('container.status')}</TableHead>
            <TableHead>{t('container.ports')}</TableHead>
            <TableHead>{t('container.cpuMemory')}</TableHead>
            <TableHead className="text-right">{t('container.operations')}</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {pagedContainers.map((container) => {
            const isExpanded = expandedContainers.has(container.id);
            const isSelected = selectedContainers.has(container.id);
            return (
              <>
                <TableRow key={container.id} className={`cursor-pointer hover:bg-muted/50 ${isSelected ? 'bg-primary/5' : ''}`} onClick={() => toggleExpanded(container.id)}>
                  <TableCell onClick={(e) => e.stopPropagation()}>
                    <Checkbox checked={isSelected} onCheckedChange={() => toggleSelectContainer(container.id)} />
                  </TableCell>
                  <TableCell>
                    <div className="flex items-center gap-2">
                      <Button
                        variant="ghost"
                        size="icon"
                        className="h-6 w-6"
                        aria-label={t('expand')}
                        aria-expanded={isExpanded}
                        onClick={(e) => { e.stopPropagation(); toggleExpanded(container.id); }}
                      >
                        {isExpanded ? <ChevronDown className="h-4 w-4" /> : <ChevronRight className="h-4 w-4" />}
                      </Button>
                      <div>
                        <div className="font-medium">{container.name}</div>
                        <div className="text-xs text-muted-foreground">{container.id}</div>
                      </div>
                    </div>
                  </TableCell>
                  <TableCell><div className="text-sm">{container.image}</div></TableCell>
                  <TableCell>{getStatusBadge(container.state)}</TableCell>
                  <TableCell>
                    <div className="text-sm">
                      {container.ports.length > 0 ? (
                        container.ports.map((port, idx) => (
                          <div key={idx}>{port.publicPort ? `${port.publicPort}:` : ''}{port.privatePort}/{port.type}</div>
                        ))
                      ) : (
                        <span className="text-muted-foreground">-</span>
                      )}
                    </div>
                  </TableCell>
                  <TableCell>
                    {container.resourceUsage ? (
                      <div className="space-y-1 min-w-[120px]">
                        <div className="flex items-center gap-2">
                          <span className="text-xs w-8">CPU</span>
                          <Progress value={container.resourceUsage.cpuPercent} className="h-2" />
                          <span className="text-xs w-12">{container.resourceUsage.cpuPercent.toFixed(1)}%</span>
                        </div>
                        <div className="flex items-center gap-2">
                          <span className="text-xs w-8">MEM</span>
                          <Progress value={container.resourceUsage.memoryPercent} className="h-2" />
                          <span className="text-xs w-12">{formatStorageSize(container.resourceUsage.memoryUsage)}</span>
                        </div>
                      </div>
                    ) : (
                      <span className="text-muted-foreground">-</span>
                    )}
                  </TableCell>
                  <TableCell className="text-right">
                    <div className="flex items-center justify-end gap-1" onClick={(e) => e.stopPropagation()}>
                      {container.state === 'running' ? (
                        <Button variant="ghost" size="icon" onClick={() => onStop(container.id)} title={t('actions.stop')}><Square className="h-4 w-4" /></Button>
                      ) : (
                        <Button variant="ghost" size="icon" onClick={() => onStart(container.id)} title={t('actions.start')}><Play className="h-4 w-4" /></Button>
                      )}
                      <Button variant="ghost" size="icon" onClick={() => onRestart(container.id)} title={t('actions.restart')}><RotateCcw className="h-4 w-4" /></Button>
                      <Button variant="ghost" size="icon" onClick={() => onViewLogs(container.id)} title="Logs"><Terminal className="h-4 w-4" /></Button>
                      <Button variant="ghost" size="icon" onClick={() => setDeleteDialog({ open: true, id: container.id, name: container.name })} title={t('actions.delete')} className="text-destructive hover:text-destructive"><Trash2 className="h-4 w-4" /></Button>
                    </div>
                  </TableCell>
                </TableRow>
                {isExpanded && (
                  <TableRow key={`${container.id}-detail`}>
                    <TableCell colSpan={7} className="p-0">
                      <div className="p-4 bg-muted/20">
                        <ContainerDetailPanel containerId={container.id} isExpanded={true} onToggle={() => toggleExpanded(container.id)} />
                      </div>
                    </TableCell>
                  </TableRow>
                )}
              </>
            );
          })}
        </TableBody>
        </Table>
      )}

      {/* 分页 */}
      {totalPages > 1 && (
        <Pagination
          page={page}
          totalPages={totalPages}
          total={filteredContainers.length}
          onPageChange={setPage}
        />
      )}

      <AlertDialog open={deleteDialog.open} onOpenChange={(open) => setDeleteDialog({ ...deleteDialog, open })}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>{t('container.confirmDelete')}</AlertDialogTitle>
            <AlertDialogDescription>{t('container.confirmDeleteDesc', { name: deleteDialog.name })}</AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>{t('actions.cancel')}</AlertDialogCancel>
            <AlertDialogAction onClick={() => { onRemove(deleteDialog.id, true); setDeleteDialog({ open: false, id: '', name: '' }); }} className="bg-destructive text-destructive-foreground hover:bg-destructive/90">{t('actions.delete')}</AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </>
  );
}