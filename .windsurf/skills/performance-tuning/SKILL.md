---
name: performance-tuning
description: 前后端性能调优最佳实践。当用户优化页面加载速度、数据库查询性能、API 响应时间、前端渲染性能、处理缓存策略或分析性能瓶颈时自动调用。覆盖 Web Vitals、数据库索引、缓存分层、资源优化等核心领域。
---

# 前后端性能调优最佳实践

> 目标：LCP < 2.5s · INP < 200ms · CLS < 0.1 · API P99 < 500ms

## 1. 前端性能

### Core Web Vitals 优化

```tsx
// LCP（最大内容绘制）— 优化首屏加载
// ✅ 关键图片用 priority 预加载
import Image from "next/image";
<Image src="/hero.webp" alt="首页横幅" width={1200} height={600} priority />

// ✅ 关键 CSS 内联，非关键 CSS 延迟加载
// Tailwind CSS v4 自动 tree-shake 未用的样式

// ✅ 字体优化
import { Inter } from "next/font/google";
const inter = Inter({ subsets: ["latin"], display: "swap" });
```

### 代码分割与懒加载

```tsx
import dynamic from "next/dynamic";

// 重型组件懒加载
const RichEditor = dynamic(() => import("@/components/rich-editor"), {
  loading: () => <Skeleton className="h-64 w-full" />,
  ssr: false, // 仅客户端渲染的组件
});

// 路由级代码分割 — Next.js App Router 自动处理
// 每个 page.tsx 自动成为独立 chunk
```

### 列表虚拟化

```tsx
// 大列表（>100 项）使用虚拟滚动
import { useVirtualizer } from "@tanstack/react-virtual";

function VirtualList({ items }: { items: Item[] }) {
  const parentRef = useRef<HTMLDivElement>(null);
  const virtualizer = useVirtualizer({
    count: items.length,
    getScrollElement: () => parentRef.current,
    estimateSize: () => 60, // 每行高度
  });

  return (
    <div ref={parentRef} className="h-[600px] overflow-auto">
      <div style={{ height: virtualizer.getTotalSize() }} className="relative w-full">
        {virtualizer.getVirtualItems().map((virtualRow) => (
          <div
            key={virtualRow.key}
            className="absolute left-0 top-0 w-full"
            style={{ height: virtualRow.size, transform: `translateY(${virtualRow.start}px)` }}
          >
            <ItemRow item={items[virtualRow.index]} />
          </div>
        ))}
      </div>
    </div>
  );
}
```

### React 渲染优化

```tsx
// ✅ useMemo — 昂贵计算（toSorted 不修改原数组）
const sortedItems = useMemo(
  () => items.toSorted((a, b) => a.name.localeCompare(b.name)),
  [items]
);

// ✅ useCallback — 传给子组件的回调
const handleSearch = useCallback(
  (query: string) => setFilter(query),
  []
);

// ✅ React.memo — 纯展示组件
const ItemCard = memo(function ItemCard({ item }: { item: Item }) {
  return <Card>{item.name}</Card>;
});

// ❌ 避免：不必要的 memo/useCallback（简单组件不需要）
```

### 图片优化

```tsx
// ✅ Next.js Image 自动优化
<Image
  src="/photo.jpg"
  alt="描述"
  width={800}
  height={600}
  sizes="(max-width: 768px) 100vw, (max-width: 1200px) 50vw, 33vw"
  placeholder="blur"
  blurDataURL={blurHash}
/>

// 格式优先级：AVIF > WebP > JPEG
// Next.js 自动根据浏览器支持提供最优格式
```

## 2. 后端性能

### 数据库查询优化

```csharp
// ✅ 只查需要的列
var names = await db.Queryable<User>()
    .Select(u => new { u.Id, u.Name })
    .ToListAsync();

// ✅ 预加载关联数据（避免 N+1）
var users = await db.Queryable<User>()
    .Includes(u => u.Orders)
    .ToListAsync();

// ✅ 批量操作
await db.Fastest<Order>().BulkCopyAsync(orders);

// ❌ 避免循环逐条查询
foreach (var id in userIds) {
    var user = await db.Queryable<User>().InSingleAsync(id); // N+1 问题
}

// ✅ 改为批量查询
var users = await db.Queryable<User>()
    .Where(u => userIds.Contains(u.Id))
    .ToListAsync();
```

### 索引策略

```csharp
// 高频查询字段必须加索引
[SugarIndex("ix_orders_user_id", nameof(UserId), OrderByType.Asc)]
[SugarIndex("ix_orders_status_created", nameof(Status), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
public class Order : BaseEntity { }

// 索引原则：
// 1. WHERE/JOIN/ORDER BY 的字段加索引
// 2. 高选择性字段优先（如 user_id > status）
// 3. 覆盖索引减少回表
// 4. 避免过多索引（影响写入性能）
```

### 慢查询监控

```csharp
db.Aop.OnLogExecuted = (sql, pars) =>
{
    if (db.Ado.SqlExecutionTime.TotalMilliseconds > 200)
    {
        Log.Warning("慢查询 ({Time}ms): {Sql}",
            db.Ado.SqlExecutionTime.TotalMilliseconds, sql);
    }
};
```

## 3. 缓存分层

### 缓存金字塔

```
浏览器缓存（Cache-Control）     ← 静态资源
CDN 缓存                       ← 公共页面/API
应用内存缓存（IMemoryCache）    ← 热点数据
分布式缓存（Redis）             ← 跨实例共享
数据库查询缓存                  ← SqlSugar 二级缓存
```

### HTTP 缓存

```csharp
// 静态数据 — 长缓存
app.MapGet("/api/categories", GetCategories)
    .CacheOutput(p => p.Expire(TimeSpan.FromHours(1)).Tag("categories"));

// 动态数据 — 短缓存 + ETag
app.MapGet("/api/users/{id}", GetUser)
    .CacheOutput(p => p.Expire(TimeSpan.FromMinutes(5)).SetVaryByRouteValue("id"));

// 手动失效
app.MapPut("/api/categories/{id}", async (IOutputCacheStore cache, ...) =>
{
    await cache.EvictByTagAsync("categories", default);
    // ...
});
```

### 内存缓存

```csharp
// 热点数据内存缓存
public class CachedUserService(IUserService inner, IMemoryCache cache) : IUserService
{
    public async Task<User?> GetByIdAsync(long id)
    {
        var cacheKey = $"user:{id}";
        if (cache.TryGetValue(cacheKey, out User? cached))
            return cached;

        var user = await inner.GetByIdAsync(id);

        // ⚠️ 仅缓存非 null 结果，避免缓存穿透（不存在的 ID 反复查库）
        if (user is not null)
        {
            cache.Set(cacheKey, user, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10),
                SlidingExpiration = TimeSpan.FromMinutes(2),
            });
        }

        return user;
    }
}
```

## 4. API 性能

### 响应压缩

```csharp
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});

builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
    options.Level = CompressionLevel.Fastest);
```

### 限流

```csharp
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("api", cfg =>
    {
        cfg.PermitLimit = 100;
        cfg.Window = TimeSpan.FromMinutes(1);
        cfg.QueueLimit = 10;
    });
    options.RejectionStatusCode = 429;
});
```

### 异步优化

```csharp
// ❌ 顺序执行 — 每个 await 等上一个完成后才启动下一个
var users = await userService.GetListAsync();       // 等待完成
var orders = await orderService.GetRecentAsync();    // 再启动
var stats = await statsService.GetDashboardAsync();  // 再启动
// 总耗时 = T1 + T2 + T3

// ✅ 真正并行 — 先启动所有 Task，再统一 await
var usersTask = userService.GetListAsync();
var ordersTask = orderService.GetRecentAsync();
var statsTask = statsService.GetDashboardAsync();
await Task.WhenAll(usersTask, ordersTask, statsTask);
// 获取结果（Task 已完成，await 立即返回）
var users = await usersTask;
var orders = await ordersTask;
var stats = await statsTask;
// 总耗时 = Max(T1, T2, T3)
```

## 5. 性能预算

| 指标 | 目标 | 工具 |
|------|------|------|
| LCP | < 2.5s | Lighthouse |
| INP | < 200ms | Web Vitals |
| CLS | < 0.1 | Lighthouse |
| 首次字节 (TTFB) | < 200ms | DevTools |
| JS 包大小 | < 200KB (gzip) | next/bundle-analyzer |
| API P50 | < 100ms | 应用日志 |
| API P99 | < 500ms | 应用日志 |
| 数据库查询 | < 200ms | 慢查询日志 |
