'use client';

/**
 * 计划任务管理页面
 * 统一管理所有 Hangfire 定时任务，提供查看状态、手动触发、移除等功能
 */

import { useState, useMemo } from 'react';
import { toast } from 'sonner';
import {
  Calendar, Clock, Play, CheckCircle2, XCircle, RefreshCw,
  ExternalLink, Zap, Database, Shield, Image, HardDrive,
  Trash2, Key, AlertTriangle, Timer, Search, Loader2,
  Pause, RotateCcw, Settings2, History,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { Input } from '@/components/ui/input';
import { Separator } from '@/components/ui/separator';
import { Tabs, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { Skeleton } from '@/components/ui/skeleton';
import {
  Tooltip, TooltipContent, TooltipProvider, TooltipTrigger,
} from '@/components/ui/tooltip';
import {
  AlertDialog, AlertDialogAction, AlertDialogCancel,
  AlertDialogContent, AlertDialogDescription, AlertDialogFooter,
  AlertDialogHeader, AlertDialogTitle, AlertDialogTrigger,
} from '@/components/ui/alert-dialog';
import {
  Dialog, DialogContent, DialogDescription, DialogFooter,
  DialogHeader, DialogTitle,
} from '@/components/ui/dialog';
import {
  Table, TableBody, TableCell, TableHead, TableHeader, TableRow,
} from '@/components/ui/table';
import {
  useRecurringJobs, useTriggerJob, useRemoveJob,
  usePauseJob, useResumeJob, useUpdateJobCron, useJobHistory,
} from '@/hooks/useScheduler';
import type { RecurringJobInfo, JobCategory } from '@/types/scheduler';

// 分类图标 & 颜色映射
const CATEGORY_META: Record<string, { icon: React.ReactNode; color: string; label: string }> = {
  system:   { icon: <RefreshCw className="h-4 w-4" />, color: 'text-indigo-500', label: '系统' },
  ai:       { icon: <Image className="h-4 w-4" />,     color: 'text-purple-500', label: 'AI' },
  storage:  { icon: <HardDrive className="h-4 w-4" />, color: 'text-green-500',  label: '存储' },
  security: { icon: <Shield className="h-4 w-4" />,    color: 'text-blue-500',   label: '安全' },
};

// 任务图标映射（按 job id）
const JOB_ICONS: Record<string, React.ReactNode> = {
  'audit-cleanup':         <Shield className="h-4 w-4" />,
  'ai-photo-processing':   <Image className="h-4 w-4" />,
  'quota-recalculation':   <HardDrive className="h-4 w-4" />,
  'quota-warning':         <AlertTriangle className="h-4 w-4" />,
  'storage-usage-history': <Database className="h-4 w-4" />,
  'chunk-cleanup':         <Trash2 className="h-4 w-4" />,
  'database-backup':       <Database className="h-4 w-4" />,
  'refresh-token-cleanup': <Key className="h-4 w-4" />,
};

// 状态 badge 映射
function getStateBadge(state: string | null) {
  if (!state) return <Badge variant="outline" className="text-xs">未知</Badge>;
  switch (state.toLowerCase()) {
    case 'succeeded':
      return <Badge className="bg-green-500/15 text-green-600 hover:bg-green-500/20 border-0 text-xs"><CheckCircle2 className="mr-1 h-3 w-3" />成功</Badge>;
    case 'failed':
      return <Badge className="bg-red-500/15 text-red-600 hover:bg-red-500/20 border-0 text-xs"><XCircle className="mr-1 h-3 w-3" />失败</Badge>;
    case 'enqueued':
    case 'processing':
      return <Badge className="bg-blue-500/15 text-blue-600 hover:bg-blue-500/20 border-0 text-xs"><Loader2 className="mr-1 h-3 w-3 animate-spin" />执行中</Badge>;
    case 'scheduled':
      return <Badge className="bg-amber-500/15 text-amber-600 hover:bg-amber-500/20 border-0 text-xs"><Clock className="mr-1 h-3 w-3" />已调度</Badge>;
    default:
      return <Badge variant="outline" className="text-xs">{state}</Badge>;
  }
}

function formatTime(iso: string | null) {
  if (!iso) return '—';
  const d = new Date(iso);
  const now = new Date();
  const diffMs = d.getTime() - now.getTime();
  const absDiffMs = Math.abs(diffMs);

  // 小于 1 分钟
  if (absDiffMs < 60_000) return diffMs > 0 ? '即将执行' : '刚刚';
  // 小于 1 小时
  if (absDiffMs < 3_600_000) {
    const mins = Math.round(absDiffMs / 60_000);
    return diffMs > 0 ? `${mins} 分钟后` : `${mins} 分钟前`;
  }
  // 小于 24 小时
  if (absDiffMs < 86_400_000) {
    const hours = Math.round(absDiffMs / 3_600_000);
    return diffMs > 0 ? `${hours} 小时后` : `${hours} 小时前`;
  }
  return d.toLocaleString('zh-CN', { month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit' });
}

export default function SchedulerPage() {
  const [activeCategory, setActiveCategory] = useState<JobCategory>('all');
  const [searchQuery, setSearchQuery] = useState('');

  const { data: jobs, isLoading, refetch } = useRecurringJobs();
  const triggerJob = useTriggerJob();
  const removeJob = useRemoveJob();
  const pauseJob = usePauseJob();
  const resumeJob = useResumeJob();
  const updateCron = useUpdateJobCron();

  // 改 cron 对话框状态
  const [cronJob, setCronJob] = useState<RecurringJobInfo | null>(null);
  const [cronValue, setCronValue] = useState('');
  // 执行历史对话框状态
  const [historyJobId, setHistoryJobId] = useState<string | null>(null);
  const { data: history, isLoading: historyLoading } = useJobHistory(historyJobId);

  const filteredJobs = useMemo(() => {
    let list = jobs ?? [];
    if (activeCategory !== 'all') {
      list = list.filter((j) => j.category === activeCategory);
    }
    if (searchQuery.trim()) {
      const q = searchQuery.toLowerCase();
      list = list.filter((j) =>
        j.displayName.toLowerCase().includes(q) ||
        j.description.toLowerCase().includes(q) ||
        j.id.toLowerCase().includes(q)
      );
    }
    return list;
  }, [jobs, activeCategory, searchQuery]);

  const categoryStats = useMemo(() => {
    const all = jobs ?? [];
    return {
      total: all.length,
      running: all.filter((j) => !j.removed && !j.isPaused).length,
      succeeded: all.filter((j) => j.lastJobState?.toLowerCase() === 'succeeded').length,
      failed: all.filter((j) => j.lastJobState?.toLowerCase() === 'failed' || j.error).length,
    };
  }, [jobs]);

  const handleTrigger = async (job: RecurringJobInfo) => {
    try {
      await triggerJob.mutateAsync(job.id);
      toast.success(`已触发「${job.displayName}」`);
    } catch {
      toast.error(`触发「${job.displayName}」失败`);
    }
  };

  const handleRemove = async (job: RecurringJobInfo) => {
    try {
      await removeJob.mutateAsync(job.id);
      toast.success(`已移除「${job.displayName}」`);
    } catch {
      toast.error(`移除「${job.displayName}」失败`);
    }
  };

  const handlePause = async (job: RecurringJobInfo) => {
    try {
      await pauseJob.mutateAsync(job.id);
      toast.success(`已暂停「${job.displayName}」，重启后仍保持暂停`);
    } catch {
      toast.error(`暂停「${job.displayName}」失败`);
    }
  };

  const handleResume = async (job: RecurringJobInfo) => {
    try {
      await resumeJob.mutateAsync(job.id);
      toast.success(`已恢复「${job.displayName}」`);
    } catch {
      toast.error(`恢复「${job.displayName}」失败`);
    }
  };

  const handleOpenCronDialog = (job: RecurringJobInfo) => {
    setCronValue(job.cron);
    setCronJob(job);
  };

  const handleSaveCron = async () => {
    if (!cronJob) return;
    try {
      await updateCron.mutateAsync({ jobId: cronJob.id, cron: cronValue.trim() });
      toast.success(`「${cronJob.displayName}」的调度已更新`);
      setCronJob(null);
    } catch {
      toast.error('更新调度失败，请检查 cron 表达式');
    }
  };

  return (
    <div className="flex-1 space-y-6 p-6">
      {/* ===== Header ===== */}
      <div className="flex flex-col gap-4 md:flex-row md:items-center md:justify-between">
        <div className="flex items-center gap-3">
          <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-primary/10">
            <Calendar className="h-5 w-5 text-primary" />
          </div>
          <div>
            <h1 className="text-2xl font-bold tracking-tight">计划任务</h1>
            <p className="text-sm text-muted-foreground">统一管理 Hangfire 定时任务调度</p>
          </div>
        </div>
        <div className="flex items-center gap-2">
          <Button variant="outline" size="sm" onClick={() => refetch()} disabled={isLoading}>
            <RefreshCw className={`mr-1.5 h-3.5 w-3.5 ${isLoading ? 'animate-spin' : ''}`} />
            刷新
          </Button>
          <Button variant="outline" size="sm" asChild>
            <a href="/hangfire" target="_blank" rel="noopener noreferrer">
              <ExternalLink className="mr-1.5 h-3.5 w-3.5" />
              Hangfire 控制台
            </a>
          </Button>
        </div>
      </div>

      {/* ===== 概览统计 ===== */}
      <div className="grid gap-4 md:grid-cols-4">
        <Card>
          <CardHeader className="flex flex-row items-center justify-between pb-2">
            <CardTitle className="text-sm font-medium text-muted-foreground">任务总数</CardTitle>
            <Zap className="h-4 w-4 text-primary" />
          </CardHeader>
          <CardContent>
            <div className="text-2xl font-bold">{isLoading ? <Skeleton className="h-8 w-12" /> : categoryStats.total}</div>
            <p className="mt-1 text-xs text-muted-foreground">已注册定时任务</p>
          </CardContent>
        </Card>
        <Card>
          <CardHeader className="flex flex-row items-center justify-between pb-2">
            <CardTitle className="text-sm font-medium text-muted-foreground">运行中</CardTitle>
            <Play className="h-4 w-4 text-green-500" />
          </CardHeader>
          <CardContent>
            <div className="text-2xl font-bold text-green-600">{isLoading ? <Skeleton className="h-8 w-12" /> : categoryStats.running}</div>
            <p className="mt-1 text-xs text-muted-foreground">活跃调度任务</p>
          </CardContent>
        </Card>
        <Card>
          <CardHeader className="flex flex-row items-center justify-between pb-2">
            <CardTitle className="text-sm font-medium text-muted-foreground">最近成功</CardTitle>
            <CheckCircle2 className="h-4 w-4 text-green-500" />
          </CardHeader>
          <CardContent>
            <div className="text-2xl font-bold text-green-600">{isLoading ? <Skeleton className="h-8 w-12" /> : categoryStats.succeeded}</div>
            <p className="mt-1 text-xs text-muted-foreground">上次执行成功</p>
          </CardContent>
        </Card>
        <Card>
          <CardHeader className="flex flex-row items-center justify-between pb-2">
            <CardTitle className="text-sm font-medium text-muted-foreground">失败/异常</CardTitle>
            <XCircle className="h-4 w-4 text-red-500" />
          </CardHeader>
          <CardContent>
            <div className="text-2xl font-bold text-red-600">{isLoading ? <Skeleton className="h-8 w-12" /> : categoryStats.failed}</div>
            <p className="mt-1 text-xs text-muted-foreground">需要关注</p>
          </CardContent>
        </Card>
      </div>

      {/* ===== 搜索 + 分类标签 ===== */}
      <Card>
        <CardContent className="p-4">
          <div className="flex flex-col gap-3">
            <div className="flex items-center gap-2">
              <div className="relative flex-1">
                <Search className="absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-muted-foreground" />
                <Input
                  placeholder="搜索任务名称、描述..."
                  value={searchQuery}
                  onChange={(e) => setSearchQuery(e.target.value)}
                  className="pl-9 h-9"
                />
              </div>
            </div>
            <Tabs value={activeCategory} onValueChange={(v) => setActiveCategory(v as JobCategory)}>
              <TabsList className="h-8">
                <TabsTrigger value="all" className="text-xs px-3 h-7">
                  全部
                  <Badge variant="secondary" className="ml-1.5 h-4 px-1 text-[10px]">{jobs?.length ?? 0}</Badge>
                </TabsTrigger>
                {Object.entries(CATEGORY_META).map(([key, meta]) => {
                  const count = (jobs ?? []).filter((j) => j.category === key).length;
                  return (
                    <TabsTrigger key={key} value={key} className="text-xs px-3 h-7">
                      {meta.label}
                      {count > 0 && <Badge variant="secondary" className="ml-1.5 h-4 px-1 text-[10px]">{count}</Badge>}
                    </TabsTrigger>
                  );
                })}
              </TabsList>
            </Tabs>
          </div>
        </CardContent>
      </Card>

      {/* ===== 任务列表 ===== */}
      <Card>
        <CardHeader className="pb-3">
          <CardTitle className="text-base">
            任务列表
            <Badge variant="outline" className="ml-2 font-normal">{filteredJobs.length} 个</Badge>
          </CardTitle>
        </CardHeader>
        <CardContent className="pt-0">
          {isLoading ? (
            <div className="space-y-3">
              {Array.from({ length: 5 }).map((_, i) => (
                <Skeleton key={i} className="h-16 w-full" />
              ))}
            </div>
          ) : filteredJobs.length === 0 ? (
            <div className="flex flex-col items-center justify-center py-12 text-muted-foreground">
              <Calendar className="h-10 w-10 mb-3 opacity-40" />
              <p className="text-sm">暂无匹配的任务</p>
            </div>
          ) : (
            <TooltipProvider>
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead className="w-70">任务</TableHead>
                    <TableHead>调度</TableHead>
                    <TableHead>上次执行</TableHead>
                    <TableHead>下次执行</TableHead>
                    <TableHead>状态</TableHead>
                    <TableHead className="text-right">操作</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {filteredJobs.map((job) => {
                    const catMeta = CATEGORY_META[job.category];
                    const jobIcon = JOB_ICONS[job.id] ?? <Timer className="h-4 w-4" />;
                    return (
                      <TableRow key={job.id} className={job.removed ? 'opacity-50' : ''}>
                        <TableCell>
                          <div className="flex items-center gap-3">
                            <div className={`flex h-8 w-8 items-center justify-center rounded-md bg-muted ${catMeta?.color ?? 'text-muted-foreground'}`}>
                              {jobIcon}
                            </div>
                            <div className="min-w-0">
                              <div className="flex items-center gap-2">
                                <span className="font-medium text-sm truncate">{job.displayName}</span>
                                {catMeta && (
                                  <Badge variant="outline" className="text-[10px] px-1.5 h-4 shrink-0">{catMeta.label}</Badge>
                                )}
                              </div>
                              <p className="text-xs text-muted-foreground truncate max-w-55">{job.description}</p>
                            </div>
                          </div>
                        </TableCell>
                        <TableCell>
                          <Tooltip>
                            <TooltipTrigger asChild>
                              <div className="flex items-center gap-1.5">
                                <Clock className="h-3.5 w-3.5 text-muted-foreground" />
                                <span className="text-sm">{job.cronDescription || job.cron}</span>
                              </div>
                            </TooltipTrigger>
                            <TooltipContent>
                              <code className="text-xs">{job.cron}</code>
                            </TooltipContent>
                          </Tooltip>
                        </TableCell>
                        <TableCell>
                          <span className="text-sm text-muted-foreground">{formatTime(job.lastExecution)}</span>
                        </TableCell>
                        <TableCell>
                          <span className="text-sm">{formatTime(job.nextExecution)}</span>
                        </TableCell>
                        <TableCell>
                          {job.isPaused ? (
                            <Badge variant="secondary" className="text-xs">
                              <Pause className="mr-1 h-3 w-3" />已暂停
                            </Badge>
                          ) : job.removed ? (
                            <Badge variant="outline" className="text-xs text-muted-foreground">已移除</Badge>
                          ) : job.error ? (
                            <Tooltip>
                              <TooltipTrigger asChild>
                                <Badge className="bg-red-500/15 text-red-600 hover:bg-red-500/20 border-0 text-xs cursor-help">
                                  <XCircle className="mr-1 h-3 w-3" />错误
                                </Badge>
                              </TooltipTrigger>
                              <TooltipContent className="max-w-xs">
                                <p className="text-xs break-all">{job.error}</p>
                              </TooltipContent>
                            </Tooltip>
                          ) : (
                            getStateBadge(job.lastJobState)
                          )}
                        </TableCell>
                        <TableCell className="text-right">
                          <div className="flex items-center justify-end gap-1">
                            <Tooltip>
                              <TooltipTrigger asChild>
                                <Button
                                  variant="ghost"
                                  size="icon"
                                  className="h-7 w-7"
                                  onClick={() => handleTrigger(job)}
                                  disabled={triggerJob.isPending || job.removed || job.isPaused}
                                >
                                  <Play className="h-3.5 w-3.5" />
                                </Button>
                              </TooltipTrigger>
                              <TooltipContent>立即执行</TooltipContent>
                            </Tooltip>

                            <Tooltip>
                              <TooltipTrigger asChild>
                                <Button
                                  variant="ghost"
                                  size="icon"
                                  className="h-7 w-7"
                                  onClick={() => setHistoryJobId(job.id)}
                                >
                                  <History className="h-3.5 w-3.5" />
                                </Button>
                              </TooltipTrigger>
                              <TooltipContent>执行历史</TooltipContent>
                            </Tooltip>

                            <Tooltip>
                              <TooltipTrigger asChild>
                                <Button
                                  variant="ghost"
                                  size="icon"
                                  className="h-7 w-7"
                                  onClick={() => handleOpenCronDialog(job)}
                                >
                                  <Settings2 className="h-3.5 w-3.5" />
                                </Button>
                              </TooltipTrigger>
                              <TooltipContent>修改调度周期</TooltipContent>
                            </Tooltip>

                            {job.isPaused ? (
                              <Tooltip>
                                <TooltipTrigger asChild>
                                  <Button
                                    variant="ghost"
                                    size="icon"
                                    className="h-7 w-7 text-green-600 hover:text-green-600"
                                    onClick={() => handleResume(job)}
                                    disabled={resumeJob.isPending}
                                  >
                                    <RotateCcw className="h-3.5 w-3.5" />
                                  </Button>
                                </TooltipTrigger>
                                <TooltipContent>恢复调度</TooltipContent>
                              </Tooltip>
                            ) : (
                              <Tooltip>
                                <TooltipTrigger asChild>
                                  <Button
                                    variant="ghost"
                                    size="icon"
                                    className="h-7 w-7"
                                    onClick={() => handlePause(job)}
                                    disabled={pauseJob.isPending || job.removed}
                                  >
                                    <Pause className="h-3.5 w-3.5" />
                                  </Button>
                                </TooltipTrigger>
                                <TooltipContent>暂停调度（重启后仍保持）</TooltipContent>
                              </Tooltip>
                            )}

                            <AlertDialog>
                              <Tooltip>
                                <TooltipTrigger asChild>
                                  <AlertDialogTrigger asChild>
                                    <Button
                                      variant="ghost"
                                      size="icon"
                                      className="h-7 w-7 text-destructive hover:text-destructive"
                                      disabled={job.removed}
                                    >
                                      <Trash2 className="h-3.5 w-3.5" />
                                    </Button>
                                  </AlertDialogTrigger>
                                </TooltipTrigger>
                                <TooltipContent>移除任务</TooltipContent>
                              </Tooltip>
                              <AlertDialogContent>
                                <AlertDialogHeader>
                                  <AlertDialogTitle>确认移除任务</AlertDialogTitle>
                                  <AlertDialogDescription>
                                    确定要移除「{job.displayName}」吗？移除后该任务将不再自动调度执行。重启应用后任务会重新注册。
                                  </AlertDialogDescription>
                                </AlertDialogHeader>
                                <AlertDialogFooter>
                                  <AlertDialogCancel>取消</AlertDialogCancel>
                                  <AlertDialogAction
                                    onClick={() => handleRemove(job)}
                                    className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
                                  >
                                    确认移除
                                  </AlertDialogAction>
                                </AlertDialogFooter>
                              </AlertDialogContent>
                            </AlertDialog>
                          </div>
                        </TableCell>
                      </TableRow>
                    );
                  })}
                </TableBody>
              </Table>
            </TooltipProvider>
          )}
        </CardContent>
      </Card>

      {/* ===== 修改调度周期对话框 ===== */}
      <Dialog open={cronJob !== null} onOpenChange={(open) => !open && setCronJob(null)}>
        <DialogContent className="sm:max-w-md">
          <DialogHeader>
            <DialogTitle>修改调度周期</DialogTitle>
            <DialogDescription>
              {cronJob?.displayName}（{cronJob?.id}）。cron 为 5 段：分 时 日 月 周。
              暂停中的任务只保存新值，恢复后生效。
            </DialogDescription>
          </DialogHeader>
          <div className="space-y-2 py-2">
            <Input
              value={cronValue}
              onChange={(e) => setCronValue(e.target.value)}
              placeholder="0 2 * * *"
              className="font-mono"
              spellCheck={false}
            />
            <p className="text-xs text-muted-foreground">
              常用：每天 2:00 = <code>0 2 * * *</code>；每小时 = <code>0 * * * *</code>；每 10 分钟 = <code>*/10 * * * *</code>
            </p>
          </div>
          <DialogFooter>
            <Button variant="outline" onClick={() => setCronJob(null)}>取消</Button>
            <Button onClick={handleSaveCron} disabled={updateCron.isPending || !cronValue.trim()}>
              {updateCron.isPending && <Loader2 className="mr-1.5 h-3.5 w-3.5 animate-spin" />}
              保存
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {/* ===== 执行历史对话框 ===== */}
      <Dialog open={historyJobId !== null} onOpenChange={(open) => !open && setHistoryJobId(null)}>
        <DialogContent className="sm:max-w-[560px]">
          <DialogHeader>
            <DialogTitle>执行历史</DialogTitle>
            <DialogDescription>
              {jobs?.find((j) => j.id === historyJobId)?.displayName ?? historyJobId} 最近的执行记录
            </DialogDescription>
          </DialogHeader>
          {historyLoading ? (
            <div className="flex items-center justify-center py-12">
              <Loader2 className="h-8 w-8 animate-spin text-muted-foreground" />
            </div>
          ) : !history || history.length === 0 ? (
            <div className="flex flex-col items-center justify-center py-12 text-muted-foreground">
              <History className="h-10 w-10 mb-3 opacity-40" />
              <p className="text-sm">暂无执行记录（Hangfire 默认只保留近期作业）</p>
            </div>
          ) : (
            <div className="space-y-2">
              {history.map((exec) => (
                <div key={exec.jobId} className="flex items-center gap-3 rounded-lg border p-3">
                  {exec.state === 'Succeeded' ? (
                    <CheckCircle2 className="h-4 w-4 shrink-0 text-green-500" />
                  ) : (
                    <XCircle className="h-4 w-4 shrink-0 text-destructive" />
                  )}
                  <div className="min-w-0 flex-1">
                    <div className="flex items-center gap-2 text-sm">
                      <span className="font-medium">
                        {exec.state === 'Succeeded' ? '成功' : '失败'}
                      </span>
                      {exec.durationMs != null && (
                        <span className="text-xs text-muted-foreground">
                          耗时 {exec.durationMs < 1000
                            ? `${exec.durationMs} ms`
                            : `${(exec.durationMs / 1000).toFixed(1)} s`}
                        </span>
                      )}
                    </div>
                    <p className="text-xs text-muted-foreground">
                      {exec.startedAt ? new Date(exec.startedAt).toLocaleString('zh-CN') : '时间未知'}
                    </p>
                    {exec.error && (
                      <p className="mt-1 text-xs text-destructive break-all line-clamp-2">{exec.error}</p>
                    )}
                  </div>
                </div>
              ))}
            </div>
          )}
        </DialogContent>
      </Dialog>
    </div>
  );
}
