'use client';

// 恢复对话框组件

import { useState, useEffect } from 'react';
import { Loader2, CheckCircle, XCircle } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Progress } from '@/components/ui/progress';
import { Switch } from '@/components/ui/switch';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { useRestoreBackup, useRestoreProgress, useCancelRestore } from '@/hooks/useBackup';

interface RestoreDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  backupId: string;
}

export function RestoreDialog({ open, onOpenChange, backupId }: RestoreDialogProps) {
  const [targetPath, setTargetPath] = useState('');
  const [overwriteExisting, setOverwriteExisting] = useState(false);
  const [taskId, setTaskId] = useState<string | null>(null);

  const restoreBackup = useRestoreBackup();
  const cancelRestore = useCancelRestore();
  const { data: progress } = useRestoreProgress(taskId ?? '', !!taskId);

  useEffect(() => {
    if (!open) {
      setTaskId(null);
      setTargetPath('');
      setOverwriteExisting(false);
    }
  }, [open]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    
    const result = await restoreBackup.mutateAsync({
      backupId,
      targetPath: targetPath || undefined,
      overwriteExisting,
    });
    
    setTaskId(result.taskId);
  };

  const handleCancel = () => {
    if (taskId) {
      cancelRestore.mutate(taskId);
    }
  };

  const isRestoring = taskId && progress?.status === 'Running';
  const isCompleted = progress?.status === 'Completed';
  const isFailed = progress?.status === 'Failed';

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>恢复备份</DialogTitle>
          <DialogDescription>
            将备份数据恢复到指定位置
          </DialogDescription>
        </DialogHeader>

        {!taskId ? (
          <form onSubmit={handleSubmit}>
            <div className="space-y-4 py-4">
              <div className="space-y-2">
                <Label htmlFor="targetPath">目标路径（可选）</Label>
                <Input
                  id="targetPath"
                  placeholder="留空则恢复到原位置"
                  value={targetPath}
                  onChange={(e) => setTargetPath(e.target.value)}
                  disabled={restoreBackup.isPending}
                />
              </div>

              <div className="flex items-center justify-between">
                <Label htmlFor="overwrite">覆盖已存在的文件</Label>
                <Switch
                  id="overwrite"
                  checked={overwriteExisting}
                  onCheckedChange={setOverwriteExisting}
                  disabled={restoreBackup.isPending}
                />
              </div>
            </div>

            <DialogFooter>
              <Button
                type="button"
                variant="outline"
                onClick={() => onOpenChange(false)}
                disabled={restoreBackup.isPending}
              >
                取消
              </Button>
              <Button type="submit" disabled={restoreBackup.isPending}>
                {restoreBackup.isPending ? (
                  <>
                    <Loader2 className="h-4 w-4 mr-2 animate-spin" />
                    启动中...
                  </>
                ) : (
                  '开始恢复'
                )}
              </Button>
            </DialogFooter>
          </form>
        ) : (
          <div className="space-y-4 py-4">
            {isRestoring && (
              <>
                <div className="space-y-2">
                  <div className="flex justify-between text-sm">
                    <span>恢复进度</span>
                    <span>{progress?.progress.toFixed(1)}%</span>
                  </div>
                  <Progress value={progress?.progress ?? 0} />
                </div>
                <div className="text-sm text-muted-foreground">
                  <p>已处理: {progress?.processedFiles} / {progress?.totalFiles} 文件</p>
                  {progress?.currentFile && (
                    <p className="truncate">当前: {progress.currentFile}</p>
                  )}
                </div>
                <DialogFooter>
                  <Button variant="outline" onClick={handleCancel}>
                    取消恢复
                  </Button>
                </DialogFooter>
              </>
            )}

            {isCompleted && (
              <div className="text-center py-4">
                <CheckCircle className="h-12 w-12 text-green-500 mx-auto mb-4" />
                <p className="font-medium">恢复完成</p>
                <p className="text-sm text-muted-foreground">
                  已恢复 {progress?.processedFiles} 个文件
                </p>
                <DialogFooter className="mt-4">
                  <Button onClick={() => onOpenChange(false)}>关闭</Button>
                </DialogFooter>
              </div>
            )}

            {isFailed && (
              <div className="text-center py-4">
                <XCircle className="h-12 w-12 text-destructive mx-auto mb-4" />
                <p className="font-medium">恢复失败</p>
                <p className="text-sm text-destructive">{progress?.errorMessage}</p>
                <DialogFooter className="mt-4">
                  <Button variant="outline" onClick={() => setTaskId(null)}>
                    重试
                  </Button>
                  <Button onClick={() => onOpenChange(false)}>关闭</Button>
                </DialogFooter>
              </div>
            )}
          </div>
        )}
      </DialogContent>
    </Dialog>
  );
}
