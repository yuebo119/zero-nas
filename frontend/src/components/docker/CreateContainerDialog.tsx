'use client';

// 创建容器对话框组件

import { useState } from 'react';
import { Plus, Minus, Loader2 } from 'lucide-react';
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
  Tabs,
  TabsContent,
  TabsList,
  TabsTrigger,
} from '@/components/ui/tabs';
import { useCreateContainer } from '@/hooks/useDocker';
import { toast } from 'sonner';
import type { CreateContainerRequest, PortMappingRequest, VolumeMountRequest } from '@/types/docker';

interface CreateContainerDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
}

// 端口映射配置组件
function PortMappingConfig({
  ports,
  onChange,
}: {
  ports: PortMappingRequest[];
  onChange: (ports: PortMappingRequest[]) => void;
}) {
  const addPort = () => {
    onChange([...ports, { containerPort: 80, hostPort: 8080, protocol: 'tcp' }]);
  };

  const removePort = (index: number) => {
    onChange(ports.filter((_, i) => i !== index));
  };

  const updatePort = (index: number, field: keyof PortMappingRequest, value: string | number) => {
    const newPorts = [...ports];
    newPorts[index] = { ...newPorts[index], [field]: value };
    onChange(newPorts);
  };

  return (
    <div className="space-y-3">
      <div className="flex items-center justify-between">
        <Label>端口映射</Label>
        <Button type="button" variant="outline" size="sm" onClick={addPort}>
          <Plus className="h-4 w-4 mr-1" />
          添加
        </Button>
      </div>
      {ports.length === 0 ? (
        <p className="text-sm text-muted-foreground">暂无端口映射配置</p>
      ) : (
        <div className="space-y-2">
          {ports.map((port, index) => (
            <div key={index} className="flex items-center gap-2">
              <Input
                type="number"
                placeholder="主机端口"
                value={port.hostPort}
                onChange={(e) => updatePort(index, 'hostPort', parseInt(e.target.value) || 0)}
                className="w-24"
              />
              <span className="text-muted-foreground">:</span>
              <Input
                type="number"
                placeholder="容器端口"
                value={port.containerPort}
                onChange={(e) => updatePort(index, 'containerPort', parseInt(e.target.value) || 0)}
                className="w-24"
              />
              <select
                value={port.protocol || 'tcp'}
                onChange={(e) => updatePort(index, 'protocol', e.target.value)}
                className="h-10 px-3 rounded-md border bg-background"
              >
                <option value="tcp">TCP</option>
                <option value="udp">UDP</option>
              </select>
              <Button
                type="button"
                variant="ghost"
                size="icon"
                onClick={() => removePort(index)}
                className="text-destructive"
              >
                <Minus className="h-4 w-4" />
              </Button>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}

// 环境变量配置组件
function EnvironmentConfig({
  environment,
  onChange,
}: {
  environment: Record<string, string>;
  onChange: (env: Record<string, string>) => void;
}) {
  const entries = Object.entries(environment);

  const addEnv = () => {
    onChange({ ...environment, [`VAR_${entries.length + 1}`]: '' });
  };

  const removeEnv = (key: string) => {
    const newEnv = { ...environment };
    delete newEnv[key];
    onChange(newEnv);
  };

  const updateEnv = (oldKey: string, newKey: string, value: string) => {
    const newEnv: Record<string, string> = {};
    for (const [k, v] of Object.entries(environment)) {
      if (k === oldKey) {
        newEnv[newKey] = value;
      } else {
        newEnv[k] = v;
      }
    }
    onChange(newEnv);
  };

  return (
    <div className="space-y-3">
      <div className="flex items-center justify-between">
        <Label>环境变量</Label>
        <Button type="button" variant="outline" size="sm" onClick={addEnv}>
          <Plus className="h-4 w-4 mr-1" />
          添加
        </Button>
      </div>
      {entries.length === 0 ? (
        <p className="text-sm text-muted-foreground">暂无环境变量配置</p>
      ) : (
        <div className="space-y-2">
          {entries.map(([key, value], index) => (
            <div key={index} className="flex items-center gap-2">
              <Input
                placeholder="变量名"
                value={key}
                onChange={(e) => updateEnv(key, e.target.value, value)}
                className="flex-1"
              />
              <span className="text-muted-foreground">=</span>
              <Input
                placeholder="值"
                value={value}
                onChange={(e) => updateEnv(key, key, e.target.value)}
                className="flex-1"
              />
              <Button
                type="button"
                variant="ghost"
                size="icon"
                onClick={() => removeEnv(key)}
                className="text-destructive"
              >
                <Minus className="h-4 w-4" />
              </Button>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}

// 卷挂载配置组件
function VolumeMountConfig({
  volumes,
  onChange,
}: {
  volumes: VolumeMountRequest[];
  onChange: (volumes: VolumeMountRequest[]) => void;
}) {
  const addVolume = () => {
    onChange([...volumes, { hostPath: '', containerPath: '', readOnly: false }]);
  };

  const removeVolume = (index: number) => {
    onChange(volumes.filter((_, i) => i !== index));
  };

  const updateVolume = (index: number, field: keyof VolumeMountRequest, value: string | boolean) => {
    const newVolumes = [...volumes];
    newVolumes[index] = { ...newVolumes[index], [field]: value };
    onChange(newVolumes);
  };

  return (
    <div className="space-y-3">
      <div className="flex items-center justify-between">
        <Label>卷挂载</Label>
        <Button type="button" variant="outline" size="sm" onClick={addVolume}>
          <Plus className="h-4 w-4 mr-1" />
          添加
        </Button>
      </div>
      {volumes.length === 0 ? (
        <p className="text-sm text-muted-foreground">暂无卷挂载配置</p>
      ) : (
        <div className="space-y-2">
          {volumes.map((volume, index) => (
            <div key={index} className="flex items-center gap-2">
              <Input
                placeholder="主机路径"
                value={volume.hostPath}
                onChange={(e) => updateVolume(index, 'hostPath', e.target.value)}
                className="flex-1"
              />
              <span className="text-muted-foreground">:</span>
              <Input
                placeholder="容器路径"
                value={volume.containerPath}
                onChange={(e) => updateVolume(index, 'containerPath', e.target.value)}
                className="flex-1"
              />
              <div className="flex items-center gap-1">
                <Switch
                  checked={volume.readOnly}
                  onCheckedChange={(checked) => updateVolume(index, 'readOnly', checked)}
                />
                <span className="text-xs text-muted-foreground">只读</span>
              </div>
              <Button
                type="button"
                variant="ghost"
                size="icon"
                onClick={() => removeVolume(index)}
                className="text-destructive"
              >
                <Minus className="h-4 w-4" />
              </Button>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}

export function CreateContainerDialog({ open, onOpenChange }: CreateContainerDialogProps) {
  const createContainer = useCreateContainer();
  
  const [formData, setFormData] = useState<CreateContainerRequest>({
    name: '',
    image: '',
    ports: [],
    environment: {},
    volumes: [],
    autoStart: true,
  });

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    
    if (!formData.name.trim()) {
      toast.error('请输入容器名称');
      return;
    }
    
    if (!formData.image.trim()) {
      toast.error('请输入镜像名称');
      return;
    }

    try {
      const result = await createContainer.mutateAsync(formData);
      if (result.success) {
        toast.success('容器创建成功', { description: `容器 ID: ${result.containerId}` });
        onOpenChange(false);
        // 重置表单
        setFormData({
          name: '',
          image: '',
          ports: [],
          environment: {},
          volumes: [],
          autoStart: true,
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
      <DialogContent className="max-w-2xl max-h-[90vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle>创建容器</DialogTitle>
          <DialogDescription>
            配置并创建新的 Docker 容器
          </DialogDescription>
        </DialogHeader>

        <form onSubmit={handleSubmit}>
          <Tabs defaultValue="basic" className="w-full">
            <TabsList className="grid w-full grid-cols-4">
              <TabsTrigger value="basic">基本信息</TabsTrigger>
              <TabsTrigger value="ports">端口映射</TabsTrigger>
              <TabsTrigger value="env">环境变量</TabsTrigger>
              <TabsTrigger value="volumes">卷挂载</TabsTrigger>
            </TabsList>

            <TabsContent value="basic" className="space-y-4 mt-4">
              <div className="space-y-2">
                <Label htmlFor="name">容器名称 *</Label>
                <Input
                  id="name"
                  placeholder="my-container"
                  value={formData.name}
                  onChange={(e) => setFormData({ ...formData, name: e.target.value })}
                />
              </div>
              <div className="space-y-2">
                <Label htmlFor="image">镜像 *</Label>
                <Input
                  id="image"
                  placeholder="nginx:latest"
                  value={formData.image}
                  onChange={(e) => setFormData({ ...formData, image: e.target.value })}
                />
                <p className="text-xs text-muted-foreground">
                  输入镜像名称和标签，如 nginx:latest
                </p>
              </div>
              <div className="flex items-center justify-between">
                <div className="space-y-0.5">
                  <Label>自动启动</Label>
                  <p className="text-xs text-muted-foreground">创建后自动启动容器</p>
                </div>
                <Switch
                  checked={formData.autoStart}
                  onCheckedChange={(checked) => setFormData({ ...formData, autoStart: checked })}
                />
              </div>
            </TabsContent>

            <TabsContent value="ports" className="mt-4">
              <PortMappingConfig
                ports={formData.ports || []}
                onChange={(ports) => setFormData({ ...formData, ports })}
              />
            </TabsContent>

            <TabsContent value="env" className="mt-4">
              <EnvironmentConfig
                environment={formData.environment || {}}
                onChange={(environment) => setFormData({ ...formData, environment })}
              />
            </TabsContent>

            <TabsContent value="volumes" className="mt-4">
              <VolumeMountConfig
                volumes={formData.volumes || []}
                onChange={(volumes) => setFormData({ ...formData, volumes })}
              />
            </TabsContent>
          </Tabs>

          <DialogFooter className="mt-6">
            <Button type="button" variant="outline" onClick={() => onOpenChange(false)}>
              取消
            </Button>
            <Button type="submit" disabled={createContainer.isPending}>
              {createContainer.isPending && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
              创建容器
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
