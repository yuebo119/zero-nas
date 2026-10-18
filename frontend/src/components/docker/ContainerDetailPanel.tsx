'use client';

// 容器详情面板组件

import { useState } from 'react';
import { ChevronDown, ChevronUp, Network, HardDrive, Settings, Cpu, MemoryStick, Terminal } from 'lucide-react';
import { useTranslations } from 'next-intl';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Progress } from '@/components/ui/progress';
import { Skeleton } from '@/components/ui/skeleton';
import {
  Collapsible, CollapsibleContent, CollapsibleTrigger,
} from '@/components/ui/collapsible';
import { useContainerDetail, useContainerStats } from '@/hooks/useDocker';
import type { ContainerDetail } from '@/types/docker';
import { ContainerTerminalPanel } from '@/components/docker/terminal/ContainerTerminalPanel';

interface ContainerDetailPanelProps {
  containerId: string;
  isExpanded: boolean;
  onToggle: () => void;
}

// 格式化字节大小
function formatBytes(bytes: number): string {
  if (bytes === 0) return '0 B';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return `${parseFloat((bytes / Math.pow(k, i)).toFixed(2))} ${sizes[i]}`;
}

// 详情区块组件
function DetailSection({ title, icon: Icon, children }: { title: string; icon: React.ElementType; children: React.ReactNode }) {
  return (
    <div className="space-y-2">
      <div className="flex items-center gap-2 text-sm font-medium text-muted-foreground">
        <Icon className="h-4 w-4" />
        {title}
      </div>
      <div className="pl-6">{children}</div>
    </div>
  );
}

// 键值对显示组件
function KeyValue({ label, value }: { label: string; value: React.ReactNode }) {
  return (
    <div className="flex items-start gap-2 text-sm">
      <span className="text-muted-foreground min-w-[100px]">{label}:</span>
      <span className="font-mono break-all">{value || '-'}</span>
    </div>
  );
}

export function ContainerDetailPanel({ containerId, isExpanded, onToggle }: ContainerDetailPanelProps) {
  const { data: stats } = useContainerStats(containerId);
  const t = useTranslations('docker');
  const { data: detail, isLoading, error } = useContainerDetail(containerId);
  // 终端面板的打开/关闭状态
  const [isTerminalOpen, setIsTerminalOpen] = useState(false);

  // 格式化 CPU 核心数
  function formatCpu(nanoCpus: number): string {
    if (nanoCpus === 0) return t('detail.unlimited');
    const cpus = nanoCpus / 1e9;
    return cpus >= 1 ? t('detail.cpuCores', { count: cpus.toFixed(1) }) : t('detail.cpuMillicores', { count: (cpus * 1000).toFixed(0) });
  }

  if (!isExpanded) {
    return (
      <Button variant="ghost" size="sm" onClick={onToggle} className="w-full justify-start text-muted-foreground hover:text-foreground">
        <ChevronDown className="h-4 w-4 mr-2" />
        {t('actions.expand')}
      </Button>
    );
  }

  if (isLoading) {
    return (
      <div className="space-y-4 p-4 bg-muted/50 rounded-lg">
        <Skeleton className="h-4 w-1/3" />
        <Skeleton className="h-20 w-full" />
        <Skeleton className="h-20 w-full" />
      </div>
    );
  }

  if (error || !detail) {
    return (
      <div className="p-4 bg-destructive/10 rounded-lg text-destructive text-sm">
        {t('detail.loadFailed')}
      </div>
    );
  }

  return (
    <Collapsible open={isExpanded} onOpenChange={onToggle}>
      <CollapsibleTrigger asChild>
        <Button variant="ghost" size="sm" className="w-full justify-start text-muted-foreground hover:text-foreground">
          <ChevronUp className="h-4 w-4 mr-2" />
          {t('actions.collapse')}
        </Button>
      </CollapsibleTrigger>
      <CollapsibleContent>
        <div className="mt-2 p-4 bg-muted/30 rounded-lg space-y-6">
          {/* 实时资源使用（3 秒轮询） */}
          <DetailSection title={t('detail.liveUsage')} icon={Cpu}>
            {stats ? (
              <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
                <div className="space-y-1">
                  <div className="flex justify-between text-xs">
                    <span className="text-muted-foreground">CPU</span>
                    <span>{stats.cpuPercent.toFixed(2)}%</span>
                  </div>
                  <Progress value={Math.min(stats.cpuPercent, 100)} className="h-1.5" />
                </div>
                <div className="space-y-1">
                  <div className="flex justify-between text-xs">
                    <span className="text-muted-foreground">{t('detail.memory')}</span>
                    <span>
                      {formatBytes(stats.memoryUsage)} / {stats.memoryLimit > 0 ? formatBytes(stats.memoryLimit) : t('detail.unlimited')}
                    </span>
                  </div>
                  <Progress value={Math.min(stats.memoryPercent, 100)} className="h-1.5" />
                </div>
                <div className="space-y-1">
                  <div className="flex justify-between text-xs">
                    <span className="text-muted-foreground">{t('detail.networkRx')}</span>
                    <span>{formatBytes(stats.networkRx)}</span>
                  </div>
                </div>
                <div className="space-y-1">
                  <div className="flex justify-between text-xs">
                    <span className="text-muted-foreground">{t('detail.networkTx')}</span>
                    <span>{formatBytes(stats.networkTx)}</span>
                  </div>
                </div>
              </div>
            ) : (
              <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
                <Skeleton className="h-8" />
                <Skeleton className="h-8" />
                <Skeleton className="h-8" />
                <Skeleton className="h-8" />
              </div>
            )}
          </DetailSection>

          {/* 基本配置 */}
          <DetailSection title={t('detail.config')} icon={Settings}>
            <div className="grid grid-cols-1 md:grid-cols-2 gap-2">
              <KeyValue label={t('detail.hostname')} value={detail.config.hostname} />
              <KeyValue label={t('detail.user')} value={detail.config.user || 'root'} />
              <KeyValue label={t('detail.workingDir')} value={detail.config.workingDir} />
              <KeyValue label={t('detail.networkMode')} value={detail.hostConfig.networkMode} />
            </div>
            {detail.config.cmd.length > 0 && (
              <div className="mt-2">
                <KeyValue label={t('detail.command')} value={detail.config.cmd.join(' ')} />
              </div>
            )}
            {detail.config.entrypoint.length > 0 && (
              <div className="mt-2">
                <KeyValue label={t('detail.entrypoint')} value={detail.config.entrypoint.join(' ')} />
              </div>
            )}
          </DetailSection>

          {/* 资源限制 */}
          <DetailSection title={t('detail.resources')} icon={Cpu}>
            <div className="grid grid-cols-1 md:grid-cols-2 gap-2">
              <KeyValue label={t('detail.memoryLimit')} value={detail.hostConfig.memory > 0 ? formatBytes(detail.hostConfig.memory) : t('detail.unlimited')} />
              <KeyValue label={t('detail.memorySwap')} value={detail.hostConfig.memorySwap > 0 ? formatBytes(detail.hostConfig.memorySwap) : t('detail.unlimited')} />
              <KeyValue label={t('detail.cpuQuota')} value={formatCpu(detail.hostConfig.nanoCpus)} />
              <KeyValue label={t('detail.cpuShares')} value={detail.hostConfig.cpuShares > 0 ? detail.hostConfig.cpuShares.toString() : t('detail.default')} />
            </div>
            <div className="mt-2">
              <KeyValue 
                label={t('detail.restartPolicy')} 
                value={
                  <Badge variant="outline">
                    {detail.hostConfig.restartPolicy.name || 'no'}
                    {detail.hostConfig.restartPolicy.maximumRetryCount > 0 && 
                      ` (${t('detail.maxRetry', { count: detail.hostConfig.restartPolicy.maximumRetryCount })})`}
                  </Badge>
                } 
              />
            </div>
          </DetailSection>

          {/* 网络配置 */}
          <DetailSection title={t('detail.network')} icon={Network}>
            {Object.entries(detail.networkSettings.networks).length > 0 ? (
              <div className="space-y-3">
                {Object.entries(detail.networkSettings.networks).map(([networkName, networkInfo]) => (
                  <div key={networkName} className="p-2 bg-background rounded border">
                    <div className="font-medium text-sm mb-2">{networkName}</div>
                    <div className="grid grid-cols-1 md:grid-cols-2 gap-1 text-xs">
                      <KeyValue label={t('detail.ipAddress')} value={networkInfo.ipAddress} />
                      <KeyValue label={t('detail.gateway')} value={networkInfo.gateway} />
                      <KeyValue label={t('detail.macAddress')} value={networkInfo.macAddress} />
                      <KeyValue label={t('detail.subnetPrefix')} value={`/${networkInfo.ipPrefixLen}`} />
                    </div>
                  </div>
                ))}
              </div>
            ) : (
              <span className="text-muted-foreground text-sm">{t('detail.noNetwork')}</span>
            )}
            {Object.entries(detail.networkSettings.ports).length > 0 && (
              <div className="mt-3">
                <div className="text-sm font-medium mb-2">{t('detail.portMapping')}</div>
                <div className="flex flex-wrap gap-2">
                  {Object.entries(detail.networkSettings.ports).map(([containerPort, bindings]) => (
                    bindings.map((binding, idx) => (
                      <Badge key={`${containerPort}-${idx}`} variant="secondary">
                        {binding.hostIp || '0.0.0.0'}:{binding.hostPort} → {containerPort}
                      </Badge>
                    ))
                  ))}
                </div>
              </div>
            )}
          </DetailSection>

          {/* 挂载卷 */}
          <DetailSection title={t('detail.storage')} icon={HardDrive}>
            {detail.mounts.length > 0 ? (
              <div className="space-y-2">
                {detail.mounts.map((mount, idx) => (
                  <div key={idx} className="p-2 bg-background rounded border text-xs">
                    <div className="flex items-center gap-2 mb-1">
                      <Badge variant={mount.type === 'bind' ? 'default' : 'secondary'}>{mount.type}</Badge>
                      <Badge variant={mount.rw ? 'outline' : 'destructive'}>{mount.rw ? t('detail.readWrite') : t('detail.readOnly')}</Badge>
                    </div>
                    <div className="font-mono">{mount.source} → {mount.destination}</div>
                  </div>
                ))}
              </div>
            ) : (
              <span className="text-muted-foreground text-sm">{t('detail.noStorage')}</span>
            )}
          </DetailSection>

          {/* 环境变量 */}
          {detail.config.env.length > 0 && (
            <DetailSection title={t('detail.envVars')} icon={MemoryStick}>
              <div className="max-h-40 overflow-y-auto space-y-1">
                {detail.config.env.map((env, idx) => {
                  const [key, ...valueParts] = env.split('=');
                  const value = valueParts.join('=');
                  return (
                    <div key={idx} className="text-xs font-mono p-1 bg-background rounded">
                      <span className="text-blue-500">{key}</span>
                      <span className="text-muted-foreground">=</span>
                      <span className="break-all">{value}</span>
                    </div>
                  );
                })}
              </div>
            </DetailSection>
          )}
        </div>

          {/* 终端入口按钮 - 仅对运行中的容器显示 */}
          {detail.state === 'running' && (
            <div className="mt-4 pt-4 border-t">
              <Button
                variant="outline"
                size="sm"
                onClick={() => setIsTerminalOpen(true)}
                disabled={isTerminalOpen}
                className="gap-2"
              >
                <Terminal className="h-4 w-4" />
                {t('actions.terminal')}
              </Button>
            </div>
          )}

          {/* 终端面板 - 条件渲染 */}
          {detail.state === 'running' && (
            <ContainerTerminalPanel
              containerId={containerId}
              containerName={detail.name}
              isOpen={isTerminalOpen}
              onClose={() => setIsTerminalOpen(false)}
            />
          )}
      </CollapsibleContent>
    </Collapsible>
  );
}