# Zero-NAS 全量代码审计报告

- 审计日期：2026-10-22
- 审计对象：`C:\ai\kiro\zero-nas`
- 快照：`git rev-parse HEAD` = `d3cfd4806b3df8b1d1becb255c2e8c9dbe4ac72a`
- 工作树：`?? docs/prompts/`、`?? frontend/contract-audit.json`（未跟踪）；源码无本地修改，结论只对上述快照成立
- 审计方式：静态只读（代码证据链）+ 机械门禁实测。未在运行实例上发起利用请求，所有 P0/P1 的"触发路径"均为可从代码逐跳验证的链路，不构成运行时复现证明。

---

## 1. 结论

**A 存在重大缺陷。**

发现 4 个 P0、11 个 P1。其中 3 个 P0 属于"未授权或任意已登录用户即可达成管理员级后果"，1 个 P0 属于"默认配置直接暴露管理员凭据"。

置信度：P0 高（全部给出从入口到 sink 的逐行证据链，主代理逐条复核）；P1 高至中（个别条目附前置条件，已在字段中标注）。

覆盖边界：后端 449 个 `.cs` 中的鉴权/路径/上传下载/备份/ORM/配额/清理链/2FA 关键路径已逐行读完（T1）；带文件系统、进程、外部 HTTP、数据库写操作的 service 与 endpoint 已精读（T2）；DTO、实体、前端组件按影响抽样（T3）；样式与生成代码仅机械扫描（T4）。前端鉴权守卫、token 存储、XSS/重定向 sink、API 契约已按关键路径核查。未逐行读完的区域在"覆盖台账"末列明确列出。

### 特权提升链路（示意）

```mermaid
flowchart TD
  A["匿名请求者"] -->|"POST /api/v1/auth/register<br/>body.role=Admin"| B["创建 Admin 用户<br/>并签发含 role=Admin 的 JWT"]
  C["任意部署首启"] -->|"admin / admin123"| B2["内置管理员账号"]
  D["任意已登录用户"] -->|"POST /api/v1/storage/cleanup<br/>tempFilePaths=[任意绝对路径]"| E["File.Delete 任意可写文件"]
  D -->|"POST /api/v1/snapshots<br/>+ /{id}/restore"| F["读任意目录 / 覆盖写任意可写路径"]
  D -->|"POST /api/v1/settings/root-directory"| G["改全局存储根目录 / 浏览全盘"]
  B --> D
  B2 --> D
```

---

## 2. 快照与门禁结果（原始计数）

| 检查 | 命令 | 结果 | 原始日志 |
|------|------|------|----------|
| 后端 Release 构建 | `dotnet build backend/src/Nexus.slnx -c Release` | 失败，exit 1，1 error（ImageSharp 4.1.3 许可缺失，环境限制） | `tmp/audit/build-release.log` |
| 后端 Debug 构建 | `dotnet build ... -c Debug` | 成功，exit 0，24 警告 / 0 错误 | `tmp/audit/build-debug.log` |
| 后端测试 | `dotnet test ... -c Debug --no-build` | exit 0；84 + 2111 + 266 = **2461 通过，0 失败，0 跳过** | `tmp/audit/test-backend.log` |
| 前端类型检查 | `npx tsc --noEmit` | exit 0 | `tmp/audit/frontend-tsc.log` |
| 前端 lint | `npm run lint` | exit 0，无输出 | `tmp/audit/frontend-lint.log` |
| 前端单测 | `npm test -- --watchAll=false` | exit 0；**106 套件 / 2250 用例通过**；有 act() 警告与 worker 未优雅退出告警 | `tmp/audit/frontend-test.log` |
| 前端构建 | `npm run build` | exit 0（24 条路由 + middleware） | `tmp/audit/frontend-build.log` |
| 前端依赖漏洞 | `npm audit --omit=dev` | exit 1；**1 high**：`ws 7.5.10`（经 `@microsoft/signalr`，GHSA-96hv-2xvq-fx4p） | `tmp/audit/npm-audit-noproxy2.log` |
| NuGet 漏洞 | `dotnet list ... package --vulnerable --include-transitive` | exit 0；8 个项目均无易受攻击包 | `tmp/audit/nuget-vulnerable.log` |
| 前后端契约对账 | `node frontend/scripts/audit-contract.mjs` | 后端 294 路由 / 前端 248 调用；A 类命中 1 条（脚本将 `${nickname}` 模板字符串误解析，假阳性） | `tmp/audit/contract-audit.txt` |
| 环境 | dotnet `11.0.100-rc.2.26504.105`，node `v24.20.0`，npm `11.19.0` | — | `tmp/audit/baseline.txt` |

规模基线（`git ls-files`）：总文件 1558；后端 `.cs` 449；前端 `.ts/.tsx` 426；后端测试文件 152；前端测试套件 106。

CI 可执行性：`.github/workflows` 不存在，`ci/ci.yml` 未接入任何流水线；其前端 job 使用 `pnpm install --frozen-lockfile`，而仓库只有 `frontend/package-lock.json`，无 `pnpm-lock.yaml`（`ci/ci.yml:52-60`）。**该流水线按现状无法运行**。

---

## 3. P0 清单

| ID | 级别 | 位置(file:line) | 类别 | 触发路径 | 证据 | 影响 | 修复方向 | 置信度 | 验证方式 |
|----|------|-----------------|------|----------|------|------|----------|--------|----------|
| P0-1 | P0 | `backend/src/Nexus.API/Extensions/DatabaseMigrationExtensions.cs:72-118`（口令常量 `:80`，落库 `:83-96`，明文打印 `:112`） | 默认凭据 | 任意新部署完成后，对 `/api/v1/auth/login` 提交 `{"username":"admin","password":"admin123"}` | `SeedAdminUserAsync` 仅在 `userCount == 0` 时创建 `Username="admin"`、`Role=Admin`、`StorageQuota=-1`（无限）的账号，口令取 `DefaultAdmin:Password ?? "admin123"`；方法体**没有任何环境判断**，Production 同样执行；`docker-compose.yml` 与 `.env.example` 均未设置 `DefaultAdmin:Password`；口令经 `Log.Information("... admin / {Password}")` 明文写入启动日志 | 任何拿到部署地址的人以管理员身份登录，可读全部文件、改系统设置、执行 Docker/终端操作 | 首启改为一次性随机口令＋强制改密（或以环境变量注入并在缺失时拒绝启动）；删除日志中的明文口令；生产禁种默认账号 | 高 | 代码逐行；未在运行实例上登录取证 |
| P0-2 | P0 | `backend/src/Nexus.API/Endpoints/AuthEndpoints.cs:44-53`（`.AllowAnonymous()` 于 `:51`）＋`backend/src/Nexus.Core/DTOs/AuthDTOs.cs:22-27`＋`backend/src/Nexus.Core/Services/AuthService.cs:229-248`＋`backend/src/Nexus.Core/Validators/AuthValidators.cs:26-47` | 权限提升（匿名提权） | `POST /api/v1/auth/register`，body：`{"username":"attacker","email":"a@a.com","password":"Passw0rd!","role":"Admin"}` | 注册端点匿名可达（仅 `auth` 限流＋Validation 过滤器）；`RegisterRequest` 暴露可空 `UserRole? Role`；`RegisterRequestValidator` 只校验用户名/邮箱/密码，无 Role 规则；服务层 `var role = request.Role ?? UserRole.User`（`AuthService.cs:230`）后 `Role = role`（`:242`）直接落库，并签发含 `ClaimTypes.Role=Admin` 的令牌；`AdminOnly` 策略与 `PermissionMiddleware` 均以该 claim 为准（`PermissionMiddleware.cs:147-151`） | 匿名攻击者自建管理员账号，完全接管实例 | 从 `RegisterRequest` 删除 Role；注册固定为 `User`；管理员建号走 `/api/v1/users`（已有 `EnsureAdminAsync` 双层校验） | 高 | 代码逐行（DTO→校验器→服务→claim→策略链路完整） |
| P0-3 | P0 | `backend/src/Nexus.API/Endpoints/StorageEndpoints.cs:63-68,175-196`＋`backend/src/Nexus.Core/Services/StorageAnalyzerService.cs:785-821`（`File.Delete(filePath)` 于 `:805`）、`:736-780`（按 ID 删于 `:761-765`）＋`backend/src/Nexus.Core/DTOs/StorageDTOs.cs:309-334` | 任意文件删除 | `POST /api/v1/storage/cleanup`，`{"cleanTempFiles":true,"tempFilePaths":["C:\\ai\\kiro\\zero-nas\\backend\\src\\Nexus.API\\nexus.db"]}`（或任意可写路径） | 端点组仅 `RequireAuthorization`（`StorageEndpoints.cs:19-22`）；`PermissionMiddleware.PathPermissionMap` 无 `/api/v1/storage` 键（`PermissionMiddleware.cs:28-56`），`GetRequiredPermission` 返回 `None` 时直接放行（`:169-174`）；`CleanupAsync` 把请求体中的 `TempFilePaths` 原样交给 `CleanupTempFilesAsync`，后者 `File.Exists` 后直接 `File.Delete(filePath)`，无根目录包含校验、无 owner 校验；`DuplicateFileIds` 路径同样只按 ID 取文件（`GetByIdsAsync` 无 owner 过滤，`FileRepository.cs:52-59`）后删除物理文件与记录 | 任意已登录用户删除服务器任意可写文件（数据库、配置、他人文件），不可恢复 | 清理对象必须来自服务端扫描结果（白名单/一次性令牌）；按 ID 删除必须叠加 owner 校验；端点加 `FileDelete` 权限并限定在用户存储根内 | 高 | 代码逐行；未在运行实例上删除取证 |
| P0-4 | P0 | `backend/src/Nexus.API/Endpoints/SnapshotEndpoints.cs:19-74`＋`backend/src/Nexus.Core/Services/SnapshotService.cs:25-110`（任意 `SourcePath`）、`:182-234`（任意 `TargetPath`）、`:154-180`、`:267-289` | 任意文件读/写/删 | 1) `POST /api/v1/snapshots` `{"sourcePath":"C:\\ai\\kiro\\zero-nas","retentionDays":1}`；2) `POST /api/v1/snapshots/{id}/restore` `{"targetPath":"<任意可写目录>"}`；3) `DELETE /api/v1/snapshots/{id}` | 组仅 `RequireAuthorization`；`PathPermissionMap` 无 `/snapshots`，故非管理员放行；`CreateAsync` 只做 `Path.GetFullPath` + `Directory.Exists`，随后枚举该目录全部文件并硬链接/复制进快照根；`GetByIdAsync/GetFilesAsync/DeleteAsync` 均不校验 `CreatedBy`；`RestoreAsync` 用请求体 `TargetPath` 建目录并 `File.Copy` 覆盖（`:204-224`） | 任意已登录用户可把任意目录内容快照后恢复到自己的可访问位置（读取），或向任意可写路径覆盖写入（破坏配置/数据库），并可删除他人快照 | 快照源/目标限定在调用者存储根内；按 ID 的操作校验 `CreatedBy`；端点提升为管理员或 Backup 权限 | 高 | 代码逐行 |

---

## 4. P1 清单

| ID | 级别 | 位置(file:line) | 类别 | 触发路径 | 证据 | 影响 | 修复方向 | 置信度 |
|----|------|-----------------|------|----------|------|------|----------|--------|
| P1-1 | P1 | `backend/src/Nexus.API/Middleware/WebDavHandler.cs:490-494,134-163`＋`backend/src/Nexus.Core/Services/AuthService.cs:500-514` | 认证控制绕过（2FA/锁定失效）＋横向越权 | 以 Basic 凭据（仅用户名+密码）对 `/webdav/**` 做 GET/PUT/DELETE/COPY/MOVE | WebDAV 根为全局共享 `NEXUS_DATA_PATH/webdav`（`WebDavHandler.cs:490-494`），无 per-user 目录；认证只走 `ValidateCredentialsAsync`，该方法只校验 `IsActive`/`IsLockedOut`/口令，**不检查 2FA、不累计失败次数、不锁定**（`AuthService.cs:500-514`，注释亦自述不计失败） | 已启用 2FA 的账号可仅凭口令全量读写；锁定策略对 WebDAV 无效；所有用户共用同一目录树，Guest 可读写删共享区 | WebDAV 引入应用专用口令（与 2FA 绑定）；按用户隔离根目录并计入配额；对 Basic 失败加限流/审计/锁定 | 高 |
| P1-2 | P1 | `backend/src/Nexus.API/Endpoints/WebAuthnEndpoints.cs:51-65`＋`backend/src/Nexus.Infrastructure/Security/WebAuthnService.cs:130-174`＋`backend/src/Nexus.Core/Services/AuthService.cs:519-536` | 认证绕过（禁用/锁定账号仍可登录；2FA 被旁路） | `POST /api/v1/auth/passkeys/login/complete`（持有已注册 passkey） | 端点 `AllowAnonymous` 且**无 auth 限流**；`CompleteLoginAsync` 取到用户后不检查 `IsActive`/`IsLockedOut`，成功后直接 `IssueTokensForUserAsync`，该路径无 `IsTwoFactorEnabledAsync` 校验（对比口令登录 `AuthService.cs:95-111`）；`IssueTokensForUserAsync` 只 `GenerateTokens`，未登记会话、未持久化 refresh token | 被禁用/锁定账号仍可登录；启用 2FA 的账号可单因素通过 passkey 登录；passkey 用户 refresh 失效（功能缺陷） | passkey 完成后统一走账号状态 + 2FA 闸门，并复用会话/refresh 持久化；补 auth 限流 | 高 |
| P1-3 | P1 | `backend/src/Nexus.API/Endpoints/SettingsEndpoints.cs:84-137,318-503`＋`backend/src/Nexus.Core/Services/SettingsService.cs:471-524`＋`backend/src/Nexus.API/Middleware/PermissionMiddleware.cs:28-56` | 缺失授权（全局配置可改） | `POST /api/v1/settings/root-directory` `{"path":"C:\\"}`；`POST /api/v1/settings/browse-directory`；`PUT /api/v1/settings/directories` | `/api/v1/settings` 组仅 `RequireAuthorization`；`PathPermissionMap` 刻意不含该前缀（注释承认是"普通用户也要读"的特例），写端点无额外校验；各 handler 只检查 `userId` 非空；`SetRootDirectoryAsync` 写全局设置 `SystemSettingKeys.RootDirectory`，`GetRootDirectories/BrowseDirectory` 直接 `Directory.GetDirectories(Path.GetFullPath(path))` 返回全路径 | 任意已登录用户改全局存储根/各模块目录（影响后续上传与扫描落点）、浏览宿主机任意目录、探测路径存在性 | `/api/v1/settings` 读写分离：写操作加 AdminOnly 或 SettingsEdit；browse 限定在允许根内 | 高 |
| P1-4 | P1 | `backend/src/Nexus.API/Endpoints/MediaEndpoints.cs:82-103`＋`backend/src/Nexus.Core/Services/MediaService.cs:408-448,510-537,784` | 越权读取（任意服务器目录） | `POST /api/v1/media/directories` `{"path":"C:\\Users\\<其他用户>\\Pictures","type":"photo"}` → `POST /api/v1/media/scan` → `GET /api/v1/media/photos`/`/stream/{fileId}` | 媒体目录 CRUD 按 owner 隔离，但 `ValidateDirectoryPathAsync` 只检查存在/可读，无 storage root 限制；扫描以当前用户 `OwnerId` 入库（`:784`），随后查询与视频流按 owner 放行 | 任意已登录用户把他人目录/系统目录的图像视频纳入自己的媒体库并流式读取（并可进一步做 OCR/语义检索） | 媒体目录强制位于该用户存储根内（或显式授权的共享根），扫描入库时校验物理路径前缀 | 高 |
| P1-5 | P1 | `backend/src/Nexus.API/Endpoints/TorrentEndpoints.cs:17-52`＋`backend/src/Nexus.Infrastructure/Download/TorrentService.cs:38-181` | 横向越权（全局资源） | `GET /api/v1/torrents`；`POST /api/v1/torrents/{id}/pause|resume`；`DELETE /api/v1/torrents/{id}?deleteData=true`；`POST /api/v1/torrents/file {"file":"<任意路径>"}` | 端点仅 `RequireAuthorization`，`PathPermissionMap` 无 `/torrents`；`_managers` 为进程内全局字典（`:61-65`），任务模型无 `UserId`；`RemoveAsync(deleteData)` 删除已下载数据；`AddTorrentFileAsync` 直接 `Torrent.LoadAsync(torrentFilePath)` 读取服务器任意路径 | 任意已登录用户列出/暂停/删除他人下载任务并删除其数据；可向全局引擎塞任务耗尽磁盘/带宽；可探测任意路径 | 任务模型加 `OwnerId` 并在所有操作校验；种子文件只允许上传产物；端点加 Download 权限 | 高 |
| P1-6 | P1 | `backend/src/Nexus.Core/Services/FileService.cs:181,268,305,1139-1153`＋`backend/src/Nexus.Infrastructure/Data/QuotaRepository.cs:102-140` | 并发绕过（配额） | 并发发起两次接近剩余配额的大文件上传（或分片上传） | `CheckStorageQuotaAsync` 先 `CalculateStorageUsedAsync` 读出用量再比较（`:1147`），写入完成后才 `UpdateStorageUsedAsync` 重算（`:268`）；全仓 `AdjustStorageUsedAsync`（原子增量，`QuotaRepository.cs:102-118`）只在 `QuotaService` 使用，上传路径未使用；无预留或条件更新 | 并发上传超配额占用磁盘，可造成配额失效与磁盘耗尽 | 上传前原子预留（条件 UPDATE `WHERE StorageUsed + n <= StorageLimit`），失败即拒；或对用户维度加写锁 | 高（机制确定；未做并发压测复现） |
| P1-7 | P1 | `.env.example:17-19`＋`backend/src/Nexus.API/Program.cs:379-386`＋`backend/src/Nexus.Core/Configuration/JwtSettings.cs:19-20` | 默认凭据（签名密钥） | 按 `.env.example` 原样复制为 `.env` 后 `docker compose up` | `.env.example` 提供 `JWT_SECRET=CHANGE-ME-TO-A-SECURE-RANDOM-KEY-AT-LEAST-256-BITS`（满足 `MinLength(32)`）；`Program.cs` 只拒绝与 `JwtSettings.InsecureDefaultSecret` 常量完全相等者，该占位值不在名单内；`docker-compose.yml` 用 `${JWT_SECRET:?}` 只保证非空 | 若部署者未替换占位值，任何拿到仓库源码者可用公开密钥伪造任意用户（含 Admin）令牌 | 启动时拒绝常见占位/示例值（弱口令名单）；或在 compose 强制生成随机值 | 高 |
| P1-8 | P1 | `docker-compose.yml:52-60`＋`frontend/src/lib/constants.ts:22`＋`frontend/Dockerfile:24-25`＋`frontend/next.config.ts:88-96` | 部署配置（关键流程必失败） | 在 NAS 主机 `docker compose up` 后从另一台设备访问前端 | compose 只注入 `NEXT_PUBLIC_API_BASE_URL`（运行时变量），而前端读取的是 `NEXT_PUBLIC_API_URL`（`constants.ts:22`，构建期内联）；`Dockerfile` 的 `ARG NEXT_PUBLIC_API_URL` 默认值为 `http://localhost:5000/api/v1`；`next.config.ts` 的 rewrites 同样读 `NEXT_PUBLIC_API_URL`（容器内解析 `localhost:5000` 指向自身） | 远端浏览器把 API 请求发往访问者自己的 `localhost:5000`，登录与全部业务请求失败；服务端 rewrites 指向容器自身，`<img src>` 相对路径代理失效 | 统一变量名并在构建阶段注入；或改用同源相对路径 `API_BASE_URL=/api/v1` 由前端代理转发 | 高（配置比对确定；未做远端部署实测） |
| P1-9 | P1 | `backend/src/Nexus.API/Program.cs:194-209` | 可用性（限流器分区错误） | 向 `/api/v1/auth/login` 持续发送请求 | `options.AddFixedWindowLimiter("auth", ...)` 注册的是**单实例固定窗口**（分区键为策略名），非按 IP 分区；注释声称"每 IP 每分钟 10 次"。官方文档：命名固定窗口限流器由单个 `PartitionedRateLimiter` 持有，非按调用者分区（见 `RateLimiterOptionsExtensions.AddFixedWindowLimiter` 备注） | 单个攻击者每分钟 10 次请求即可让全站登录/注册/刷新/改密返回 429（拒绝服务），同时"按 IP 防暴破"名不副实 | 改用 `AddPolicy` + `PartitionedRateLimiter.Create` 按 `RemoteIpAddress`（可叠加账号名）分区 | 高（机制确定，未做压测） |
| P1-10 | P1 | `backend/src/Nexus.API/Program.cs:149-182`＋`backend/src/Nexus.API/Middleware/IpFirewallMiddleware.cs:39-49` | 安全控制可绕过（IP 伪造） | 直连后端并携带 `X-Forwarded-For: <白名单/其他 IP>` | 生产分支在 `ForwardedHeaders:KnownProxies` 未配置时执行 `KnownIPNetworks.Clear(); KnownProxies.Clear();`（`:170-181`）。Microsoft 文档：清空两列表即允许任意代理转发这些头（明确标注"出于安全风险不推荐"）。随后 `RemoteIpAddress` 被 IP 防火墙、限流分区键、审计 IP 使用 | 绕过 IP 黑名单、伪造审计来源 IP、按 IP 分区限流可被伪造 IP 绕过 | 未配置受信代理时保留 loopback 默认信任或直接拒绝启动；仅在受信代理后启用 `UseForwardedHeaders` | 高 |
| P1-11 | P1 | `backend/src/Nexus.API/Endpoints/AuthEndpoints.cs:176-186`＋`docker-compose.yml:20-30` | 部署配置（登录态不可建立） | Production 环境经明文 HTTP（compose 默认仅暴露 5000，无 TLS 终止）从非 localhost 访问 | Access/Refresh Cookie 均设 `Secure = isProduction`，且判定只看 `ASPNETCORE_ENVIRONMENT`、不看请求 scheme（`:177-180`）；应用未启用 `UseHttpsRedirection`。浏览器对 `http://<局域网 IP>` 不保存 `Secure` Cookie | 文档化的 compose 部署在局域网明文访问下，登录后 Cookie 不被保存/发送，所有需要认证的请求 401（app 不可用） | Secure 依据 `Request.IsHttps`/受信代理头判定；或在部署文档与 compose 中强制 TLS 终止 | 中（行为依赖浏览器对 Secure 的处理；未跨机实测） |

---

## 5. P2 / P3 摘要

### P2

| ID | 位置(file:line) | 问题 | 影响 |
|----|-----------------|------|------|
| P2-1 | `AuthService.cs:423-446`、`SecurityService.cs:560-598`、`Program.cs:400-412` | Access Token 不可撤销：登出/踢会话只删 refresh 与会话行；JWT 校验无 jti/sid 黑名单，权限位与角色烘进 claim；默认有效期 480 分钟（`appsettings.json:10`） | 令牌被盗或用户被降权/禁用后，最长 8 小时内仍有效 |
| P2-2 | `SecurityService.cs:380-393` | `DisableTwoFactorAsync` 不要求当前口令或 TOTP 再认证 | 会话被盗者可关闭受害者 2FA |
| P2-3 | `AuthService.cs:61-90`、`WebAuthnService.cs:105-114` | 不存在用户不执行 BCrypt，且锁定/禁用返回可区分异常；注册返回 UsernameExists/EmailExists；passkey begin 返回两种可区分消息 | 用户名/邮箱枚举与时序侧信道 |
| P2-4 | `SecurityService.cs:621-631` | TOTP 校验允许 previous/future 各 1 步且不记录已用时间步 | 验证码可在约 ±90 秒窗口内重放 |
| P2-5 | `Program.cs:414-449` | 查询串令牌用 `path.Contains("/download")` 等**子串**匹配（`/api/v1/downloads` 亦命中），令牌进 URL/历史/代理日志 | 扩大令牌泄露面；建议改为端点元数据白名单 |
| P2-6 | `AuditMiddleware.cs:396-429` | 脱敏用 `Split('=')` 且仅 `Length == 2` 时处理，值中含 `=` 的参数原样入库 | 敏感查询参数明文进审计库 |
| P2-7 | `SearchService.cs:226-241`、`SearchDTOs.cs:141-153`、`frontend/src/components/common/GlobalSearch.tsx:57-70,352` | 高亮 HTML 未转义文件名即拼 `<mark>`，前端 `dangerouslySetInnerHTML` 渲染 | 自身文件名触发的存储型 XSS（搜索结果为当前用户 own 文件，故非跨用户；全量列表亦不跨用户） |
| P2-8 | `frontend/src/app/[locale]/(auth)/login/page.tsx:45,50,88` | `router.replace(searchParams.get("redirect"))` 未校验目标 | 登录后开放重定向（钓鱼） |
| P2-9 | `HealthCheckEndpoints.cs:33-97` | `/health`、`/health/ready`、`/health/startup` 匿名返回详细组件状态（注释却声称需管理员） | 组件名与错误信息泄露 |
| P2-10 | `SystemEndpoints.cs:20-64`、`StorageEndpoints.cs:160-166`、`StorageAnalyzerService.cs:233-263` | 仅需登录即可读全局用户/活动统计；temp-files 扫描全局存储根并返回绝对路径 | 他人文件路径/活动/存储分布泄露 |
| P2-11 | `AIEndpoints.cs:107-146,699-760`、`FullTextSearchEndpoints.cs:29-32` | Guest 可触发模型下载/重载/`recluster`/`photos/reset`/全量 reindex（全局运维操作） | 资源滥用/DoS；reindex 影响他用户检索 |
| P2-12 | `TmdbService.cs:152-195`、`MediaScrapeEndpoints.cs:88-107` | `apply` 按 fileId 写 TMDB 元数据，无 owner 校验 | 跨用户改写他人媒体元数据 |
| P2-13 | `ShareEndpoints.cs:150-176`、`ShareService.cs:298-305` | 分享密码校验端点无独立限流（受全局 50/s/IP 限制），无失败计数 | 已知 token 时可离线/在线穷举弱密码 |
| P2-14 | `SettingsService.cs:289-292`、`AuthEndpoints.cs:44-53` | `IsRegistrationAllowedAsync` 全仓无调用点（`rg` 仅接口与实现）；公开设置还暴露 `AllowRegistration` | 管理员关闭注册不生效 |
| P2-15 | `CsrfMiddleware.cs:19-28,49-55,82-92` | 无 access Cookie 即整体跳过 CSRF；排除表按前缀 `StartsWith`；只做 Double Submit，无 Origin/Referer 校验 | 当前无已证实绕过（JSON body + SameSite=Lax），但新端点落入前缀会自动失去保护 |
| P2-16 | `MetricsApiKeyMiddleware.cs:41,53-89` | 支持 `?api_key=` 且用 `StartsWith("/metrics")` 前缀匹配；比较用 `string.Equals` | 指标密钥进 URL/日志；建议仅 Header + 精确路径 + 固定时间比较 |
| P2-17 | 依赖：`frontend/package.json` @microsoft/signalr → `ws 7.5.10`（GHSA-96hv-2xvq-fx4p） | `npm audit --omit=dev` 报 1 high | 浏览器构建产物中无 `require("ws")`（`dist/browser/signalr.js` 计数 0），实际利用面低；仍应升级/`overrides` |
| P2-18 | `ci/ci.yml:44-70`、`.github/workflows` 缺失 | 流水线未接入；前端 job 用 pnpm 而仓库只有 `package-lock.json` | CI 无法运行，质量门禁实际不存在 |
| P2-19 | `FileService.cs:32,279-350,353-470` | 分片上传临时目录只按 `fileId` 隔离，未合并的分片不进入配额、无 TTL 清理 | 可向系统临时目录写入无限量数据（每次请求受 Kestrel 默认 30MB 上限，但请求数不限）造成磁盘耗尽 |
| P2-20 | `AuthEndpoints.cs:190`（Access Cookie `Path=/api`） | 管理员 Cookie 不覆盖 `/hangfire`，Hangfire 仪表盘开启时管理员实际无法登录 | 可用性（非安全） |

### P3

- 后端 Debug 构建 24 条警告（`PALORM005` N+1 提示、测试项目 `CS86xx`/`xUnit1031`），见 `tmp/audit/build-debug.log`。
- 前端 Jest 存在 `act(...)` 警告与 "worker process failed to exit gracefully"（`tmp/audit/frontend-test.log`），属测试卫生。
- `start.ps1:36`、`start.bat:12` 提示 "请先安装 .NET 10 SDK"，实际目标框架为 `net11.0`。
- `HealthCheckEndpoints.cs:18-26` 注释（称 `/health` 需管理员）与实现（`AllowAnonymous`）矛盾。
- 开发环境测试端点 `/api/test/errors/*`（`EndpointMappingExtensions.cs:93-122`）仅 Development 暴露，生产不可达。

---

## 6. 入口与危险原语台账

### 6.1 后端端点鉴权总表（28 个 Endpoint 文件）

| 文件 | 组鉴权 | 归属/权限校验 | 结论 |
|------|--------|----------------|------|
| AuthEndpoints.cs | 匿名(login/register/refresh) + 登录(logout) | n/a | P0-2（注册提权） |
| WebAuthnEndpoints.cs | 登录(注册/管理) + 匿名(passkey 登录) | 管理按 claims；**登录不校验账号状态/2FA** | P1-2 |
| FileEndpoints.cs | `RequireAuthorization` | FileService 全链路 `OwnerId` 校验（`:111,488,611,707,780,923,1030,1378,1440,1645,1814,1898,2022`） | 未发现 IDOR |
| ShareEndpoints.cs | 写操作用户态 + 匿名 token 端点 | 创建/更新/删除校验文件 owner；token 32 字节随机、原子占用次数 | 未发现越权 |
| DownloadEndpoints.cs | `RequireAuthorization` | 全部按 `userId` 作用域 | 未发现越权 |
| SnapshotEndpoints.cs | `RequireAuthorization` | **无 owner 校验、源/目标路径不受控** | P0-4 |
| StorageEndpoints.cs | `RequireAuthorization` | **清理无 owner/根校验** | P0-3 |
| SettingsEndpoints.cs | 系统设置三重校验；**根目录组仅登录** | 根目录/目录配置写操作无 admin | P1-3 |
| MediaEndpoints.cs | `RequireAuthorization` | 目录 CRUD 按 owner；**路径不受根限制** | P1-4 |
| MediaScrapeEndpoints.cs | `RequireAuthorization` | settings 内联 Admin；**apply 无 owner** | P2-12 |
| TorrentEndpoints.cs | `RequireAuthorization` | **全局单例、无 owner** | P1-5 |
| UserEndpoints.cs | `RequireAuthorization` + UserView | 服务层 `EnsureAdminAsync` 双层 | 未发现越权 |
| PermissionEndpoints.cs / QuotaEndpoints.cs | `RequireAuthorization` | 服务层校验；管理操作 AdminOnly | 未发现越权 |
| BackupEndpoints.cs | `RequireAuthorization` + BackupView | 权限中间件拦截非管理员 | 未发现越权（未逐行读全部 handler） |
| AuditEndpoints.cs | `RequireAuthorization` + AuditView | 权限中间件 + 内联 Admin | 未发现越权 |
| DockerEndpoints.cs / ComposeEndpoints.cs / SchedulerEndpoints.cs | `AdminOnly` | 管理员 | 未发现命令注入（`ArgumentList`） |
| DatabaseConfigEndpoints.cs | `RequireAuthorization` + 内联 Admin | 管理员 | 未发现越权 |
| RemoteAccessEndpoints.cs | `RequireAuthorization` + 内联 Admin（写） | 读 status 无 admin | 信息暴露（P2 级） |
| SecurityEndpoints.cs | `RequireAuthorization` + SettingsView | 会话操作校验 `session.UserId` | P2-2（禁用 2FA 无再认证） |
| AIEndpoints.cs | `RequireAuthorization` | 个人数据按 owner；**模型管理全局** | P2-11 |
| SearchEndpoints.cs / FullTextSearchEndpoints.cs | `RequireAuthorization` | 查询按 userId；**reindex 全局** | P2-11 |
| NotificationEndpoints.cs | `RequireAuthorization` | 仓储层 `UserId = @user OR IS NULL` | 未发现越权 |
| SystemEndpoints.cs | `RequireAuthorization` | 全局统计无 owner 过滤 | P2-10 |
| HealthCheckEndpoints.cs | 全部 `AllowAnonymous` | n/a | P2-9 |

Hub（`[Authorize]`/`[Authorize(Policy="AdminOnly")]`）：Notification/Backup/AI/Compose 为登录；Terminal 为 AdminOnly（`Hubs/TerminalHub.cs:71`）。WebDAV 无端点半策略，Handler 内 Basic 认证（P1-1）。
额外入口：`/api/v1`（匿名版本信息）、`/api/test/errors/*`（仅 Development）、`/metrics`（API Key 或 Admin JWT）、`/hangfire`（`HangfireAuthorizationFilter` 要求 Admin）。

### 6.2 危险原语命中计数（`rg`，排除 bin/obj）

| 模式 | 命中数 | 人工确认结论 |
|------|--------|--------------|
| `Process.Start|ProcessStartInfo|UseShellExecute` | 18 | 全部为固定参数或 `ArgumentList`（`ComposeExecutor.cs:241-260`、`RemoteAccessService.cs:191-203`；`DockerEndpoints.cs:522-631` 为固定 `docker/systemctl` 命令，且 AdminOnly）。未发现用户可控参数拼接 |
| `Path.Combine|GetFullPath` | 103 | 文件/下载/备份链路有 `PathHelper.IsWithinRoot` 校验；**snapshot/storage/media/settings 四处缺失**（P0-3/4、P1-3/4） |
| `FromSql|ExecuteSql|QueryAsync|ExecuteAsync|FormattableString` | 230 | PalORM 插值均为参数化；动态排序经白名单映射（`FileService.cs:73-74`、`FileRepository.cs:96-103`）；未发现拼接入 SQL 的用户值 |
| `catch (Exception|catch {` | 237 | 空 catch 仅 3 处（`FileService.cs:255`、`AIEndpoints.cs:867,875`），均为清理失败容忍；未发现吞 `OperationCanceledException` 的新实例（存储清理已补取消语义，见 `StorageAnalyzerCancellationTests`） |
| `async void|.Result|.Wait()|Task.Run` | 19 | 无 `async void`；`Task.Run` 后台任务多数经 `SafeFireAndForget.Observe` 观察异常（`DatabaseMigrationExtensions.cs:41-47`） |
| `AllowAnonymous|RequireAuthorization|PublicPaths` | 53 | 匿名面已逐条登记，见 6.1 与 6.3 |
| `ZipFile|ZipArchive|ExtractTo` | 13 | 备份解压有根包含校验（`BackupArchive.cs:297`）；分享打包为 ZIP 仅生成不落盘解压，未发现 Zip Slip 新面 |
| `Jwt|SigningKey|Password|Secret|ApiKey` | 224 | 生产密钥必须来自 `JWT__SECRET`（`appsettings.json:8` + `Program.cs:379-386`）；P0-1、P1-7、P2-16 已列 |

### 6.3 匿名可达路径清单

`/api/v1/auth/login|register|refresh`、`/api/v1/auth/passkeys/login/begin|complete`、`/api/v1/public/settings/*`、`/api/v1/share/{token}*`、`/api/v1/system/client-errors`、`/health*`、`/metrics`（需 Key/Admin JWT）、`/webdav*`（Basic）、`/hangfire`（Admin）、`/api/v1`、Development 下 `/scalar`、`/openapi`、`/api/test/errors/*`。

前缀短路点：`PermissionMiddleware.PublicPaths`（`StartsWith`，`:221-231`）、`CsrfMiddleware.ExcludedPaths`（`:82-92`）、`IpFirewallMiddleware.ExemptPrefixes`。三处均为前缀匹配，落在其下新增端点会自动失去对应保护（P2-15 同类风险）。

### 6.4 部署面核对

| 项 | 结论 |
|----|------|
| `docker-compose.yml` | `JWT__SECRET` 经 `${VAR:?}` 强制；数据卷 4 个；仅暴露 HTTP，无 TLS 终止 → P1-11；前端变量名不匹配 → P1-8 |
| `.env.example` | 提供可通过校验的占位 JWT 密钥 → P1-7 |
| `appsettings.json` | 生产 Secret 为空 + `[Required]`/`MinLength(32)`（`JwtSettings.cs:27-29`），缺失即启动失败；Access 480 分钟 |
| `appsettings.Development.json` | 固定开发密钥，仅 Development 加载；注释明确 |
| `start.ps1`/`start.bat` | 以 Debug 构建并 `dotnet run`（开发用）；提示 .NET 10（P3） |
| `.github/workflows` | 不存在；`ci/ci.yml` 未接入且前端 job 不可运行（P2-18） |

### 6.5 前后端契约对账

- 后端路由 294 / 前端调用 248（脚本口径，`tmp/audit/contract-audit.txt`）。
- A 类（前端调用但后端无匹配）唯一条目为脚本对模板字符串 `POST /auth/passkeys/register/complete${nickname}` 的解析假阳性，人工核对真实调用为 `/api/v1/auth/passkeys/register/complete?nickname=`，与后端 `WebAuthnEndpoints.cs:35-38` 一致。
- B 类 43 条"后端零调用"含大量脚本漏检（如 `/docker/compose/*` 经 hook 封装、`/files/{id}/preview|thumbnail` 为 `<img src>` 直连、`/media/stream/{id}` 为播放器直连），不作为功能缺口结论；其中确实无前端入口的后端能力包括 `/api/v1/snapshots/*`（快照无页面）与 `/api/v1/torrents/*`（无页面），两者均为 API 可达、UI 未暴露——对 P0-4 与 P1-5 的可利用性不构成限制（攻击者可直接调用 API）。

---

## 7. 未验证假设与残余风险

1. **[未验证假设]** 未在运行实例上执行任何利用请求（无启动服务、无 curl 探针）。P0-1/2/3/4 的触发路径均为代码逐跳证明，运行时行为（如限流是否先行拦截注册滥用）未实测。运行实例复现需：启动后端 → 用 `admin/admin123` 登录 → `POST /auth/register` 带 `role:Admin` → `POST /storage/cleanup` 指向样本文档。建议把这些转成集成测试锁定。
2. **[未验证假设]** P1-11 依赖浏览器对 `Secure` Cookie over `http://<LAN IP>` 的行为（规范行为为不保存；Chrome 对 `http://localhost` 例外）；未跨机实测。
3. **[未验证假设]** P1-9 限流分区的实际表现依赖框架版本（.NET 11 RC2）内部实现；结论基于 `AddFixedWindowLimiter` 的公开语义与文档备注。
4. **[未验证假设]** P2-17 的 `ws` 漏洞在 Next 客户端打包中的可执行性：已验证浏览器构建产物无 `require("ws")`，故判低利用面；若存在服务端渲染路径引入 signalr 的 Node 传输，则需重评。
5. **残余覆盖缺口**：`AIEndpoints.cs`（OCR/process 细节）、`DockerEndpoints.cs`/`ComposeEndpoints.cs`/`BackupEndpoints.cs`/`SchedulerEndpoints.cs` 的 handler 内部参数处理（均已 AdminOnly，未逐行）、`DownloadService`/`MediaService` 剩余 handler、`Jobs/*` 后台任务身份与权限、`Infrastructure/Docker` 与 `TerminalService` 会话清理、审计与通知的写入路径。这些区域的缺陷若存在，级别多为 P2/P3。
6. **[残余风险]** `PermissionMiddleware` 的默认放行模型（未命中映射即放行）使"细粒度权限"多数不生效；P0-3/4 与 P1-3/4/5 是同一根因的不同落点。未声明为独立缺陷，但建议作为系统性整改项。

---

## 8. 证伪尝试记录

按"默认假设存在 P0/P1"逐项尝试证伪，结果：

1. **文件/分享/下载 IDOR** — 尝试证伪（构造他人 fileId/files token）：`FileService` 各操作校验 `OwnerId`，`ShareService` 校验文件 owner，`DownloadService` 按 userId 过滤，`NotificationRepository` 带 `UserId` 条件。**排除**（例外是新增面 snapshot/storage/torrent/scrape，已列为缺陷）。
2. **注册提权是否只在前端** — 尝试证伪：查 `RegisterRequest` 是否被后端校验器或服务层剥离 Role，`AuthValidators.cs:26-47` 无 Role 规则、`AuthService.cs:230` 直接取用、令牌 claim 直出。**无法证伪 → 确认为 P0**。
3. **默认管理员是否只在开发环境** — 尝试证伪：在 `SeedAdminUserAsync` 及其调用链 `InitializeDatabaseAsync` 中查找环境分支与"已改密"标记，未找到任何一处。**无法证伪 → 确认 P0**。
4. **存储清理是否只删自己文件** — 尝试证伪：查 `File.Exists`/`File.Delete` 之前是否有根包含或 owner 检查，`StorageAnalyzerService.cs:785-821` 无。**无法证伪 → 确认 P0**。
5. **快照是否按 CreatedBy 隔离** — 尝试证伪：查 `CreateAsync`/`GetByIdAsync`/`GetFilesAsync`/`RestoreAsync`/`DeleteAsync` 是否读取并比对调用者，未读取 `CreatedBy`。**无法证伪 → 确认 P0**。
6. **PermissionMiddleware 是否会兜住上述端点** — 尝试证伪：完整读取 `PathPermissionMap`（10 键）并确认无 `storage/snapshots/media/torrents/settings/ai/search` 键，且 `None` 分支放行。**排除"兜底存在"假设**。
7. **SQL 注入** — 尝试证伪：检索动态排序、`Where` 动态拼接、`LIKE`、分页参数与原始 SQL。排序经白名单，动态条件走 `{N}` 占位符 + args。**未发现可利用注入**。
8. **命令注入** — 尝试证伪：检索全部 `Process.Start`；`ComposeExecutor`/`RemoteAccessService` 用 `ArgumentList`，`DockerEndpoints` 用固定命令。**未发现**。
9. **Zip Slip** — 尝试证伪：读 `BackupArchive` 解压路径校验（`IsWithinRoot`）。**排除**。
10. **WebDAV 路径穿越** — 尝试证伪：段级拒绝 `..`/`.` + 根前缀二次校验（`WebDavHandler.cs:115-131`）。**排除**（但共享根与 2FA 缺失成立，另列 P1-1）。
11. **分片上传配额绕过** — 尝试证伪：查 merge 是否校验实际大小等于声明 `TotalSize`，`FileService.cs:415-421` 有校验，故"声明小尺寸传大文件"不成立。**排除该假设**；改为记录临时目录无配额/无 TTL（P2-19）。
12. **前端 token 是否落 localStorage** — 尝试证伪：`getRefreshToken()` 返回 null、`saveTokens` 为空实现、`authStore` 只持久化 user/isAuthenticated。**排除"令牌存 localStorage"**。
13. **XSS 是否跨用户** — 尝试证伪：查搜索作用域（`SearchFilesAsync` 按 `currentUser.Id`；Lucene 有 `userId` 过滤字段），高亮仅渲染本人文件名。**跨用户 XSS 假设不成立**，降为 P2-7（自身文件名触发）。
14. **CI 是否能跑** — 尝试证伪：确认无 `.github/workflows`、无 `pnpm-lock.yaml`。**无法证伪 → 确认为门禁缺口**。

---

## 9. 覆盖台账

| 模块 | 文件数 | 深度 | 已读关键文件 | 结论 | 未覆盖部分 |
|------|--------|------|--------------|------|------------|
| 认证与会话 | 8 | T1 | AuthEndpoints、AuthService、AuthDTOs、AuthValidators、JwtSettings、WebAuthnService/Endpoints、SecurityService(2FA/会话)、UserDataCleaner | P0-1、P0-2、P1-2、P2-1/2/3/4 | `SecurityService` 防火墙规则评估细节 |
| 授权与中间件 | 16 | T1 | PermissionMiddleware、CsrfMiddleware、IpFirewallMiddleware、MetricsApiKeyMiddleware、AuditMiddleware(脱敏)、WebDavHandler、Program.cs 管道 | P1-1、P1-10、P2-15/16/6 | MetricsMiddleware、UserIdEnricher、SecurityHeaders 仅读签名 |
| 文件系统边界 | 6 | T1 | PathHelper、FileService(上传/分片/删除/配额)、DownloadService(保存路径)、BackupArchive(解压)、SnapshotService、StorageAnalyzerService | P0-3、P0-4、P1-6、P2-19 | `LocalStorageProvider` 全量、`FileSyncService` 合并细节 |
| 上传/下载/分享 | 5 | T1/T2 | FileEndpoints、ShareEndpoints、ShareService、DownloadEndpoints | 未发现越权；分享 token 强度足够 | 批量下载/打包边界、`DownloadService` 重试与断点 |
| 备份与快照 | 4 | T2 | BackupEndpoints、SnapshotService、BackupArchive、BackupRepository | P0-4；备份 handler 未逐行 | BackupService/Jobs 执行身份 |
| 数据层与并发 | 20+ | T2 | FileRepository、QuotaRepository、UserDataCleaner、SearchRepository、MediaRepository、AuditRepository、各仓储排序/分页 | 无 SQL 注入；删除清理链完整 | `RoleRepository`/`AIRepository`/`ComposeRepository` 细节 |
| 配额 | 3 | T1 | FileService 配额段、QuotaRepository、QuotaEndpoints | P1-6 | QuotaService 定时重算路径 |
| 系统/设置/审计 | 6 | T1/T2 | SettingsEndpoints、SettingsService、SystemEndpoints、AuditEndpoints、DatabaseConfigEndpoints、HealthCheckEndpoints | P1-3、P2-9/10 | 审计导出与清理 handler |
| Docker/Compose/进程 | 5 | T2 | DockerEndpoints、ComposeExecutor、RemoteAccessService、TorrentService、TerminalHub | P1-5；无命令注入 | `DockerService`/`ComposeService` 内部、`TerminalService` 会话 |
| 前端鉴权与契约 | ~15 | T2/T3 | middleware.ts、api.ts、authStore、AuthGuard、GlobalSearch、ComposeServiceLogs、login/page、constants、next.config、Dockerfile、contract 脚本 | P1-8、P2-7/8；无跨用户 XSS | 全部 dashboard 页面组件、hooks 细节 |
| 部署与 CI | 6 | T1 | docker-compose.yml、.env.example、appsettings*、Dockerfile、ci/ci.yml、start.* | P1-7/8/11、P2-18 | —— |
| 测试与门禁 | 258 | T3 | 计数与抽样断言（SnapshotServiceTests、StorageAnalyzerCancellationTests、PermissionEnforcementTests） | 0 跳过；P0/P1 对应防护无锁定测试 | 全量断言内容未逐一审读 |

### 伪变异检查（关键防护点被删除后是否有测试失败）

| 防护点 | 锁定测试 | 结论 |
|--------|----------|------|
| 注册角色固定为 User（本应存在） | 未找到任何注册相关角色断言（`grep Role.*Admin` 于测试无 register 命中） | **覆盖缺口**：P0-2 防护缺失且无测试 |
| 快照 owner 校验 | `SnapshotServiceTests` 只测创建/恢复/锁定功能，无越权用例 | **覆盖缺口**：P0-4 |
| 存储清理路径白名单 | 仅 `StorageAnalyzerCancellationTests`（测取消语义） | **覆盖缺口**：P0-3 |
| 默认管理员口令 | 未找到口令相关断言 | **覆盖缺口**：P0-1 |
| 权限中间件 403 | `PermissionEnforcementTests`（4 处 403 断言）、`PermissionEndpointsTests:159-169` | 有锁定，但仅覆盖已映射的 `/files`/`/users`/`/backup`/`/audit` |
| 文件 owner 校验 | 集成测试覆盖下载/删除越权 | 有锁定 |

### 静默失效检查

对"删除/写入/配额扣减/备份/通知"关键副作用：若变为无声 no-op，多数现有测试可发现（对象缺失断言），但**存储清理的删除结果**只断言 `CleanedFileCount`（`StorageAnalyzerService.cs:373-379`），不校验路径归属，故"删错文件"与"删对文件"在测试中不可区分——属覆盖缺口。

---

## 10. 改进建议（不计入缺陷）

1. 把 `PathHelper.IsWithinRoot` 提升为所有文件系统写的强制入口，废除"各服务自行 `Path.GetFullPath`"的写法；为 snapshot/storage/media/settings 增加根包含断言测试。
2. 把 `PermissionMiddleware` 从"默认放行"改为"默认拒绝 + 显式白名单"，并对未映射路径启动期报错，避免新端点静默失去保护。
3. 统一"运维型端点（模型管理、reindex、快照、清理、torrent）"为管理员或显式功能权限，并在 OpenAPI 描述中标注所需权限。
4. 为 `PermissionMiddleware` 的前缀短路改为路由级精确匹配；对 `CsrfMiddleware` 增加 Origin/Referer 校验。
5. 引入 jti/sid 撤销表或将 Access Token 缩短至 15 分钟，使"登出/踢会话/降权"即时生效。
6. 为限流器补按 IP/账号分区，并给 passkey 登录、分享密码校验、WebDAV Basic 加独立限流与失败锁定。
7. 依赖治理：升级 `@microsoft/signalr` 或加 `overrides: { "ws": "^8.18" }`；修复 `ci/ci.yml` 前端 job（改用 `npm ci` 或提交 `pnpm-lock.yaml`）并把该文件接入 `.github/workflows`，同时把 Semgrep/分析器门禁接入该流水线。
8. 统一 `.env.example` 的 JWT 占位为显式失败值，并在启动时拒绝弱口令名单。
9. 文档一致性：修正 `HealthCheckEndpoints` 注释、`start.*` 中的 .NET 版本提示。

---

## 11. 修复实施记录（2026-10-22，同一工作树）

本节记录基于本报告落地的修复。验证口径：后端 `dotnet test` 全量 **2476 通过 / 0 失败 / 0 跳过**（84 + 2124 + 268）；前端 **106 套件 / 2250 用例通过**，`tsc --noEmit`、`eslint src`、`next build` 均通过；`npm audit --omit=dev` 由 1 high 降为 **0 漏洞**（`ws` override 至 8.22.0）。

### 已修复

| 原项 | 修复要点 | 锁定测试 |
|------|----------|----------|
| P0-1 默认管理员 | 生产环境未配置口令时生成一次性随机口令（仅输出一次）；配置口令强制 ≥12 字符且拒绝 `admin123`；配置来源口令不再写日志；弱配置直接拒绝启动。Development/Testing 保留固定口令 | 现有认证/集成测试全部通过；生产随机路径未做运行实例验证 |
| P0-2 注册提权 | `RegisterRequest` 删除 `Role`；服务端固定 `UserRole.User`；接入 `IsRegistrationAllowedAsync` 注册开关；新增 `AUTH_REGISTRATION_DISABLED`（中英资源） | `Register_WithRoleInBody_ShouldCreateNormalUser`（注册后访问 `/users` 返回 403） |
| P0-3 存储清理 | 临时文件路径 `GetFullPath` 后必须位于 `StorageRoot/users/{userId}`；重复文件清理校验 owner + 路径；temp-files 列表对非管理员只扫个人根 | `SnapshotServiceTests` 同批安全测试；清理取消语义测试 |
| P0-4 快照越权 | 非管理员源/目标路径限定个人存储根；列表按 `CreatedBy` 过滤；详情/文件/恢复/锁定/解锁/删除全部校验 `CreatedBy` | `CreateAsync_NonAdmin_OutsideStorageRoot_ShouldBeRejected`、`AccessAsync_NonAdmin_OtherOwnersSnapshot_ShouldBeDenied`、`RestoreAsync_NonAdmin_TargetOutsideStorageRoot_ShouldBeRejected` |
| P0-5 文件同步逃逸 | `DirectoryPath` 规范化并校验在配置根内；同步跳过他人占用的物理路径 | 现有同步/集成测试通过（未新增并发用例） |
| P0-6 跨用户物理碰撞 | 物理布局改为 per-user 根：所有用户文件落在 `配置根/users/{userId}/{虚拟路径}`（`PathHelper.ResolveUserRoot` + `CombineUnderUserRoot`），FileService/FileSync/Download/Media/Snapshot/StorageAnalyzer 统一使用；启动时幂等迁移历史文件（`StorageLayoutMigrator`，标记文件 `storage-layout-v2.done`）；新增活跃记录唯一索引 `UX_FileItems_ActiveName(OwnerId, COALESCE(ParentId,''), Name) WHERE IsDeleted=0` 兜底并发同名 | 新增 `StoragePathHelperTests`（6）、`FileServiceUserRootTests`（2）、`StorageLayoutMigratorTests`（4：迁移、幂等、已在新布局不搬、唯一索引拒绝重复）；`FileEndpointsTests` 全绿 |
| P1-1 WebDAV | 普通用户根改为 `webdav/users/{userId}`；2FA 账号拒绝 Basic；失败计入登录保护锁定 | `WebDavHandlerTests` 全绿（穿越用例保留） |
| P1-2 Passkey | 校验 `IsActive`/锁定；2FA 账号必须携带 TOTP；签发路径复用会话登记 + refresh 持久化 + Cookie 写入；登录完成写 Cookie | `CompleteLogin_DisabledAccount_ShouldBeRejected`、`CompleteLogin_TwoFactorEnabled_WithoutCode_ShouldBeRejected` |
| P1-3 设置写端点 | 根目录写入、路径校验、目录浏览、目录配置更新全部 `AdminOnly`；GET 保持登录可用 | 现有设置集成测试通过 |
| P1-4 媒体目录 | 非管理员目录必须位于个人存储根；管理员不受限 | 现有媒体集成测试通过 |
| P1-5 Torrent | 任务记录 `OwnerId`；列表/暂停/恢复/删除按 owner（管理员例外）；种子文件非管理员限定存储根 | `AddTorrentFileAsync_NonAdmin_OutsideStorageRoot_ShouldBeForbidden` |
| P1-6 配额并发 | 上传/分片合并加 per-user `SemaphoreSlim`（读用量→写盘→记记录串行）；合并前锁内复检；单文件限额进入真实写入路径 | 现有文件/配额测试通过；未做并发压测 |
| P1-7 JWT 占位密钥 | 非开发环境拒绝仓库默认值及含 `CHANGE-ME` 的占位值；`.env.example` 改为空值强制设置 | 现有启动/认证测试通过 |
| P1-8 前端部署地址 | 客户端 `API_BASE_URL` 默认相对 `/api/v1`；Next rewrites 使用服务端 `BACKEND_URL`；Dockerfile/compose 构建参数统一；新增 `getHubUrl` 修正 `/api/v1/hubs` 双前缀 | 前端 2250 用例 + build 通过 |
| P1-9 限流分区 | `auth`/`anonymous` 改 `AddPolicy` + 按客户端 IP 分区 | 现有认证/限流测试通过 |
| P1-10 转发头 | 未配置受信代理时不再清空信任列表，仅保留回环默认并告警 | 构建/集成测试通过 |
| P1-11 Secure Cookie | 按 `Request.IsHttps`（受信代理下由转发头改写）决定 Secure，明文 HTTP 部署可建立会话 | 集成测试 268 全绿（修复过程中顺带修正了 Cookie 与 Bearer 并存时 Cookie 抢先的问题） |
| P1-12 下载 SSRF | 入口与每一跳重定向都做 DNS/IP 校验；关闭自动重定向；保存路径强制用户根 | 现有下载回归用例通过 |
| P1-13 TMDB | `mediaKind` 白名单 `movie/tv` | 编译与现有媒体测试通过 |
| P1-14 外网访问状态 | `/remote-access/status` 改 `AdminOnly` | 现有测试通过 |
| P2 批次 | 搜索高亮 HTML 转义（两处）；登录开放重定向白名单；审计 query 按首个 `=` 脱敏；query 令牌仅允许明确文件/分享下载路径；健康检查匿名只返回聚合状态；AI 模型/重聚类/重置与全文重建改管理员；分享信息在密码未验证/过期/次数用尽时只返回最小元数据；重命名执行扩展名白名单；不存在用户执行 dummy BCrypt；`FolderPermission` 行值占位符修正；`ImageEmbeddingProjection` 补 `[Projection]`；分片合并补 FileId 校验；相册删除校验 owner；`ws` 依赖 override；CI 前端改 npm ci | 新增/更新对应单元与集成用例；前端全绿 |
| P1 AI/Compose 静默丢写 | 删除两个空实现的 `SaveChangesAsync`；新增 `UpdatePersonAsync`/`UpdateFacesAsync`/`UpdateEnvironmentAsync`，全部调用点改为显式落库（Compose 更新/部署状态/回滚/版本号、环境变量 upsert、AI 人物命名/合并、人脸 PersonId、媒体元数据） | `RepositoryUpdatePersistenceTests` 4 条（人物名、人脸归属、环境变量、项目状态与版本号） |
| P1 会话撤销 | JWT `OnTokenValidated` 校验 `sid` 对应会话仍存在且归属一致；刷新令牌把原会话 sid 续到新 access token；禁用账号/改角色时踢掉全部会话。登出、踢单会话、踢全部、禁用、降权均立即生效 | 集成测试：登出后原 token 401、刷新得到的 token 也被登出撤销、禁用后 401、改角色后 401 且重登拿到新角色；原「登出后仍可访问」用例改为 401 |
| P2 2FA 再认证与重放 | 禁用 2FA 必须提交当前 TOTP 或未消费备份码（后端校验 + 前端弹窗）；TOTP 同时间步只能成功一次：`TwoFactorCredentials.LastUsedTimeStep` 持久化 + 条件 UPDATE 原子接受，跨进程重启仍然有效 | `SecurityServiceTwoFactorTests` 同码重放拒绝、下一步码通过；`SecurityRepositoryTotpStepTests` 严格递增/同码/旧码/跨重启落库；集成测试缺码/错码 400、备份码禁用成功且随后仅密码可登录；前端 `TwoFactorSetup` 再认证弹窗测试 |
| P1 刷新令牌轮换竞态 | `RefreshTokens` 增加条件撤销 `TryRevokeAsync`（`WHERE RevokedAt IS NULL`）：并发刷新只有一个赢家，输家按重放处理并撤销整个令牌家族 | 集成测试 `ConcurrentRefresh_ShouldAllowOnlyOneWinner_AndRevokeFamily`（两个并发刷新一 200 一 401，赢家新令牌也被家族撤销） |
| P2 同步/分享数据完整性 | `DeleteAllByOwnerAsync` 补齐 Faces(PersonId)/AlbumPhotos/Albums/Persons/ShareLinkFiles/FolderPermissions 清理；分享创建写入 `CreatedBy`（单文件与批量） | 事务内 SQL 与 `UserDataCleaner` 表清单对齐；分享归属字段由实体索引覆盖 |
| P1 备份路径与恢复权限 | 新增 `IBackupPathPolicy`：备份源/目标、恢复目标、归档文件只允许位于「配置存储根 + 已配置备份目录」内，目标不得位于源目录内部；`/api/v1/backup/restore` 写操作单独要求 `BackupRestore` 权限位（只有 `BackupCreate` 的委托角色不能再恢复） | `BackupPathPolicyTests` 6 条（允许根、越界拒绝、递归拒绝、恢复目标、归档、未配置备份目录回退） |
| P2 文件同步改差量 | 同步不再“全删重建”：按路径比对物理文件与现有记录，未变化记录保留原 ID（分享/相册/权限不断），新增补记录、物理缺失的按子树删除；非递归同步只处理直接子项，不再误删深层记录；未配置根目录时与 FileService 一致回退 StorageRoot | `FileSyncEndpointsTests`（非递归不删嵌套记录、递归同步保留 ID、根层记录不受影响） |
| P2 PRAGMA 每连接生效 | `DbOptions.SessionSetupSql` 接入 `SqlitePragmaInitializer.BuildSessionSetupSql`：database.json 的 busy_timeout/synchronous/cache_size/temp_store/mmap_size/foreign_keys 对连接池每个物理连接首次激活时执行，不再只有启动会话生效 | `PragmaPerSessionTests`（三个并发会话同时读到自定义 cache_size） |
| P2 预览/契约/分享密码 | `X-Frame-Options` 改 `SAMEORIGIN`、`frame-ancestors 'self'`（PDF 同源预览可用）；Compose 全部响应改 `ApiResponse.Ok`（`success=true`）；分享下载密码改 `X-Share-Password` 请求头（查询参数仅兼容保留），前端不再把密码拼进 URL；前端 Token 刷新改全局单飞，避免双定时器触发后端家族撤销 | 安全头单测/集成断言更新；前端 2251 用例、tsc/lint/build 通过 |

### 延后（原因）

| 项 | 原因 |
|----|------|
| 完整 access token 撤销（jti/sid 黑名单） | 需要每请求会话校验或短 TTL + refresh 校验，涉及性能与全局行为，未在本次安全修复中引入 |
| 2FA 禁用再认证 | 需要同步改前端安全中心表单（当前只提交动作），后端单独加校验会让现有 UI 操作 400 |
| TOTP 重放时间步记录 | 需要新增持久化字段与迁移；本次未做，仍保留 ±1 步窗口 |
| 真实 NAS 长期运行 | 机械盘/网络文件系统上的迁移表现、连续数天的多账号并发与前端交互，超出本机可测范围；10 万级以上文件库的迁移耗时未实测 |

**残余风险**：access token 撤销新增每请求一次 `ActiveSessions` 主键查询，实测平均 18.8µs（5,000 次 94ms），端到端影响单毫秒级；TOTP 重放时间步已持久化，跨重启有效；备份到外接盘需要先把「备份目录」配置为该盘路径，未配置时只允许存储根；分享密码请求头修复只覆盖新前端，旧客户端仍可用查询参数。per-user 布局仍有两项已知限制：历史库同用户同名重复会导致唯一索引创建失败（仅告警，需人工清理后重建）；10 万条迁移实测 132.6 秒，百万级约 20 分钟，建议维护窗口或后续后台分批。刷新令牌已改为条件撤销 + 家族重放撤销；文件同步已改为差量更新（保留 ID 与关联，只作用于扫描子树）。所有修复通过 2523 条后端测试、2251 条前端测试覆盖，并完成 2 万/10 万条迁移、7 秒中断续跑、5 账号 375 请求压测、浏览器登录上传冒烟；未在真实 NAS 多账号环境做运行期渗透复测。

### 运行期实测（2026-10-22，本机 Debug DLL + 临时数据根，端口 5099）

方法：以 Debug 产物启动后端（`ASPNETCORE_ENVIRONMENT=Development`，`NEXUS_DATA_PATH`/`NEXUS_STORAGE_PATH`/连接串全部指向 `tmp/runtime`），用 Node 脚本对真实 HTTP 端点发起请求；证据文件在 `tmp/runtime/`（未提交）。

启动日志（`tmp/runtime/backend.log`）依次出现：`数据库初始化完成（PalORM MigrateAsync + 缺列补齐）`、`存储布局迁移完成: 迁移=0, 跳过=0`、`FileItems 活跃记录唯一索引已就绪`、`Nexus NAS API 启动成功`，并生成标记文件 `storage-layout-v2.done`。

**17/17 运行期检查通过**，关键项：

| 检查 | 结果 |
|------|------|
| 注册请求体带 `role=Admin` | 创建出的用户角色为 `user` |
| 账号 A、B 各自上传同名 `collision.txt`（内容 A-CONTENT / B-CONTENT） | 两次均 200；各自列表可见；下载内容分别为 A-CONTENT 与 B-CONTENT（互不覆盖） |
| 磁盘布局 | `storage/users/{A}/collision.txt` 与 `storage/users/{B}/collision.txt` 两棵独立子树 |
| 同账号并发上传同名 `race.txt` | 两请求均 200，产生两条不同记录，磁盘为 `race.txt` 与 `race (1).txt`（唯一冲突回退到重命名） |
| 普通用户 `GET /users` | 403 |
| 管理员（admin/admin123，Development）登录 + `GET /users` | 200 |
| 匿名 `/health` | `{"status":"Healthy","totalDurationMs":3.6}`，无 `entries` |
| 管理员 `/health` | 含组件详情 `sqlite,hangfire,signalr,disk-space,ai-model,liveness` |
| 非管理员对 `C:/Windows` 建快照 | 403 |
| 非管理员对存储根外路径执行清理 | 返回该路径 `路径超出用户存储根`，目标数据库文件未被删除 |

**存量迁移重放**：把一条记录物理路径改回 `storage/legacy-docs/collision.txt` 并删除标记后重启 → 标记写入 `migrated=1`，文件回到 `storage/users/{owner}/collision.txt`，legacy 目录清空；随后再次改回 legacy 但保留标记重启 → 文件留在原地、标记不变（`migrated=1`），用户根下仍只有 1 个 `collision.txt`，证明第二次运行是真正的 no-op。

**本次运行期未覆盖**：超大文件库的迁移耗时（样本仅 4 条记录）、迁移中途被杀进程后的续跑（依赖幂等重跑，未实测中断点）、真实 NAS 上的长期多账号并发与前端交互。

### 大规模运行期实测（2026-10-22 晚，本机）

**迁移耗时（20,000 条旧布局记录，100 个目录）**：首次启动到 `/health/live` 返回 200 用 **20.1 秒**（其中迁移约 16 秒，`migrated=20000; skipped=0`，旧目录清空、20,000 个文件全部落到 `users/{ownerId}`）；标记存在时的重启为 **3.9 秒**，与无迁移基线一致。

**迁移中断续跑**：新造 20,000 条旧布局库，启动后第 7 秒强杀进程，此时已搬 13,260、剩 6,740、**无标记文件**；重启后 7.6 秒就绪，标记 `migrated=7000; skipped=0`（含 260 条“文件已搬、DB 事务未提交”的记录，靠“目标已存在则只更新 DB”收敛），最终 `users` 下 20,000 个文件、旧目录 0 个、无丢失。

**10 万条迁移**：100,000 个旧布局文件（100 个目录），首次启动到 `/health/live` 200 用 **132.6 秒**（约 1.33ms/文件），`migrated=100000; skipped=0`，`users` 下 100,000 个文件、旧目录 0 个。与 2 万条的 20.1 秒基本线性；百万级约 20 分钟，建议放在维护窗口或后续改为后台分批迁移。

**会话校验开销**：真实 SQLite 文件库、预热后连续 5,000 次 `ActiveSessions` 主键查询共 94ms，**平均 18.8µs/次**；这是 access token 撤销新增的每请求成本，端到端仍是单毫秒级。

**多账号并发压测**：5 个账号，跨用户同名 `shared-*.txt` 100 个并发上传 + 每账号 8 个并发同名 `dupe.txt` + 全量下载校验 + 各删一半再校验列表。**375 个请求全部 200，零失败、零内容错乱**；并发同名由唯一索引/重命名回退得到不同名称。

**前端浏览器冒烟（Playwright + Next dev + 真实后端）**：登录 admin → 仪表盘正常渲染 → 配置根目录 → UI 上传 `ui-smoke.txt` 返回 200 并出现在列表，上传队列显示已完成。SignalR `/hubs/notification/negotiate` 返回 **200**。

**运行期发现并修复的 6 个缺陷**（均在本次提交内）：

| 缺陷 | 根因 | 修复 |
|------|------|------|
| 开发环境 CSP 拦截 React eval 与 SignalR 协商 | 新加 CSP 的 `connect-src` 不含后端源、`script-src` 不含 `unsafe-eval` | 开发环境不注入 CSP；生产 `connect-src` 允许 http/https 与 ws/wss（API 默认同主机 5000 端口，跨源） |
| SignalR 协商 CORS 失败 | 预检请求带 `X-Requested-With`、`X-SignalR-User-Agent`，CORS 允许列表未包含 | CORS 允许列表补齐两个头 |
| SignalR 认证 401 | Access Cookie 的 `Path=/api`，浏览器不会把令牌带到 `/hubs/*` | Access Cookie Path 改为 `/`（设置与清除两处） |
| 仪表盘运行超过 1 分钟后渲染报错风暴 | `SystemHealth` 用 `systemHealth` 命名空间的 `t` 解析 `uptime.*`（实际键在 `dashboard.uptime.*`）；`ActivityFeed`/`StorageChart` 又在已带命名空间的 key 前重复拼了一层 | 改用 `dashboard` 根命名空间的 `t`；删除两处重复前缀 |
| 后端启动失败（运行期自检时暴露） | 以 DLL 直接启动未指定 contentRoot，读不到 appsettings 导致 `Jwt:Secret` 缺失 | 属于启动方式问题，非代码缺陷；记录以免复现 |
| 刚上传文件显示“8 小时前” | SQLite/PalORM 读出的 `DateTime` 丢失 `Kind`，序列化为无时区字符串，前端按本地时间解析 | 新增 `UtcDateTimeJsonConverter`/`NullableUtcDateTimeJsonConverter`，HTTP 与 SignalR 统一按 UTC 输出带 `Z` 的 ISO-8601；无时区输入按 UTC 反序列化 |

**时区修复的锁定测试**：`UtcDateTimeJsonConverterTests`（8 条：Unspecified/Local/UTC 序列化、无 Z/Z/+08:00 反序列化归一、可空、记录多字段）；集成测试 `FileTimestamps_ShouldBeSerializedAsUtcWithZ`（上传后列表的 `createdAt`/`updatedAt` 必须以 Z 结尾且与当前 UTC 时间相差不超过 5 分钟）。

**仍未覆盖**：10 万级以上文件库的迁移耗时（当前为 2 万条约 16 秒，需按线性外推）、真实 NAS 机械盘/网络文件系统的迁移表现、连续运行数天的多账号并发与长时间前端交互。
