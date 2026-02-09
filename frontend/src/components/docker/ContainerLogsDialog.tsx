'use client';

// 容器日志对话框组件

import { useEffect, useRef } from 'react';
import { RefreshCw, Download } from 'lucide-react';
import { useTranslations } from 'next-intl';
import { Button } from '@/components/ui/button';
import {
  Dialog, DialogContent, DialogHeader, DialogTitle,
} from '@/components/ui/dialog';
import { ScrollArea } from '@/components/ui/scroll-area';
import { useContainerLogs } from '@/hooks/useDocker';

interface ContainerLogsDialogProps {
  containerId: string | null;
  containerName: string;
  open: boolean;
  onOpenChange: (open: boolean) => void;
}

export function ContainerLogsDialog({ containerId, containerName, open, onOpenChange }: ContainerLogsDialogProps) {
  const t = useTranslations('docker');
  const { data: logs, isLoading, refetch } = useContainerLogs(containerId || '', 200);
  const scrollRef = useRef<HTMLDivElement>(null);

  // 自动滚动到底部
  useEffect(() => {
    if (scrollRef.current && logs) {
      scrollRef.current.scrollTop = scrollRef.current.scrollHeight;
    }
  }, [logs]);

  // 下载日志
  const handleDownload = () => {
    if (!logs) return;
    const blob = new Blob([logs.logs], { type: 'text/plain' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `${containerName}-logs.txt`;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-4xl h-[80vh] flex flex-col">
        <DialogHeader className="flex-shrink-0">
          <div className="flex items-center justify-between">
            <DialogTitle>{t('logs.title', { name: containerName })}</DialogTitle>
            <div className="flex items-center gap-2">
              <Button variant="outline" size="sm" onClick={() => refetch()}>
                <RefreshCw className="h-4 w-4 mr-1" />
                {t('actions.refresh')}
              </Button>
              <Button variant="outline" size="sm" onClick={handleDownload}>
                <Download className="h-4 w-4 mr-1" />
                {t('actions.download')}
              </Button>
            </div>
          </div>
        </DialogHeader>
        <ScrollArea className="flex-1 mt-4" ref={scrollRef}>
          {isLoading ? (
            <div className="flex items-center justify-center h-full">
              <div className="animate-spin rounded-full h-8 w-8 border-b-2 border-primary" />
            </div>
          ) : (
            <pre className="text-xs font-mono bg-black text-green-400 p-4 rounded-lg whitespace-pre-wrap break-all">
              {logs?.logs || t('logs.noLogs')}
            </pre>
          )}
        </ScrollArea>
      </DialogContent>
    </Dialog>
  );
}