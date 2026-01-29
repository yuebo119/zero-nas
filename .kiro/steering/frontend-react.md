---
inclusion: fileMatch
fileMatchPattern: "**/*.tsx,**/*.ts,**/frontend/**"
---

# 前端开发规范

## 技术栈版本

- Next.js 15 (App Router)
- React 19
- TypeScript 5
- shadcn/ui (最新)
- Tailwind CSS 3
- Zustand 4
- TanStack Query 5
- Framer Motion 11

## 目录结构

```
frontend/src/
├── app/                    # App Router 页面
│   ├── (dashboard)/        # 仪表盘布局组
│   │   ├── files/          # 文件管理
│   │   ├── media/          # 媒体中心
│   │   └── settings/       # 系统设置
│   └── api/                # API Routes
├── components/
│   ├── ui/                 # shadcn/ui 组件
│   ├── layout/             # 布局组件
│   ├── dashboard/          # 仪表盘组件
│   ├── files/              # 文件管理组件
│   └── common/             # 通用组件
├── hooks/                  # 自定义 Hooks
├── stores/                 # Zustand 状态
├── lib/                    # 工具函数
└── types/                  # TypeScript 类型
```

## 命名规范

| 类型 | 规范 | 示例 |
|------|------|------|
| 组件 | PascalCase | `FileExplorer` |
| Hook | use + PascalCase | `useFiles` |
| 类型/接口 | PascalCase | `FileItem` |
| 变量/函数 | camelCase | `getFileById` |
| 常量 | SCREAMING_SNAKE | `MAX_FILE_SIZE` |

## 组件规范

```typescript
// 组件文件结构
import React, { useState, useCallback } from 'react';
import { useFiles } from '@/hooks/useFiles';
import type { FileItem } from '@/types/file';

interface FileExplorerProps {
  folderId?: string;
  onFileSelect?: (file: FileItem) => void;
  className?: string;
}

export const FileExplorer: React.FC<FileExplorerProps> = ({
  folderId,
  onFileSelect,
  className,
}) => {
  // 1. State 声明
  const [selectedFiles, setSelectedFiles] = useState<string[]>([]);
  
  // 2. Hooks 调用
  const { files, isLoading, error } = useFiles(folderId);
  
  // 3. 回调函数（使用 useCallback）
  const handleFileClick = useCallback((file: FileItem) => {
    onFileSelect?.(file);
  }, [onFileSelect]);
  
  // 4. 提前返回（loading/error）
  if (isLoading) return <FileSkeleton />;
  if (error) return <ErrorMessage error={error} />;
  
  // 5. 渲染
  return (
    <div className={cn('file-explorer', className)}>
      {/* ... */}
    </div>
  );
};

export default FileExplorer;
```

## 状态管理

### Zustand Store

```typescript
// stores/themeStore.ts
import { create } from 'zustand';
import { persist } from 'zustand/middleware';

interface ThemeState {
  currentTheme: 'spaceos' | 'apple' | 'minimal';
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

### TanStack Query

```typescript
// hooks/useFiles.ts
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';

export const useFiles = (folderId?: string) => {
  const queryClient = useQueryClient();
  
  const query = useQuery({
    queryKey: ['files', folderId],
    queryFn: () => api.get(`/files?folderId=${folderId}`),
    staleTime: 30000,
  });
  
  const uploadMutation = useMutation({
    mutationFn: (file: File) => uploadFile(file),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['files', folderId] });
    },
  });
  
  return { ...query, uploadFile: uploadMutation.mutateAsync };
};
```

## 主题系统

三种主题通过 CSS Variables 实现毫秒级切换：

| 主题 | 背景 | 卡片 | 圆角 |
|------|------|------|------|
| SpaceOS | 流体渐变 `#1a1a1f` | 玻璃拟态 `blur(40px)` | 20px |
| Apple | 深灰渐变 `#1c1c1e` | macOS 风格 | 16px |
| Minimal | 纯白 `#fafafa` | 细边框 | 12px |

## 错误处理

使用项目定义的错误码（`docs/08-错误码规范.md`）：

```typescript
import { errorMessages, handleApiError } from '@/lib/errors';

// API 错误拦截
apiClient.interceptors.response.use(
  (response) => response,
  (error) => {
    const userMessage = handleApiError(error.response?.data?.error);
    toast.error(userMessage);
    return Promise.reject(error);
  }
);
```

## 测试规范

- 单元测试：Vitest + Testing Library
- E2E 测试：Playwright
- 覆盖率目标：85%

```typescript
// 组件测试示例
describe('FileExplorer', () => {
  it('renders file list correctly', () => {
    render(<FileExplorer path="/" />);
    expect(screen.getByText('document.pdf')).toBeInTheDocument();
  });
});
```
