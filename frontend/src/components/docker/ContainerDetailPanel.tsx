'use client';

// 容器详情面板组件

import { useState } from 'react';
import { ChevronDown, ChevronUp, Network, HardDrive, Settings, Cpu, MemoryStick } from 'lucide-react';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Progress } from '@/components/ui/progress';
import { Skeleton } from '@/components/ui/skeleton';
import {
  Collapsible,
  CollapsibleContent,
  CollapsibleTrigger,
} from '@/components/ui/collapsible';
import { useContainerDetail } from '@/hooks/useDocker';
import type { ContainerDetail } from '@/types/docker';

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

// 格式化 CPU 核心数
function formatCpu(nanoCpus: number): string {
  if (nanoCpus === 0) return '无限制';
  const cpus = nanoCpus / 1e9;
  return cpus >= 1 ? `${cpus.toFixed(1)} 核` : `${(cpus * 1000).toFixed(0)} 毫核`;
}

// 详情区块组件
function DetailSection({ 
  title, 
  icon: Icon, 
  children 
}: { 
  title: string; 
  icon: React.ElementType; 
  children: React.ReactNode;
}) {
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
  const { data: detail, isLoading, error } = useContainerDetail(containerId);

  if (!isExpanded) {
    return (
      <Button
        variant="ghost"
        size="sm"
        onClick={onToggle}
        className="w-full justify-start text-muted-foreground hover:text-foreground"
      >
        <ChevronDown className="h-4 w-4 mr-2" />
        展开详情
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
        加载容器详情失败
      </div>
    );
  }

  return (
    <Collapsible open={isExpanded} onOpenChange={onToggle}>
      <CollapsibleTrigger asChild>
        <Button
          variant="ghost"
          size="sm"
          className="w-full justify-start text-muted-foreground hover:text-foreground"
        >
          <ChevronUp className="h-4 w-4 mr-2" />
          收起详情
        </Button>
      </CollapsibleTrigger>
      <CollapsibleContent>
        <div className="mt-2 p-4 bg-muted/30 rounded-lg space-y-6">
          {/* 基本配置 */}
          <DetailSection title="容器配置" icon={Settings}>
            <div className="grid grid-cols-1 md:grid-cols-2 gap-2">
              <KeyValue label="主机名" value={detail.config.hostname} />
              <KeyValue label="用户" value={detail.config.user || 'root'} />
              <KeyValue label="工作目录" value={detail.config.workingDir} />
              <KeyValue label="网络模式" value={detail.hostConfig.networkMode} />
            </div>
            {detail.config.cmd.length > 0 && (
              <div className="mt-2">
                <KeyValue label="命令" value={detail.config.cmd.join(' ')} />
              </div>
            )}
            {detail.config.entrypoint.length > 0 && (
              <div className="mt-2">
                <KeyValue label="入口点" value={detail.config.entrypoint.join(' ')} />
              </div>
            )}
          </DetailSection>

          {/* 资源限制 */}
          <DetailSection title="资源限制" icon={Cpu}>
            <div className="grid grid-cols-1 md:grid-cols-2 gap-2">
              <KeyValue label="内存限制" value={detail.hostConfig.memory > 0 ? formatBytes(detail.hostConfig.memory) : '无限制'} />
              <KeyValue label="内存+交换" value={detail.hostConfig.memorySwap > 0 ? formatBytes(detail.hostConfig.memorySwap) : '无限制'} />
              <KeyValue label="CPU 配额" value={formatCpu(detail.hostConfig.nanoCpus)} />
              <KeyValue label="CPU 份额" value={detail.hostConfig.cpuShares > 0 ? detail.hostConfig.cpuShares.toString() : '默认'} />
            </div>
            <div className="mt-2">
              <KeyValue 
                label="重启策略" 
                value={
                  <Badge variant="outline">
                    {detail.hostConfig.restartPolicy.name || 'no'}
                    {detail.hostConfig.restartPolicy.maximumRetryCount > 0 && 
                      ` (最多 ${detail.hostConfig.restartPolicy.maximumRetryCount} 次)`}
                  </Badge>
                } 
              />
            </div>
          </DetailSection>

          {/* 网络配置 */}
          <DetailSection title="网络配置" icon={Network}>
            {Object.entries(detail.networkSettings.networks).length > 0 ? (
              <div className="space-y-3">
                {Object.entries(detail.networkSettings.networks).map(([networkName, networkInfo]) => (
                  <div key={networkName} className="p-2 bg-background rounded border">
                    <div className="font-medium text-sm mb-2">{networkName}</div>
                    <div className="grid grid-cols-1 md:grid-cols-2 gap-1 text-xs">
                      <KeyValue label="IP 地址" value={networkInfo.ipAddress} />
                      <KeyValue label="网关" value={networkInfo.gateway} />
                      <KeyValue label="MAC 地址" value={networkInfo.macAddress} />
                      <KeyValue label="子网前缀" value={`/${networkInfo.ipPrefixLen}`} />
                    </div>
                  </div>
                ))}
              </div>
            ) : (
              <span className="text-muted-foreground text-sm">无网络配置</span>
            )}
            
            {/* 端口映射 */}
            {Object.entries(detail.networkSettings.ports).length > 0 && (
              <div className="mt-3">
                <div className="text-sm font-medium mb-2">端口映射</div>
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
          <DetailSection title="存储挂载" icon={HardDrive}>
            {detail.mounts.length > 0 ? (
              <div className="space-y-2">
                {detail.mounts.map((mount, idx) => (
                  <div key={idx} className="p-2 bg-background rounded border text-xs">
                    <div className="flex items-center gap-2 mb-1">
                      <Badge variant={mount.type === 'bind' ? 'default' : 'secondary'}>
                        {mount.type}
                      </Badge>
                      <Badge variant={mount.rw ? 'outline' : 'destructive'}>
                        {mount.rw ? '读写' : '只读'}
                      </Badge>
                    </div>
                    <div className="font-mono">
                      {mount.source} → {mount.destination}
                    </div>
                  </div>
                ))}
              </div>
            ) : (
              <span className="text-muted-foreground text-sm">无存储挂载</span>
            )}
          </DetailSection>

          {/* 环境变量 */}
          {detail.config.env.length > 0 && (
            <DetailSection title="环境变量" icon={MemoryStick}>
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
      </CollapsibleContent>
    </Collapsible>
  );
}
