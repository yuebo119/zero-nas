'use client';

/**
 * 计划任务管理页面
 * 统一管理所有 Hangfire 定时任务，提供查看状态、手动触发、移除等功能
 */

import { useState, useMemo, useCallback } from 'react';
import { formatCronHuman } from '@/lib/cron-human';
import { useTranslations } from 'next-intl';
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

// 分类图标 & 颜色映射（label 为 i18n 键，渲染时解析）
const CATEGORY_META: Record<string, { icon: React.ReactNode; color: string; labelKey: string }> = {
  system:   { icon: <RefreshCw className="h-4 w-4" />, color: 'text-indigo-500', labelKey: 'categories.system' },
  ai:       { icon: <Image className="h-4 w-4" />,     color: 'text-purple-500', labelKey: 'categories.ai' },
  storage:  { icon: <HardDrive className="h-4 w-4" />, color: 'text-green-500',  labelKey: 'categories.storage' },
  security: { icon: <Shield className="h-4 w-4" />,    color: 'text-blue-500',   labelKey: 'categories.security' },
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
function getStateBadge(state: string | null, t: ReturnType<typeof useTranslations<'scheduler'>>) {
  if (!state) return <Badge variant="outline" className="text-xs">{t('status.unknown')}</Badge>;
  switch (state.toLowerCase()) {
    case 'succeeded':
      return <Badge className="bg-green-500/15 text-green-600 hover:bg-green-500/20 border-0 text-xs"><CheckCircle2 className="mr-1 h-3 w-3" />{t('status.succeeded')}</Badge>;
    case 'failed':
      return <Badge className="bg-red-500/15 text-red-600 hover:bg-red-500/20 border-0 text-xs"><XCircle className="mr-1 h-3 w-3" />{t('status.failed')}</Badge>;
    case 'enqueued':
    case 'processing':
      return <Badge className="bg-blue-500/15 text-blue-600 hover:bg-blue-500/20 border-0 text-xs"><Loader2 className="mr-1 h-3 w-3 animate-spin" />{t('status.running')}</Badge>;
    case 'scheduled':
      return <Badge className="bg-amber-500/15 text-amber-600 hover:bg-amber-500/20 border-0 text-xs"><Clock className="mr-1 h-3 w-3" />{t('status.scheduled')}</Badge>;
    default:
      return <Badge variant="outline" className="text-xs">{state}</Badge>;
  }
}

function formatTime(iso: string | null, t: ReturnType<typeof useTranslations<'scheduler'>>) {
  if (!iso) return '—';
  const d = new Date(iso);
  const now = new Date();
  const diffMs = d.getTime() - now.getTime();
  const absDiffMs = Math.abs(diffMs);

  // 小于 1 分钟
  if (absDiffMs < 60_000) return diffMs > 0 ? t('time.soon') : t('time.justNow');
  // 小于 1 小时
  if (absDiffMs < 3_600_000) {
    const mins = Math.round(absDiffMs / 60_000);
    return diffMs > 0 ? t('time.inMinutes', { count: mins }) : t('time.minutesAgo', { count: mins });
  }
  // 小于 24 小时
  if (absDiffMs < 86_400_000) {
    const hours = Math.round(absDiffMs / 3_600_000);
    return diffMs > 0 ? t('time.inHours', { count: hours }) : t('time.hoursAgo', { count: hours });
  }
  return d.toLocaleString();
}

/**
 * 解析后端返回的「翻译 key + 中文兜底」字段。
 * next-intl 对缺失的 key 会返回 key 本身，因此检测解析结果是否仍等于 key
 * 来判断是否需要回退到后端原文。
 */
function translateJobField(
  t: ReturnType<typeof useTranslations>,
  key: string | null | undefined,
  fallback: string
): string {
  if (!key) return fallback;
  const resolved = t(key as Parameters<typeof t>[0]);
  return resolved === key ? fallback : resolved;
}

export default function SchedulerPage() {
  const t = useTranslations('scheduler');
  const tc = useTranslations('common.actions');

  // 后端把任务名/描述的翻译 key 一并返回，按当前语言解析；
  // key 缺失或解析失败时回退到后端给的中文原文（英文界面不会整片露中文）。
  const jobName = useCallback(
    (job: RecurringJobInfo) => translateJobField(t, job.displayNameKey, job.displayName),
    [t]
  );
  const jobDesc = useCallback(
    (job: RecurringJobInfo) => translateJobField(t, job.descriptionKey, job.description),
    [t]
  );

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
        jobName(j).toLowerCase().includes(q) ||
        jobDesc(j).toLowerCase().includes(q) ||
        j.id.toLowerCase().includes(q)
      );
    }
    return list;
  }, [jobs, activeCategory, searchQuery, jobName, jobDesc]);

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
      toast.success(t('toast.triggered', { name: jobName(job) }));
    } catch {
      toast.error(t('toast.triggerFailed', { name: jobName(job) }));
    }
  };

  const handleRemove = async (job: RecurringJobInfo) => {
    try {
      await removeJob.mutateAsync(job.id);
      toast.success(t('toast.removed', { name: jobName(job) }));
    } catch {
      toast.error(t('toast.removeFailed', { name: jobName(job) }));
    }
  };

  const handlePause = async (job: RecurringJobInfo) => {
    try {
      await pauseJob.mutateAsync(job.id);
      toast.success(t('toast.paused', { name: jobName(job) }));
    } catch {
      toast.error(t('toast.pauseFailed', { name: jobName(job) }));
    }
  };

  const handleResume = async (job: RecurringJobInfo) => {
    try {
      await resumeJob.mutateAsync(job.id);
      toast.success(t('toast.resumed', { name: jobName(job) }));
    } catch {
      toast.error(t('toast.resumeFailed', { name: jobName(job) }));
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
      toast.success(t('toast.cronUpdated', { name: jobName(cronJob) }));
      setCronJob(null);
    } catch {
      toast.error(t('toast.cronUpdateFailed'));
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
            <h1 className="text-2xl font-bold tracking-tight">{t('title')}</h1>
            <p className="text-sm text-muted-foreground">{t('subtitle')}</p>
          </div>
        </div>
        <div className="flex items-center gap-2">
          <Button variant="outline" size="sm" onClick={() => refetch()} disabled={isLoading}>
            <RefreshCw className={`mr-1.5 h-3.5 w-3.5 ${isLoading ? 'animate-spin' : ''}`} />
            {t('actions.refresh')}
          </Button>
          <Button variant="outline" size="sm" asChild>
            <a href="/hangfire" target="_blank" rel="noopener noreferrer">
              <ExternalLink className="mr-1.5 h-3.5 w-3.5" />
              {t('actions.hangfireConsole')}
            </a>
          </Button>
        </div>
      </div>

      {/* ===== 概览统计 ===== */}
      <div className="grid gap-4 md:grid-cols-4">
        <Card>
          <CardHeader className="flex flex-row items-center justify-between pb-2">
            <CardTitle className="text-sm font-medium text-muted-foreground">{t('stats.total')}</CardTitle>
            <Zap className="h-4 w-4 text-primary" />
          </CardHeader>
          <CardContent>
            <div className="text-2xl font-bold">{isLoading ? <Skeleton className="h-8 w-12" /> : categoryStats.total}</div>
            <p className="mt-1 text-xs text-muted-foreground">{t('stats.totalHint')}</p>
          </CardContent>
        </Card>
        <Card>
          <CardHeader className="flex flex-row items-center justify-between pb-2">
            <CardTitle className="text-sm font-medium text-muted-foreground">{t('stats.running')}</CardTitle>
            <Play className="h-4 w-4 text-green-500" />
          </CardHeader>
          <CardContent>
            <div className="text-2xl font-bold text-green-600">{isLoading ? <Skeleton className="h-8 w-12" /> : categoryStats.running}</div>
            <p className="mt-1 text-xs text-muted-foreground">{t('stats.runningHint')}</p>
          </CardContent>
        </Card>
        <Card>
          <CardHeader className="flex flex-row items-center justify-between pb-2">
            <CardTitle className="text-sm font-medium text-muted-foreground">{t('stats.succeeded')}</CardTitle>
            <CheckCircle2 className="h-4 w-4 text-green-500" />
          </CardHeader>
          <CardContent>
            <div className="text-2xl font-bold text-green-600">{isLoading ? <Skeleton className="h-8 w-12" /> : categoryStats.succeeded}</div>
            <p className="mt-1 text-xs text-muted-foreground">{t('stats.succeededHint')}</p>
          </CardContent>
        </Card>
        <Card>
          <CardHeader className="flex flex-row items-center justify-between pb-2">
            <CardTitle className="text-sm font-medium text-muted-foreground">{t('stats.failed')}</CardTitle>
            <XCircle className="h-4 w-4 text-red-500" />
          </CardHeader>
          <CardContent>
            <div className="text-2xl font-bold text-red-600">{isLoading ? <Skeleton className="h-8 w-12" /> : categoryStats.failed}</div>
            <p className="mt-1 text-xs text-muted-foreground">{t('stats.failedHint')}</p>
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
                  placeholder={t('searchPlaceholder')}
                  value={searchQuery}
                  onChange={(e) => setSearchQuery(e.target.value)}
                  className="pl-9 h-9"
                />
              </div>
            </div>
            <Tabs value={activeCategory} onValueChange={(v) => setActiveCategory(v as JobCategory)}>
              <TabsList className="h-8">
                <TabsTrigger value="all" className="text-xs px-3 h-7">
                  {t('categories.all')}
                  <Badge variant="secondary" className="ml-1.5 h-4 px-1 text-[10px]">{jobs?.length ?? 0}</Badge>
                </TabsTrigger>
                {Object.entries(CATEGORY_META).map(([key, meta]) => {
                  const count = (jobs ?? []).filter((j) => j.category === key).length;
                  return (
                    <TabsTrigger key={key} value={key} className="text-xs px-3 h-7">
                      {t(meta.labelKey as 'categories.system' | 'categories.ai' | 'categories.storage' | 'categories.security')}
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
            {t('list.title')}
            <Badge variant="outline" className="ml-2 font-normal">{t('list.count', { count: filteredJobs.length })}</Badge>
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
              <p className="text-sm">{t('list.empty')}</p>
            </div>
          ) : (
            <TooltipProvider>
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead className="w-70">{t('table.task')}</TableHead>
                    <TableHead>{t('table.schedule')}</TableHead>
                    <TableHead>{t('table.lastExecution')}</TableHead>
                    <TableHead>{t('table.nextExecution')}</TableHead>
                    <TableHead>{t('table.status')}</TableHead>
                    <TableHead className="text-right">{t('table.operations')}</TableHead>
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
                                <span className="font-medium text-sm truncate">{jobName(job)}</span>
                                {catMeta && (
                                  <Badge variant="outline" className="text-[10px] px-1.5 h-4 shrink-0">
                                    {t(catMeta.labelKey as 'categories.system' | 'categories.ai' | 'categories.storage' | 'categories.security')}
                                  </Badge>
                                )}
                              </div>
                              <p className="text-xs text-muted-foreground truncate max-w-55">{jobDesc(job)}</p>
                            </div>
                          </div>
                        </TableCell>
                        <TableCell>
                          <Tooltip>
                            <TooltipTrigger asChild>
                              <div className="flex items-center gap-1.5">
                                <Clock className="h-3.5 w-3.5 text-muted-foreground" />
                                <span className="text-sm">{formatCronHuman(job.cron, job.cronDescription || job.cron, t)}</span>
                              </div>
                            </TooltipTrigger>
                            <TooltipContent>
                              <code className="text-xs">{job.cron}</code>
                            </TooltipContent>
                          </Tooltip>
                        </TableCell>
                        <TableCell>
                          <span className="text-sm text-muted-foreground">{formatTime(job.lastExecution, t)}</span>
                        </TableCell>
                        <TableCell>
                          <span className="text-sm">{formatTime(job.nextExecution, t)}</span>
                        </TableCell>
                        <TableCell>
                          {job.isPaused ? (
                            <Badge variant="secondary" className="text-xs">
                              <Pause className="mr-1 h-3 w-3" />{t('status.paused')}
                            </Badge>
                          ) : job.removed ? (
                            <Badge variant="outline" className="text-xs text-muted-foreground">{t('status.removed')}</Badge>
                          ) : job.error ? (
                            <Tooltip>
                              <TooltipTrigger asChild>
                                <Badge className="bg-red-500/15 text-red-600 hover:bg-red-500/20 border-0 text-xs cursor-help">
                                  <XCircle className="mr-1 h-3 w-3" />{t('status.error')}
                                </Badge>
                              </TooltipTrigger>
                              <TooltipContent className="max-w-xs">
                                <p className="text-xs break-all">{job.error}</p>
                              </TooltipContent>
                            </Tooltip>
                          ) : (
                            getStateBadge(job.lastJobState, t)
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
                                  aria-label={t('tooltips.trigger')}
                                >
                                  <Play className="h-3.5 w-3.5" />
                                </Button>
                              </TooltipTrigger>
                              <TooltipContent>{t('tooltips.trigger')}</TooltipContent>
                            </Tooltip>

                            <Tooltip>
                              <TooltipTrigger asChild>
                                <Button
                                  variant="ghost"
                                  size="icon"
                                  className="h-7 w-7"
                                  onClick={() => setHistoryJobId(job.id)}
                                  aria-label={t('tooltips.history')}
                                >
                                  <History className="h-3.5 w-3.5" />
                                </Button>
                              </TooltipTrigger>
                              <TooltipContent>{t('tooltips.history')}</TooltipContent>
                            </Tooltip>

                            <Tooltip>
                              <TooltipTrigger asChild>
                                <Button
                                  variant="ghost"
                                  size="icon"
                                  className="h-7 w-7"
                                  onClick={() => handleOpenCronDialog(job)}
                                  aria-label={t('tooltips.editCron')}
                                >
                                  <Settings2 className="h-3.5 w-3.5" />
                                </Button>
                              </TooltipTrigger>
                              <TooltipContent>{t('tooltips.editCron')}</TooltipContent>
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
                                    aria-label={t('tooltips.resume')}
                                  >
                                    <RotateCcw className="h-3.5 w-3.5" />
                                  </Button>
                                </TooltipTrigger>
                                <TooltipContent>{t('tooltips.resume')}</TooltipContent>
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
                                    aria-label={t('tooltips.pause')}
                                  >
                                    <Pause className="h-3.5 w-3.5" />
                                  </Button>
                                </TooltipTrigger>
                                <TooltipContent>{t('tooltips.pause')}</TooltipContent>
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
                                      aria-label={t('tooltips.remove')}
                                    >
                                      <Trash2 className="h-3.5 w-3.5" />
                                    </Button>
                                  </AlertDialogTrigger>
                                </TooltipTrigger>
                                <TooltipContent>{t('tooltips.remove')}</TooltipContent>
                              </Tooltip>
                              <AlertDialogContent>
                                <AlertDialogHeader>
                                  <AlertDialogTitle>{t('removeConfirm.title')}</AlertDialogTitle>
                                  <AlertDialogDescription>
                                    {t('removeConfirm.description', { name: jobName(job) })}
                                  </AlertDialogDescription>
                                </AlertDialogHeader>
                                <AlertDialogFooter>
                                  <AlertDialogCancel>{tc('cancel')}</AlertDialogCancel>
                                  <AlertDialogAction
                                    onClick={() => handleRemove(job)}
                                    className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
                                  >
                                    {t('removeConfirm.confirm')}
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
            <DialogTitle>{t('cronDialog.title')}</DialogTitle>
            <DialogDescription>
              {t('cronDialog.description', { name: (cronJob ? jobName(cronJob) : ''), id: cronJob?.id ?? '' })}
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
            <p className="text-xs text-muted-foreground">{t('cronDialog.hint')}</p>
          </div>
          <DialogFooter>
            <Button variant="outline" onClick={() => setCronJob(null)}>{tc('cancel')}</Button>
            <Button onClick={handleSaveCron} disabled={updateCron.isPending || !cronValue.trim()}>
              {updateCron.isPending && <Loader2 className="mr-1.5 h-3.5 w-3.5 animate-spin" />}
              {t('cronDialog.save')}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {/* ===== 执行历史对话框 ===== */}
      <Dialog open={historyJobId !== null} onOpenChange={(open) => !open && setHistoryJobId(null)}>
        <DialogContent className="sm:max-w-[560px]">
          <DialogHeader>
            <DialogTitle>{t('historyDialog.title')}</DialogTitle>
            <DialogDescription>
              {t('historyDialog.description', { name: (jobs?.find((j) => j.id === historyJobId) ? jobName(jobs.find((j) => j.id === historyJobId)!) : historyJobId ?? '') })}
            </DialogDescription>
          </DialogHeader>
          {historyLoading ? (
            <div className="flex items-center justify-center py-12">
              <Loader2 className="h-8 w-8 animate-spin text-muted-foreground" />
            </div>
          ) : !history || history.length === 0 ? (
            <div className="flex flex-col items-center justify-center py-12 text-muted-foreground">
              <History className="h-10 w-10 mb-3 opacity-40" />
              <p className="text-sm">{t('historyDialog.empty')}</p>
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
                        {exec.state === 'Succeeded' ? t('status.succeeded') : t('status.failed')}
                      </span>
                      {exec.durationMs != null && (
                        <span className="text-xs text-muted-foreground">
                          {exec.durationMs < 1000
                            ? t('historyDialog.durationMs', { count: exec.durationMs })
                            : t('historyDialog.durationSec', { count: (exec.durationMs / 1000).toFixed(1) })}
                        </span>
                      )}
                    </div>
                    <p className="text-xs text-muted-foreground">
                      {exec.startedAt ? new Date(exec.startedAt).toLocaleString() : t('historyDialog.timeUnknown')}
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
