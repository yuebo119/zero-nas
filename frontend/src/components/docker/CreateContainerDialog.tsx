'use client';

// 创建容器对话框组件

import { useState } from 'react';
import { Plus, Minus, Loader2 } from 'lucide-react';
import { useTranslations } from 'next-intl';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Switch } from '@/components/ui/switch';
import {
  Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle,
} from '@/components/ui/dialog';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { useCreateContainer } from '@/hooks/useDocker';
import { toast } from 'sonner';
import type { CreateContainerRequest, PortMappingRequest, VolumeMountRequest } from '@/types/docker';

interface CreateContainerDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
}

// 端口映射配置组件
function PortMappingConfig({ ports, onChange, t }: { ports: PortMappingRequest[]; onChange: (ports: PortMappingRequest[]) => void; t: ReturnType<typeof useTranslations> }) {
  const addPort = () => { onChange([...ports, { containerPort: 80, hostPort: 8080, protocol: 'tcp' }]); };
  const removePort = (index: number) => { onChange(ports.filter((_, i) => i !== index)); };
  const updatePort = (index: number, field: keyof PortMappingRequest, value: string | number) => {
    const newPorts = [...ports];
    newPorts[index] = { ...newPorts[index], [field]: value };
    onChange(newPorts);
  };

  return (
    <div className="space-y-3">
      <div className="flex items-center justify-between">
        <Label>{t('createContainer.portMapping')}</Label>
        <Button type="button" variant="outline" size="sm" onClick={addPort}>
          <Plus className="h-4 w-4 mr-1" />{t('actions.add')}
        </Button>
      </div>
      {ports.length === 0 ? (
        <p className="text-sm text-muted-foreground">{t('createContainer.noPortMapping')}</p>
      ) : (
        <div className="space-y-2">
          {ports.map((port, index) => (
            <div key={index} className="flex items-center gap-2">
              <Input type="number" placeholder={t('createContainer.hostPort')} value={port.hostPort} onChange={(e) => updatePort(index, 'hostPort', parseInt(e.target.value) || 0)} className="w-24" />
              <span className="text-muted-foreground">:</span>
              <Input type="number" placeholder={t('createContainer.containerPort')} value={port.containerPort} onChange={(e) => updatePort(index, 'containerPort', parseInt(e.target.value) || 0)} className="w-24" />
              <select value={port.protocol || 'tcp'} onChange={(e) => updatePort(index, 'protocol', e.target.value)} className="h-10 px-3 rounded-md border bg-background">
                <option value="tcp">TCP</option>
                <option value="udp">UDP</option>
              </select>
              <Button type="button" variant="ghost" size="icon" onClick={() => removePort(index)} className="text-destructive"><Minus className="h-4 w-4" /></Button>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}

// 环境变量配置组件
function EnvironmentConfig({ environment, onChange, t }: { environment: Record<string, string>; onChange: (env: Record<string, string>) => void; t: ReturnType<typeof useTranslations> }) {
  const entries = Object.entries(environment);
  const addEnv = () => { onChange({ ...environment, [`VAR_${entries.length + 1}`]: '' }); };
  const removeEnv = (key: string) => { const newEnv = { ...environment }; delete newEnv[key]; onChange(newEnv); };
  const updateEnv = (oldKey: string, newKey: string, value: string) => {
    const newEnv: Record<string, string> = {};
    for (const [k, v] of Object.entries(environment)) {
      if (k === oldKey) { newEnv[newKey] = value; } else { newEnv[k] = v; }
    }
    onChange(newEnv);
  };

  return (
    <div className="space-y-3">
      <div className="flex items-center justify-between">
        <Label>{t('createContainer.envVars')}</Label>
        <Button type="button" variant="outline" size="sm" onClick={addEnv}>
          <Plus className="h-4 w-4 mr-1" />{t('actions.add')}
        </Button>
      </div>
      {entries.length === 0 ? (
        <p className="text-sm text-muted-foreground">{t('createContainer.noEnvVars')}</p>
      ) : (
        <div className="space-y-2">
          {entries.map(([key, value], index) => (
            <div key={index} className="flex items-center gap-2">
              <Input placeholder={t('createContainer.varName')} value={key} onChange={(e) => updateEnv(key, e.target.value, value)} className="flex-1" />
              <span className="text-muted-foreground">=</span>
              <Input placeholder={t('createContainer.varValue')} value={value} onChange={(e) => updateEnv(key, key, e.target.value)} className="flex-1" />
              <Button type="button" variant="ghost" size="icon" onClick={() => removeEnv(key)} className="text-destructive"><Minus className="h-4 w-4" /></Button>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}

// 卷挂载配置组件
function VolumeMountConfig({ volumes, onChange, t }: { volumes: VolumeMountRequest[]; onChange: (volumes: VolumeMountRequest[]) => void; t: ReturnType<typeof useTranslations> }) {
  const addVolume = () => { onChange([...volumes, { hostPath: '', containerPath: '', readOnly: false }]); };
  const removeVolume = (index: number) => { onChange(volumes.filter((_, i) => i !== index)); };
  const updateVolume = (index: number, field: keyof VolumeMountRequest, value: string | boolean) => {
    const newVolumes = [...volumes];
    newVolumes[index] = { ...newVolumes[index], [field]: value };
    onChange(newVolumes);
  };

  return (
    <div className="space-y-3">
      <div className="flex items-center justify-between">
        <Label>{t('createContainer.volumeMount')}</Label>
        <Button type="button" variant="outline" size="sm" onClick={addVolume}>
          <Plus className="h-4 w-4 mr-1" />{t('actions.add')}
        </Button>
      </div>
      {volumes.length === 0 ? (
        <p className="text-sm text-muted-foreground">{t('createContainer.noVolumeMount')}</p>
      ) : (
        <div className="space-y-2">
          {volumes.map((volume, index) => (
            <div key={index} className="flex items-center gap-2">
              <Input placeholder={t('createContainer.hostPath')} value={volume.hostPath} onChange={(e) => updateVolume(index, 'hostPath', e.target.value)} className="flex-1" />
              <span className="text-muted-foreground">:</span>
              <Input placeholder={t('createContainer.containerPath')} value={volume.containerPath} onChange={(e) => updateVolume(index, 'containerPath', e.target.value)} className="flex-1" />
              <div className="flex items-center gap-1">
                <Switch checked={volume.readOnly} onCheckedChange={(checked) => updateVolume(index, 'readOnly', checked)} />
                <span className="text-xs text-muted-foreground">{t('detail.readOnly')}</span>
              </div>
              <Button type="button" variant="ghost" size="icon" onClick={() => removeVolume(index)} className="text-destructive"><Minus className="h-4 w-4" /></Button>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}

export function CreateContainerDialog({ open, onOpenChange }: CreateContainerDialogProps) {
  const t = useTranslations('docker');
  const createContainer = useCreateContainer();
  const [formData, setFormData] = useState<CreateContainerRequest>({
    name: '', image: '', ports: [], environment: {}, volumes: [], autoStart: true,
  });

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!formData.name.trim()) { toast.error(t('createContainer.nameRequired')); return; }
    if (!formData.image.trim()) { toast.error(t('createContainer.imageRequired')); return; }
    try {
      const result = await createContainer.mutateAsync(formData);
      if (result.success) {
        toast.success(t('createContainer.success'), { description: t('createContainer.successDesc', { id: result.containerId ?? '' }) });
        onOpenChange(false);
        setFormData({ name: '', image: '', ports: [], environment: {}, volumes: [], autoStart: true });
      } else {
        toast.error(t('createContainer.failed'), { description: result.message });
      }
    } catch {
      toast.error(t('createContainer.failed'), { description: t('createContainer.failedRetry') });
    }
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-2xl max-h-[90vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle>{t('createContainer.title')}</DialogTitle>
          <DialogDescription>{t('createContainer.description')}</DialogDescription>
        </DialogHeader>
        <form onSubmit={handleSubmit}>
          <Tabs defaultValue="basic" className="w-full">
            <TabsList className="grid w-full grid-cols-4">
              <TabsTrigger value="basic">{t('createContainer.basicInfo')}</TabsTrigger>
              <TabsTrigger value="ports">{t('createContainer.portMapping')}</TabsTrigger>
              <TabsTrigger value="env">{t('createContainer.envVars')}</TabsTrigger>
              <TabsTrigger value="volumes">{t('createContainer.volumeMount')}</TabsTrigger>
            </TabsList>
            <TabsContent value="basic" className="space-y-4 mt-4">
              <div className="space-y-2">
                <Label htmlFor="name">{t('createContainer.containerName')}</Label>
                <Input id="name" placeholder="my-container" value={formData.name} onChange={(e) => setFormData({ ...formData, name: e.target.value })} />
              </div>
              <div className="space-y-2">
                <Label htmlFor="image">{t('createContainer.imageName')}</Label>
                <Input id="image" placeholder="nginx:latest" value={formData.image} onChange={(e) => setFormData({ ...formData, image: e.target.value })} />
                <p className="text-xs text-muted-foreground">{t('createContainer.imageHint')}</p>
              </div>
              <div className="flex items-center justify-between">
                <div className="space-y-0.5">
                  <Label>{t('createContainer.autoStart')}</Label>
                  <p className="text-xs text-muted-foreground">{t('createContainer.autoStartDesc')}</p>
                </div>
                <Switch checked={formData.autoStart} onCheckedChange={(checked) => setFormData({ ...formData, autoStart: checked })} />
              </div>
            </TabsContent>
            <TabsContent value="ports" className="mt-4">
              <PortMappingConfig ports={formData.ports || []} onChange={(ports) => setFormData({ ...formData, ports })} t={t} />
            </TabsContent>
            <TabsContent value="env" className="mt-4">
              <EnvironmentConfig environment={formData.environment || {}} onChange={(environment) => setFormData({ ...formData, environment })} t={t} />
            </TabsContent>
            <TabsContent value="volumes" className="mt-4">
              <VolumeMountConfig volumes={formData.volumes || []} onChange={(volumes) => setFormData({ ...formData, volumes })} t={t} />
            </TabsContent>
          </Tabs>
          <DialogFooter className="mt-6">
            <Button type="button" variant="outline" onClick={() => onOpenChange(false)}>{t('actions.cancel')}</Button>
            <Button type="submit" disabled={createContainer.isPending}>
              {createContainer.isPending && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
              {t('actions.createContainer')}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}