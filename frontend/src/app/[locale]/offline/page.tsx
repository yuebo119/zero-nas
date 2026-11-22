'use client';

/**
 * 离线页面
 * 当用户离线时显示
 */

import { WifiOff, RefreshCw } from 'lucide-react';
import { useTranslations } from 'next-intl';
import { Button } from '@/components/ui/button';

export default function OfflinePage() {
  const t = useTranslations('common.offline');
  const tc = useTranslations('common.actions');
  const handleRetry = () => {
    window.location.reload();
  };

  return (
    <div className="min-h-screen flex items-center justify-center bg-background">
      <div className="text-center space-y-6 p-8">
        <div className="flex justify-center">
          <div className="p-6 rounded-full bg-muted">
            <WifiOff className="h-16 w-16 text-muted-foreground" />
          </div>
        </div>
        
        <div className="space-y-2">
          <h1 className="text-2xl font-bold">{t('title')}</h1>
          <p className="text-muted-foreground max-w-md">
            {t('description')}
          </p>
        </div>

        <div className="space-y-4">
          <Button onClick={handleRetry} className="gap-2">
            <RefreshCw className="h-4 w-4" />
            {tc('retry')}
          </Button>
          
          <p className="text-sm text-muted-foreground">
            {t('cachedHint')}
          </p>
        </div>
      </div>
    </div>
  );
}
