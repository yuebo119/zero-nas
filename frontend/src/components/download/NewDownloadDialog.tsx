'use client';

// 新建下载对话框组件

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

interface NewDownloadDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onSubmit: (url: string, fileName?: string) => Promise<void>;
  isSubmitting: boolean;
}

export function NewDownloadDialog({
  open,
  onOpenChange,
  onSubmit,
  isSubmitting,
}: NewDownloadDialogProps) {
  const [url, setUrl] = useState('');
  const [fileName, setFileName] = useState('');

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!url.trim()) return;
    
    await onSubmit(url.trim(), fileName.trim() || undefined);
    setUrl('');
    setFileName('');
    onOpenChange(false);
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>新建下载</DialogTitle>
          <DialogDescription>
            输入下载链接开始下载文件
          </DialogDescription>
        </DialogHeader>
        
        <form onSubmit={handleSubmit}>
          <div className="space-y-4 py-4">
            <div className="space-y-2">
              <Label htmlFor="url">下载链接</Label>
              <Input
                id="url"
                placeholder="https://example.com/file.zip"
                value={url}
                onChange={(e) => setUrl(e.target.value)}
                disabled={isSubmitting}
              />
              <p className="text-xs text-muted-foreground">
                支持 HTTP/HTTPS 直链下载
              </p>
            </div>
            <div className="space-y-2">
              <Label htmlFor="fileName">文件名（可选）</Label>
              <Input
                id="fileName"
                placeholder="自动从链接获取"
                value={fileName}
                onChange={(e) => setFileName(e.target.value)}
                disabled={isSubmitting}
              />
            </div>
          </div>
          
          <DialogFooter>
            <Button
              type="button"
              variant="outline"
              onClick={() => onOpenChange(false)}
              disabled={isSubmitting}
            >
              取消
            </Button>
            <Button type="submit" disabled={!url.trim() || isSubmitting}>
              {isSubmitting ? (
                <>
                  <Loader2 className="h-4 w-4 mr-2 animate-spin" />
                  创建中...
                </>
              ) : (
                <>
                  <Download className="h-4 w-4 mr-2" />
                  开始下载
                </>
              )}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
