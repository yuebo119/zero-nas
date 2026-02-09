'use client';

// 新建/编辑备份计划对话框

import { useState, useEffect } from 'react';
import { Loader2, Search } from 'lucide-react';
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
import { DirectoryPicker } from '@/components/common';
import type { BackupPlan, CreateBackupPlanRequest, BackupType, ScheduleFrequency } from '@/types/backup';

interface NewBackupPlanDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onSubmit: (request: CreateBackupPlanRequest) => Promise<void>;
  isSubmitting: boolean;
  editPlan?: BackupPlan | null;
}

export function NewBackupPlanDialog({ open, onOpenChange, onSubmit, isSubmitting, editPlan }: NewBackupPlanDialogProps) {
  const t = useTranslations('backup');
  const [name, setName] = useState('');
  const [sourcePath, setSourcePath] = useState('');
  const [destinationPath, setDestinationPath] = useState('');
  const [type, setType] = useState<BackupType>('Full');
  const [frequency, setFrequency] = useState<ScheduleFrequency>('Daily');
  const [hour, setHour] = useState(2);
  const [minute, setMinute] = useState(0);
  const [dayOfWeek, setDayOfWeek] = useState(0);
  const [dayOfMonth, setDayOfMonth] = useState(1);
  const [retentionDays, setRetentionDays] = useState(30);
  const [maxVersions, setMaxVersions] = useState(10);
  const [showSourcePicker, setShowSourcePicker] = useState(false);
  const [showDestPicker, setShowDestPicker] = useState(false);

  useEffect(() => {
    if (editPlan) {
      setName(editPlan.name); setSourcePath(editPlan.sourcePath); setDestinationPath(editPlan.destinationPath);
      setType(editPlan.type); setFrequency(editPlan.schedule.frequency); setHour(editPlan.schedule.hour);
      setMinute(editPlan.schedule.minute); setDayOfWeek(editPlan.schedule.dayOfWeek ?? 0);
      setDayOfMonth(editPlan.schedule.dayOfMonth ?? 1); setRetentionDays(editPlan.retentionDays); setMaxVersions(editPlan.maxVersions);
    } else { resetForm(); }
  }, [editPlan, open]);

  const resetForm = () => {
    setName(''); setSourcePath(''); setDestinationPath(''); setType('Full'); setFrequency('Daily');
    setHour(2); setMinute(0); setDayOfWeek(0); setDayOfMonth(1); setRetentionDays(30); setMaxVersions(10);
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    await onSubmit({
      name, sourcePath, destinationPath, type,
      schedule: { frequency, hour, minute, dayOfWeek: frequency === 'Weekly' ? dayOfWeek : undefined, dayOfMonth: frequency === 'Monthly' ? dayOfMonth : undefined },
      retentionDays, maxVersions,
    });
    resetForm(); onOpenChange(false);
  };

  const dayKeys = ['schedule.sun', 'schedule.mon', 'schedule.tue', 'schedule.wed', 'schedule.thu', 'schedule.fri', 'schedule.sat'] as const;

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-lg">
        <DialogHeader>
          <DialogTitle>{editPlan ? t('newPlan.editTitle') : t('newPlan.title')}</DialogTitle>
          <DialogDescription>{t('newPlan.description')}</DialogDescription>
        </DialogHeader>
        <form onSubmit={handleSubmit}>
          <div className="space-y-4 py-4">
            <div className="space-y-2">
              <Label htmlFor="name">{t('newPlan.planName')}</Label>
              <Input id="name" placeholder={t('newPlan.planNamePlaceholder')} value={name} onChange={(e) => setName(e.target.value)} disabled={isSubmitting} required />
            </div>
            <div className="space-y-2">
              <Label htmlFor="sourcePath">{t('newPlan.sourcePath')}</Label>
              <div className="flex gap-2">
                <Input id="sourcePath" placeholder={t('newPlan.sourcePathPlaceholder')} value={sourcePath} onChange={(e) => setSourcePath(e.target.value)} disabled={isSubmitting} required className="flex-1" />
                <Button type="button" variant="outline" onClick={() => setShowSourcePicker(true)} disabled={isSubmitting}><Search className="h-4 w-4 mr-1" />{t('actions.browse')}</Button>
              </div>
            </div>
            <div className="space-y-2">
              <Label htmlFor="destinationPath">{t('newPlan.destinationPath')}</Label>
              <div className="flex gap-2">
                <Input id="destinationPath" placeholder={t('newPlan.destinationPathPlaceholder')} value={destinationPath} onChange={(e) => setDestinationPath(e.target.value)} disabled={isSubmitting} required className="flex-1" />
                <Button type="button" variant="outline" onClick={() => setShowDestPicker(true)} disabled={isSubmitting}><Search className="h-4 w-4 mr-1" />{t('actions.browse')}</Button>
              </div>
            </div>
            <div className="grid grid-cols-2 gap-4">
              <div className="space-y-2">
                <Label>{t('newPlan.backupType')}</Label>
                <Select value={type} onValueChange={(v) => setType(v as BackupType)}>
                  <SelectTrigger><SelectValue /></SelectTrigger>
                  <SelectContent>
                    <SelectItem value="Full">{t('plan.fullBackup')}</SelectItem>
                    <SelectItem value="Incremental">{t('plan.incrementalBackup')}</SelectItem>
                  </SelectContent>
                </Select>
              </div>
              <div className="space-y-2">
                <Label>{t('schedule.frequency')}</Label>
                <Select value={frequency} onValueChange={(v) => setFrequency(v as ScheduleFrequency)}>
                  <SelectTrigger><SelectValue /></SelectTrigger>
                  <SelectContent>
                    <SelectItem value="Hourly">{t('schedule.hourly')}</SelectItem>
                    <SelectItem value="Daily">{t('schedule.daily')}</SelectItem>
                    <SelectItem value="Weekly">{t('schedule.weekly')}</SelectItem>
                    <SelectItem value="Monthly">{t('schedule.monthly')}</SelectItem>
                  </SelectContent>
                </Select>
              </div>
            </div>

            <div className="grid grid-cols-2 gap-4">
              <div className="space-y-2">
                <Label>{t('schedule.executionTime')}</Label>
                <div className="flex gap-2">
                  <Input type="number" min={0} max={23} value={hour} onChange={(e) => setHour(parseInt(e.target.value) || 0)} disabled={isSubmitting} className="w-20" />
                  <span className="self-center">:</span>
                  <Input type="number" min={0} max={59} value={minute} onChange={(e) => setMinute(parseInt(e.target.value) || 0)} disabled={isSubmitting} className="w-20" />
                </div>
              </div>
              {frequency === 'Weekly' && (
                <div className="space-y-2">
                  <Label>{t('schedule.dayOfWeek')}</Label>
                  <Select value={dayOfWeek.toString()} onValueChange={(v) => setDayOfWeek(parseInt(v))}>
                    <SelectTrigger><SelectValue /></SelectTrigger>
                    <SelectContent>
                      {dayKeys.map((key, i) => (<SelectItem key={i} value={i.toString()}>{t(key)}</SelectItem>))}
                    </SelectContent>
                  </Select>
                </div>
              )}
              {frequency === 'Monthly' && (
                <div className="space-y-2">
                  <Label>{t('schedule.dayOfMonth')}</Label>
                  <Input type="number" min={1} max={31} value={dayOfMonth} onChange={(e) => setDayOfMonth(parseInt(e.target.value) || 1)} disabled={isSubmitting} />
                </div>
              )}
            </div>
            <div className="grid grid-cols-2 gap-4">
              <div className="space-y-2">
                <Label htmlFor="retentionDays">{t('newPlan.retentionDays')}</Label>
                <Input id="retentionDays" type="number" min={1} value={retentionDays} onChange={(e) => setRetentionDays(parseInt(e.target.value) || 30)} disabled={isSubmitting} />
              </div>
              <div className="space-y-2">
                <Label htmlFor="maxVersions">{t('newPlan.maxVersions')}</Label>
                <Input id="maxVersions" type="number" min={1} value={maxVersions} onChange={(e) => setMaxVersions(parseInt(e.target.value) || 10)} disabled={isSubmitting} />
              </div>
            </div>
          </div>
          <DialogFooter>
            <Button type="button" variant="outline" onClick={() => onOpenChange(false)} disabled={isSubmitting}>{t('actions.cancel')}</Button>
            <Button type="submit" disabled={!name || !sourcePath || !destinationPath || isSubmitting}>
              {isSubmitting ? (<><Loader2 className="h-4 w-4 mr-2 animate-spin" />{t('actions.saving')}</>) : (editPlan ? t('actions.save') : t('actions.create'))}
            </Button>
          </DialogFooter>
        </form>
        <DirectoryPicker open={showSourcePicker} onOpenChange={setShowSourcePicker} onSelect={(path) => setSourcePath(path)} initialPath={sourcePath} title={t('newPlan.selectSourceDir')} description={t('newPlan.selectSourceDirDesc')} />
        <DirectoryPicker open={showDestPicker} onOpenChange={setShowDestPicker} onSelect={(path) => setDestinationPath(path)} initialPath={destinationPath} title={t('newPlan.selectDestDir')} description={t('newPlan.selectDestDirDesc')} />
      </DialogContent>
    </Dialog>
  );
}