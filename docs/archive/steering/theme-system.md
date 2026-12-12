---
inclusion: fileMatch
fileMatchPattern: "**/theme*,**/Theme*,**/*style*,**/*.css"
---

# 主题系统规范

## 三种主题风格

| 主题 | 背景 | 卡片 | 圆角 | 动效 |
|------|------|------|------|------|
| **SpaceOS** | 流体渐变 `#1a1a1f` | 玻璃拟态 `blur(40px)` | 20px | 扫光/呼吸灯/粒子 |
| **Apple** | 深灰渐变 `#1c1c1e` | macOS 风格 | 16px | 呼吸灯/弹性 |
| **Minimal** | 纯白 `#fafafa` | 细边框 | 12px | 无动画 |

## 主题配置

```typescript
export type ThemeType = 'spaceos' | 'apple' | 'minimal';

export const themes: Record<ThemeType, ThemeConfig> = {
  spaceos: {
    name: 'SpaceOS',
    background: 'linear-gradient(180deg, #1a1a1f 0%, #0f0f12 100%)',
    sidebar: 'rgba(20, 20, 25, 0.85)',
    card: 'rgba(255, 255, 255, 0.02)',
    primary: '#3b82f6',
    secondary: '#8b5cf6',
    text: '#ffffff',
    textMuted: 'rgba(255, 255, 255, 0.5)',
    border: 'rgba(255, 255, 255, 0.06)',
    radius: '20px',
  },
  apple: {
    name: 'Apple',
    background: 'linear-gradient(180deg, #1c1c1e 0%, #000000 100%)',
    sidebar: 'rgba(28, 28, 30, 0.95)',
    card: 'rgba(255, 255, 255, 0.05)',
    primary: '#0a84ff',
    secondary: '#bf5af2',
    text: '#ffffff',
    textMuted: 'rgba(255, 255, 255, 0.55)',
    border: 'rgba(255, 255, 255, 0.08)',
    radius: '16px',
  },
  minimal: {
    name: 'Minimal',
    background: '#fafafa',
    sidebar: '#ffffff',
    card: '#ffffff',
    primary: '#000000',
    secondary: '#666666',
    text: '#000000',
    textMuted: '#666666',
    border: '#e5e5e5',
    radius: '12px',
  }
};
```

## Zustand 状态管理

```typescript
import { create } from 'zustand';
import { persist } from 'zustand/middleware';

interface ThemeState {
  currentTheme: ThemeType;
  setTheme: (theme: ThemeType) => void;
}

export const useThemeStore = create<ThemeState>()(
  persist(
    (set) => ({
      currentTheme: 'spaceos',
      setTheme: (theme) => set({ currentTheme: theme }),
    }),
    { name: 'theme-storage' }
  )
);
```

## CSS Variables 实现

```css
:root[data-theme="spaceos"] {
  --background: linear-gradient(180deg, #1a1a1f 0%, #0f0f12 100%);
  --card-bg: rgba(255, 255, 255, 0.02);
  --card-border: rgba(255, 255, 255, 0.06);
  --card-radius: 20px;
  --text-primary: #ffffff;
  --text-muted: rgba(255, 255, 255, 0.5);
  --accent: #3b82f6;
}

:root[data-theme="apple"] {
  --background: linear-gradient(180deg, #1c1c1e 0%, #000000 100%);
  --card-bg: rgba(255, 255, 255, 0.05);
  --card-border: rgba(255, 255, 255, 0.08);
  --card-radius: 16px;
  --text-primary: #ffffff;
  --text-muted: rgba(255, 255, 255, 0.55);
  --accent: #0a84ff;
}

:root[data-theme="minimal"] {
  --background: #fafafa;
  --card-bg: #ffffff;
  --card-border: #e5e5e5;
  --card-radius: 12px;
  --text-primary: #000000;
  --text-muted: #666666;
  --accent: #000000;
}
```

## 主题切换器组件

贴边隐藏式设计，右下角 4px 渐变细条，鼠标移入展开：

```typescript
export const ThemeSwitcher: React.FC = () => {
  const { currentTheme, setTheme } = useThemeStore();
  const [isExpanded, setIsExpanded] = useState(false);
  
  return (
    <div
      className="fixed bottom-4 right-0 z-50"
      onMouseEnter={() => setIsExpanded(true)}
      onMouseLeave={() => setIsExpanded(false)}
    >
      {/* 收起状态：4px 渐变细条 */}
      <div className={cn(
        "w-1 h-16 rounded-l-full bg-gradient-to-b from-blue-500 to-purple-500",
        isExpanded && "hidden"
      )} />
      
      {/* 展开状态：主题选择按钮 */}
      <AnimatePresence>
        {isExpanded && (
          <motion.div
            initial={{ opacity: 0, x: 20 }}
            animate={{ opacity: 1, x: 0 }}
            exit={{ opacity: 0, x: 20 }}
            className="flex gap-2 p-2 bg-card rounded-l-lg"
          >
            {(['spaceos', 'apple', 'minimal'] as const).map((theme) => (
              <button
                key={theme}
                onClick={() => setTheme(theme)}
                className={cn(
                  "px-3 py-1 rounded-md",
                  currentTheme === theme && "bg-accent text-white"
                )}
              >
                {themes[theme].name}
              </button>
            ))}
          </motion.div>
        )}
      </AnimatePresence>
    </div>
  );
};
```

## 原型预览

三套完整原型位于 `prototypes/` 目录：

- `Nexus-超级完整原型-SpaceOS.html` - 13页完整原型
- `Nexus-超级完整原型-Apple.html` - 13页完整原型
- `Nexus-超级完整原型-Minimal.html` - 13页完整原型
