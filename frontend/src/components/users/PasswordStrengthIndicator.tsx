'use client';

import { Check, X } from 'lucide-react';
import { Progress } from '@/components/ui/progress';
import { cn } from '@/lib/utils';
import { calculatePasswordStrength, type PasswordStrength } from '@/lib/validation';

/**
 * 密码强度指示器组件 Props
 */
interface PasswordStrengthIndicatorProps {
  /** 密码 */
  password: string;
  /** 自定义类名 */
  className?: string;
}

/**
 * 密码要求项
 */
interface PasswordRequirement {
  label: string;
  test: (password: string) => boolean;
}

/**
 * 密码要求列表
 */
const PASSWORD_REQUIREMENTS: PasswordRequirement[] = [
  { label: '至少 6 个字符', test: (p) => p.length >= 6 },
  { label: '包含大写字母', test: (p) => /[A-Z]/.test(p) },
  { label: '包含小写字母', test: (p) => /[a-z]/.test(p) },
  { label: '包含数字', test: (p) => /\d/.test(p) },
  { label: '包含特殊字符', test: (p) => /[!@#$%^&*(),.?":{}|<>]/.test(p) },
];

/**
 * 获取强度配置
 */
function getStrengthConfig(strength: PasswordStrength) {
  const configs = {
    weak: {
      label: '弱',
      color: 'bg-destructive',
      textColor: 'text-destructive',
      percent: 33,
    },
    medium: {
      label: '中',
      color: 'bg-yellow-500',
      textColor: 'text-yellow-600',
      percent: 66,
    },
    strong: {
      label: '强',
      color: 'bg-green-500',
      textColor: 'text-green-600',
      percent: 100,
    },
  };
  return configs[strength];
}

/**
 * 密码强度指示器组件
 * 
 * 显示强度条和要求提示
 * 
 * Requirements: 3.4
 */
export function PasswordStrengthIndicator({
  password,
  className,
}: PasswordStrengthIndicatorProps) {
  const strength = calculatePasswordStrength(password);
  const config = getStrengthConfig(strength);

  if (!password) {
    return null;
  }

  return (
    <div className={cn('space-y-3', className)}>
      {/* 强度条 */}
      <div className="space-y-1">
        <div className="flex items-center justify-between text-xs">
          <span className="text-muted-foreground">密码强度</span>
          <span className={cn('font-medium', config.textColor)}>
            {config.label}
          </span>
        </div>
        <Progress
          value={config.percent}
          className={cn('h-1.5', `[&>div]:${config.color}`)}
        />
      </div>

      {/* 要求列表 */}
      <div className="space-y-1">
        {PASSWORD_REQUIREMENTS.map((req, index) => {
          const passed = req.test(password);
          return (
            <div
              key={index}
              className={cn(
                'flex items-center gap-2 text-xs',
                passed ? 'text-green-600' : 'text-muted-foreground'
              )}
            >
              {passed ? (
                <Check className="h-3 w-3" />
              ) : (
                <X className="h-3 w-3" />
              )}
              <span>{req.label}</span>
            </div>
          );
        })}
      </div>
    </div>
  );
}
