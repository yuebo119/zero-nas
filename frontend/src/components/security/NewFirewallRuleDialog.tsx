'use client';

// 新建/编辑防火墙规则对话框

import { useState, useEffect } from 'react';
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
import type { FirewallRule, CreateFirewallRuleRequest, FirewallRuleType } from '@/types/security';

interface NewFirewallRuleDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onSubmit: (request: CreateFirewallRuleRequest) => Promise<void>;
  isSubmitting: boolean;
  editRule?: FirewallRule | null;
}

export function NewFirewallRuleDialog({
  open,
  onOpenChange,
  onSubmit,
  isSubmitting,
  editRule,
}: NewFirewallRuleDialogProps) {
  const [name, setName] = useState('');
  const [type, setType] = useState<FirewallRuleType>('Block');
  const [ipAddress, setIpAddress] = useState('');
  const [ipRange, setIpRange] = useState('');
  const [description, setDescription] = useState('');

  useEffect(() => {
    if (editRule) {
      setName(editRule.name);
      setType(editRule.type);
      setIpAddress(editRule.ipAddress);
      setIpRange(editRule.ipRange || '');
      setDescription(editRule.description || '');
    } else {
      resetForm();
    }
  }, [editRule, open]);

  const resetForm = () => {
    setName('');
    setType('Block');
    setIpAddress('');
    setIpRange('');
    setDescription('');
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    
    await onSubmit({
      name,
      type,
      ipAddress,
      ipRange: ipRange || undefined,
      description: description || undefined,
    });
    
    resetForm();
    onOpenChange(false);
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{editRule ? '编辑防火墙规则' : '新建防火墙规则'}</DialogTitle>
          <DialogDescription>
            配置 IP 地址的访问权限
          </DialogDescription>
        </DialogHeader>

        <form onSubmit={handleSubmit}>
          <div className="space-y-4 py-4">
            <div className="space-y-2">
              <Label htmlFor="name">规则名称</Label>
              <Input
                id="name"
                placeholder="例如：阻止恶意 IP"
                value={name}
                onChange={(e) => setName(e.target.value)}
                disabled={isSubmitting}
                required
              />
            </div>

            <div className="space-y-2">
              <Label>规则类型</Label>
              <Select value={type} onValueChange={(v) => setType(v as FirewallRuleType)}>
                <SelectTrigger>
                  <SelectValue />
                </SelectTrigger>
                <SelectContent>
                  <SelectItem value="Block">阻止</SelectItem>
                  <SelectItem value="Allow">允许</SelectItem>
                </SelectContent>
              </Select>
            </div>

            <div className="space-y-2">
              <Label htmlFor="ipAddress">IP 地址</Label>
              <Input
                id="ipAddress"
                placeholder="例如：192.168.1.100 或 *"
                value={ipAddress}
                onChange={(e) => setIpAddress(e.target.value)}
                disabled={isSubmitting}
                required
              />
              <p className="text-xs text-muted-foreground">
                使用 * 匹配所有 IP 地址
              </p>
            </div>

            <div className="space-y-2">
              <Label htmlFor="ipRange">IP 范围（可选）</Label>
              <Input
                id="ipRange"
                placeholder="例如：192.168.1.0/24"
                value={ipRange}
                onChange={(e) => setIpRange(e.target.value)}
                disabled={isSubmitting}
              />
            </div>

            <div className="space-y-2">
              <Label htmlFor="description">描述（可选）</Label>
              <Input
                id="description"
                placeholder="规则描述"
                value={description}
                onChange={(e) => setDescription(e.target.value)}
                disabled={isSubmitting}
              />
            </div>
          </div>

          <DialogFooter>
            <Button
              type="button"
              variant="outline"
              onClick={() => onOpenChange(false)}
              disabled={isSubmitting}
            >
              取消
            </Button>
            <Button type="submit" disabled={!name || !ipAddress || isSubmitting}>
              {isSubmitting ? (
                <>
                  <Loader2 className="h-4 w-4 mr-2 animate-spin" />
                  保存中...
                </>
              ) : (
                editRule ? '保存' : '创建'
              )}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
