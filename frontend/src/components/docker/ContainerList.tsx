'use client';

// 容器列表组件

import { useState, useMemo } from 'react';
import { Play, Square, RotateCcw, Trash2, Terminal, ChevronDown, ChevronRight, Search, Filter, Loader2 } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Progress } from '@/components/ui/progress';
import { Input } from '@/components/ui/input';
import { Checkbox } from '@/components/ui/checkbox';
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
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { ContainerDetailPanel } from './ContainerDetailPanel';
import { useBatchContainerOperation } from '@/hooks/useDocker';
import { toast } from 'sonner';
import type { Container } from '@/types/docker';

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
function formatBytes(bytes: number): string {
  if (bytes === 0) return '0 B';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return `${parseFloat((bytes / Math.pow(k, i)).toFixed(1))} ${sizes[i]}`;
}

// 获取状态徽章样式
function getStatusBadge(state: string) {
  switch (state) {
    case 'running':
      return <Badge className="bg-green-500">运行中</Badge>;
    case 'paused':
      return <Badge className="bg-yellow-500">已暂停</Badge>;
    case 'exited':
    case 'created':
      return <Badge variant="secondary">已停止</Badge>;
    default:
      return <Badge variant="outline">{state}</Badge>;
  }
}

export function ContainerList({
  containers,
  isLoading,
  onStart,
  onStop,
  onRestart,
  onRemove,
  onViewLogs,
}: ContainerListProps) {
  const [deleteDialog, setDeleteDialog] = useState<{ open: boolean; id: string; name: string }>({
    open: false,
    id: '',
    name: '',
  });
  const [expandedContainers, setExpandedContainers] = useState<Set<string>>(new Set());
  const [searchTerm, setSearchTerm] = useState('');
  const [statusFilter, setStatusFilter] = useState<string>('all');
  const [selectedContainers, setSelectedContainers] = useState<Set<string>>(new Set());
  
  const batchOperation = useBatchContainerOperation();

  // 筛选容器
  const filteredContainers = useMemo(() => {
    return containers.filter(container => {
      // 搜索筛选
      const matchesSearch = searchTerm === '' || 
        container.name.toLowerCase().includes(searchTerm.toLowerCase()) ||
        container.image.toLowerCase().includes(searchTerm.toLowerCase()) ||
        container.id.toLowerCase().includes(searchTerm.toLowerCase());
      
      // 状态筛选
      const matchesStatus = statusFilter === 'all' || container.state === statusFilter;
      
      return matchesSearch && matchesStatus;
    });
  }, [containers, searchTerm, statusFilter]);

  const toggleExpanded = (containerId: string) => {
    setExpandedContainers(prev => {
      const next = new Set(prev);
      if (next.has(containerId)) {
        next.delete(containerId);
      } else {
        next.add(containerId);
      }
      return next;
    });
  };

  const toggleSelectContainer = (containerId: string) => {
    setSelectedContainers(prev => {
      const next = new Set(prev);
      if (next.has(containerId)) {
        next.delete(containerId);
      } else {
        next.add(containerId);
      }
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
        toast.success(`批量${operation === 'start' ? '启动' : operation === 'stop' ? '停止' : operation === 'restart' ? '重启' : '删除'}完成`, {
          description: `成功: ${result.successCount}, 失败: ${result.failedCount}`,
        });
        setSelectedContainers(new Set());
      } else {
        toast.error('批量操作失败', { description: result.results.filter(r => !r.success).map(r => r.message).join(', ') });
      }
    } catch (error) {
      toast.error('批量操作失败');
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
    return (
      <div className="text-center py-12 text-muted-foreground">
        暂无容器
      </div>
    );
  }

  return (
    <>
      {/* 搜索和筛选工具栏 */}
      <div className="flex flex-col sm:flex-row items-start sm:items-center gap-4 mb-4">
        <div className="relative flex-1 w-full sm:max-w-xs">
          <Search className="absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
          <Input
            placeholder="搜索容器名称、镜像..."
            value={searchTerm}
            onChange={(e) => setSearchTerm(e.target.value)}
            className="pl-10"
          />
        </div>
        <Select value={statusFilter} onValueChange={setStatusFilter}>
          <SelectTrigger className="w-full sm:w-[140px]">
            <Filter className="h-4 w-4 mr-2" />
            <SelectValue placeholder="状态筛选" />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value="all">全部状态</SelectItem>
            <SelectItem value="running">运行中</SelectItem>
            <SelectItem value="paused">已暂停</SelectItem>
            <SelectItem value="exited">已停止</SelectItem>
            <SelectItem value="created">已创建</SelectItem>
          </SelectContent>
        </Select>
        
        {/* 批量操作工具栏 */}
        {selectedContainers.size > 0 && (
          <div className="flex items-center gap-2 ml-auto">
            <span className="text-sm text-muted-foreground">
              已选择 {selectedContainers.size} 个
            </span>
            <Button
              variant="outline"
              size="sm"
              onClick={() => handleBatchOperation('start')}
              disabled={batchOperation.isPending}
            >
              <Play className="h-4 w-4 mr-1" />
              启动
            </Button>
            <Button
              variant="outline"
              size="sm"
              onClick={() => handleBatchOperation('stop')}
              disabled={batchOperation.isPending}
            >
              <Square className="h-4 w-4 mr-1" />
              停止
            </Button>
            <Button
              variant="outline"
              size="sm"
              onClick={() => handleBatchOperation('restart')}
              disabled={batchOperation.isPending}
            >
              <RotateCcw className="h-4 w-4 mr-1" />
              重启
            </Button>
            <Button
              variant="outline"
              size="sm"
              onClick={() => handleBatchOperation('remove')}
              disabled={batchOperation.isPending}
              className="text-destructive hover:text-destructive"
            >
              <Trash2 className="h-4 w-4 mr-1" />
              删除
            </Button>
            {batchOperation.isPending && <Loader2 className="h-4 w-4 animate-spin" />}
          </div>
        )}
      </div>

      {filteredContainers.length === 0 ? (
        <div className="text-center py-12 text-muted-foreground">
          没有匹配的容器
        </div>
      ) : (
        <Table>
        <TableHeader>
          <TableRow>
            <TableHead className="w-[40px]">
              <Checkbox
                checked={selectedContainers.size === filteredContainers.length && filteredContainers.length > 0}
                onCheckedChange={toggleSelectAll}
              />
            </TableHead>
            <TableHead>名称</TableHead>
            <TableHead>镜像</TableHead>
            <TableHead>状态</TableHead>
            <TableHead>端口</TableHead>
            <TableHead>CPU / 内存</TableHead>
            <TableHead className="text-right">操作</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {filteredContainers.map((container) => {
            const isExpanded = expandedContainers.has(container.id);
            const isSelected = selectedContainers.has(container.id);
            return (
              <>
                <TableRow 
                  key={container.id} 
                  className={`cursor-pointer hover:bg-muted/50 ${isSelected ? 'bg-primary/5' : ''}`}
                  onClick={() => toggleExpanded(container.id)}
                >
                  <TableCell onClick={(e) => e.stopPropagation()}>
                    <Checkbox
                      checked={isSelected}
                      onCheckedChange={() => toggleSelectContainer(container.id)}
                    />
                  </TableCell>
                  <TableCell>
                    <div className="flex items-center gap-2">
                      <Button
                        variant="ghost"
                        size="icon"
                        className="h-6 w-6"
                        onClick={(e) => {
                          e.stopPropagation();
                          toggleExpanded(container.id);
                        }}
                      >
                        {isExpanded ? (
                          <ChevronDown className="h-4 w-4" />
                        ) : (
                          <ChevronRight className="h-4 w-4" />
                        )}
                      </Button>
                      <div>
                        <div className="font-medium">{container.name}</div>
                        <div className="text-xs text-muted-foreground">{container.id}</div>
                      </div>
                    </div>
                  </TableCell>
                  <TableCell>
                    <div className="text-sm">{container.image}</div>
                  </TableCell>
                  <TableCell>{getStatusBadge(container.state)}</TableCell>
                  <TableCell>
                    <div className="text-sm">
                      {container.ports.length > 0 ? (
                        container.ports.map((port, idx) => (
                          <div key={idx}>
                            {port.publicPort ? `${port.publicPort}:` : ''}
                            {port.privatePort}/{port.type}
                          </div>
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
                          <span className="text-xs w-12">
                            {container.resourceUsage.cpuPercent.toFixed(1)}%
                          </span>
                        </div>
                        <div className="flex items-center gap-2">
                          <span className="text-xs w-8">内存</span>
                          <Progress value={container.resourceUsage.memoryPercent} className="h-2" />
                          <span className="text-xs w-12">
                            {formatBytes(container.resourceUsage.memoryUsage)}
                          </span>
                        </div>
                      </div>
                    ) : (
                      <span className="text-muted-foreground">-</span>
                    )}
                  </TableCell>
                  <TableCell className="text-right">
                    <div className="flex items-center justify-end gap-1" onClick={(e) => e.stopPropagation()}>
                      {container.state === 'running' ? (
                        <Button
                          variant="ghost"
                          size="icon"
                          onClick={() => onStop(container.id)}
                          title="停止"
                        >
                          <Square className="h-4 w-4" />
                        </Button>
                      ) : (
                        <Button
                          variant="ghost"
                          size="icon"
                          onClick={() => onStart(container.id)}
                          title="启动"
                        >
                          <Play className="h-4 w-4" />
                        </Button>
                      )}
                      <Button
                        variant="ghost"
                        size="icon"
                        onClick={() => onRestart(container.id)}
                        title="重启"
                      >
                        <RotateCcw className="h-4 w-4" />
                      </Button>
                      <Button
                        variant="ghost"
                        size="icon"
                        onClick={() => onViewLogs(container.id)}
                        title="日志"
                      >
                        <Terminal className="h-4 w-4" />
                      </Button>
                      <Button
                        variant="ghost"
                        size="icon"
                        onClick={() =>
                          setDeleteDialog({ open: true, id: container.id, name: container.name })
                        }
                        title="删除"
                        className="text-destructive hover:text-destructive"
                      >
                        <Trash2 className="h-4 w-4" />
                      </Button>
                    </div>
                  </TableCell>
                </TableRow>
                {isExpanded && (
                  <TableRow key={`${container.id}-detail`}>
                    <TableCell colSpan={7} className="p-0">
                      <div className="p-4 bg-muted/20">
                        <ContainerDetailPanel
                          containerId={container.id}
                          isExpanded={true}
                          onToggle={() => toggleExpanded(container.id)}
                        />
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

      <AlertDialog
        open={deleteDialog.open}
        onOpenChange={(open) => setDeleteDialog({ ...deleteDialog, open })}
      >
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>确认删除容器</AlertDialogTitle>
            <AlertDialogDescription>
              确定要删除容器 &ldquo;{deleteDialog.name}&rdquo; 吗？此操作不可撤销。
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>取消</AlertDialogCancel>
            <AlertDialogAction
              onClick={() => {
                onRemove(deleteDialog.id, true);
                setDeleteDialog({ open: false, id: '', name: '' });
              }}
              className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
            >
              删除
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </>
  );
}
