---
name: frontend-nextjs
description: Next.js App Router + TypeScript + Tailwind CSS v4 + shadcn/ui 前端开发最佳实践。当用户创建页面、编写组件、配置路由、处理数据获取、管理状态、编写前端测试时自动调用。覆盖 Server Components、Server Actions、Zustand、TanStack Query 等现代前端模式。
---

# Next.js App Router + Tailwind CSS v4 + shadcn/ui 最佳实践

> 技术栈：Next.js 15 App Router + TypeScript + Tailwind CSS v4 + shadcn/ui + Zustand + TanStack Query + Lucide React

## 1. 项目结构

```
web/
├── app/                        # App Router 路由
│   ├── layout.tsx              # 根布局
│   ├── page.tsx                # 首页
│   ├── globals.css             # Tailwind v4 入口
│   ├── (auth)/                 # 路由分组：认证相关
│   │   ├── login/page.tsx
│   │   └── register/page.tsx
│   ├── (dashboard)/            # 路由分组：仪表盘
│   │   ├── layout.tsx          # 仪表盘布局
│   │   ├── page.tsx
│   │   └── settings/page.tsx
│   └── api/                    # API 路由（BFF）
├── components/
│   ├── ui/                     # shadcn/ui 组件（自动生成）
│   ├── layout/                 # 布局组件
│   │   ├── header.tsx
│   │   ├── sidebar.tsx
│   │   └── footer.tsx
│   ├── forms/                  # 表单组件
│   └── shared/                 # 通用业务组件
├── hooks/                      # 自定义 Hooks
├── lib/                        # 工具函数
│   ├── api.ts                  # API 客户端
│   ├── utils.ts                # 通用工具（cn 函数等）
│   └── validations.ts          # Zod 验证 schema
├── stores/                     # Zustand 状态管理
├── types/                      # TypeScript 类型定义
├── public/                     # 静态资源
└── next.config.ts              # Next.js 配置
# 注意：Tailwind v4 不再使用 tailwind.config.ts，改用 app/globals.css 中的 @theme 配置
```

## 2. Server Components vs Client Components

### 核心原则：Server First

```tsx
// ✅ 默认是 Server Component — 直接异步获取数据
// app/(dashboard)/page.tsx
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";

export default async function DashboardPage() {
  // 直接在服务端获取数据，不暴露 API 密钥
  const res = await fetch(`${process.env.API_BASE_URL}/api/stats`, {
    headers: { Authorization: `Bearer ${getServerToken()}` },
    next: { revalidate: 60 }, // ISR：60秒重验证
  });
  if (!res.ok) throw new Error(`API 错误: ${res.status}`);
  const stats = await res.json();

  return (
    <div className="grid gap-4 md:grid-cols-2 lg:grid-cols-4">
      <StatCard title="总用户" value={stats.totalUsers} />
      <StatCard title="今日活跃" value={stats.dailyActive} />
    </div>
  );
}

// ✅ 纯展示组件 — 保持 Server Component
function StatCard({ title, value }: { title: string; value: number }) {
  return (
    <Card>
      <CardHeader className="flex flex-row items-center justify-between pb-2">
        <CardTitle className="text-sm font-medium">{title}</CardTitle>
      </CardHeader>
      <CardContent>
        <div className="text-2xl font-bold">{value.toLocaleString()}</div>
      </CardContent>
    </Card>
  );
}
```

```tsx
// ✅ 需要交互时才用 Client Component — 最小化客户端代码
"use client";

import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";

export function SearchBar({ onSearch }: { onSearch: (q: string) => void }) {
  const [query, setQuery] = useState("");

  return (
    <div className="flex gap-2">
      <Input
        value={query}
        onChange={(e) => setQuery(e.target.value)}
        placeholder="搜索..."
        className="max-w-sm"
      />
      <Button onClick={() => onSearch(query)}>搜索</Button>
    </div>
  );
}
```

### 组件划分规则

| 场景 | 类型 | 原因 |
|------|------|------|
| 数据获取 + 展示 | Server | 减少客户端 JS |
| 纯展示（无状态） | Server | 默认即可 |
| 用户交互（点击/输入） | Client | 需要 `useState`/`useEffect` |
| 表单 | Client | 需要状态管理 |
| 动画/拖拽 | Client | 需要 DOM 操作 |

## 3. Server Actions

```tsx
// app/(dashboard)/settings/actions.ts
"use server";

import { revalidatePath } from "next/cache";
import { z } from "zod";

const UpdateProfileSchema = z.object({
  name: z.string().min(2, "名称至少2个字符"),
  email: z.string().email("邮箱格式无效"),
});

/// 更新用户资料
export async function updateProfile(formData: FormData) {
  const parsed = UpdateProfileSchema.safeParse({
    name: formData.get("name"),
    email: formData.get("email"),
  });

  if (!parsed.success) {
    return { error: parsed.error.flatten().fieldErrors };
  }

  const res = await fetch(`${process.env.API_BASE_URL}/api/profile`, {
    method: "PUT",
    headers: {
      "Content-Type": "application/json",
      Authorization: `Bearer ${await getServerToken()}`,
    },
    body: JSON.stringify(parsed.data),
  });

  if (!res.ok) {
    return { error: { _form: ["更新失败"] } };
  }

  revalidatePath("/settings");
  return { success: true };
}
```

## 4. Tailwind CSS v4 要点

### CSS-First 配置

```css
/* app/globals.css — Tailwind v4 新方式 */
@import "tailwindcss";

/* 自定义设计令牌 */
@theme {
  --color-brand-50: oklch(0.97 0.02 250);
  --color-brand-500: oklch(0.55 0.2 250);
  --color-brand-900: oklch(0.25 0.1 250);

  --font-sans: "Inter", system-ui, sans-serif;
  --font-mono: "JetBrains Mono", monospace;

  --breakpoint-xs: 475px;

  --animate-fade-in: fade-in 0.3s ease-out;
}

@keyframes fade-in {
  from { opacity: 0; transform: translateY(-4px); }
  to { opacity: 1; transform: translateY(0); }
}
```

### Tailwind v4 新特性速查

```tsx
// 容器查询（无需插件）
<div className="@container">
  <div className="@sm:grid-cols-2 @lg:grid-cols-3 grid gap-4">
    {items.map(item => <Card key={item.id} {...item} />)}
  </div>
</div>

// 3D 变换
<div className="rotate-x-12 rotate-y-6 perspective-800">
  <Card />
</div>

// 渐变位置控制
<div className="bg-linear-to-r from-brand-500 from-20% via-purple-500 via-60% to-pink-500">
  Hero Banner
</div>

// not- 变体
<div className="not-last:mb-4">列表项</div>

// inert 变体
<div className="inert:opacity-50 inert:pointer-events-none">
  可禁用区域
</div>
```

## 5. 状态管理

### Zustand（客户端全局状态）

```tsx
// stores/auth-store.ts
import { create } from "zustand";
import { persist } from "zustand/middleware";

interface AuthState {
  user: User | null;
  token: string | null;
  setAuth: (user: User, token: string) => void;
  logout: () => void;
}

export const useAuthStore = create<AuthState>()(
  persist(
    (set) => ({
      user: null,
      token: null,
      setAuth: (user, token) => set({ user, token }),
      logout: () => set({ user: null, token: null }),
    }),
    { name: "auth-storage" }
  )
);
```

### TanStack Query（服务端数据缓存）

```tsx
// app/providers.tsx — 必须在根布局中包裹
"use client";

import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { useState } from "react";

export function Providers({ children }: { children: React.ReactNode }) {
  const [queryClient] = useState(
    () => new QueryClient({
      defaultOptions: {
        queries: { staleTime: 60 * 1000, retry: 1 },
      },
    })
  );

  return (
    <QueryClientProvider client={queryClient}>
      {children}
    </QueryClientProvider>
  );
}

// app/layout.tsx 中使用：
// <Providers>{children}</Providers>
```

```tsx
// hooks/use-users.ts
import { useQuery, useMutation, useQueryClient } from "@tanstack/react-query";
import { api } from "@/lib/api";

/// 获取用户列表
export function useUsers(page: number, size: number) {
  return useQuery({
    queryKey: ["users", page, size],
    queryFn: () => api.get<PageResponse<User>>(`/api/users?page=${page}&size=${size}`),
    staleTime: 5 * 60 * 1000, // 5分钟内不重新请求
  });
}

/// 创建用户
export function useCreateUser() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (data: CreateUserRequest) => api.post<{ id: number }>("/api/users", data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ["users"] });
    },
  });
}
```

## 6. API 客户端

```tsx
// lib/api.ts
const BASE_URL = process.env.NEXT_PUBLIC_API_BASE_URL;

/// API 错误类（与 error-handling Skill 的 TanStack Query 重试逻辑配合）
class ApiError extends Error {
  constructor(
    public status: number,
    message: string,
    public errors?: Record<string, string[]>
  ) {
    super(message);
    this.name = "ApiError";
  }
}

class ApiClient {
  private async request<T>(path: string, options?: RequestInit): Promise<T> {
    const token = useAuthStore.getState().token;
    const headers: Record<string, string> = {
      ...(token && { Authorization: `Bearer ${token}` }),
    };
    // 仅在有请求体时设置 Content-Type（GET/DELETE 不应带此头）
    if (options?.body) headers["Content-Type"] = "application/json";
    const res = await fetch(`${BASE_URL}${path}`, {
      ...options,
      headers: { ...headers, ...options?.headers },
    });

    if (!res.ok) {
      if (res.status === 401) useAuthStore.getState().logout();
      const body = await res.json().catch(() => ({}));
      throw new ApiError(res.status, body.title || body.message || `HTTP ${res.status}`, body.errors);
    }

    // 204 No Content 无响应体（DELETE 等场景）
    if (res.status === 204) return undefined as T;
    return res.json();
  }

  get<T>(path: string) { return this.request<T>(path); }
  post<T>(path: string, body: unknown) {
    return this.request<T>(path, { method: "POST", body: JSON.stringify(body) });
  }
  put<T>(path: string, body: unknown) {
    return this.request<T>(path, { method: "PUT", body: JSON.stringify(body) });
  }
  patch<T>(path: string, body: unknown) {
    return this.request<T>(path, { method: "PATCH", body: JSON.stringify(body) });
  }
  delete(path: string) {
    return this.request<void>(path, { method: "DELETE" });
  }
}

export const api = new ApiClient();
```

## 7. 通用工具

```tsx
// lib/utils.ts
import { clsx, type ClassValue } from "clsx";
import { twMerge } from "tailwind-merge";

/// 合并 Tailwind 类名（shadcn/ui 标准）
export function cn(...inputs: ClassValue[]) {
  return twMerge(clsx(inputs));
}

/// 格式化日期
export function formatDate(date: string | Date, locale = "zh-CN") {
  return new Intl.DateTimeFormat(locale, {
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
  }).format(new Date(date));
}

/// 防抖
export function debounce<T extends (...args: unknown[]) => unknown>(fn: T, ms: number) {
  let timer: ReturnType<typeof setTimeout>;
  return (...args: Parameters<T>) => {
    clearTimeout(timer);
    timer = setTimeout(() => fn(...args), ms);
  };
}
```

## 决策速查

| 场景 | 方案 |
|------|------|
| 页面级数据获取 | Server Component + `fetch` + ISR |
| 客户端数据获取 | TanStack Query |
| 全局状态（认证/主题） | Zustand + `persist` |
| 表单提交 | Server Actions + Zod 验证 |
| 图标 | Lucide React |
| UI 组件 | shadcn/ui |
| 样式 | Tailwind CSS v4 utility classes |
| 类名合并 | `cn()` = `clsx` + `twMerge` |
