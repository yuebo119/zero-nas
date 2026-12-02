"use client";

/**
 * 分享访问页面
 * 用于访问分享链接并下载文件
 * 支持单文件、多文件、文件夹分享
 * 重新设计的详情页，更加详细和美观
 */

import { useState, useCallback, useMemo } from "react";
import { useParams } from "next/navigation";
import { useTranslations, useLocale } from "next-intl";
import { formatDateByLocale, formatDateTimeByLocale } from '@/lib/i18n-utils';
import { parseContentDispositionFileName } from '@/lib/content-disposition';
import { saveResponseToFile } from '@/lib/downloadStream';
import { toast } from 'sonner';
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Card, CardContent, CardHeader, CardTitle, CardDescription } from "@/components/ui/card";
import { ScrollArea } from "@/components/ui/scroll-area";
import { Badge } from "@/components/ui/badge";
import { Separator } from "@/components/ui/separator";
import { useShareInfo, useVerifySharePassword, getShareDownloadUrl } from "@/hooks/useShare";
import {
  Download,
  Lock,
  FileIcon,
  FolderIcon,
  Package,
  Clock,
  AlertCircle,
  CheckCircle2,
  File,
  Image,
  Video,
  Music,
  FileText,
  Archive,
  HardDrive,
  Files,
  Shield,
  Calendar,
  Loader2,
  FileCode,
  FileSpreadsheet,
  Presentation,
} from "lucide-react";
import type { ShareFileItem } from "@/types/file";
import { formatFileSize } from "@/lib/i18n-utils";

// 根据 MIME 类型获取图标和颜色
function getFileIconAndColor(mimeType?: string, type?: string): { icon: React.ReactNode; color: string; bgColor: string } {
  const iconClass = "h-5 w-5";
  
  if (type === "folder") {
    return { 
      icon: <FolderIcon className={iconClass} />, 
      color: "text-yellow-600", 
      bgColor: "bg-yellow-100 dark:bg-yellow-900/30" 
    };
  }
  
  if (!mimeType) {
    return { 
      icon: <File className={iconClass} />, 
      color: "text-gray-500", 
      bgColor: "bg-gray-100 dark:bg-gray-800" 
    };
  }
  
  if (mimeType.startsWith("image/")) {
    return { 
      icon: <Image className={iconClass} />, 
      color: "text-green-600", 
      bgColor: "bg-green-100 dark:bg-green-900/30" 
    };
  }
  
  if (mimeType.startsWith("video/")) {
    return { 
      icon: <Video className={iconClass} />, 
      color: "text-purple-600", 
      bgColor: "bg-purple-100 dark:bg-purple-900/30" 
    };
  }
  
  if (mimeType.startsWith("audio/")) {
    return { 
      icon: <Music className={iconClass} />, 
      color: "text-pink-600", 
      bgColor: "bg-pink-100 dark:bg-pink-900/30" 
    };
  }
  
  if (mimeType.includes("pdf")) {
    return { 
      icon: <FileText className={iconClass} />, 
      color: "text-red-600", 
      bgColor: "bg-red-100 dark:bg-red-900/30" 
    };
  }
  
  if (mimeType.includes("zip") || mimeType.includes("rar") || mimeType.includes("7z") || mimeType.includes("tar")) {
    return { 
      icon: <Archive className={iconClass} />, 
      color: "text-orange-600", 
      bgColor: "bg-orange-100 dark:bg-orange-900/30" 
    };
  }
  
  if (mimeType.includes("javascript") || mimeType.includes("typescript") || mimeType.includes("json") || mimeType.includes("html") || mimeType.includes("css")) {
    return { 
      icon: <FileCode className={iconClass} />, 
      color: "text-blue-600", 
      bgColor: "bg-blue-100 dark:bg-blue-900/30" 
    };
  }
  
  if (mimeType.includes("spreadsheet") || mimeType.includes("excel") || mimeType.includes("csv")) {
    return { 
      icon: <FileSpreadsheet className={iconClass} />, 
      color: "text-emerald-600", 
      bgColor: "bg-emerald-100 dark:bg-emerald-900/30" 
    };
  }
  
  if (mimeType.includes("presentation") || mimeType.includes("powerpoint")) {
    return { 
      icon: <Presentation className={iconClass} />, 
      color: "text-amber-600", 
      bgColor: "bg-amber-100 dark:bg-amber-900/30" 
    };
  }
  
  if (mimeType.includes("word") || mimeType.includes("document")) {
    return { 
      icon: <FileText className={iconClass} />, 
      color: "text-blue-600", 
      bgColor: "bg-blue-100 dark:bg-blue-900/30" 
    };
  }
  
  return { 
    icon: <File className={iconClass} />, 
    color: "text-gray-500", 
    bgColor: "bg-gray-100 dark:bg-gray-800" 
  };
}

// 大图标组件
function LargeIcon({ mimeType, fileType }: { mimeType?: string; fileType: string }) {
  const iconClass = "h-16 w-16";
  
  if (fileType === "batch") return <Package className={`${iconClass} text-blue-500`} />;
  if (fileType === "folder") return <FolderIcon className={`${iconClass} text-yellow-500`} />;
  if (!mimeType) return <FileIcon className={`${iconClass} text-gray-400`} />;
  if (mimeType.startsWith("image/")) return <Image className={`${iconClass} text-green-500`} />;
  if (mimeType.startsWith("video/")) return <Video className={`${iconClass} text-purple-500`} />;
  if (mimeType.startsWith("audio/")) return <Music className={`${iconClass} text-pink-500`} />;
  if (mimeType.includes("pdf")) return <FileText className={`${iconClass} text-red-500`} />;
  if (mimeType.includes("zip") || mimeType.includes("rar")) return <Archive className={`${iconClass} text-orange-500`} />;
  return <FileIcon className={`${iconClass} text-gray-400`} />;
}

// 文件列表项组件
function FileListItem({ file }: { file: ShareFileItem }) {
  const locale = useLocale();
  const { icon, color, bgColor } = getFileIconAndColor(file.mimeType, file.type);
  
  // 解析文件路径，获取目录层级
  const pathParts = file.name.split('/');
  const fileName = pathParts[pathParts.length - 1];
  const directory = pathParts.length > 1 ? pathParts.slice(0, -1).join('/') : null;
  const depth = pathParts.length - 1;
  
  return (
    <div 
      className="flex items-center gap-3 py-3 px-4 hover:bg-muted/50 transition-colors border-b last:border-b-0"
      style={{ paddingLeft: `${16 + depth * 16}px` }}
    >
      <div className={`flex-shrink-0 w-9 h-9 rounded-lg ${bgColor} flex items-center justify-center ${color}`}>
        {icon}
      </div>
      <div className="flex-1 min-w-0">
        <p className="text-sm font-medium truncate">{fileName}</p>
        {directory && (
          <p className="text-xs text-muted-foreground truncate flex items-center gap-1">
            <FolderIcon className="h-3 w-3" />
            {directory}
          </p>
        )}
      </div>
      <div className="flex items-center gap-2">
        <Badge variant="secondary" className="text-xs font-normal">
          {formatFileSize(file.size, locale)}
        </Badge>
      </div>
    </div>
  );
}

// 统计信息组件
function StatsCard({ icon, label, value, color }: { icon: React.ReactNode; label: string; value: string; color: string }) {
  return (
    <div className="flex items-center gap-3 p-3 rounded-lg bg-muted/50">
      <div className={`w-10 h-10 rounded-full ${color} flex items-center justify-center`}>
        {icon}
      </div>
      <div>
        <p className="text-xs text-muted-foreground">{label}</p>
        <p className="text-sm font-semibold">{value}</p>
      </div>
    </div>
  );
}

export default function SharePage() {
  const t = useTranslations('share');
  const locale = useLocale();
  const params = useParams();
  const token = params.token as string;

  const [password, setPassword] = useState("");
  const [isPasswordVerified, setIsPasswordVerified] = useState(false);
  const [passwordError, setPasswordError] = useState("");
  const [isDownloading, setIsDownloading] = useState(false);

  const { data: shareInfo, isLoading, error } = useShareInfo(token);
  const verifyPassword = useVerifySharePassword();

  // 计算文件统计信息
  const fileStats = useMemo(() => {
    if (!shareInfo?.files) return { folders: 0, files: 0, images: 0, videos: 0, others: 0 };
    
    let folders = 0, files = 0, images = 0, videos = 0, others = 0;
    
    shareInfo.files.forEach(file => {
      if (file.type === "folder") {
        folders++;
      } else {
        files++;
        if (file.mimeType?.startsWith("image/")) images++;
        else if (file.mimeType?.startsWith("video/")) videos++;
        else others++;
      }
    });
    
    return { folders, files, images, videos, others };
  }, [shareInfo?.files]);

  // 验证密码
  const handleVerifyPassword = useCallback(async () => {
    if (!password) {
      setPasswordError(t('public.password.errorRequired'));
      return;
    }

    try {
      const isValid = await verifyPassword.mutateAsync({ token, password });
      if (isValid) {
        setIsPasswordVerified(true);
        setPasswordError("");
      } else {
        setPasswordError(t('public.password.errorWrong'));
      }
    } catch {
      setPasswordError(t('public.password.errorFailed'));
    }
  }, [token, password, verifyPassword, t]);

  // 下载文件
  const handleDownload = useCallback(async () => {
    setIsDownloading(true);
    const downloadUrl = getShareDownloadUrl(
      token,
      // 末段带文件名，兼容忽略 Content-Disposition 的客户端
      shareInfo?.fileName
    );

    try {
      // 用 fetch 取回内容再触发下载：直接 iframe 指向跨域 URL 时，
      // 部分浏览器会忽略 Content-Disposition，退化成 URL 末段或随机名。
      // 走 blob 才能可靠地用后端给的原文件名（含扩展名）。
      // 分享密码走请求头，避免进入 URL/访问日志。
      const response = await fetch(downloadUrl, {
        credentials: 'include',
        headers: shareInfo?.requiresPassword && password
          ? { 'X-Share-Password': password }
          : undefined,
      });
      if (!response.ok) throw new Error(`HTTP ${response.status}`);

      const serverName = parseContentDispositionFileName(
        response.headers.get('content-disposition')
      );
      const fileName = serverName || shareInfo?.fileName || 'download';
      const streamed = await saveResponseToFile(response, fileName);
      if (streamed === 'streamed') return;

      // 不支持文件流式写入的浏览器保留兼容路径，并延迟撤销 URL 以下载完成。
      const blob = await response.blob();
      const objectUrl = window.URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = objectUrl;
      link.setAttribute('download', fileName);
      document.body.appendChild(link);
      link.click();
      link.remove();
      window.setTimeout(() => window.URL.revokeObjectURL(objectUrl), 60_000);
    } catch {
      toast.error(t('public.download.failed'));
    } finally {
      setIsDownloading(false);
    }
  }, [token, password, shareInfo, t]);

  // 加载中
  if (isLoading) {
    return (
      <div className="min-h-screen flex items-center justify-center bg-background text-foreground">
        <div className="text-center">
          <Loader2 className="h-12 w-12 animate-spin text-primary mx-auto" />
          <p className="mt-4 text-muted-foreground">{t('public.loading')}</p>
        </div>
      </div>
    );
  }

  // 错误或不存在
  if (error || !shareInfo) {
    return (
      <div className="min-h-screen flex items-center justify-center bg-background text-foreground p-4">
        <Card className="w-full max-w-md shadow-xl">
          <CardHeader className="text-center pb-2">
            <div className="mx-auto mb-4 h-20 w-20 rounded-full bg-destructive/10 flex items-center justify-center">
              <AlertCircle className="h-10 w-10 text-destructive" />
            </div>
            <CardTitle className="text-xl text-destructive">{t('public.invalid.title')}</CardTitle>
            <CardDescription className="text-base">
              {t('public.invalid.description')}
            </CardDescription>
          </CardHeader>
          <CardContent className="text-center">
            <p className="text-sm text-muted-foreground">
              {t('public.invalid.hint')}
            </p>
          </CardContent>
        </Card>
      </div>
    );
  }

  // 已过期
  if (shareInfo.isExpired) {
    return (
      <div className="min-h-screen flex items-center justify-center bg-background text-foreground p-4">
        <Card className="w-full max-w-md shadow-xl">
          <CardHeader className="text-center pb-2">
            <div className="mx-auto mb-4 h-20 w-20 rounded-full bg-orange-500/10 flex items-center justify-center">
              <Clock className="h-10 w-10 text-orange-500" />
            </div>
            <CardTitle className="text-xl text-orange-600 dark:text-orange-400">{t('public.expired.title')}</CardTitle>
            <CardDescription className="text-base">
              {t('public.expired.description', {
                date: shareInfo.expiresAt ? formatDateTimeByLocale(shareInfo.expiresAt, locale) : '',
              })}
            </CardDescription>
          </CardHeader>
          <CardContent className="text-center">
            <p className="text-sm text-muted-foreground">
              {t('public.expired.hint')}
            </p>
          </CardContent>
        </Card>
      </div>
    );
  }

  // 已达最大下载次数
  if (shareInfo.isMaxDownloadsReached) {
    return (
      <div className="min-h-screen flex items-center justify-center bg-background text-foreground p-4">
        <Card className="w-full max-w-md shadow-xl">
          <CardHeader className="text-center pb-2">
            <div className="mx-auto mb-4 h-20 w-20 rounded-full bg-yellow-500/10 flex items-center justify-center">
              <Download className="h-10 w-10 text-yellow-500" />
            </div>
            <CardTitle className="text-xl text-yellow-600 dark:text-yellow-400">{t('public.exhausted.title')}</CardTitle>
            <CardDescription className="text-base">
              {t('public.exhausted.description')}
            </CardDescription>
          </CardHeader>
          <CardContent className="text-center">
            <p className="text-sm text-muted-foreground">
              {t('public.exhausted.hint')}
            </p>
          </CardContent>
        </Card>
      </div>
    );
  }

  // 需要密码验证
  if (shareInfo.requiresPassword && !isPasswordVerified) {
    return (
      <div className="min-h-screen flex items-center justify-center bg-background text-foreground p-4">
        <Card className="w-full max-w-md shadow-xl">
          <CardHeader className="text-center pb-4">
            <div className="mx-auto mb-4 h-20 w-20 rounded-full bg-primary/10 flex items-center justify-center">
              <Lock className="h-10 w-10 text-primary" />
            </div>
            <CardTitle className="text-xl">{t('public.password.title')}</CardTitle>
            <CardDescription className="text-base">
              {t('public.password.description')}
            </CardDescription>
          </CardHeader>
          <CardContent className="space-y-6">
            {/* 文件预览信息 */}
            <div className="flex items-center gap-4 p-4 rounded-xl bg-muted/50">
              <div className="flex-shrink-0">
                <LargeIcon mimeType={shareInfo.mimeType} fileType={shareInfo.fileType} />
              </div>
              <div className="flex-1 min-w-0">
                <h3 className="font-semibold truncate">{shareInfo.fileName}</h3>
                <p className="text-sm text-muted-foreground">
                  {formatFileSize(shareInfo.fileSize, locale)}
                </p>
                {(shareInfo.isBatch || shareInfo.fileType === "folder") && (
                  <Badge variant="secondary" className="mt-1">
                    {shareInfo.fileType === "folder" ? t('public.fileType.folder') : t('public.fileType.batch')}
                  </Badge>
                )}
              </div>
            </div>

            {/* 密码输入 */}
            <div className="space-y-3">
              <Input
                type="password"
                placeholder={t('public.password.placeholder')}
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                onKeyDown={(e) => e.key === "Enter" && handleVerifyPassword()}
                className="h-12 text-base"
              />
              {passwordError && (
                <p className="text-sm text-destructive flex items-center gap-1">
                  <AlertCircle className="h-4 w-4" />
                  {passwordError}
                </p>
              )}
            </div>

            <Button
              className="w-full h-12 text-base"
              onClick={handleVerifyPassword}
              disabled={verifyPassword.isPending}
            >
              {verifyPassword.isPending ? (
                <>
                  <Loader2 className="h-5 w-5 mr-2 animate-spin" />
                  {t('public.password.verifying')}
                </>
              ) : (
                <>
                  <Shield className="h-5 w-5 mr-2" />
                  {t('public.password.verify')}
                </>
              )}
            </Button>
          </CardContent>
        </Card>
      </div>
    );
  }

  // 判断是否有文件列表需要显示
  const hasFileList = shareInfo.files && shareInfo.files.length > 0;
  // 只有真正多于一个项目时才按 ZIP 打包下载并展示「多个项目」徽标；
  // 单文件批量分享后端会直接返回原文件（保留原文件名与扩展名）。
  const isMultipleItems =
    shareInfo.fileType === "folder" || (shareInfo.files?.length ?? 0) > 1;
  const totalItems = shareInfo.files?.length || 1;

  // 显示文件信息和下载按钮
  return (
    <div className="min-h-screen bg-background text-foreground p-4 md:p-8">
      {/* 背景装饰 - 使用主题 CSS 变量 */}
      <div className="fixed inset-0 overflow-hidden pointer-events-none">
        <div className="absolute -top-40 -right-40 w-80 h-80 rounded-full blur-3xl" style={{ backgroundColor: 'hsl(var(--primary) / 0.05)' }} />
        <div className="absolute -bottom-40 -left-40 w-80 h-80 rounded-full blur-3xl" style={{ backgroundColor: 'hsl(var(--accent) / 0.05)' }} />
        <div className="absolute top-1/2 left-1/2 -translate-x-1/2 -translate-y-1/2 w-96 h-96 rounded-full blur-3xl" style={{ backgroundColor: 'hsl(var(--secondary) / 0.05)' }} />
      </div>

      <div className="relative max-w-3xl mx-auto space-y-6">
        {/* 头部卡片 */}
        <Card className="shadow-xl overflow-hidden">
          {/* 顶部装饰条 - 使用主题色 */}
          <div className="h-2 bg-gradient-to-r from-primary via-accent to-primary" />
          
          <CardHeader className="pb-4">
            <div className="flex items-start gap-6">
              {/* 大图标 */}
              <div className="flex-shrink-0 w-24 h-24 rounded-2xl bg-gradient-to-br from-primary/10 to-primary/5 flex items-center justify-center">
                <LargeIcon mimeType={shareInfo.mimeType} fileType={shareInfo.fileType} />
              </div>
              
              {/* 文件信息 */}
              <div className="flex-1 min-w-0 space-y-2">
                <CardTitle className="text-2xl truncate">{shareInfo.fileName}</CardTitle>
                <div className="flex flex-wrap items-center gap-2">
                  <Badge variant="secondary" className="text-sm">
                    <HardDrive className="h-3.5 w-3.5 mr-1" />
                    {formatFileSize(shareInfo.fileSize, locale)}
                  </Badge>
                  {isMultipleItems && (
                    <Badge variant="outline" className="text-sm">
                      <Files className="h-3.5 w-3.5 mr-1" />
                      {t('public.itemsCount', { count: totalItems })}
                    </Badge>
                  )}
                  {shareInfo.fileType === "folder" && (
                    <Badge className="bg-yellow-500/10 text-yellow-600 hover:bg-yellow-500/20">
                      <FolderIcon className="h-3.5 w-3.5 mr-1" />
                      {t('public.fileType.folder')}
                    </Badge>
                  )}
                  {shareInfo.isBatch && shareInfo.fileType !== "folder" && (
                    <Badge className="bg-blue-500/10 text-blue-600 hover:bg-blue-500/20">
                      <Package className="h-3.5 w-3.5 mr-1" />
                      {t('public.fileType.batchShare')}
                    </Badge>
                  )}
                </div>
                
                {/* 分享状态信息 */}
                <div className="flex flex-wrap items-center gap-4 text-sm text-muted-foreground pt-1">
                  {shareInfo.expiresAt && (
                    <div className="flex items-center gap-1.5">
                      <Calendar className="h-4 w-4" />
                      <span>{t('public.validUntil', { date: formatDateByLocale(shareInfo.expiresAt, locale) })}</span>
                    </div>
                  )}
                  {shareInfo.requiresPassword && isPasswordVerified && (
                    <div className="flex items-center gap-1.5 text-green-600">
                      <CheckCircle2 className="h-4 w-4" />
                      <span>{t('public.password.verified')}</span>
                    </div>
                  )}
                </div>
              </div>
            </div>
          </CardHeader>

          {/* 统计信息 */}
          {hasFileList && (
            <>
              <Separator />
              <CardContent className="py-4">
                <div className="grid grid-cols-2 md:grid-cols-4 gap-3">
                  {fileStats.folders > 0 && (
                    <StatsCard
                      icon={<FolderIcon className="h-5 w-5 text-yellow-600" />}
                      label={t('public.stats.folders')}
                      value={t('public.countValue', { count: fileStats.folders })}
                      color="bg-yellow-100 dark:bg-yellow-900/30"
                    />
                  )}
                  {fileStats.images > 0 && (
                    <StatsCard
                      icon={<Image className="h-5 w-5 text-green-600" />}
                      label={t('public.stats.images')}
                      value={t('public.countValue', { count: fileStats.images })}
                      color="bg-green-100 dark:bg-green-800"
                    />
                  )}
                  {fileStats.videos > 0 && (
                    <StatsCard
                      icon={<Video className="h-5 w-5 text-purple-600" />}
                      label={t('public.stats.videos')}
                      value={t('public.countValue', { count: fileStats.videos })}
                      color="bg-purple-100 dark:bg-purple-900/30"
                    />
                  )}
                  {fileStats.others > 0 && (
                    <StatsCard
                      icon={<File className="h-5 w-5 text-gray-600" />}
                      label={t('public.stats.others')}
                      value={t('public.countValue', { count: fileStats.others })}
                      color="bg-gray-100 dark:bg-gray-800"
                    />
                  )}
                </div>
              </CardContent>
            </>
          )}
        </Card>

        {/* 文件列表卡片 */}
        {hasFileList && (
          <Card className="shadow-xl">
            <CardHeader className="pb-3">
              <div className="flex items-center justify-between">
                <CardTitle className="text-lg flex items-center gap-2">
                  <Files className="h-5 w-5" />
                  {t('public.fileList.title')}
                </CardTitle>
                <Badge variant="outline">{t('public.itemsCount', { count: shareInfo.files!.length })}</Badge>
              </div>
            </CardHeader>
            <Separator />
            <ScrollArea className="h-[400px]">
              <div className="divide-y">
                {shareInfo.files!.map((file) => (
                  <FileListItem key={file.id} file={file} />
                ))}
              </div>
            </ScrollArea>
          </Card>
        )}

        {/* 下载卡片 */}
        <Card className="shadow-xl">
          <CardContent className="py-6">
            <div className="flex flex-col md:flex-row items-center gap-4">
              <div className="flex-1 text-center md:text-left">
                <h3 className="font-semibold text-lg">{t('public.download.title')}</h3>
                <p className="text-sm text-muted-foreground">
                  {isMultipleItems 
                    ? t('public.download.zipHint', { count: totalItems })
                    : t('public.download.singleHint')}
                </p>
              </div>
              <Button 
                size="lg" 
                className="w-full md:w-auto min-w-[200px] h-14 text-lg gap-2"
                onClick={handleDownload}
                disabled={isDownloading}
              >
                {isDownloading ? (
                  <>
                    <Loader2 className="h-6 w-6 animate-spin" />
                    {t('public.download.preparing')}
                  </>
                ) : (
                  <>
                    <Download className="h-6 w-6" />
                    {isMultipleItems ? t('public.download.zipButton') : t('public.download.button')}
                  </>
                )}
              </Button>
            </div>
          </CardContent>
        </Card>

        {/* 底部信息 */}
        <div className="text-center py-4">
          <p className="text-sm text-muted-foreground">
            {t.rich('public.poweredBy', {
              app: (chunks) => <span className="font-semibold text-primary">{chunks}</span>,
            })}
          </p>
        </div>
      </div>
    </div>
  );
}
