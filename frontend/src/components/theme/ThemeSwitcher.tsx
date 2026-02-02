'use client';

import { useState } from 'react';
import { Palette, Sun, Moon, Monitor, Check } from 'lucide-react';
import { Button } from '@/components/ui/button';
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogTrigger,
} from '@/components/ui/dialog';
import { useThemeStore, themes } from '@/stores/themeStore';
import { cn } from '@/lib/utils';
import type { ThemeType, ColorMode } from '@/types/user';

/**
 * 主题切换器组件
 * 提供主题和颜色模式的切换界面
 */
export function ThemeSwitcher() {
  const [isOpen, setIsOpen] = useState(false);
  const { theme, colorMode, setTheme, setColorMode } = useThemeStore();

  // 颜色模式选项
  const colorModes: { value: ColorMode; label: string; icon: React.ReactNode }[] = [
    { value: 'light', label: '浅色', icon: <Sun className="h-4 w-4" /> },
    { value: 'dark', label: '深色', icon: <Moon className="h-4 w-4" /> },
    { value: 'system', label: '跟随系统', icon: <Monitor className="h-4 w-4" /> },
  ];

  return (
    <Dialog open={isOpen} onOpenChange={setIsOpen}>
      <DialogTrigger asChild>
        <Button variant="ghost" size="icon" title="主题设置">
          <Palette className="h-5 w-5" />
        </Button>
      </DialogTrigger>
      <DialogContent className="sm:max-w-md">
        <DialogHeader>
          <DialogTitle>主题设置</DialogTitle>
        </DialogHeader>

        <div className="space-y-6">
          {/* 主题选择 */}
          <div className="space-y-3">
            <h4 className="text-sm font-medium">选择主题</h4>
            <div className="grid grid-cols-3 gap-3">
              {(Object.keys(themes) as ThemeType[]).map((themeKey) => {
                const themeConfig = themes[themeKey];
                const isSelected = theme === themeKey;

                return (
                  <button
                    key={themeKey}
                    onClick={() => setTheme(themeKey)}
                    className={cn(
                      'relative flex flex-col items-center gap-2 p-3 rounded-lg border-2 transition-all',
                      isSelected
                        ? 'border-primary bg-primary/5'
                        : 'border-transparent bg-muted/50 hover:bg-muted'
                    )}
                  >
                    {/* 主题预览 */}
                    <ThemePreview theme={themeKey} />
                    
                    {/* 主题名称 */}
                    <span className="text-xs font-medium">
                      {themeConfig.displayName}
                    </span>

                    {/* 选中标记 */}
                    {isSelected && (
                      <div className="absolute top-1 right-1 h-4 w-4 rounded-full bg-primary flex items-center justify-center">
                        <Check className="h-3 w-3 text-primary-foreground" />
                      </div>
                    )}
                  </button>
                );
              })}
            </div>
          </div>

          {/* 颜色模式选择 */}
          <div className="space-y-3">
            <h4 className="text-sm font-medium">颜色模式</h4>
            <div className="flex gap-2">
              {colorModes.map((mode) => {
                const isSelected = colorMode === mode.value;

                return (
                  <Button
                    key={mode.value}
                    variant={isSelected ? 'default' : 'outline'}
                    size="sm"
                    onClick={() => setColorMode(mode.value)}
                    className="flex-1"
                  >
                    {mode.icon}
                    <span className="ml-2">{mode.label}</span>
                  </Button>
                );
              })}
            </div>
          </div>

          {/* 主题描述 */}
          <div className="p-3 rounded-lg bg-muted/50">
            <p className="text-sm text-muted-foreground">
              {themes[theme].description}
            </p>
          </div>
        </div>
      </DialogContent>
    </Dialog>
  );
}

/**
 * 主题预览组件
 */
function ThemePreview({ theme }: { theme: ThemeType }) {
  const themeConfig = themes[theme];
  const vars = themeConfig.variables.dark; // 使用深色模式预览

  // 解析 HSL 颜色
  const parseHsl = (hsl: string) => `hsl(${hsl})`;

  return (
    <div
      className="w-full aspect-video rounded overflow-hidden"
      style={{ backgroundColor: parseHsl(vars.background) }}
    >
      {/* 模拟侧边栏 */}
      <div
        className="h-full w-1/4 float-left"
        style={{ backgroundColor: parseHsl(vars.sidebar) }}
      />
      
      {/* 模拟内容区 */}
      <div className="h-full p-1">
        {/* 模拟卡片 */}
        <div
          className="h-1/2 rounded-sm mb-1"
          style={{ backgroundColor: parseHsl(vars.card) }}
        />
        {/* 模拟按钮 */}
        <div className="flex gap-1">
          <div
            className="h-2 w-6 rounded-sm"
            style={{ backgroundColor: parseHsl(vars.primary) }}
          />
          <div
            className="h-2 w-4 rounded-sm"
            style={{ backgroundColor: parseHsl(vars.secondary) }}
          />
        </div>
      </div>
    </div>
  );
}

/**
 * 快速颜色模式切换按钮
 */
export function ColorModeToggle() {
  const { resolvedColorMode, toggleColorMode } = useThemeStore();

  return (
    <Button
      variant="ghost"
      size="icon"
      onClick={toggleColorMode}
      title={resolvedColorMode === 'dark' ? '切换到浅色模式' : '切换到深色模式'}
    >
      {resolvedColorMode === 'dark' ? (
        <Sun className="h-5 w-5" />
      ) : (
        <Moon className="h-5 w-5" />
      )}
    </Button>
  );
}
