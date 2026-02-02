'use client';

// 拉取镜像对话框组件

import { useState } from 'react';
import { Download, Loader2 } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';

interface PullImageDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onPull: (imageName: string, tag: string) => Promise<void>;
  isPulling: boolean;
}

export function PullImageDialog({
  open,
  onOpenChange,
  onPull,
  isPulling,
}: PullImageDialogProps) {
  const [imageName, setImageName] = useState('');
  const [tag, setTag] = useState('latest');

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!imageName.trim()) return;
    
    await onPull(imageName.trim(), tag.trim() || 'latest');
    setImageName('');
    setTag('latest');
    onOpenChange(false);
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>拉取镜像</DialogTitle>
          <DialogDescription>
            从 Docker Hub 或其他镜像仓库拉取镜像
          </DialogDescription>
        </DialogHeader>
        
        <form onSubmit={handleSubmit}>
          <div className="space-y-4 py-4">
            <div className="space-y-2">
              <Label htmlFor="imageName">镜像名称</Label>
              <Input
                id="imageName"
                placeholder="例如: nginx, redis, mysql"
                value={imageName}
                onChange={(e) => setImageName(e.target.value)}
                disabled={isPulling}
              />
            </div>
            <div className="space-y-2">
              <Label htmlFor="tag">标签</Label>
              <Input
                id="tag"
                placeholder="latest"
                value={tag}
                onChange={(e) => setTag(e.target.value)}
                disabled={isPulling}
              />
            </div>
          </div>
          
          <DialogFooter>
            <Button
              type="button"
              variant="outline"
              onClick={() => onOpenChange(false)}
              disabled={isPulling}
            >
              取消
            </Button>
            <Button type="submit" disabled={!imageName.trim() || isPulling}>
              {isPulling ? (
                <>
                  <Loader2 className="h-4 w-4 mr-2 animate-spin" />
                  拉取中...
                </>
              ) : (
                <>
                  <Download className="h-4 w-4 mr-2" />
                  拉取
                </>
              )}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
