'use client';

// 创建网络对话框组件

import { useState } from 'react';
import { Loader2 } from 'lucide-react';
import { useTranslations } from 'next-intl';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Switch } from '@/components/ui/switch';
import {
  Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle,
} from '@/components/ui/dialog';
import {
  Select, SelectContent, SelectItem, SelectTrigger, SelectValue,
} from '@/components/ui/select';
import { useCreateNetwork } from '@/hooks/useDocker';
import { toast } from 'sonner';
import type { CreateNetworkRequest } from '@/types/docker';

interface CreateNetworkDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onSuccess?: () => void;
}

export function CreateNetworkDialog({ open, onOpenChange, onSuccess }: CreateNetworkDialogProps) {
  const t = useTranslations('docker');
  const createNetwork = useCreateNetwork();
  const [formData, setFormData] = useState<CreateNetworkRequest>({
    name: '', driver: 'bridge', subnet: '', gateway: '', internal: false, attachable: true,
  });

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!formData.name.trim()) { toast.error(t('createNetwork.nameRequired')); return; }
    try {
      const result = await createNetwork.mutateAsync({
        ...formData, subnet: formData.subnet?.trim() || undefined, gateway: formData.gateway?.trim() || undefined,
      });
      if (result.success) {
        toast.success(t('createNetwork.success'));
        onOpenChange(false); onSuccess?.();
        setFormData({ name: '', driver: 'bridge', subnet: '', gateway: '', internal: false, attachable: true });
      } else {
        toast.error(t('createNetwork.failed'), { description: result.message });
      }
    } catch {
      toast.error(t('createNetwork.failed'), { description: t('createNetwork.failedRetry') });
    }
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{t('createNetwork.title')}</DialogTitle>
          <DialogDescription>{t('createNetwork.description')}</DialogDescription>
        </DialogHeader>
        <form onSubmit={handleSubmit}>
          <div className="space-y-4 py-4">
            <div className="space-y-2">
              <Label htmlFor="name">{t('createNetwork.networkName')}</Label>
              <Input id="name" placeholder="my-network" value={formData.name} onChange={(e) => setFormData({ ...formData, name: e.target.value })} />
            </div>
            <div className="space-y-2">
              <Label htmlFor="driver">{t('createNetwork.driverType')}</Label>
              <Select value={formData.driver} onValueChange={(value) => setFormData({ ...formData, driver: value })}>
                <SelectTrigger><SelectValue placeholder={t('createNetwork.driverPlaceholder')} /></SelectTrigger>
                <SelectContent>
                  <SelectItem value="bridge">{t('createNetwork.bridgeDefault')}</SelectItem>
                  <SelectItem value="overlay">overlay</SelectItem>
                  <SelectItem value="macvlan">macvlan</SelectItem>
                  <SelectItem value="ipvlan">ipvlan</SelectItem>
                </SelectContent>
              </Select>
            </div>
            <div className="space-y-2">
              <Label htmlFor="subnet">{t('createNetwork.subnet')}</Label>
              <Input id="subnet" placeholder="172.20.0.0/16" value={formData.subnet || ''} onChange={(e) => setFormData({ ...formData, subnet: e.target.value })} />
              <p className="text-xs text-muted-foreground">{t('createNetwork.subnetHint')}</p>
            </div>
            <div className="space-y-2">
              <Label htmlFor="gateway">{t('createNetwork.gateway')}</Label>
              <Input id="gateway" placeholder="172.20.0.1" value={formData.gateway || ''} onChange={(e) => setFormData({ ...formData, gateway: e.target.value })} />
            </div>
            <div className="flex items-center justify-between">
              <div className="space-y-0.5">
                <Label>{t('createNetwork.internal')}</Label>
                <p className="text-xs text-muted-foreground">{t('createNetwork.internalDesc')}</p>
              </div>
              <Switch checked={formData.internal} onCheckedChange={(checked) => setFormData({ ...formData, internal: checked })} />
            </div>
            <div className="flex items-center justify-between">
              <div className="space-y-0.5">
                <Label>{t('createNetwork.attachable')}</Label>
                <p className="text-xs text-muted-foreground">{t('createNetwork.attachableDesc')}</p>
              </div>
              <Switch checked={formData.attachable} onCheckedChange={(checked) => setFormData({ ...formData, attachable: checked })} />
            </div>
          </div>
          <DialogFooter>
            <Button type="button" variant="outline" onClick={() => onOpenChange(false)}>{t('actions.cancel')}</Button>
            <Button type="submit" disabled={createNetwork.isPending}>
              {createNetwork.isPending && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
              {t('actions.createNetwork')}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}