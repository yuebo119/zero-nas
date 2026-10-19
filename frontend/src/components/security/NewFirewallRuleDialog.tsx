'use client';

/**
 * 新建/编辑防火墙规则对话框
 * 
 * 支持创建和编辑防火墙规则，包含实时验证反馈。
 * 
 * @see 需求 6.2 - 用户填写规则名称、类型、IP 地址等信息
 * @see 需求 6.3 - 验证输入并创建规则
 * @see 需求 6.7 - 用户可以编辑现有规则
 */

import { useState, useEffect, useCallback, useMemo } from 'react';
import { useTranslations } from 'next-intl';
import { Loader2, AlertCircle } from 'lucide-react';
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
import { 
  validateFirewallRule, 
  isValidIPAddress, 
  isValidCIDR,
} from '@/lib/security-utils';
import type { FirewallRule, CreateFirewallRuleRequest, FirewallRuleType } from '@/types/security';

interface NewFirewallRuleDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onSubmit: (request: CreateFirewallRuleRequest) => Promise<void>;
  isSubmitting: boolean;
  editRule?: FirewallRule | null;
}

interface FormErrors {
  name?: string;
  type?: string;
  ipAddress?: string;
  ipRange?: string;
}

export function NewFirewallRuleDialog({
  open,
  onOpenChange,
  onSubmit,
  isSubmitting,
  editRule,
}: NewFirewallRuleDialogProps) {
  const t = useTranslations('security.newRule');
  const tCommon = useTranslations('common.actions');

  const [name, setName] = useState('');
  const [type, setType] = useState<FirewallRuleType>('Block');
  const [ipAddress, setIpAddress] = useState('');
  const [ipRange, setIpRange] = useState('');
  const [description, setDescription] = useState('');
  const [errors, setErrors] = useState<FormErrors>({});
  const [touched, setTouched] = useState<Record<string, boolean>>({});

  const resetForm = useCallback(() => {
    setName('');
    setType('Block');
    setIpAddress('');
    setIpRange('');
    setDescription('');
    setErrors({});
    setTouched({});
  }, []);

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
    setErrors({});
    setTouched({});
  }, [editRule, open, resetForm]);

  const validateField = useCallback((field: string, value: string) => {
    const newErrors: FormErrors = { ...errors };
    switch (field) {
      case 'name':
        if (!value.trim()) newErrors.name = t('ruleNameRequired');
        else delete newErrors.name;
        break;
      case 'ipAddress':
        if (!isValidIPAddress(value)) newErrors.ipAddress = t('ipAddressInvalid');
        else delete newErrors.ipAddress;
        break;
      case 'ipRange':
        if (value && !isValidCIDR(value)) newErrors.ipRange = t('ipRangeInvalid');
        else delete newErrors.ipRange;
        break;
    }
    setErrors(newErrors);
  }, [errors, t]);

  const handleBlur = useCallback((field: string) => {
    setTouched(prev => ({ ...prev, [field]: true }));
    switch (field) {
      case 'name': validateField('name', name); break;
      case 'ipAddress': validateField('ipAddress', ipAddress); break;
      case 'ipRange': validateField('ipRange', ipRange); break;
    }
  }, [name, ipAddress, ipRange, validateField]);

  const isFormValid = useMemo(() => {
    const request: CreateFirewallRuleRequest = {
      name, type, ipAddress,
      ipRange: ipRange || undefined,
      description: description || undefined,
    };
    return validateFirewallRule(request).valid;
  }, [name, type, ipAddress, ipRange, description]);

  const handleSubmit = useCallback(async (e: React.FormEvent) => {
    e.preventDefault();
    const request: CreateFirewallRuleRequest = {
      name, type, ipAddress,
      ipRange: ipRange || undefined,
      description: description || undefined,
    };
    const result = validateFirewallRule(request);
    if (!result.valid) {
      setErrors(result.errors);
      setTouched({ name: true, ipAddress: true, ipRange: true });
      return;
    }
    await onSubmit(request);
    resetForm();
    onOpenChange(false);
  }, [name, type, ipAddress, ipRange, description, onSubmit, onOpenChange, resetForm]);

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{editRule ? t('editTitle') : t('createTitle')}</DialogTitle>
          <DialogDescription>{t('description')}</DialogDescription>
        </DialogHeader>
        <form onSubmit={handleSubmit}>
          <div className="space-y-4 py-4">
            <div className="space-y-2">
              <Label htmlFor="name">{t('ruleName')} <span className="text-destructive">*</span></Label>
              <Input
                id="name"
                placeholder={t('ruleNamePlaceholder')}
                value={name}
                onChange={(e) => { setName(e.target.value); if (touched.name) validateField('name', e.target.value); }}
                onBlur={() => handleBlur('name')}
                disabled={isSubmitting}
                className={touched.name && errors.name ? 'border-destructive' : ''}
              />
              {touched.name && errors.name && (
                <p className="text-sm text-destructive flex items-center gap-1">
                  <AlertCircle className="h-3 w-3" />{errors.name}
                </p>
              )}
            </div>
            <div className="space-y-2">
              <Label>{t('ruleType')} <span className="text-destructive">*</span></Label>
              <Select value={type} onValueChange={(v) => setType(v as FirewallRuleType)} disabled={isSubmitting}>
                <SelectTrigger><SelectValue /></SelectTrigger>
                <SelectContent>
                  <SelectItem value="Block">{t('block')}</SelectItem>
                  <SelectItem value="Allow">{t('allow')}</SelectItem>
                </SelectContent>
              </Select>
            </div>
            <div className="space-y-2">
              <Label htmlFor="ipAddress">{t('ipAddress')} <span className="text-destructive">*</span></Label>
              <Input
                id="ipAddress"
                placeholder={t('ipAddressPlaceholder')}
                value={ipAddress}
                onChange={(e) => { setIpAddress(e.target.value); if (touched.ipAddress) validateField('ipAddress', e.target.value); }}
                onBlur={() => handleBlur('ipAddress')}
                disabled={isSubmitting}
                className={touched.ipAddress && errors.ipAddress ? 'border-destructive' : ''}
              />
              {touched.ipAddress && errors.ipAddress ? (
                <p className="text-sm text-destructive flex items-center gap-1">
                  <AlertCircle className="h-3 w-3" />{errors.ipAddress}
                </p>
              ) : (
                <p className="text-xs text-muted-foreground">{t('ipAddressHint')}</p>
              )}
            </div>
            <div className="space-y-2">
              <Label htmlFor="ipRange">{t('ipRange')}</Label>
              <Input
                id="ipRange"
                placeholder={t('ipRangePlaceholder')}
                value={ipRange}
                onChange={(e) => { setIpRange(e.target.value); if (touched.ipRange) validateField('ipRange', e.target.value); }}
                onBlur={() => handleBlur('ipRange')}
                disabled={isSubmitting}
                className={touched.ipRange && errors.ipRange ? 'border-destructive' : ''}
              />
              {touched.ipRange && errors.ipRange && (
                <p className="text-sm text-destructive flex items-center gap-1">
                  <AlertCircle className="h-3 w-3" />{errors.ipRange}
                </p>
              )}
            </div>
            <div className="space-y-2">
              <Label htmlFor="description">{t('descriptionLabel')}</Label>
              <Input
                id="description"
                placeholder={t('descriptionPlaceholder')}
                value={description}
                onChange={(e) => setDescription(e.target.value)}
                disabled={isSubmitting}
              />
            </div>
          </div>
          <DialogFooter>
            <Button type="button" variant="outline" onClick={() => onOpenChange(false)} disabled={isSubmitting}>{tCommon('cancel')}</Button>
            <Button type="submit" disabled={!isFormValid || isSubmitting}>
              {isSubmitting ? (<><Loader2 className="h-4 w-4 mr-2 animate-spin" />{t('saving')}</>) : (editRule ? t('save') : t('create'))}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
