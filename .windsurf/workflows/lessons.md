# 历史经验教训

> 自动生成自中央 `reviews.jsonl`，由 `/learn` workflow 更新。
> 各角色 workflow 在执行前**必须读取本文件中对应章节**，避免重复犯错。
>
> 最后更新：2026-02-16 | 数据来源：62 条审查记录（i-zone）+ qq-bot-summary 项目回顾

---

## PM 注意事项

### [LL-PM-001] 用户旅程必须闭环（高频：8 次）

历史项目中最常见的问题是**功能做了但旅程断裂**：按钮不可点、页面无入口、注册后无引导。

**必查清单：**

- 每个页面的交互按钮是否都有实际功能（不能是装饰品）
- 新用户注册后是否有 Onboarding 引导，Dashboard 是否有真实数据
- 每个 Hook/API 是否都有对应的 UI 入口（如 useBookmark 必须有收藏按钮）
- 通知点击是否能跳转到对应内容
- 列表页是否有分页/加载更多

**典型案例：**

- 搜索框是装饰品，输入无反应（i-zone Phase 9）
- 收藏按钮有 Hook 无 UI 入口（i-zone Phase 14）
- 注册后 Dashboard 全是 0，用户死胡同（i-zone Phase 9）
- 通知 targetType 为 Project 时用 ID 而非 slug，链接 404（i-zone Phase 16）

### [LL-PM-002] 契约一致性（高频：5 次）

前后端契约不匹配是高严重度问题的主要来源。

**必查清单：**

- 评论系统的 targetType 映射是否覆盖所有实体类型（Post/Project/Gig）
- pathMap 是否与后端 API 路由完全一致
- 枚举值是否使用常量而非硬编码数字
- DTO 字段名是否前后端一致

**典型案例：**

- useComments 缺少 Gig 评论路径 targetType=2（i-zone Phase 23）
- 项目评论 targetType=0 未在 pathMap 中（i-zone Phase 24）
- CommentSection 注释与实际 targetType 映射不一致（i-zone Phase 24）

### [LL-PM-003] 安全与权限（高频：5 次）

**必查清单：**

- AuthGuard 的 PUBLIC_ROUTES 是否覆盖所有公开页面（/projects/、/gigs/、/feed/、/u/）
- Token 过期是否有自动刷新机制
- 编辑/删除页面是否有权限校验（ownerId 检查）
- API 返回的 DTO 是否暴露了敏感字段（如 email）
- SSR 场景下 QueryClient 是否会跨请求泄漏状态

**典型案例：**

- AuthGuard 未放行项目详情页，公开页面需登录（i-zone Phase 19）
- ExploreUserDto 暴露 email 字段（i-zone Phase 21）
- QueryClient 模块级单例导致跨请求状态泄漏（i-zone Phase 22）

---

## 架构师注意事项

### [LL-ARCH-001] API 契约设计要点

- 评论/点赞/收藏等通用功能，targetType 枚举必须在 ADR 中明确定义所有值
- DTO 设计时检查是否暴露了不必要的字段（最小化原则）
- 公开 API 和需认证 API 必须在契约中明确标注

### [LL-ARCH-002] 数据模型要点

- 删除实体时必须考虑级联删除（子评论、Like、Notification、Bookmark）
- 计数器字段（FollowerCount 等）递减时必须防止负数（Math.Max(0, count-1)）
- 邮箱和用户名比较必须规范化（ToLower + Trim）

### [LL-ARCH-003] 实时通信架构要点（qq-bot-summary 新增）

- SSE 流必须有心跳 keepalive（每 15s 发送 `: heartbeat`），否则 Nginx/代理会超时断连
- WebSocket 双向通信使用 echo/id + TaskCompletionSource 匹配请求和响应
- 反向 WebSocket（客户端主动连接服务端）比正向 WS 更易部署
- 第三方 API 认证格式必须从官方文档确认，不要猜测（如 NapCat 需要 SHA256 哈希）

### [LL-ARCH-004] SPA 部署要点（qq-bot-summary 新增）

- path-based SPA 路由需要后端 fallback 所有前端路径到 index.html
- Vanilla JS SPA 适合轻量管理面板，零构建工具，单文件部署
- 但单文件超过 500 行应考虑拆分

---

## 开发者注意事项

### [LL-DEV-001] 前端高频问题（按出现次数排序）

1. **暗色模式遗漏**（7+ 次）— 每个颜色类都要加 `dark:` 变体
2. **数字未格式化**（5+ 次）— 统计数字使用 `formatCount()`
3. **时间格式不一致**（3+ 次）— 列表页用 `formatRelativeTime()`，详情页用 `formatDate()`
4. **Loading 用 Spinner 而非 Skeleton**（3+ 次）— 列表页统一用 Skeleton
5. **空状态无提示** — `.map()` 渲染列表时必须处理空数组

### [LL-DEV-002] 后端高频问题

1. **级联删除遗漏** — 删除 Post/Project/Gig 时检查 Like/Comment/Notification/Bookmark
2. **自操作未检查** — 关注/点赞/收藏操作检查是否在操作自己
3. **null-forgiving 滥用** — 可空字段用 null 条件运算符替代 `!`
4. **异步调用** — 同步方法中不要调用异步操作

### [LL-DEV-003] 代码质量

- 不要重复实现已有的 Hook（如 debounce）
- DTO 定义放在 Models/Dtos/ 目录，不要散落在 Endpoints 文件中
- 使用 `router.push()` 而非 `window.history.back()`

### [LL-DEV-004] 实时通信开发要点（qq-bot-summary 新增）

1. **SSE 心跳** — SSE 端点每 15s 发送 `: heartbeat\n\n` 防止代理超时
2. **SSE 重连** — 前端 EventSource.onerror 中实现自动重连（延迟 3s）
3. **并发控制** — 异步操作（如 AI 总结生成）使用 SemaphoreSlim per group 防止重复
4. **图片尺寸** — 聊天中的图片必须有 max-width/max-height 限制
5. **配置验证** — 目录路径输入使用 debounce（600ms）实时验证，API 连通性用按钮手动触发

### [LL-DEV-005] Vanilla JS SPA 开发要点（qq-bot-summary 新增）

- 使用 CSS 变量实现暗色主题（替代 Tailwind dark: 变体）
- SPA 路由使用 `history.pushState` + `popstate` 事件
- 使用 `esc()` 函数对所有用户输入进行 HTML 转义防 XSS

### [LL-DEV-006] Tailwind v4 迁移要点（z-zone learn2 新增）

1. **渐变类名变更** — `bg-gradient-to-*` 改为 `bg-linear-to-*`（如 `bg-gradient-to-br` → `bg-linear-to-br`）
2. **任意值简化** — `h-[500px]` 改为 `h-125`，`w-[800px]` 改为 `w-200`
3. **批量迁移** — 使用全局搜索替换，一次性处理所有文件

### [LL-DEV-007] 前端 UI 布局模式（z-zone learn2 新增）

1. **确定性渐变封面** — 无封面图时，基于实体 ID hash 从预定义渐变色数组取模，显示首字母
2. **2 列详情布局** — `flex-col lg:flex-row` + `lg:w-80` 侧边栏，移动端自动堆叠
3. **可折叠 CTA** — 侧边栏表单默认收起显示引导文案，点击展开
4. **分段式筛选器** — 外层 `rounded-lg border bg-zinc-50 p-0.5`，内层按钮切换高亮
5. **进度步骤条** — 圆形节点 + 连接线，当前步骤 ring 高亮，已完成绿色勾

### [LL-DEV-008] 文件重命名必须全量搜索引用（forge 新增）

- 重命名文件后，必须用 `git grep` 扫描所有跟踪文件中的旧名引用
- 扫描范围包括：`.md`、`.ps1`、`.json`、`.gitignore`
- gitignored 的自动生成文件（pack.json/state.json）需单独处理或重新生成
- ASCII 框图中的文件名容易被遗漏

### [LL-DEV-009] Workflow 副本必须同步（forge 新增）

- 修改 `forge/workflows/` 后必须同步到 `.windsurf/workflows/`
- 否则 Cascade 读取的是过期版本，导致行为不一致
- 建议在每次 workflow 修改后立即执行 `Copy-Item` 同步

---

## UI 审查员注意事项

### [LL-UI-001] 必查项（历史高频）

1. **暗色模式全覆盖** — 检查所有 `bg-`、`text-`、`border-` 是否有 `dark:` 变体
2. **数字格式化** — 所有 Count 类数字是否使用 `formatCount()`
3. **时间格式一致** — 列表页 `formatRelativeTime()`，详情页 `formatDate()`
4. **Loading 一致性** — 列表页 Skeleton，操作中 Spinner
5. **空状态提示** — 列表为空时显示友好提示
6. **表单错误提示** — 表单提交失败时显示具体错误信息

---

## QA 注意事项

### [LL-QA-001] 旅程验证重点

- **新用户旅程**：注册 → Onboarding → Dashboard（数据非空）→ Feed（非空）→ 发帖
- **社交闭环**：关注 → Feed 出现 → 点赞/评论 → 通知 → 点击跳转
- **内容闭环**：创建项目 → 详情页 → 评论 → 收藏 → 搜索可找到
- **权限边界**：未登录访问公开页 → 正常；未登录访问私有页 → 跳转登录

### [LL-QA-002] 安全验证重点

- Token 过期后操作是否自动刷新（不能静默失败）
- 编辑/删除他人内容是否被拒绝
- API 返回数据是否包含敏感字段

### [LL-QA-003] 数据一致性重点

- 删除内容后，相关计数器是否同步减少
- 删除内容后，相关子数据（评论、通知）是否清理
- 计数器是否可能出现负数

### [LL-QA-004] 实时通信测试重点（qq-bot-summary 新增）

- SSE 端点是否在 15s 内发送心跳（防止代理超时）
- WebSocket 断连后是否自动重连
- 并发触发同一操作是否有锁保护
- 图片消息是否正确渲染且不超出容器
