"use client";

/**
 * 分享弹窗组件
 * 用于创建和管理文件分享链接
 * 支持单文件和多文件分享（多文件时打包为 ZIP）
 */

import { useState, useCallback, useMemo } from "react";
import { useTranslations } from "next-intl";
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogFooter,
} from "@/components/ui/dialog";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { useCreateShare, useCreateBatchShare, copyShareLink } from "@/hooks/useShare";
import type { FileItem, ShareLinkDto } from "@/types/file";

interface ShareDialogProps {
  /** 是否打开 */
  open: boolean;
  /** 关闭回调 */
  onClose: () => void;
  /** 要分享的文件（支持多文件） */
  files: FileItem[];
  /** 兼容旧版单文件属性 */
  file?: FileItem | null;
}

export function ShareDialog({ open, onClose, files, file }: ShareDialogProps) {
  const t = useTranslations('files.share');
  const tc = useTranslations('common');

  // 兼容旧版单文件属性；用 useMemo 稳定引用，避免下游 hook 依赖每次渲染都变
  const filesToShare = useMemo(
    () => (files.length > 0 ? files : (file ? [file] : [])),
    [files, file]
  );
  
  const [password, setPassword] = useState("");
  const [expiresIn, setExpiresIn] = useState<string>("7"); // 天数
  const [maxDownloads, setMaxDownloads] = useState<string>("");
  const [shareResult, setShareResult] = useState<ShareLinkDto | null>(null);
  const [copied, setCopied] = useState(false);

  const createShare = useCreateShare();
  const createBatchShare = useCreateBatchShare();

  // 重置表单
  const resetForm = useCallback(() => {
    setPassword("");
    setExpiresIn("7");
    setMaxDownloads("");
    setShareResult(null);
    setCopied(false);
  }, []);

  // 关闭弹窗
  const handleClose = useCallback(() => {
    resetForm();
    onClose();
  }, [onClose, resetForm]);

  // 创建分享链接
  const handleCreateShare = useCallback(async () => {
    if (filesToShare.length === 0) return;

    try {
      const expiresAt = expiresIn
        ? new Date(Date.now() + parseInt(expiresIn) * 24 * 60 * 60 * 1000).toISOString()
        : undefined;

      let result: ShareLinkDto;

      if (filesToShare.length === 1) {
        // 单文件分享
        result = await createShare.mutateAsync({
          fileId: filesToShare[0].id,
          password: password || undefined,
          expiresAt,
          maxDownloads: maxDownloads ? parseInt(maxDownloads) : undefined,
        });
      } else {
        // 多文件分享（打包为 ZIP）
        result = await createBatchShare.mutateAsync({
          fileIds: filesToShare.map(f => f.id),
          password: password || undefined,
          expiresAt,
          maxDownloads: maxDownloads ? parseInt(maxDownloads) : undefined,
        });
      }

      setShareResult(result);
    } catch (error) {
      console.error(t('createFailed'), error);
    }
  }, [filesToShare, password, expiresIn, maxDownloads, createShare, createBatchShare, t]);

  // 复制链接
  const handleCopyLink = useCallback(async () => {
    if (!shareResult) return;

    const success = await copyShareLink(shareResult.token);
    if (success) {
      setCopied(true);
      setTimeout(() => setCopied(false), 2000);
    }
  }, [shareResult]);

  // 获取完整分享 URL
  const getFullShareUrl = useCallback(() => {
    if (!shareResult) return "";
    const baseUrl = typeof window !== "undefined" ? window.location.origin : "";
    return `${baseUrl}/s/${shareResult.token}`;
  }, [shareResult]);

  // 获取标题
  const getTitle = useCallback(() => {
    if (shareResult) return t('linkCreated');
    if (filesToShare.length === 1) return t('shareSingle', { name: filesToShare[0].name });
    return t('shareMultiple', { count: filesToShare.length });
  }, [shareResult, filesToShare, t]);

  if (filesToShare.length === 0) return null;

  const isPending = createShare.isPending || createBatchShare.isPending;

  return (
    <Dialog open={open} onOpenChange={(isOpen) => !isOpen && handleClose()}>
      <DialogContent className="sm:max-w-md">
        <DialogHeader>
          <DialogTitle>{getTitle()}</DialogTitle>
        </DialogHeader>

        {shareResult ? (
          // 显示分享结果
          <div className="space-y-4">
            <div className="flex items-center space-x-2">
              <Input
                value={getFullShareUrl()}
                readOnly
                className="flex-1"
              />
              <Button
                type="button"
                size="sm"
                onClick={handleCopyLink}
                variant={copied ? "default" : "outline"}
              >
                {copied ? t('copied') : t('copy')}
              </Button>
            </div>

            {filesToShare.length > 1 && (
              <p className="text-sm text-muted-foreground">
                📦 {t('zipHint', { count: filesToShare.length })}
              </p>
            )}

            {shareResult.hasPassword && (
              <p className="text-sm text-muted-foreground">
                🔒 {t('passwordHint', { password })}
              </p>
            )}

            {shareResult.expiresAt && (
              <p className="text-sm text-muted-foreground">
                ⏰ {t('expiresAt', { time: new Date(shareResult.expiresAt).toLocaleString() })}
              </p>
            )}

            {shareResult.maxDownloads && (
              <p className="text-sm text-muted-foreground">
                📥 {t('maxDownloads', { count: shareResult.maxDownloads })}
              </p>
            )}
          </div>
        ) : (
          // 显示创建表单
          <div className="space-y-4">
            {/* 多文件提示 */}
            {filesToShare.length > 1 && (
              <div className="p-3 bg-muted rounded-lg text-sm">
                <p className="font-medium mb-1">{t('willShareCount', { count: filesToShare.length })}</p>
                <ul className="text-muted-foreground space-y-0.5 max-h-24 overflow-auto">
                  {filesToShare.slice(0, 5).map(f => (
                    <li key={f.id} className="truncate">• {f.name}</li>
                  ))}
                  {filesToShare.length > 5 && (
                    <li className="text-muted-foreground">{t('moreFiles', { count: filesToShare.length - 5 })}</li>
                  )}
                </ul>
                <p className="mt-2 text-xs text-muted-foreground">
                  {t('autoZipHint')}
                </p>
              </div>
            )}

            <div className="space-y-2">
              <Label htmlFor="password">{t('passwordLabel')}</Label>
              <Input
                id="password"
                type="password"
                placeholder={t('passwordPlaceholder')}
                value={password}
                onChange={(e) => setPassword(e.target.value)}
              />
            </div>

            <div className="space-y-2">
              <Label htmlFor="expiresIn">{t('expiresInLabel')}</Label>
              <Input
                id="expiresIn"
                type="number"
                placeholder={t('expiresInPlaceholder')}
                value={expiresIn}
                onChange={(e) => setExpiresIn(e.target.value)}
                min="1"
              />
            </div>

            <div className="space-y-2">
              <Label htmlFor="maxDownloads">{t('maxDownloadsLabel')}</Label>
              <Input
                id="maxDownloads"
                type="number"
                placeholder={t('maxDownloadsPlaceholder')}
                value={maxDownloads}
                onChange={(e) => setMaxDownloads(e.target.value)}
                min="1"
              />
            </div>
          </div>
        )}

        <DialogFooter>
          {shareResult ? (
            <Button onClick={handleClose}>{t('done')}</Button>
          ) : (
            <>
              <Button variant="outline" onClick={handleClose}>
                {tc('actions.cancel')}
              </Button>
              <Button
                onClick={handleCreateShare}
                disabled={isPending}
              >
                {isPending ? t('creating') : t('createLink')}
              </Button>
            </>
          )}
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
