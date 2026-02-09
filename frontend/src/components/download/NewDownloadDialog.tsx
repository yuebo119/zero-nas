'use client';

/**
 * 新建下载对话框组件
 * 支持指定下载目录
 */

import { useState } from 'react';
import { useTranslations } from 'next-intl';
import { Download, Loader2, FolderOpen, Link2, FileText } from 'lucide-react';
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
import { DirectorySelector } from './DirectorySelector';

interface NewDownloadDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onSubmit: (url: string, fileName?: string, savePath?: string) => Promise<void>;
  isSubmitting: boolean;
}

export function NewDownloadDialog({
  open,
  onOpenChange,
  onSubmit,
  isSubmitting,
}: NewDownloadDialogProps) {
  const t = useTranslations('download.newDownload');
  const tc = useTranslations('common.actions');

  const [url, setUrl] = useState('');
  const [fileName, setFileName] = useState('');
  const [savePath, setSavePath] = useState('/');
  const [directorySelectorOpen, setDirectorySelectorOpen] = useState(false);

  // 从 URL 自动提取文件名
  const extractFileName = (inputUrl: string) => {
    try {
      const urlObj = new URL(inputUrl);
      const pathname = urlObj.pathname;
      const name = pathname.split('/').pop() || '';
      // 解码 URL 编码的文件名
      return decodeURIComponent(name);
    } catch {
      return '';
    }
  };

  // URL 变化时自动提取文件名
  const handleUrlChange = (value: string) => {
    setUrl(value);
    if (!fileName) {
      const extracted = extractFileName(value);
      if (extracted) {
        setFileName(extracted);
      }
    }
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!url.trim()) return;
    
    await onSubmit(url.trim(), fileName.trim() || undefined, savePath || undefined);
    setUrl('');
    setFileName('');
    setSavePath('/');
    onOpenChange(false);
  };

  const handleClose = () => {
    setUrl('');
    setFileName('');
    setSavePath('/');
    onOpenChange(false);
  };

  return (
    <>
      <Dialog open={open} onOpenChange={handleClose}>
        <DialogContent className="sm:max-w-lg">
          <DialogHeader>
            <DialogTitle className="flex items-center gap-2">
              <Download className="h-5 w-5 text-primary" />
              {t('title')}
            </DialogTitle>
            <DialogDescription>
              {t('description')}
            </DialogDescription>
          </DialogHeader>
          
          <form onSubmit={handleSubmit}>
            <div className="space-y-5 py-4">
              {/* 下载链接 */}
              <div className="space-y-2">
                <Label htmlFor="url" className="flex items-center gap-2">
                  <Link2 className="h-4 w-4" />
                  {t('url')}
                </Label>
                <Input
                  id="url"
                  placeholder={t('urlPlaceholder')}
                  value={url}
                  onChange={(e) => handleUrlChange(e.target.value)}
                  disabled={isSubmitting}
                  className="font-mono text-sm"
                />
                <p className="text-xs text-muted-foreground">
                  {t('urlHint')}
                </p>
              </div>

              {/* 文件名 */}
              <div className="space-y-2">
                <Label htmlFor="fileName" className="flex items-center gap-2">
                  <FileText className="h-4 w-4" />
                  {t('fileName')}
                </Label>
                <Input
                  id="fileName"
                  placeholder={t('fileNamePlaceholder')}
                  value={fileName}
                  onChange={(e) => setFileName(e.target.value)}
                  disabled={isSubmitting}
                />
              </div>

              {/* 保存目录 */}
              <div className="space-y-2">
                <Label className="flex items-center gap-2">
                  <FolderOpen className="h-4 w-4" />
                  {t('savePath')}
                </Label>
                <div className="flex gap-2">
                  <div className="flex-1 flex items-center px-3 py-2 bg-muted/50 border rounded-md">
                    <FolderOpen className="h-4 w-4 text-yellow-500 mr-2 shrink-0" />
                    <span className="text-sm truncate">{savePath || '/'}</span>
                  </div>
                  <Button
                    type="button"
                    variant="outline"
                    onClick={() => setDirectorySelectorOpen(true)}
                    disabled={isSubmitting}
                  >
                    {t('selectDirectory')}
                  </Button>
                </div>
              </div>
            </div>
            
            <DialogFooter>
              <Button
                type="button"
                variant="outline"
                onClick={handleClose}
                disabled={isSubmitting}
              >
                {tc('cancel')}
              </Button>
              <Button type="submit" disabled={!url.trim() || isSubmitting}>
                {isSubmitting ? (
                  <>
                    <Loader2 className="h-4 w-4 mr-2 animate-spin" />
                    {t('creating')}
                  </>
                ) : (
                  <>
                    <Download className="h-4 w-4 mr-2" />
                    {t('startDownload')}
                  </>
                )}
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>

      {/* 目录选择器 */}
      <DirectorySelector
        open={directorySelectorOpen}
        onOpenChange={setDirectorySelectorOpen}
        onSelect={setSavePath}
        currentPath={savePath}
      />
    </>
  );
}
