'use client';

// 创建卷对话框组件

import { useState } from 'react';
import { Loader2 } from 'lucide-react';
import { useTranslations } from 'next-intl';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import {
  Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle,
} from '@/components/ui/dialog';
import {
  Select, SelectContent, SelectItem, SelectTrigger, SelectValue,
} from '@/components/ui/select';
import { useCreateVolume } from '@/hooks/useDocker';
import { toast } from 'sonner';
import type { CreateVolumeRequest } from '@/types/docker';

interface CreateVolumeDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onSuccess?: () => void;
}

export function CreateVolumeDialog({ open, onOpenChange, onSuccess }: CreateVolumeDialogProps) {
  const t = useTranslations('docker');
  const createVolume = useCreateVolume();
  const [formData, setFormData] = useState<CreateVolumeRequest>({ name: '', driver: 'local' });

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!formData.name.trim()) { toast.error(t('createVolume.nameRequired')); return; }
    try {
      const result = await createVolume.mutateAsync(formData);
      if (result.success) {
        toast.success(t('createVolume.success'));
        onOpenChange(false); onSuccess?.();
        setFormData({ name: '', driver: 'local' });
      } else {
        toast.error(t('createVolume.failed'), { description: result.message });
      }
    } catch {
      toast.error(t('createVolume.failed'), { description: t('createVolume.failedRetry') });
    }
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{t('createVolume.title')}</DialogTitle>
          <DialogDescription>{t('createVolume.description')}</DialogDescription>
        </DialogHeader>
        <form onSubmit={handleSubmit}>
          <div className="space-y-4 py-4">
            <div className="space-y-2">
              <Label htmlFor="name">{t('createVolume.volumeName')}</Label>
              <Input id="name" placeholder="my-volume" value={formData.name} onChange={(e) => setFormData({ ...formData, name: e.target.value })} />
            </div>
            <div className="space-y-2">
              <Label htmlFor="driver">{t('createVolume.driverType')}</Label>
              <Select value={formData.driver} onValueChange={(value) => setFormData({ ...formData, driver: value })}>
                <SelectTrigger><SelectValue placeholder={t('createVolume.driverPlaceholder')} /></SelectTrigger>
                <SelectContent>
                  <SelectItem value="local">{t('createVolume.localDefault')}</SelectItem>
                </SelectContent>
              </Select>
              <p className="text-xs text-muted-foreground">{t('createVolume.localDesc')}</p>
            </div>
          </div>
          <DialogFooter>
            <Button type="button" variant="outline" onClick={() => onOpenChange(false)}>{t('actions.cancel')}</Button>
            <Button type="submit" disabled={createVolume.isPending}>
              {createVolume.isPending && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
              {t('createVolume.createButton')}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}