"use client";

/**
 * 分享弹窗组件
 * 用于创建和管理文件分享链接
 * 支持单文件和多文件分享（多文件时打包为 ZIP）
 */

import { useState, useCallback } from "react";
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
  // 兼容旧版单文件属性
  const filesToShare = files.length > 0 ? files : (file ? [file] : []);
  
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
      console.error("创建分享链接失败:", error);
    }
  }, [filesToShare, password, expiresIn, maxDownloads, createShare, createBatchShare]);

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
    if (shareResult) return "分享链接已创建";
    if (filesToShare.length === 1) return `分享 "${filesToShare[0].name}"`;
    return `分享 ${filesToShare.length} 个文件`;
  }, [shareResult, filesToShare]);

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
                {copied ? "已复制" : "复制"}
              </Button>
            </div>

            {filesToShare.length > 1 && (
              <p className="text-sm text-muted-foreground">
                📦 包含 {filesToShare.length} 个文件，下载时将打包为 ZIP
              </p>
            )}

            {shareResult.hasPassword && (
              <p className="text-sm text-muted-foreground">
                🔒 访问密码: {password}
              </p>
            )}

            {shareResult.expiresAt && (
              <p className="text-sm text-muted-foreground">
                ⏰ 过期时间: {new Date(shareResult.expiresAt).toLocaleString()}
              </p>
            )}

            {shareResult.maxDownloads && (
              <p className="text-sm text-muted-foreground">
                📥 最大下载次数: {shareResult.maxDownloads}
              </p>
            )}
          </div>
        ) : (
          // 显示创建表单
          <div className="space-y-4">
            {/* 多文件提示 */}
            {filesToShare.length > 1 && (
              <div className="p-3 bg-muted rounded-lg text-sm">
                <p className="font-medium mb-1">将分享 {filesToShare.length} 个文件：</p>
                <ul className="text-muted-foreground space-y-0.5 max-h-24 overflow-auto">
                  {filesToShare.slice(0, 5).map(f => (
                    <li key={f.id} className="truncate">• {f.name}</li>
                  ))}
                  {filesToShare.length > 5 && (
                    <li className="text-muted-foreground">... 还有 {filesToShare.length - 5} 个文件</li>
                  )}
                </ul>
                <p className="mt-2 text-xs text-muted-foreground">
                  下载时将自动打包为 ZIP 文件
                </p>
              </div>
            )}

            <div className="space-y-2">
              <Label htmlFor="password">访问密码（可选）</Label>
              <Input
                id="password"
                type="password"
                placeholder="留空则无需密码"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
              />
            </div>

            <div className="space-y-2">
              <Label htmlFor="expiresIn">有效期（天）</Label>
              <Input
                id="expiresIn"
                type="number"
                placeholder="留空则永久有效"
                value={expiresIn}
                onChange={(e) => setExpiresIn(e.target.value)}
                min="1"
              />
            </div>

            <div className="space-y-2">
              <Label htmlFor="maxDownloads">最大下载次数（可选）</Label>
              <Input
                id="maxDownloads"
                type="number"
                placeholder="留空则不限制"
                value={maxDownloads}
                onChange={(e) => setMaxDownloads(e.target.value)}
                min="1"
              />
            </div>
          </div>
        )}

        <DialogFooter>
          {shareResult ? (
            <Button onClick={handleClose}>完成</Button>
          ) : (
            <>
              <Button variant="outline" onClick={handleClose}>
                取消
              </Button>
              <Button
                onClick={handleCreateShare}
                disabled={isPending}
              >
                {isPending ? "创建中..." : "创建分享链接"}
              </Button>
            </>
          )}
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
