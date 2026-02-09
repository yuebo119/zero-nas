'use client';

import { useState, useEffect } from 'react';
import { useTranslations } from 'next-intl';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { cn, formatStorageSize } from '@/lib/utils';

/**
 * 存储配额滑块组件 Props
 */
interface StorageQuotaSliderProps {
  /** 配额值（字节） */
  value: number;
  /** 值变更回调 */
  onChange: (value: number) => void;
  /** 最小值（GB） */
  min?: number;
  /** 最大值（GB） */
  max?: number;
  /** 步长（GB） */
  step?: number;
  /** 自定义类名 */
  className?: string;
}

/**
 * 预设配额选项（GB）
 */
const PRESET_QUOTAS = [1, 5, 10, 50, 100, 500, 1000];

/**
 * GB 转字节
 */
function gbToBytes(gb: number): number {
  return gb * 1024 * 1024 * 1024;
}

/**
 * 字节转 GB
 */
function bytesToGb(bytes: number): number {
  return bytes / (1024 * 1024 * 1024);
}

/**
 * 存储配额滑块组件
 * 
 * 支持滑块和数字输入，实时显示换算大小
 * 
 * Requirements: 3.5
 */
export function StorageQuotaSlider({
  value,
  onChange,
  min = 1,
  max = 10240,
  step = 1,
  className,
}: StorageQuotaSliderProps) {
  const t = useTranslations('users');
  // 转换为 GB 显示
  const [gbValue, setGbValue] = useState(bytesToGb(value));
  const [inputValue, setInputValue] = useState(String(Math.round(bytesToGb(value))));

  // 同步外部值变化
  useEffect(() => {
    const newGb = bytesToGb(value);
    setGbValue(newGb);
    setInputValue(String(Math.round(newGb)));
  }, [value]);

  // 处理滑块变化
  const handleSliderChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const newGb = Number(e.target.value);
    setGbValue(newGb);
    setInputValue(String(newGb));
    onChange(gbToBytes(newGb));
  };

  // 处理输入框变化
  const handleInputChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const inputVal = e.target.value;
    setInputValue(inputVal);
    
    const numVal = Number(inputVal);
    if (!isNaN(numVal) && numVal >= min && numVal <= max) {
      setGbValue(numVal);
      onChange(gbToBytes(numVal));
    }
  };

  // 处理输入框失焦
  const handleInputBlur = () => {
    const numVal = Number(inputValue);
    if (isNaN(numVal) || numVal < min) {
      setGbValue(min);
      setInputValue(String(min));
      onChange(gbToBytes(min));
    } else if (numVal > max) {
      setGbValue(max);
      setInputValue(String(max));
      onChange(gbToBytes(max));
    }
  };

  // 处理预设选择
  const handlePresetClick = (preset: number) => {
    setGbValue(preset);
    setInputValue(String(preset));
    onChange(gbToBytes(preset));
  };

  return (
    <div className={cn('space-y-4', className)}>
      {/* 滑块 */}
      <div className="space-y-2">
        <div className="flex items-center justify-between">
          <Label>{t('quota.storageQuota')}</Label>
          <span className="text-sm font-medium">
            {formatStorageSize(value)}
          </span>
        </div>
        <input
          type="range"
          min={min}
          max={max}
          step={step}
          value={gbValue}
          onChange={handleSliderChange}
          className="w-full h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
        />
        <div className="flex items-center justify-between text-xs text-muted-foreground">
          <span>{min} GB</span>
          <span>{max} GB</span>
        </div>
      </div>

      {/* 数字输入 */}
      <div className="flex items-center gap-2">
        <Input
          type="number"
          value={inputValue}
          onChange={handleInputChange}
          onBlur={handleInputBlur}
          min={min}
          max={max}
          className="w-24"
        />
        <span className="text-sm text-muted-foreground">GB</span>
      </div>

      {/* 预设选项 */}
      <div className="flex flex-wrap gap-2">
        {PRESET_QUOTAS.filter(q => q >= min && q <= max).map((preset) => (
          <button
            key={preset}
            type="button"
            onClick={() => handlePresetClick(preset)}
            className={cn(
              'px-3 py-1 text-xs rounded-full border transition-colors',
              Math.round(gbValue) === preset
                ? 'bg-primary text-primary-foreground border-primary'
                : 'bg-background hover:bg-muted border-input'
            )}
          >
            {preset >= 1000 ? `${preset / 1000} TB` : `${preset} GB`}
          </button>
        ))}
      </div>
    </div>
  );
}
