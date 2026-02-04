'use client';

// 创建卷对话框组件

import { useState } from 'react';
import { Loader2 } from 'lucide-react';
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
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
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
  const createVolume = useCreateVolume();
  
  const [formData, setFormData] = useState<CreateVolumeRequest>({
    name: '',
    driver: 'local',
  });

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    
    if (!formData.name.trim()) {
      toast.error('请输入卷名称');
      return;
    }

    try {
      const result = await createVolume.mutateAsync(formData);
      
      if (result.success) {
        toast.success('卷创建成功');
        onOpenChange(false);
        onSuccess?.();
        // 重置表单
        setFormData({
          name: '',
          driver: 'local',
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
          <DialogTitle>创建卷</DialogTitle>
          <DialogDescription>
            创建新的 Docker 卷用于持久化数据
          </DialogDescription>
        </DialogHeader>

        <form onSubmit={handleSubmit}>
          <div className="space-y-4 py-4">
            <div className="space-y-2">
              <Label htmlFor="name">卷名称 *</Label>
              <Input
                id="name"
                placeholder="my-volume"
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
                  <SelectItem value="local">local (默认)</SelectItem>
                </SelectContent>
              </Select>
              <p className="text-xs text-muted-foreground">
                local 驱动将数据存储在主机文件系统上
              </p>
            </div>
          </div>

          <DialogFooter>
            <Button type="button" variant="outline" onClick={() => onOpenChange(false)}>
              取消
            </Button>
            <Button type="submit" disabled={createVolume.isPending}>
              {createVolume.isPending && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
              创建卷
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
