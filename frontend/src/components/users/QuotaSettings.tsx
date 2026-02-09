'use client';

/**
 * 配额设置组件
 * 提供存储配额滑块、单文件限制设置、无限存储开关
 * 
 * Requirements: 8.6
 */

import { useState, useCallback, useMemo, useEffect } from 'react';
import { useTranslations } from 'next-intl';
import { Label } from '@/components/ui/label';
import { Slider } from '@/components/ui/slider';
import { Switch } from '@/components/ui/switch';
import { Input } from '@/components/ui/input';
import { Badge } from '@/components/ui/badge';
import { Progress } from '@/components/ui/progress';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import {
  Tooltip,
  TooltipContent,
  TooltipProvider,
  TooltipTrigger,
} from '@/components/ui/tooltip';
import { cn } from '@/lib/utils';
import { formatStorageSize } from '@/hooks/useQuota';
import {
  HardDrive,
  FileUp,
  Infinity,
  AlertTriangle,
  Info,
} from 'lucide-react';
import { UserRole, DefaultRoleQuotas } from '@/types/user';

/**
 * 配额设置值
 */
export interface QuotaSettingsValue {
  /** 存储配额（字节），-1 表示无限 */
  storageLimit: number;
  /** 单文件大小限制（字节），-1 表示无限 */
  singleFileLimit: number;
  /** 是否无限存储 */
  unlimitedStorage: boolean;
}

/**
 * 配额设置组件 Props
 */
interface QuotaSettingsProps {
  /** 当前配额值 */
  value: QuotaSettingsValue;
  /** 配额变更回调 */
  onChange: (value: QuotaSettingsValue) => void;
  /** 当前已使用存储（字节），用于显示进度 */
  storageUsed?: number;
  /** 用户角色，用于显示默认值提示 */
  role?: UserRole;
  /** 是否禁用 */
  disabled?: boolean;
  /** 是否显示使用进度 */
  showUsageProgress?: boolean;
  /** 是否紧凑模式 */
  compact?: boolean;
  /** 自定义类名 */
  className?: string;
}

/**
 * 存储单位选项
 */
const STORAGE_UNITS = [
  { value: 'MB', label: 'MB', bytes: 1024 * 1024 },
  { value: 'GB', label: 'GB', bytes: 1024 * 1024 * 1024 },
  { value: 'TB', label: 'TB', bytes: 1024 * 1024 * 1024 * 1024 },
] as const;

/**
 * 预设存储配额选项（GB）
 */
const PRESET_QUOTAS = [1, 5, 10, 50, 100, 200, 500, 1000];

/**
 * 预设单文件限制选项（MB）
 */
const PRESET_FILE_LIMITS = [10, 50, 100, 500, 1024, 2048, 5120, 10240];

/**
 * 将字节转换为指定单位的值
 */
function bytesToUnit(bytes: number, unit: string): number {
  const unitInfo = STORAGE_UNITS.find((u) => u.value === unit);
  if (!unitInfo || bytes < 0) return 0;
  return bytes / unitInfo.bytes;
}

/**
 * 将指定单位的值转换为字节
 */
function unitToBytes(value: number, unit: string): number {
  const unitInfo = STORAGE_UNITS.find((u) => u.value === unit);
  if (!unitInfo) return 0;
  return Math.round(value * unitInfo.bytes);
}

/**
 * 根据字节数自动选择合适的单位
 */
function autoSelectUnit(bytes: number): string {
  if (bytes < 0) return 'GB';
  if (bytes >= 1024 * 1024 * 1024 * 1024) return 'TB';
  if (bytes >= 1024 * 1024 * 1024) return 'GB';
  return 'MB';
}

/**
 * 配额设置组件
 */
export function QuotaSettings({
  value,
  onChange,
  storageUsed = 0,
  role,
  disabled = false,
  showUsageProgress = true,
  compact = false,
  className,
}: QuotaSettingsProps) {
  const t = useTranslations('users');
  // 存储配额单位
  const [storageUnit, setStorageUnit] = useState(() =>
    autoSelectUnit(value.storageLimit)
  );
  // 单文件限制单位
  const [fileLimitUnit, setFileLimitUnit] = useState(() =>
    autoSelectUnit(value.singleFileLimit)
  );

  // 存储配额输入值
  const [storageInputValue, setStorageInputValue] = useState(() =>
    value.unlimitedStorage ? '' : bytesToUnit(value.storageLimit, storageUnit).toString()
  );
  // 单文件限制输入值
  const [fileLimitInputValue, setFileLimitInputValue] = useState(() =>
    value.singleFileLimit < 0 ? '' : bytesToUnit(value.singleFileLimit, fileLimitUnit).toString()
  );

  // 同步外部值变化
  useEffect(() => {
    if (value.unlimitedStorage) {
      setStorageInputValue('');
    } else {
      const unit = autoSelectUnit(value.storageLimit);
      setStorageUnit(unit);
      setStorageInputValue(bytesToUnit(value.storageLimit, unit).toString());
    }
  }, [value.storageLimit, value.unlimitedStorage]);

  useEffect(() => {
    if (value.singleFileLimit < 0) {
      setFileLimitInputValue('');
    } else {
      const unit = autoSelectUnit(value.singleFileLimit);
      setFileLimitUnit(unit);
      setFileLimitInputValue(bytesToUnit(value.singleFileLimit, unit).toString());
    }
  }, [value.singleFileLimit]);

  // 角色默认配额
  const roleDefaults = useMemo(() => {
    if (!role) return null;
    return DefaultRoleQuotas[role];
  }, [role]);

  // 使用百分比
  const usagePercent = useMemo(() => {
    if (value.unlimitedStorage || value.storageLimit <= 0) return 0;
    return Math.min(100, (storageUsed / value.storageLimit) * 100);
  }, [storageUsed, value.storageLimit, value.unlimitedStorage]);

  // 处理无限存储开关
  const handleUnlimitedChange = useCallback(
    (checked: boolean) => {
      onChange({
        ...value,
        unlimitedStorage: checked,
        storageLimit: checked ? -1 : (roleDefaults?.storageLimit ?? 100 * 1024 * 1024 * 1024),
      });
    },
    [onChange, value, roleDefaults]
  );

  // 处理存储配额变更
  const handleStorageChange = useCallback(
    (inputValue: string) => {
      setStorageInputValue(inputValue);
      const numValue = parseFloat(inputValue);
      if (!isNaN(numValue) && numValue > 0) {
        const bytes = unitToBytes(numValue, storageUnit);
        onChange({
          ...value,
          storageLimit: bytes,
          unlimitedStorage: false,
        });
      }
    },
    [onChange, value, storageUnit]
  );

  // 处理存储单位变更
  const handleStorageUnitChange = useCallback(
    (unit: string) => {
      const currentBytes = value.storageLimit;
      setStorageUnit(unit);
      if (currentBytes > 0) {
        setStorageInputValue(bytesToUnit(currentBytes, unit).toString());
      }
    },
    [value.storageLimit]
  );

  // 处理单文件限制变更
  const handleFileLimitChange = useCallback(
    (inputValue: string) => {
      setFileLimitInputValue(inputValue);
      if (inputValue === '' || inputValue === '-1') {
        onChange({
          ...value,
          singleFileLimit: -1,
        });
      } else {
        const numValue = parseFloat(inputValue);
        if (!isNaN(numValue) && numValue > 0) {
          const bytes = unitToBytes(numValue, fileLimitUnit);
          onChange({
            ...value,
            singleFileLimit: bytes,
          });
        }
      }
    },
    [onChange, value, fileLimitUnit]
  );

  // 处理单文件限制单位变更
  const handleFileLimitUnitChange = useCallback(
    (unit: string) => {
      const currentBytes = value.singleFileLimit;
      setFileLimitUnit(unit);
      if (currentBytes > 0) {
        setFileLimitInputValue(bytesToUnit(currentBytes, unit).toString());
      }
    },
    [value.singleFileLimit]
  );

  // 处理预设配额选择
  const handlePresetQuotaSelect = useCallback(
    (gb: number) => {
      const bytes = gb * 1024 * 1024 * 1024;
      setStorageUnit('GB');
      setStorageInputValue(gb.toString());
      onChange({
        ...value,
        storageLimit: bytes,
        unlimitedStorage: false,
      });
    },
    [onChange, value]
  );

  // 处理预设文件限制选择
  const handlePresetFileLimitSelect = useCallback(
    (mb: number) => {
      const bytes = mb * 1024 * 1024;
      if (mb >= 1024) {
        setFileLimitUnit('GB');
        setFileLimitInputValue((mb / 1024).toString());
      } else {
        setFileLimitUnit('MB');
        setFileLimitInputValue(mb.toString());
      }
      onChange({
        ...value,
        singleFileLimit: bytes,
      });
    },
    [onChange, value]
  );

  return (
    <div className={cn('space-y-6', className)}>
      {/* 无限存储开关 */}
      <div className="flex items-center justify-between">
        <div className="flex items-center gap-2">
          <Infinity className="h-4 w-4 text-muted-foreground" />
          <Label htmlFor="unlimited-storage" className="font-medium">
            {t('quota.unlimitedStorage')}
          </Label>
          <TooltipProvider>
            <Tooltip>
              <TooltipTrigger asChild>
                <Info className="h-3.5 w-3.5 text-muted-foreground cursor-help" />
              </TooltipTrigger>
              <TooltipContent>
                <p>{t('quota.unlimitedStorageTooltip')}</p>
              </TooltipContent>
            </Tooltip>
          </TooltipProvider>
        </div>
        <Switch
          id="unlimited-storage"
          checked={value.unlimitedStorage}
          onCheckedChange={handleUnlimitedChange}
          disabled={disabled}
        />
      </div>

      {/* 存储配额设置 */}
      {!value.unlimitedStorage && (
        <div className="space-y-3">
          <div className="flex items-center gap-2">
            <HardDrive className="h-4 w-4 text-muted-foreground" />
            <Label className="font-medium">{t('quota.storageQuota')}</Label>
            {roleDefaults && (
              <Badge variant="outline" className="text-xs">
                {t('quota.defaultQuota', { value: formatStorageSize(roleDefaults.storageLimit) })}
              </Badge>
            )}
          </div>

          {/* 配额输入 */}
          <div className="flex items-center gap-2">
            <Input
              type="number"
              value={storageInputValue}
              onChange={(e) => handleStorageChange(e.target.value)}
              placeholder={t('quota.inputPlaceholder')}
              min="1"
              disabled={disabled}
              className="flex-1"
            />
            <Select
              value={storageUnit}
              onValueChange={handleStorageUnitChange}
              disabled={disabled}
            >
              <SelectTrigger className="w-20">
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {STORAGE_UNITS.map((unit) => (
                  <SelectItem key={unit.value} value={unit.value}>
                    {unit.label}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>

          {/* 预设配额快捷选择 */}
          {!compact && (
            <div className="flex flex-wrap gap-1.5">
              {PRESET_QUOTAS.map((gb) => (
                <Badge
                  key={gb}
                  variant={
                    value.storageLimit === gb * 1024 * 1024 * 1024
                      ? 'default'
                      : 'outline'
                  }
                  className="cursor-pointer hover:bg-primary/10"
                  onClick={() => !disabled && handlePresetQuotaSelect(gb)}
                >
                  {gb >= 1000 ? `${gb / 1000} TB` : `${gb} GB`}
                </Badge>
              ))}
            </div>
          )}

          {/* 使用进度 */}
          {showUsageProgress && storageUsed > 0 && (
            <div className="space-y-1.5">
              <div className="flex items-center justify-between text-xs">
                <span className="text-muted-foreground">{t('quota.used')}</span>
                <span className="font-medium">
                  {formatStorageSize(storageUsed)} / {formatStorageSize(value.storageLimit)}
                </span>
              </div>
              <Progress
                value={usagePercent}
                className={cn(
                  'h-1.5',
                  usagePercent > 90 && '[&>div]:bg-destructive',
                  usagePercent > 75 && usagePercent <= 90 && '[&>div]:bg-yellow-500'
                )}
              />
              {usagePercent > 75 && (
                <div className="flex items-center gap-1 text-xs text-yellow-600">
                  <AlertTriangle className="h-3 w-3" />
                  <span>
                    {usagePercent > 90 ? t('quota.storageTight') : t('quota.storageLow')}
                  </span>
                </div>
              )}
            </div>
          )}
        </div>
      )}

      {/* 单文件大小限制 */}
      <div className="space-y-3">
        <div className="flex items-center gap-2">
          <FileUp className="h-4 w-4 text-muted-foreground" />
          <Label className="font-medium">{t('quota.singleFileLimit')}</Label>
          {roleDefaults && (
            <Badge variant="outline" className="text-xs">
              {t('quota.defaultQuota', { value: roleDefaults.singleFileLimit < 0
                ? t('quota.unlimited')
                : formatStorageSize(roleDefaults.singleFileLimit) })}
            </Badge>
          )}
        </div>

        {/* 文件限制输入 */}
        <div className="flex items-center gap-2">
          <Input
            type="number"
            value={fileLimitInputValue}
            onChange={(e) => handleFileLimitChange(e.target.value)}
            placeholder={t('quota.noLimit')}
            min="1"
            disabled={disabled}
            className="flex-1"
          />
          <Select
            value={fileLimitUnit}
            onValueChange={handleFileLimitUnitChange}
            disabled={disabled || value.singleFileLimit < 0}
          >
            <SelectTrigger className="w-20">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              {STORAGE_UNITS.map((unit) => (
                <SelectItem key={unit.value} value={unit.value}>
                  {unit.label}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>

        {/* 预设文件限制快捷选择 */}
        {!compact && (
          <div className="flex flex-wrap gap-1.5">
            <Badge
              variant={value.singleFileLimit < 0 ? 'default' : 'outline'}
              className="cursor-pointer hover:bg-primary/10"
              onClick={() => !disabled && handleFileLimitChange('-1')}
            >
              {t('quota.noLimit')}
            </Badge>
            {PRESET_FILE_LIMITS.map((mb) => (
              <Badge
                key={mb}
                variant={
                  value.singleFileLimit === mb * 1024 * 1024
                    ? 'default'
                    : 'outline'
                }
                className="cursor-pointer hover:bg-primary/10"
                onClick={() => !disabled && handlePresetFileLimitSelect(mb)}
              >
                {mb >= 1024 ? `${mb / 1024} GB` : `${mb} MB`}
              </Badge>
            ))}
          </div>
        )}
      </div>

      {/* 配额说明 */}
      {!compact && (
        <div className="text-xs text-muted-foreground bg-muted/50 rounded-md p-3 space-y-1">
          <p>• {t('quota.quotaNote1')}</p>
          <p>• {t('quota.quotaNote2')}</p>
          <p>• {t('quota.quotaNote3')}</p>
        </div>
      )}
    </div>
  );
}

/**
 * 配额滑块组件
 * 简化版配额设置，仅包含滑块
 */
export function QuotaSlider({
  value,
  onChange,
  min = 1,
  max = 1000,
  step = 1,
  unit = 'GB',
  disabled = false,
  className,
}: {
  value: number;
  onChange: (value: number) => void;
  min?: number;
  max?: number;
  step?: number;
  unit?: string;
  disabled?: boolean;
  className?: string;
}) {
  const t = useTranslations('users');
  const unitInfo = STORAGE_UNITS.find((u) => u.value === unit);
  const valueInUnit = unitInfo ? value / unitInfo.bytes : value;

  const handleChange = useCallback(
    (values: number[]) => {
      const newValue = values[0];
      if (unitInfo) {
        onChange(newValue * unitInfo.bytes);
      } else {
        onChange(newValue);
      }
    },
    [onChange, unitInfo]
  );

  return (
    <div className={cn('space-y-2', className)}>
      <div className="flex items-center justify-between text-sm">
        <span className="text-muted-foreground">{t('quota.quotaLabel')}</span>
        <span className="font-medium">
          {valueInUnit.toFixed(0)} {unit}
        </span>
      </div>
      <Slider
        value={[valueInUnit]}
        onValueChange={handleChange}
        min={min}
        max={max}
        step={step}
        disabled={disabled}
      />
      <div className="flex items-center justify-between text-xs text-muted-foreground">
        <span>{min} {unit}</span>
        <span>{max} {unit}</span>
      </div>
    </div>
  );
}

/**
 * 配额信息展示组件
 * 只读展示配额信息
 */
export function QuotaDisplay({
  storageLimit,
  storageUsed,
  singleFileLimit,
  unlimitedStorage,
  className,
}: {
  storageLimit: number;
  storageUsed: number;
  singleFileLimit: number;
  unlimitedStorage: boolean;
  className?: string;
}) {
  const t = useTranslations('users');
  const usagePercent = useMemo(() => {
    if (unlimitedStorage || storageLimit <= 0) return 0;
    return Math.min(100, (storageUsed / storageLimit) * 100);
  }, [storageUsed, storageLimit, unlimitedStorage]);

  return (
    <div className={cn('space-y-3', className)}>
      {/* 存储配额 */}
      <div className="space-y-1.5">
        <div className="flex items-center justify-between text-sm">
          <span className="flex items-center gap-1.5 text-muted-foreground">
            <HardDrive className="h-4 w-4" />
            {t('quota.storageQuota')}
          </span>
          <span className="font-medium">
            {unlimitedStorage ? (
              <span className="flex items-center gap-1 text-green-600">
                <Infinity className="h-4 w-4" />
                {t('quota.unlimited')}
              </span>
            ) : (
              `${formatStorageSize(storageUsed)} / ${formatStorageSize(storageLimit)}`
            )}
          </span>
        </div>
        {!unlimitedStorage && (
          <Progress
            value={usagePercent}
            className={cn(
              'h-2',
              usagePercent > 90 && '[&>div]:bg-destructive',
              usagePercent > 75 && usagePercent <= 90 && '[&>div]:bg-yellow-500'
            )}
          />
        )}
      </div>

      {/* 单文件限制 */}
      <div className="flex items-center justify-between text-sm">
        <span className="flex items-center gap-1.5 text-muted-foreground">
          <FileUp className="h-4 w-4" />
          {t('quota.singleFileLimit')}
        </span>
        <span className="font-medium">
          {singleFileLimit < 0 ? (
            <span className="flex items-center gap-1 text-green-600">
              <Infinity className="h-4 w-4" />
              {t('quota.unlimited')}
            </span>
          ) : (
            formatStorageSize(singleFileLimit)
          )}
        </span>
      </div>
    </div>
  );
}

export default QuotaSettings;
