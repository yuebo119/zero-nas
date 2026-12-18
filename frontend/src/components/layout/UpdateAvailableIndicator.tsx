'use client';

import { useState } from 'react';
import { useTranslations } from 'next-intl';
import { ArrowUpCircle } from 'lucide-react';
import { Button } from '@/components/ui/button';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { useAuthStore } from '@/stores/authStore';
import { useUpdateStatus } from '@/hooks/useUpdate';
import { UpdatePanel } from '@/components/settings/UpdatePanel';

/**
 * 页头新版本提示（仅管理员）：
 * 发现新版本时显示角标，点击弹出更新详情与升级流程面板。
 */
export function UpdateAvailableIndicator() {
  const t = useTranslations('settings.update');
  const { user } = useAuthStore();
  const isAdmin = user?.role === 'admin';
  const { data: status } = useUpdateStatus(isAdmin);
  const [open, setOpen] = useState(false);

  if (!isAdmin || !status?.enabled || !status.updateAvailable || !status.latestRelease) {
    return null;
  }

  const version = status.latestRelease.version;

  return (
    <>
      <Button
        variant="ghost"
        size="sm"
        className="gap-1.5 text-amber-600 hover:text-amber-700 dark:text-amber-400"
        onClick={() => setOpen(true)}
        aria-label={t('headerBadgeAria', { version })}
      >
        <ArrowUpCircle className="h-4 w-4" />
        <span className="hidden text-xs font-medium sm:inline">
          {t('headerBadge', { version })}
        </span>
      </Button>
      <Dialog open={open} onOpenChange={setOpen}>
        <DialogContent className="max-h-[85vh] max-w-3xl overflow-y-auto">
          <DialogHeader>
            <DialogTitle>{t('title')}</DialogTitle>
            <DialogDescription>{t('description')}</DialogDescription>
          </DialogHeader>
          <UpdatePanel hideIntro />
        </DialogContent>
      </Dialog>
    </>
  );
}
