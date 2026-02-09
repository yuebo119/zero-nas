'use client';

import { useTranslations } from 'next-intl';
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
 * 获取强度配置
 */
function getStrengthConfig(strength: PasswordStrength, t: ReturnType<typeof useTranslations>) {
  const configs = {
    weak: {
      label: t('password.weak'),
      color: 'bg-destructive',
      textColor: 'text-destructive',
      percent: 33,
    },
    medium: {
      label: t('password.medium'),
      color: 'bg-yellow-500',
      textColor: 'text-yellow-600',
      percent: 66,
    },
    strong: {
      label: t('password.strong'),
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
  const t = useTranslations('users');
  const strength = calculatePasswordStrength(password);
  const config = getStrengthConfig(strength, t);

  // 密码要求列表（使用翻译）
  const PASSWORD_REQUIREMENTS: PasswordRequirement[] = [
    { label: t('password.minChars'), test: (p) => p.length >= 6 },
    { label: t('password.uppercase'), test: (p) => /[A-Z]/.test(p) },
    { label: t('password.lowercase'), test: (p) => /[a-z]/.test(p) },
    { label: t('password.number'), test: (p) => /\d/.test(p) },
    { label: t('password.special'), test: (p) => /[!@#$%^&*(),.?":{}|<>]/.test(p) },
  ];

  if (!password) {
    return null;
  }

  return (
    <div className={cn('space-y-3', className)}>
      {/* 强度条 */}
      <div className="space-y-1">
        <div className="flex items-center justify-between text-xs">
          <span className="text-muted-foreground">{t('password.strength')}</span>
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
