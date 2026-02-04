'use client';

// 创建网络对话框组件

import { useState } from 'react';
import { Loader2 } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Switch } from '@/components/ui/switch';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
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
  const createNetwork = useCreateNetwork();
  
  const [formData, setFormData] = useState<CreateNetworkRequest>({
    name: '',
    driver: 'bridge',
    subnet: '',
    gateway: '',
    internal: false,
    attachable: true,
  });

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    
    if (!formData.name.trim()) {
      toast.error('请输入网络名称');
      return;
    }

    try {
      const result = await createNetwork.mutateAsync({
        ...formData,
        subnet: formData.subnet?.trim() || undefined,
        gateway: formData.gateway?.trim() || undefined,
      });
      
      if (result.success) {
        toast.success('网络创建成功');
        onOpenChange(false);
        onSuccess?.();
        // 重置表单
        setFormData({
          name: '',
          driver: 'bridge',
          subnet: '',
          gateway: '',
          internal: false,
          attachable: true,
        });
      } else {
        toast.error('创建失败', { description: result.message });
      }
    } catch (error) {
      toast.error('创建失败', { description: '请检查配置后重试' });
    }
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>创建网络</DialogTitle>
          <DialogDescription>
            创建新的 Docker 网络
          </DialogDescription>
        </DialogHeader>

        <form onSubmit={handleSubmit}>
          <div className="space-y-4 py-4">
            <div className="space-y-2">
              <Label htmlFor="name">网络名称 *</Label>
              <Input
                id="name"
                placeholder="my-network"
                value={formData.name}
                onChange={(e) => setFormData({ ...formData, name: e.target.value })}
              />
            </div>

            <div className="space-y-2">
              <Label htmlFor="driver">驱动类型</Label>
              <Select
                value={formData.driver}
                onValueChange={(value) => setFormData({ ...formData, driver: value })}
              >
                <SelectTrigger>
                  <SelectValue placeholder="选择驱动类型" />
                </SelectTrigger>
                <SelectContent>
                  <SelectItem value="bridge">bridge (默认)</SelectItem>
                  <SelectItem value="overlay">overlay</SelectItem>
                  <SelectItem value="macvlan">macvlan</SelectItem>
                  <SelectItem value="ipvlan">ipvlan</SelectItem>
                </SelectContent>
              </Select>
            </div>

            <div className="space-y-2">
              <Label htmlFor="subnet">子网 (可选)</Label>
              <Input
                id="subnet"
                placeholder="172.20.0.0/16"
                value={formData.subnet || ''}
                onChange={(e) => setFormData({ ...formData, subnet: e.target.value })}
              />
              <p className="text-xs text-muted-foreground">
                CIDR 格式，如 172.20.0.0/16
              </p>
            </div>

            <div className="space-y-2">
              <Label htmlFor="gateway">网关 (可选)</Label>
              <Input
                id="gateway"
                placeholder="172.20.0.1"
                value={formData.gateway || ''}
                onChange={(e) => setFormData({ ...formData, gateway: e.target.value })}
              />
            </div>

            <div className="flex items-center justify-between">
              <div className="space-y-0.5">
                <Label>内部网络</Label>
                <p className="text-xs text-muted-foreground">禁止外部访问</p>
              </div>
              <Switch
                checked={formData.internal}
                onCheckedChange={(checked) => setFormData({ ...formData, internal: checked })}
              />
            </div>

            <div className="flex items-center justify-between">
              <div className="space-y-0.5">
                <Label>可附加</Label>
                <p className="text-xs text-muted-foreground">允许容器手动连接</p>
              </div>
              <Switch
                checked={formData.attachable}
                onCheckedChange={(checked) => setFormData({ ...formData, attachable: checked })}
              />
            </div>
          </div>

          <DialogFooter>
            <Button type="button" variant="outline" onClick={() => onOpenChange(false)}>
              取消
            </Button>
            <Button type="submit" disabled={createNetwork.isPending}>
              {createNetwork.isPending && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
              创建网络
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
