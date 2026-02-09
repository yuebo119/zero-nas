'use client';

/**
 * PWA 更新提示组件
 */

import { useTranslations } from 'next-intl';
import { RefreshCw } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Card, CardContent } from '@/components/ui/card';
import { usePWA } from '@/hooks/usePWA';

export function UpdatePrompt() {
  const t = useTranslations('common.pwa.update');

  const { isUpdateAvailable, update } = usePWA();

  if (!isUpdateAvailable) return null;

  return (
    <div className="fixed bottom-4 left-4 right-4 md:left-auto md:right-4 md:w-96 z-50 animate-in slide-in-from-bottom-4">
      <Card className="shadow-lg border-blue-500/20 bg-blue-50 dark:bg-blue-950">
        <CardContent className="p-4">
          <div className="flex items-center gap-4">
            <div className="p-2 rounded-lg bg-blue-500/10">
              <RefreshCw className="h-6 w-6 text-blue-500" />
            </div>
            <div className="flex-1">
              <h3 className="font-semibold">{t('title')}</h3>
              <p className="text-sm text-muted-foreground">
                {t('description')}
              </p>
            </div>
            <Button size="sm" onClick={update} className="gap-2">
              <RefreshCw className="h-4 w-4" />
              {t('updateButton')}
            </Button>
          </div>
        </CardContent>
      </Card>
    </div>
  );
}
