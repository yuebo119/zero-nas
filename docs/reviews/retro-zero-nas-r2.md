# Zero-NAS 项目回顾报告 (第二轮)

**日期**: 2026-02-24
**项目**: Zero-NAS（个人 NAS 系统）
**回顾类型**: 全量第二轮回顾（基于六轮深度审计）
**上次回顾**: 2026-02-17

---

## 1. 本轮变更概况

### 1.1 Git 统计（2026-02-17 ~ 2026-02-24）

| 维度 | 数值 |
|------|------|
| 提交数（不含 merge） | 46 |
| 变更文件数 | 94 |
| 新增行数 | +10,523 |
| 删除行数 | -1,437 |
| 后端 .cs 变更文件 | 63 |
| 后端 .cs 变更行 | +7,062 / -816 |

### 1.2 提交类型分布

| 类型 | 数量 | 说明 |
|------|------|------|
| fix | 10 | 安全漏洞、数据 BUG、资源泄漏 |
| perf | 5 | N+1 查询、DbContext 池化、虚拟化列表 |
| refactor | 4 | 循环依赖消除、Program.cs 拆分 |
| security | 3 | httpOnly Cookie、SSRF 防护、路径遍历 |
| test | 3 | 集成测试 + CancellationToken 测试 |
| feat | 1 | React ErrorBoundary |
| devops | 1 | Docker 部署 + CI/CD |

### 1.3 测试增长

| 指标 | 首次回顾 | 本轮 | 增长 |
|------|----------|------|------|
| 后端测试数 | 15 | **84** | +69 (+460%) |
| 集成测试 | 0 | **16** | +16 |
| 单元测试 | 15 | **68** | +53 |

---

## 2. 六轮深度审计成果

### 2.1 审计概览

| 轮次 | Sprint | 完成项 | 核心领域 |
|------|--------|--------|----------|
| 第一轮 | S1-S4 | 16 | 安全漏洞、架构重构、连接池、测试 |
| 第三轮 | S5-S7 | 13 | CancellationToken、Cookie、API 一致性 |
| 第四轮 | S8-S9 | 8 | Hub 线程安全、批量 SQL、配置验证 |
| 第五轮 | S10-S11 | 10 | SSRF/路径遍历、资源泄漏、分页 DoS |
| 第六轮 | S12 | 8 | 分页 BUG、审计日志、CancellationToken 全栈 |
| **合计** | | **55** | |

### 2.2 关键修复分类

#### 🔴 P0 安全漏洞（9 项）
- **SEC-1~4**: httpOnly Cookie + RefreshToken 独立表 + CSRF Double Submit
- **SEC-5~7**: Cookie SameSite/Secure/MaxAge 强化
- **SEC-8**: DownloadService SSRF 防护（禁止回环/私有/链路本地地址）
- **SEC-9**: SavePath 路径遍历防护（Path.GetFullPath 规范化）
- **SEC-10**: 分片上传 FileId 路径遍历防护

#### 🔴 P0 数据完整性 BUG（2 项）
- **BUG-1**: GetUsersAsync 分页后内存过滤 → 推到 DB 层 WHERE
- **BUG-2**: RecalculateStorageUsedAsync AsNoTracking 后全量 UPDATE → ExecuteUpdateAsync

#### 🔴 P0 资源泄漏（2 项）
- **MEM-1**: MergeChunksAsync JsonDocument 缺少 using
- **MEM-2**: DownloadService CancellationTokenSource 未 Dispose

#### 🟡 P1 性能优化（7 项）
- **PERF-1**: BackupHealthService N+1 → Task.WhenAll 并行
- **PERF-2**: AddDbContext → AddDbContextPool
- **PERF-3**: 文件列表 @tanstack/react-virtual 虚拟化
- **PERF-4**: useFiles queryFn AbortSignal 传播
- **PERF-5**: UserRepository Search ToLower → EF.Functions.Like
- **S3-2**: FileService 循环依赖消除（IAuthService → ICurrentUserService）
- **S3-1**: Program.cs 拆分（661 行 → 458 行）

#### 🟡 P1 API 一致性（3 项）
- **API-1**: ComposeEndpoints → ApiResponse<T>
- **API-2**: DownloadEndpoints → ApiResponse<T>
- **API-3**: BackupEndpoints 30+ 响应点 → ApiResponse<T>.Ok/Fail 工厂方法

#### 🟡 P1 安全加固（4 项）
- **SEC-11**: 密码修改端点 RequireRateLimiting("auth")
- **SEC-12**: UserService 安全操作写入 IAuditService 审计日志
- **DOS-1**: 6 个端点 PageSize Math.Clamp(1, 100)
- **FE-1**: 移除 localStorage Token 存储

#### 🟢 P2 CancellationToken 传播（6 项）
- **CT-1~4**: 全端点 CancellationToken 传播（~89 个端点）
- **CT-5**: DownloadEndpoints 9 个端点
- **CT-6**: UserRepository/UserService 全方法（18+21 方法，44 处调用）

#### 🟢 P2 线程安全 + 代码质量（4 项）
- **TS-1**: ComposeHub/NotificationHub ConcurrentDictionary
- **CLEAN-1**: AIEndpoints static Dictionary → ConcurrentDictionary
- **CFG-1~2**: Hangfire 定时清理 + HttpClient Timeout 注册配置

---

## 3. 知识提取

### A. Bug 与质量知识

**新发现的高频 Bug 模式**:

| 模式 ID | 出现次数 | 描述 | 项目 |
|---------|----------|------|------|
| `ssrf-url-validation` | 1 | 下载 URL 未验证协议/IP，允许内网扫描 | zero-nas |
| `path-traversal-save` | 2 | 文件保存路径未规范化，允许 ../../ 遍历 | zero-nas |
| `pagination-memory-filter` | 1 | DB 分页后内存过滤导致 total 不准确 | zero-nas |
| `asnotracking-then-update` | 1 | AsNoTracking 查询后修改实体全量 UPDATE | zero-nas |
| `idisposable-leak` | 2 | IDisposable 对象（JsonDocument/CTS）未 Dispose | zero-nas |
| `static-dict-no-lock` | 2 | static Dictionary 并发访问无保护 | zero-nas |
| `pagesize-no-limit` | 6 | 分页 pageSize 无上限，可 OOM | zero-nas |

**残留 TODO 统计（当前）**:

| 位置 | 内容 | 优先级 |
|------|------|--------|
| `MediaMetadataExtractor.cs` (3) | EXIF 解析相关 TODO | 低 |
| `RunningTasksPanel.tsx` (2) | UI 相关 TODO | 低 |
| `QuotaServiceTests.cs` (1) | 测试相关 TODO | 低 |

### B. 架构与技术知识

**本轮新验证的架构模式**:

1. **ExecuteUpdateAsync 单字段更新** — 替代 AsNoTracking → Update 全量 UPDATE 模式，精确控制 SQL
2. **IHttpClientFactory Named Client** — Timeout 等配置在 DI 注册时设置，避免构造函数污染共享实例
3. **CancellationToken 全栈传播** — 从 Endpoint → Service → Repository → EF Core，完整链路
4. **ApiResponse<T>.Ok/Fail 工厂方法** — 统一 API 响应格式，语义化错误码
5. **EF.Functions.Like** — 替代 ToLower() 比较，允许 SQLite 走索引
6. **ConcurrentDictionary** — 替代 Dictionary + lock，减少锁竞争
7. **SSRF URL 白名单验证** — IsUrlSafe() 验证协议 + 解析 IP 排除内网地址
8. **Path.GetFullPath 规范化** — 路径遍历防护的标准做法

**可复用的安全模式**:

- `IsUrlSafe()` — SSRF URL 验证（协议 + IP 解析 + 排除列表）
- `SanitizeFileName()` — 文件名清洗（移除非法字符）
- `Path.GetFullPath` + `StartsWith(root)` — 路径遍历防护
- `Math.Clamp(pageSize, 1, 100)` — 分页 DoS 防护
- `RequireRateLimiting("auth")` — 敏感端点限流

### C. 流程与 Workflow 知识

**深度审计流程验证**:

六轮审计证明了系统化代码审查的价值：
- 第一轮发现的问题最多（16 项），覆盖面最广
- 后续轮次发现的问题更深入（SSRF、路径遍历、数据完整性）
- 每轮都保持编译通过 + 测试通过的纪律
- 小批量提交（每个 Sprint 独立 commit）便于回滚

**本项目 Workflow 使用情况**:

- 未使用 /go 标准流程（直接深度审计模式）
- 未使用 /pm-story（需求已在 docs/ 中定义）
- 未使用 /qa-review（审计本身包含了 QA 角色）
- `/learn` 手动触发，执行项目回顾

---

## 4. 改进建议

### 4.1 Bug 模式库改进

| 操作 | ID | 描述 | 严重度 |
|------|----|------|--------|
| **新增** | `ssrf-url-validation` | 下载/请求 URL 未验证协议和 IP | high |
| **新增** | `path-traversal-save` | 文件保存路径未规范化 | high |
| **新增** | `pagination-memory-filter` | DB 分页后内存过滤导致 total 不准 | high |
| **新增** | `asnotracking-then-update` | AsNoTracking 查询后修改实体 | medium |
| **新增** | `idisposable-leak` | IDisposable 对象未 using/Dispose | high |
| **新增** | `static-dict-no-lock` | static Dictionary 并发访问 | medium |
| **新增** | `pagesize-no-limit` | 分页 pageSize 无上限 | medium |
| **优化** | `counter-negative` | 扩展 regex 覆盖 StorageUsed 字段 | - |

### 4.2 检查清单改进

| 操作 | 分类 | 检查项 |
|------|------|--------|
| **新增** | backend | 下载/代理 URL 是否验证协议和 IP（SSRF） |
| **新增** | backend | 文件保存路径是否 Path.GetFullPath + StartsWith 验证 |
| **新增** | backend | 分页 pageSize 是否 Math.Clamp(1, 100) |
| **新增** | backend | IDisposable 对象是否 using/finally Dispose |
| **新增** | backend | DB 过滤是否在分页前执行（WHERE before SKIP/TAKE） |
| **新增** | backend | 安全操作是否写入审计日志（密码/角色/状态变更） |
| **新增** | backend | static 集合是否使用 Concurrent* 类型 |
| **新增** | backend | CancellationToken 是否从端点传播到 Repository |

### 4.3 Lessons 新增

| ID | 角色 | 标题 | 内容 |
|----|------|------|------|
| `ll-arch-nas-001` | arch | ExecuteUpdateAsync 替代全量 UPDATE | AsNoTracking 查询后不要修改实体再 Update，使用 ExecuteUpdateAsync 精确更新字段 |
| `ll-dev-nas-001` | dev | SSRF 防护三层验证 | URL 验证需要协议白名单 + IP 解析 + 排除内网地址，不能只检查域名 |
| `ll-dev-nas-002` | dev | CancellationToken 全栈传播模式 | 接口使用 default 参数向后兼容，调用方逐步传播 |
| `ll-qa-nas-001` | qa | 系统化深度审计流程 | 六轮审计证明分 Sprint 小批量修复（每轮 8-16 项）比一次性大改更安全 |

### 4.4 项目技术债更新

| 优先级 | 项目 | 说明 | 状态 |
|--------|------|------|------|
| ~~中~~ | ~~后端测试不足~~ | ~~仅 15 个测试~~ | ✅ 已解决（84 个） |
| ~~高~~ | ~~安全漏洞~~ | ~~10+ 项~~ | ✅ 已解决（0 项） |
| 中 | 删除大文件功能 | `storage/page.tsx` TODO 未实现 | 遗留 |
| 低 | 错误追踪集成 | `errorHandler.ts` Sentry 未集成 | 遗留 |
| 低 | MediaMetadataExtractor | 3 个 TODO 待处理 | 遗留 |

---

## 5. 量化指标对比

| 指标 | 首次回顾 (02-17) | 本轮 (02-24) | 变化 |
|------|------------------|--------------|------|
| 后端测试数 | 15 | **84** | +460% |
| CancellationToken 覆盖端点 | ~10 | **~89** | +790% |
| API 响应格式一致 | 4/7 端点文件 | **7/7** | 100% |
| 已知安全漏洞 | 10+ | **0** | -100% |
| 路径遍历防护 | 部分 | **全覆盖** | - |
| 分页 DoS 防护 | 2/8 端点 | **8/8** | 100% |
| 线程安全问题 | 6 处 | **0** | -100% |
| 资源泄漏点 | 2 处 | **0** | -100% |
| 审计日志覆盖 | 登录/登出 | +密码/重置 | +2 |
| 数据完整性 BUG | 2 处 | **0** | -100% |
| 残留 TODO | 3 处 | **6 处** | +3（新发现） |

---

## 6. 总结

本轮六轮深度审计共完成 **55 项优化**，覆盖安全（9 项）、数据完整性（2 项）、性能（7 项）、API 一致性（3 项）、资源泄漏（2 项）、CancellationToken 传播（6 项）、线程安全（4 项）等领域。

**最大收获**:
1. 系统化审计（分 Sprint 小批量）比一次性大改更安全、更可控
2. SSRF + 路径遍历是 NAS 类应用最危险的安全向量，必须在早期防护
3. CancellationToken 全栈传播需要从接口层开始设计，后补代价大

**项目当前状态**: 生产就绪，无 P0 遗留项。
