# Phase 1: 前端优化 — 用户故事

## 概述

系统性优化 Zero-NAS 前端性能：引入 Next.js Image 组件替代原生 `<img>` 标签、统一图片懒加载策略、分析并优化 Bundle 体积。目标是将首屏加载时间降低 30%+，图片带宽消耗降低 50%+。

## 现状分析

| 维度 | 当前状态 | 问题 |
|------|----------|------|
| **RSC** | 22/22 页面均为 `'use client'` | 零服务端渲染，JS Bundle 过大 |
| **图片优化** | 全部使用原生 `<img>` | 无 WebP/AVIF 自动转换、无尺寸优化、无 blur placeholder |
| **`next/image`** | 生产代码中未使用 | 未利用 Next.js 内置图片优化管线 |
| **懒加载** | `LazyImage` 组件 + `useLazyImage` Hook 存在但未统一使用 | PhotoGrid/VideoGrid/FileGridItem 使用原生 `loading="lazy"` |
| **代码重复** | `getAuthenticatedThumbnailUrl` 在 `PersonCard.tsx` 和 `ai-utils.ts` 各有一份 | 维护负担 |
| **Bundle** | 无分析工具配置 | 无法量化优化效果 |
| **dynamic()** | Dashboard 页已使用 | 其他页面未采用 |

## 用户画像

| 角色 | 目标 | 痛点 | 使用频率 | 技术水平 |
|------|------|------|----------|----------|
| NAS 日常用户 | 快速浏览文件和照片 | 照片页加载慢、流量大 | 高频（每日） | 初级 |
| 系统管理员 | 监控系统状态 | Dashboard 首屏渲染慢 | 中频 | 中级 |
| 移动端用户 | 手机访问 NAS | 带宽受限、图片加载慢 | 中频 | 初级 |

## 复杂度评估

**standard** — 涉及组件重构和配置优化，无复杂状态机或实时交互。

## 用户旅程地图

| 步骤 | 用户操作 | 页面 | 入口来源 | 出口去向 | 风险点 |
|------|----------|------|----------|----------|--------|
| 1 | 打开 NAS | Dashboard | URL/书签 | - | 首屏 JS 过大导致白屏 |
| 2 | 进入文件管理 | Files | 侧栏导航 | 文件详情 | 缩略图无优化尺寸 |
| 3 | 浏览照片库 | Media | 侧栏导航 | PhotoViewer | 大量原始尺寸缩略图加载 |
| 4 | 查看 AI 相册 | AI Album | 侧栏导航 | PersonDetail | PersonCard 封面图未统一懒加载 |
| 5 | 视频浏览 | Media (Video) | Tab 切换 | VideoPlayer | 视频缩略图无优化 |

## 用户故事

### Story 1: Next.js Image 组件替代原生 img

**作为** NAS 用户，**我想要** 图片自动转换为 WebP/AVIF 格式并按需缩放，**以便** 减少带宽消耗和加载时间

**验收标准：**
- [ ] Given 用户打开照片库 When 页面加载缩略图 Then 图片通过 Next.js Image 优化管线提供 WebP 格式
- [ ] Given 用户在手机端浏览 When 加载缩略图 Then 图片尺寸自动适配设备宽度（不加载原始尺寸）
- [ ] Given 图片加载中 When 尚未完成 Then 显示 blur placeholder 或骨架屏
- [ ] Given 后端需要认证 When 图片通过 Next.js Image 加载 Then 认证 token 正确传递（通过 rewrite 代理）

**边界条件：**
- 认证图片需通过 Next.js rewrites 代理（已配置 `/api/v1/:path*`），不能直接使用外部 URL + token 参数
- `next/image` 需要已知宽高或 `fill` 属性
- 缩略图 URL 格式：`/api/v1/files/{id}/thumbnail?size={size}`

**错误状态：**
- 图片加载失败 → 显示 fallback 图标 + 重试按钮（复用现有 `LazyImage` 错误状态）
- 认证过期 → 触发 token 刷新后重试

**成功指标：** 照片页带宽降低 50%+，LCP 降低 30%+

**复杂度：** standard

**优先级：** Must

---

### Story 2: 统一图片懒加载策略

**作为** 开发者，**我想要** 统一所有图片组件的懒加载实现，**以便** 减少代码重复并确保一致的用户体验

**验收标准：**
- [ ] Given 代码库中存在图片渲染 When 审查实现 Then 所有图片使用统一的 `LazyImage` 或 `next/image`
- [ ] Given `PersonCard.tsx` 中的 `getAuthenticatedThumbnailUrl` When 代码审查 Then 已删除，统一使用 `ai-utils.ts` 中的版本
- [ ] Given `PersonCard.tsx` 中的 `useLazyImageInternal` When 代码审查 Then 已删除，统一使用 `useLazyImage` Hook
- [ ] Given 照片网格中的图片 When 滚动到可视区域 Then 图片开始加载（200px 提前量）

**边界条件：**
- `PhotoGrid` / `VideoGrid` / `FileGridItem` / `PersonCard` / `GlobalSearch` 5 处需统一
- 虚拟滚动场景（`@tanstack/react-virtual` 已引入）需与懒加载兼容

**错误状态：**
- IntersectionObserver 不支持 → 降级为立即加载

**成功指标：** 图片懒加载代码行数减少 50%+，消除重复实现

**复杂度：** simple

**优先级：** Must

---

### Story 3: Bundle 分析与优化

**作为** 开发者，**我想要** 可视化分析 Bundle 组成，**以便** 识别并消除过大的依赖

**验收标准：**
- [ ] Given 运行 `npm run analyze` When 构建完成 Then 生成 Bundle 分析报告（HTML 格式）
- [ ] Given 分析报告 When 查看 Then 能识别出占用最大的 5 个依赖
- [ ] Given 识别出过大依赖 When 优化 Then 首屏 JS 体积降低（量化记录）
- [ ] Given 重型页面组件 When 非首屏 Then 使用 `next/dynamic` 延迟加载

**边界条件：**
- `@next/bundle-analyzer` 需要配置
- `recharts`（图表库）、`framer-motion`（动画库）、`@xterm/xterm`（终端组件）是已知大依赖
- `codemirror` 仅 Docker Compose 编辑页使用，应 dynamic import

**错误状态：**
- 分析工具不影响生产构建

**成功指标：** 首屏 JS Bundle < 200KB（gzip），Total JS < 500KB

**复杂度：** standard

**优先级：** Should

---

### Story 4: 页面级 RSC 优化（渐进式）

**作为** 用户，**我想要** 页面更快显示内容框架，**以便** 减少白屏等待时间

**验收标准：**
- [ ] Given Dashboard 页面布局（标题、侧栏骨架） When 首次加载 Then 由服务端渲染（不依赖客户端 JS）
- [ ] Given 页面中的交互部分（图表、操作按钮） When 首次加载 Then 以客户端组件形式 hydrate
- [ ] Given 静态页面（access-denied, offline） When 加载 Then 完全服务端渲染
- [ ] Given 需要认证的数据 When SSR Then 不在服务端获取（保持客户端 fetch + cookie 认证）

**边界条件：**
- NAS 应用数据全部需要认证，SSR 数据获取不现实 → RSC 仅用于布局/骨架/静态内容
- `next-intl` 在 RSC 中需要 `getTranslations()` 而非 `useTranslations()`
- Dashboard layout 已是 `'use client'`，需拆分为 RSC layout + 客户端 content

**错误状态：**
- RSC 渲染错误 → 降级为客户端渲染（Next.js 自动处理）

**成功指标：** FCP 降低 200ms+，TTI 不退化

**复杂度：** standard

**优先级：** Could

## API 契约草案

本 Phase 无新 API。图片优化通过 Next.js Image 优化管线 + 已有 rewrite 代理实现。

| 方法 | 路径 | 描述 | 现状 |
|------|------|------|------|
| GET | `/api/v1/files/{id}/thumbnail` | 缩略图（已有） | 通过 rewrite 代理到后端 |
| GET | `/_next/image?url=...&w=...&q=...` | Next.js Image 优化（内置） | 需配置 `images.remotePatterns` |

## 开放问题

1. 后端缩略图 API 是否支持 Accept: image/webp 内容协商？若不支持，Next.js Image 优化管线可在前端层完成格式转换
2. `next/image` 对认证图片的代理是否需要额外 loader 配置？
3. `framer-motion` 是否可替换为更轻量的 CSS 动画方案？

---

## PM 审查记录

### R2: 边界条件与性能

- **发现 3 个改进点**
- 改进 1: `getAuthenticatedThumbnailUrl` 重复 **3 处**（ai-utils.ts、PersonCard.tsx、media/page.tsx），比 R1 多发现 1 处 → 已更新 Story 2 验收标准
- 改进 2: `next/image` 认证代理方案需明确 — NAS 图片全需认证，不能直接用 `next/image` 的 `src` 属性请求外部 URL。最优方案：通过已有 `/api/v1/:path*` rewrite 代理 + `next/image` loader 配置，让 Next.js 优化管线通过代理访问后端图片（cookie 自动携带）
- 改进 3: Bundle 分析 Story 3 缺少 `recharts` 按需导入检查 — recharts 是已知大依赖（~200KB），仅 Dashboard 和 Storage 页使用，应确认是否已 tree-shake
- 本轮结论: 通过，无结构性变更

### R3: 安全与可测试性

- **发现 2 个改进点**
- 改进 1: 图片 URL 中的 `token=xxx` 查询参数在浏览器历史和服务器日志中暴露敏感信息。改用 rewrite 代理后 cookie 自动认证，无需 URL token → 安全性提升，同时简化代码
- 改进 2: Bundle 优化的可测试性 — 需在 CI 中添加 Bundle size 门禁（`next build` 输出包含各路由 JS 大小），防止后续开发引入大依赖导致退化
- 本轮结论: 通过，R1 需回看的安全改进已纳入 Story 1 认证方案
