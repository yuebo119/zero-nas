'use client';

import { useTheme, ThemeType, ColorMode } from '@/hooks/useTheme';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';
import { Sun, Moon, Monitor, Palette } from 'lucide-react';
import { useState } from 'react';

/**
 * 主题切换组件
 * 支持三种主题风格和亮暗模式切换
 */

interface ThemeSwitcherProps {
  className?: string;
  showLabel?: boolean;
}

const themes: { value: ThemeType; label: string; description: string }[] = [
  { value: 'spaceos', label: 'SpaceOS', description: '流体渐变深色主题' },
  { value: 'apple', label: 'Apple', description: 'macOS 风格主题' },
  { value: 'minimal', label: 'Minimal', description: '极简风格主题' },
];

const colorModes: { value: ColorMode; label: string; icon: React.ComponentType<{ className?: string }> }[] = [
  { value: 'light', label: '浅色', icon: Sun },
  { value: 'dark', label: '深色', icon: Moon },
  { value: 'system', label: '跟随系统', icon: Monitor },
];

export function ThemeSwitcher({ className, showLabel = true }: ThemeSwitcherProps) {
  const { theme, colorMode, setTheme, setColorMode } = useTheme();
  const [showPanel, setShowPanel] = useState(false);

  return (
    <div className={cn('relative', className)}>
      <Button
        variant="ghost"
        size="icon"
        onClick={() => setShowPanel(!showPanel)}
        aria-label="主题设置"
      >
        <Palette className="h-5 w-5" />
      </Button>

      {showPanel && (
        <div className="absolute right-0 top-full z-50 mt-2 w-72 rounded-lg border bg-card p-4 shadow-lg">
          <h3 className="mb-3 font-medium">主题设置</h3>

          {/* 主题选择 */}
          <div className="mb-4">
            <p className="mb-2 text-sm text-muted-foreground">主题风格</p>
            <div className="grid grid-cols-3 gap-2">
              {themes.map((t) => (
                <button
                  key={t.value}
                  onClick={() => setTheme(t.value)}
                  className={cn(
                    'flex flex-col items-center gap-1 rounded-lg border p-2 text-xs transition-colors',
                    theme === t.value
                      ? 'border-primary bg-primary/10'
                      : 'border-transparent hover:bg-accent'
                  )}
                >
                  <div
                    className={cn(
                      'h-8 w-8 rounded-md',
                      t.value === 'spaceos' && 'bg-gradient-to-br from-purple-500 to-blue-500',
                      t.value === 'apple' && 'bg-gradient-to-br from-gray-100 to-gray-300 dark:from-gray-700 dark:to-gray-900',
                      t.value === 'minimal' && 'bg-gray-100 dark:bg-gray-800'
                    )}
                  />
                  <span>{t.label}</span>
                </button>
              ))}
            </div>
          </div>

          {/* 颜色模式 */}
          <div>
            <p className="mb-2 text-sm text-muted-foreground">颜色模式</p>
            <div className="flex gap-2">
              {colorModes.map((mode) => (
                <button
                  key={mode.value}
                  onClick={() => setColorMode(mode.value)}
                  className={cn(
                    'flex flex-1 items-center justify-center gap-2 rounded-lg border p-2 text-sm transition-colors',
                    colorMode === mode.value
                      ? 'border-primary bg-primary/10'
                      : 'border-transparent hover:bg-accent'
                  )}
                >
                  <mode.icon className="h-4 w-4" />
                  {showLabel && <span>{mode.label}</span>}
                </button>
              ))}
            </div>
          </div>
        </div>
      )}
    </div>
  );
}

/**
 * 简单的亮暗模式切换按钮
 */
export function ColorModeToggle({ className }: { className?: string }) {
  const { effectiveColorMode, toggleColorMode } = useTheme();

  return (
    <Button
      variant="ghost"
      size="icon"
      onClick={toggleColorMode}
      className={className}
      aria-label={effectiveColorMode === 'dark' ? '切换到浅色模式' : '切换到深色模式'}
    >
      {effectiveColorMode === 'dark' ? (
        <Sun className="h-5 w-5" />
      ) : (
        <Moon className="h-5 w-5" />
      )}
    </Button>
  );
}
