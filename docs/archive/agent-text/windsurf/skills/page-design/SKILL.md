---
name: page-design
description: 整体页面设计与 UX 最佳实践。当用户需要设计页面布局、创建响应式界面、规划导航结构、设计表单交互、处理加载/空/错误状态、优化用户体验时自动调用。基于 shadcn/ui + Tailwind CSS v4 的现代设计系统。
---

# 整体页面设计与 UX 最佳实践

> 设计系统：shadcn/ui + Tailwind CSS v4 + Lucide React
> 原则：移动优先 · 一致性 · 可访问性 · 渐进增强

## 1. 页面布局模式

### 标准应用布局

```tsx
// components/layout/app-layout.tsx
import { SidebarProvider, Sidebar, SidebarContent, SidebarHeader } from "@/components/ui/sidebar";

export function AppLayout({ children }: { children: React.ReactNode }) {
  return (
    <SidebarProvider>
      <div className="flex h-screen w-full">
        {/* 侧边栏 — 桌面常驻，移动端抽屉 */}
        <AppSidebar />

        {/* 主内容区 */}
        <main className="flex-1 overflow-auto">
          {/* 顶栏 */}
          <header className="sticky top-0 z-30 flex h-14 items-center gap-4 border-b bg-background/95 px-6 backdrop-blur supports-[backdrop-filter]:bg-background/60">
            <SidebarTrigger />
            <div className="flex-1" />
            <UserMenu />
          </header>

          {/* 页面内容 — 最大宽度约束 + 内边距 */}
          <div className="mx-auto max-w-7xl p-6">
            {children}
          </div>
        </main>
      </div>
    </SidebarProvider>
  );
}
```

### 页面头部模板

```tsx
// components/shared/page-header.tsx
import { Separator } from "@/components/ui/separator";

interface PageHeaderProps {
  title: string;
  description?: string;
  actions?: React.ReactNode;
}

export function PageHeader({ title, description, actions }: PageHeaderProps) {
  return (
    <div className="mb-6">
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-bold tracking-tight">{title}</h1>
          {description && (
            <p className="mt-1 text-sm text-muted-foreground">{description}</p>
          )}
        </div>
        {actions && <div className="flex items-center gap-2">{actions}</div>}
      </div>
      <Separator className="mt-4" />
    </div>
  );
}
```

## 2. 响应式设计

### 断点策略（移动优先）

```
默认       → 手机 (< 640px)
sm:        → 小平板 (≥ 640px)
md:        → 平板 (≥ 768px)
lg:        → 笔记本 (≥ 1024px)
xl:        → 桌面 (≥ 1280px)
2xl:       → 大屏 (≥ 1536px)
```

### 响应式网格

```tsx
{/* 列表视图 — 响应式网格 */}
<div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4">
  {items.map(item => <ItemCard key={item.id} item={item} />)}
</div>

{/* 表单布局 — 两列 */}
<form className="grid gap-4 sm:grid-cols-2">
  <div className="sm:col-span-2">  {/* 跨两列 */}
    <Label>标题</Label>
    <Input />
  </div>
  <div>
    <Label>类别</Label>
    <Select />
  </div>
  <div>
    <Label>优先级</Label>
    <Select />
  </div>
  <div className="sm:col-span-2">
    <Label>描述</Label>
    <Textarea />
  </div>
</form>
```

### 响应式导航

```tsx
{/* 桌面：侧边栏 | 移动：底部标签栏 */}
<nav className="fixed bottom-0 left-0 right-0 z-50 border-t bg-background md:hidden">
  <div className="flex h-16 items-center justify-around">
    <NavItem icon={<Home />} label="首页" href="/" />
    <NavItem icon={<Search />} label="搜索" href="/search" />
    <NavItem icon={<Bell />} label="通知" href="/notifications" />
    <NavItem icon={<User />} label="我的" href="/profile" />
  </div>
</nav>
```

## 3. 数据表格设计

### 标准数据表页面

```tsx
export default function UsersPage() {
  return (
    <>
      <PageHeader
        title="用户管理"
        description="管理系统中的所有用户"
        actions={
          <Button>
            <Plus className="mr-2 h-4 w-4" />
            新增用户
          </Button>
        }
      />

      {/* 筛选栏 */}
      <div className="mb-4 flex flex-col gap-4 sm:flex-row sm:items-center">
        <Input placeholder="搜索用户..." className="sm:max-w-xs" />
        <Select>
          <SelectTrigger className="sm:w-[180px]">
            <SelectValue placeholder="状态" />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value="all">全部</SelectItem>
            <SelectItem value="active">已激活</SelectItem>
            <SelectItem value="inactive">未激活</SelectItem>
          </SelectContent>
        </Select>
        <div className="flex-1" />
        <span className="text-sm text-muted-foreground">共 {total} 条</span>
      </div>

      {/* 表格 — 桌面展示 | 移动端卡片 */}
      <div className="hidden md:block">
        <DataTable columns={columns} data={users} />
      </div>
      <div className="space-y-3 md:hidden">
        {users.map(user => <UserCard key={user.id} user={user} />)}
      </div>

      {/* 分页 */}
      <div className="mt-4 flex items-center justify-between">
        <p className="text-sm text-muted-foreground">
          第 {page} 页，共 {totalPages} 页
        </p>
        <Pagination>
          <PaginationContent>
            <PaginationItem>
              <PaginationPrevious href="#" />
            </PaginationItem>
            <PaginationItem>
              <PaginationNext href="#" />
            </PaginationItem>
          </PaginationContent>
        </Pagination>
      </div>
    </>
  );
}
```

## 4. 表单设计

### 表单规范

```tsx
"use client";

import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { Form, FormControl, FormField, FormItem, FormLabel, FormMessage } from "@/components/ui/form";
import { toast } from "sonner";

const formSchema = z.object({
  name: z.string().min(2, "名称至少 2 个字符"),
  email: z.string().email("邮箱格式无效"),
  role: z.enum(["admin", "editor", "viewer"], {
    required_error: "请选择角色",
  }),
});

export function UserForm({ onSubmit }: { onSubmit: (data: z.infer<typeof formSchema>) => Promise<void> }) {
  const form = useForm<z.infer<typeof formSchema>>({
    resolver: zodResolver(formSchema),
    defaultValues: { name: "", email: "", role: undefined },
  });

  async function handleSubmit(values: z.infer<typeof formSchema>) {
    try {
      await onSubmit(values);
      toast.success("保存成功");
      form.reset();
    } catch {
      toast.error("保存失败，请重试");
    }
  }

  return (
    <Form {...form}>
      <form onSubmit={form.handleSubmit(handleSubmit)} className="space-y-4">
        <FormField
          control={form.control}
          name="name"
          render={({ field }) => (
            <FormItem>
              <FormLabel>名称</FormLabel>
              <FormControl>
                <Input placeholder="请输入名称" {...field} />
              </FormControl>
              <FormMessage />
            </FormItem>
          )}
        />

        {/* 提交按钮 — 加载状态 */}
        <div className="flex justify-end gap-2">
          <Button type="button" variant="outline" onClick={() => form.reset()}>
            重置
          </Button>
          <Button type="submit" disabled={form.formState.isSubmitting}>
            {form.formState.isSubmitting ? (
              <>
                <Loader2 className="mr-2 h-4 w-4 animate-spin" />
                保存中...
              </>
            ) : (
              "保存"
            )}
          </Button>
        </div>
      </form>
    </Form>
  );
}
```

## 5. 状态设计（加载 / 空 / 错误）

### 加载状态

```tsx
// 骨架屏（优于 Spinner）
function TableSkeleton() {
  return (
    <div className="space-y-3">
      <Skeleton className="h-10 w-full" />
      {Array.from({ length: 5 }).map((_, i) => (
        <Skeleton key={i} className="h-12 w-full" />
      ))}
    </div>
  );
}

// Next.js loading.tsx（路由级）
export default function Loading() {
  return <TableSkeleton />;
}
```

### 空状态

```tsx
function EmptyState({
  icon: Icon,
  title,
  description,
  action,
}: {
  icon: React.ElementType;
  title: string;
  description: string;
  action?: React.ReactNode;
}) {
  return (
    <div className="flex min-h-[400px] flex-col items-center justify-center text-center">
      <div className="rounded-full bg-muted p-4">
        <Icon className="h-8 w-8 text-muted-foreground" />
      </div>
      <h3 className="mt-4 text-lg font-semibold">{title}</h3>
      <p className="mt-1 max-w-sm text-sm text-muted-foreground">{description}</p>
      {action && <div className="mt-4">{action}</div>}
    </div>
  );
}

// 使用
<EmptyState
  icon={Inbox}
  title="暂无数据"
  description="还没有创建任何项目，点击下方按钮开始"
  action={<Button>创建项目</Button>}
/>
```

### 错误状态

```tsx
// app/error.tsx（路由级错误边界）
"use client";

import { AlertCircle } from "lucide-react";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";

export default function Error({
  error,
  reset,
}: {
  error: Error & { digest?: string };
  reset: () => void;
}) {
  return (
    <div className="flex min-h-[400px] items-center justify-center p-6">
      <Alert variant="destructive" className="max-w-lg">
        <AlertCircle className="h-4 w-4" />
        <AlertTitle>出错了</AlertTitle>
        <AlertDescription className="mt-2">
          {error.message || "加载数据时出现错误"}
        </AlertDescription>
        <Button variant="outline" size="sm" className="mt-4" onClick={reset}>
          重试
        </Button>
      </Alert>
    </div>
  );
}
```

## 6. 交互模式

### 确认对话框

```tsx
<AlertDialog>
  <AlertDialogTrigger asChild>
    <Button variant="destructive" size="sm">
      <Trash2 className="mr-2 h-4 w-4" />
      删除
    </Button>
  </AlertDialogTrigger>
  <AlertDialogContent>
    <AlertDialogHeader>
      <AlertDialogTitle>确认删除？</AlertDialogTitle>
      <AlertDialogDescription>
        此操作不可撤销，将永久删除该记录及其关联数据。
      </AlertDialogDescription>
    </AlertDialogHeader>
    <AlertDialogFooter>
      <AlertDialogCancel>取消</AlertDialogCancel>
      <AlertDialogAction onClick={handleDelete}>
        确认删除
      </AlertDialogAction>
    </AlertDialogFooter>
  </AlertDialogContent>
</AlertDialog>
```

### Toast 通知

```tsx
import { toast } from "sonner";

// 成功
toast.success("保存成功");

// 错误
toast.error("操作失败，请重试");

// 异步操作
toast.promise(saveData(), {
  loading: "正在保存...",
  success: "保存成功",
  error: "保存失败",
});
```

## 7. 设计令牌 & 主题

### 颜色语义化

```
背景色     bg-background          页面主背景
卡片色     bg-card                卡片/面板背景
前景色     text-foreground        主文本
次要文本   text-muted-foreground  辅助说明文本
边框色     border                 分割线/边框
强调色     bg-primary             主操作按钮
危险色     bg-destructive         删除/危险操作
```

### 间距规范

```
组件内边距   p-4 (16px)           卡片/面板内边距
元素间距     gap-4 (16px)         同级元素间距
区块间距     space-y-6 (24px)     页面区块间距
页面边距     p-6 (24px)           页面容器内边距
```

### 排版规范

```
页面标题     text-2xl font-bold tracking-tight
区块标题     text-lg font-semibold
正文         text-sm
辅助文字     text-sm text-muted-foreground
标签/徽章    text-xs
```

## 8. 可访问性清单

- [ ] 所有交互元素可通过键盘访问（Tab / Enter / Escape）
- [ ] 图片有 `alt` 属性，装饰性图片用 `alt=""`
- [ ] 表单字段有关联的 `<Label>`
- [ ] 颜色对比度 ≥ 4.5:1（正文）/ 3:1（大文本）
- [ ] 加载状态有 `aria-busy`，动态内容有 `aria-live`
- [ ] 模态框有焦点陷阱（shadcn/ui Dialog 自动处理）
- [ ] 移动端触摸目标 ≥ 44x44px

## 设计决策速查

| 场景 | 推荐方案 |
|------|---------|
| 主按钮 | `<Button>` 默认样式 |
| 次要操作 | `<Button variant="outline">` |
| 危险操作 | `<Button variant="destructive">` + 确认对话框 |
| 加载中 | 骨架屏 > Spinner > 文字 |
| 空数据 | `EmptyState` 组件 + 引导操作 |
| 通知 | `toast()` (sonner) |
| 确认 | `AlertDialog` |
| 侧边操作 | `Sheet` |
| 复杂表单 | `Dialog` / 新页面 |
| 列表筛选 | 顶部筛选栏 + URL 参数持久化 |
