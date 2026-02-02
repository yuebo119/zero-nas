'use client';

// 新建/编辑备份计划对话框

import { useState, useEffect } from 'react';
import { Loader2, Search } from 'lucide-react';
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
import { DirectoryPicker } from '@/components/common';
import type { BackupPlan, CreateBackupPlanRequest, BackupType, ScheduleFrequency } from '@/types/backup';

interface NewBackupPlanDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onSubmit: (request: CreateBackupPlanRequest) => Promise<void>;
  isSubmitting: boolean;
  editPlan?: BackupPlan | null;
}

export function NewBackupPlanDialog({
  open,
  onOpenChange,
  onSubmit,
  isSubmitting,
  editPlan,
}: NewBackupPlanDialogProps) {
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
      setName(editPlan.name);
      setSourcePath(editPlan.sourcePath);
      setDestinationPath(editPlan.destinationPath);
      setType(editPlan.type);
      setFrequency(editPlan.schedule.frequency);
      setHour(editPlan.schedule.hour);
      setMinute(editPlan.schedule.minute);
      setDayOfWeek(editPlan.schedule.dayOfWeek ?? 0);
      setDayOfMonth(editPlan.schedule.dayOfMonth ?? 1);
      setRetentionDays(editPlan.retentionDays);
      setMaxVersions(editPlan.maxVersions);
    } else {
      resetForm();
    }
  }, [editPlan, open]);

  const resetForm = () => {
    setName('');
    setSourcePath('');
    setDestinationPath('');
    setType('Full');
    setFrequency('Daily');
    setHour(2);
    setMinute(0);
    setDayOfWeek(0);
    setDayOfMonth(1);
    setRetentionDays(30);
    setMaxVersions(10);
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    
    await onSubmit({
      name,
      sourcePath,
      destinationPath,
      type,
      schedule: {
        frequency,
        hour,
        minute,
        dayOfWeek: frequency === 'Weekly' ? dayOfWeek : undefined,
        dayOfMonth: frequency === 'Monthly' ? dayOfMonth : undefined,
      },
      retentionDays,
      maxVersions,
    });
    
    resetForm();
    onOpenChange(false);
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-lg">
        <DialogHeader>
          <DialogTitle>{editPlan ? '编辑备份计划' : '新建备份计划'}</DialogTitle>
          <DialogDescription>
            配置备份计划的源目录、目标目录和调度策略
          </DialogDescription>
        </DialogHeader>

        <form onSubmit={handleSubmit}>
          <div className="space-y-4 py-4">
            <div className="space-y-2">
              <Label htmlFor="name">计划名称</Label>
              <Input
                id="name"
                placeholder="我的备份计划"
                value={name}
                onChange={(e) => setName(e.target.value)}
                disabled={isSubmitting}
                required
              />
            </div>

            <div className="space-y-2">
              <Label htmlFor="sourcePath">源目录</Label>
              <div className="flex gap-2">
                <Input
                  id="sourcePath"
                  placeholder="点击浏览按钮选择目录..."
                  value={sourcePath}
                  onChange={(e) => setSourcePath(e.target.value)}
                  disabled={isSubmitting}
                  required
                  className="flex-1"
                />
                <Button
                  type="button"
                  variant="outline"
                  onClick={() => setShowSourcePicker(true)}
                  disabled={isSubmitting}
                >
                  <Search className="h-4 w-4 mr-1" />
                  浏览
                </Button>
              </div>
            </div>

            <div className="space-y-2">
              <Label htmlFor="destinationPath">目标目录</Label>
              <div className="flex gap-2">
                <Input
                  id="destinationPath"
                  placeholder="点击浏览按钮选择目录..."
                  value={destinationPath}
                  onChange={(e) => setDestinationPath(e.target.value)}
                  disabled={isSubmitting}
                  required
                  className="flex-1"
                />
                <Button
                  type="button"
                  variant="outline"
                  onClick={() => setShowDestPicker(true)}
                  disabled={isSubmitting}
                >
                  <Search className="h-4 w-4 mr-1" />
                  浏览
                </Button>
              </div>
            </div>

            <div className="grid grid-cols-2 gap-4">
              <div className="space-y-2">
                <Label>备份类型</Label>
                <Select value={type} onValueChange={(v) => setType(v as BackupType)}>
                  <SelectTrigger>
                    <SelectValue />
                  </SelectTrigger>
                  <SelectContent>
                    <SelectItem value="Full">完整备份</SelectItem>
                    <SelectItem value="Incremental">增量备份</SelectItem>
                  </SelectContent>
                </Select>
              </div>

              <div className="space-y-2">
                <Label>调度频率</Label>
                <Select value={frequency} onValueChange={(v) => setFrequency(v as ScheduleFrequency)}>
                  <SelectTrigger>
                    <SelectValue />
                  </SelectTrigger>
                  <SelectContent>
                    <SelectItem value="Hourly">每小时</SelectItem>
                    <SelectItem value="Daily">每天</SelectItem>
                    <SelectItem value="Weekly">每周</SelectItem>
                    <SelectItem value="Monthly">每月</SelectItem>
                  </SelectContent>
                </Select>
              </div>
            </div>

            <div className="grid grid-cols-2 gap-4">
              <div className="space-y-2">
                <Label>执行时间</Label>
                <div className="flex gap-2">
                  <Input
                    type="number"
                    min={0}
                    max={23}
                    value={hour}
                    onChange={(e) => setHour(parseInt(e.target.value) || 0)}
                    disabled={isSubmitting}
                    className="w-20"
                  />
                  <span className="self-center">:</span>
                  <Input
                    type="number"
                    min={0}
                    max={59}
                    value={minute}
                    onChange={(e) => setMinute(parseInt(e.target.value) || 0)}
                    disabled={isSubmitting}
                    className="w-20"
                  />
                </div>
              </div>

              {frequency === 'Weekly' && (
                <div className="space-y-2">
                  <Label>星期</Label>
                  <Select value={dayOfWeek.toString()} onValueChange={(v) => setDayOfWeek(parseInt(v))}>
                    <SelectTrigger>
                      <SelectValue />
                    </SelectTrigger>
                    <SelectContent>
                      <SelectItem value="0">周日</SelectItem>
                      <SelectItem value="1">周一</SelectItem>
                      <SelectItem value="2">周二</SelectItem>
                      <SelectItem value="3">周三</SelectItem>
                      <SelectItem value="4">周四</SelectItem>
                      <SelectItem value="5">周五</SelectItem>
                      <SelectItem value="6">周六</SelectItem>
                    </SelectContent>
                  </Select>
                </div>
              )}

              {frequency === 'Monthly' && (
                <div className="space-y-2">
                  <Label>日期</Label>
                  <Input
                    type="number"
                    min={1}
                    max={31}
                    value={dayOfMonth}
                    onChange={(e) => setDayOfMonth(parseInt(e.target.value) || 1)}
                    disabled={isSubmitting}
                  />
                </div>
              )}
            </div>

            <div className="grid grid-cols-2 gap-4">
              <div className="space-y-2">
                <Label htmlFor="retentionDays">保留天数</Label>
                <Input
                  id="retentionDays"
                  type="number"
                  min={1}
                  value={retentionDays}
                  onChange={(e) => setRetentionDays(parseInt(e.target.value) || 30)}
                  disabled={isSubmitting}
                />
              </div>

              <div className="space-y-2">
                <Label htmlFor="maxVersions">最大版本数</Label>
                <Input
                  id="maxVersions"
                  type="number"
                  min={1}
                  value={maxVersions}
                  onChange={(e) => setMaxVersions(parseInt(e.target.value) || 10)}
                  disabled={isSubmitting}
                />
              </div>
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
            <Button type="submit" disabled={!name || !sourcePath || !destinationPath || isSubmitting}>
              {isSubmitting ? (
                <>
                  <Loader2 className="h-4 w-4 mr-2 animate-spin" />
                  保存中...
                </>
              ) : (
                editPlan ? '保存' : '创建'
              )}
            </Button>
          </DialogFooter>
        </form>

        {/* 源目录选择器 */}
        <DirectoryPicker
          open={showSourcePicker}
          onOpenChange={setShowSourcePicker}
          onSelect={(path) => setSourcePath(path)}
          initialPath={sourcePath}
          title="选择源目录"
          description="选择需要备份的源目录"
        />

        {/* 目标目录选择器 */}
        <DirectoryPicker
          open={showDestPicker}
          onOpenChange={setShowDestPicker}
          onSelect={(path) => setDestinationPath(path)}
          initialPath={destinationPath}
          title="选择目标目录"
          description="选择备份文件的存储目录"
        />
      </DialogContent>
    </Dialog>
  );
}
