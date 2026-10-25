# Zero-NAS 全量代码审计报告（2026-10-24）

- 审计对象：`C:\ai\kiro\zero-nas`
- 快照：`git rev-parse HEAD` = `482d4f983434bcd056dac8899661135b6ac0a75a`，分支 `feat/palorm-migration`
- 工作树：`?? docs/prompts/`、`?? frontend/contract-audit.json`、`?? tmp/`（均未跟踪）；已跟踪源码无本地修改。结论只对上述快照成立。
- 审计方式：只读静态审计 + 隔离实例运行期验证。运行期数据根 `tmp/audit/runtime/`，未接触真实数据库与真实用户数据（唯一副作用：为运行期测试在 `%USERPROFILE%\NexusStorage\users\{uuid}` 下创建过两个测试用户的目录，已清理）。
- 环境：dotnet `11.0.100-rc.2.26504.105`、node `v24.20.0`、npm `11.19.0`、Windows 10 x64。
- 审计执行：主代理独立复核全部 P0/P1 代码位置；四个只读子代理分别覆盖 AI/媒体/搜索、Docker/Compose/终端、文件/分享/备份、前端（前端子代理超时失败，由主代理补做）。子代理结论一律回源码复核后才进入本报告。

---

## 1. 结论

**A 存在重大缺陷。**

发现 **1 个 P0、6 个 P1**。P0 是"任意登录用户可让服务进程在下载目录之外写入任意文件"。P1 集中在 Windows 平台的静默数据丢失、回收站/同步链的数据不可恢复、跨用户元数据写入、以及两处部署形态下"服务不可用/数据不落卷"。

置信度：P0 高（库行为由隔离探针实测 + 端点运行期建任务 + 写盘调用链逐行核对）；P1 高（3 条运行期实测，3 条为入口到 sink 的逐行代码链，均标注验证方式）。

覆盖边界：后端 28 个 Endpoint 文件、10 个中间件、6 个 Hub、全部 service/repository 的危险面已按"入口 → sink"核对；前端鉴权、token 处理、XSS sink、重定向、契约由主代理逐文件复核；部署面与 CI 已核对。未逐行读完的区域在覆盖台账末列明确列出。

---

## 2. 快照与门禁结果（原始计数）

| 检查 | 命令 | 结果 | 原始输出 |
|------|------|------|----------|
| 后端 Release 构建 | `dotnet build backend/src/Nexus.slnx -c Release` | **失败**，exit 1，1 error（ImageSharp 4.1.3 无 `sixlabors.lic`，环境/许可限制，不计代码缺陷） | 会话记录 |
| 后端 Debug 构建 | `dotnet build ... -c Debug` | 成功，exit 0，**26 警告 / 0 错误** | `tmp/audit/backend-debug-2026-10-24.log` |
| 后端测试 | `dotnet test ... -c Debug --no-build` | exit 0；**85 + 2149 + 289 = 2523 通过，0 失败，0 跳过** | 同上 |
| 前端类型检查 | `npx tsc --noEmit` | exit 0 | 会话记录 |
| 前端 lint | `npm run lint` | exit 0，无输出 | `tmp/audit/frontend-lint-2026-10-24.log` |
| 前端单测 | `npm test -- --watchAll=false` | exit 0；**106 套件 / 2251 用例通过**；有 act() 警告 | `tmp/audit/frontend-test-2026-10-24.log` |
| 前端构建 | `npm run build` | exit 0（24 条路由 + middleware） | `tmp/audit/frontend-build-2026-10-24.log` |
| 前端依赖漏洞 | `npm audit --omit=dev` | exit 0，`found 0 vulnerabilities` | `tmp/audit/npm-audit-2026-10-24.log` |
| NuGet 漏洞 | `dotnet list ... package --vulnerable --include-transitive` | 8 个项目均无易受攻击包 | `tmp/audit/nuget-vuln-2026-10-24.log` |
| 前后端契约对账 | `node scripts/audit-contract.mjs`（cwd=frontend） | 后端 294 路由 / 前端 248 调用；A 类仅 1 条，为 `${nickname}` 模板字符串解析假阳性 | 会话记录 |

规模基线（`git ls-files`）：总文件 1572；后端 `.cs` 462；前端 `.ts/.tsx` 431；后端测试文件 156（文件名口径）；前端测试文件 109（文件名口径）。

CI 现状：`.github/workflows` 不存在；`ci/ci.yml` 未接入任何流水线。该文件已改为 `npm ci`（与 `package-lock.json` 一致），但"门禁存在却未运行"仍是事实。

**测试全绿不降低以下判定。**

---

## 3. P0 清单

### P0-1 单文件种子 `name` 路径穿越 → 任意文件写入

| 字段 | 内容 |
|------|------|
| 级别 | P0 |
| 位置 | 入口 `backend/src/Nexus.API/Endpoints/TorrentEndpoints.cs:18-21,80-105`；服务 `backend/src/Nexus.Infrastructure/Download/TorrentService.cs:77-118`（根检查 `:87`、`Torrent.LoadAsync` `:95`、`SavePath` `:102`、`AddAsync` `:105`）；库路径计算 `MonoTorrent 3.0.2` `Torrent.cs:481-490`、`TorrentManager.cs:1433-1441`、`TorrentFileInfo.cs:83-95`；写盘 `MonoTorrent.PieceWriter/DiskWriter.cs:705` |
| 类别 | 路径穿越 / 任意文件写 |
| 触发路径 | 1) 任意登录用户（默认允许注册，运行期实测注册成功且 `role=user`）通过 `POST /api/v1/files/upload` 上传自造的 `.torrent`（扩展名白名单默认 opt-in 不限制）；2) `POST /api/v1/torrents/file`，body `{"file":"<自己存储根内的 .torrent 绝对路径>"}`；3) 组仅 `RequireAuthorization()`，`PermissionMiddleware.PathPermissionMap` 无 `/api/v1/torrents` 键 → 普通用户放行；4) `TorrentService` 只校验"种子文件本身在 `PathHelper.StorageRoot` 内"，不校验种子内部 `name`；5) v1 单文件种子（info 含 `length`、无 `files`）的 `Files[0].Path` 直接等于 `name`，`Torrent.cs:481-490` **不调用** `PathValidator.Validate`（该校验只在多文件分支 `:795` 与多文件 `TorrentManager.cs:1438` 调用）；6) `SetMetadata` 单文件分支 `ContainingDirectory = SavePath`，`Files` 逐项 `Path.Combine(ContainingDirectory, PathAndFileNameEscape(file.Path))`，`PathAndFileNameEscape` 只替换非法**文件名**字符，`\` 与 `..` 原样保留（`TorrentFileInfo.cs:83-95`）；7) `DiskWriter` 以 `FileMode.OpenOrCreate` 打开 `file.FullPath` 并写入分片数据（`DiskWriter.cs:705`）。 |
| 证据 | 服务端：`if (!isAdmin && !PathHelper.IsWithinRoot(fullPath, PathHelper.StorageRoot)) throw`（只关种子文件）；`var savePath = Path.Combine(_downloadRoot, ...); var manager = await _engine.AddAsync(torrent, savePath);`。库层隔离探针（`tmp/audit/torrent-probe/Program.cs`，MonoTorrent 3.0.2）实测：`name = "..\..\probe-escaped.txt"` → `manager.File = ...\save\..\..\probe-escaped.txt` → `Path.GetFullPath` 解析为 `...\Temp\probe-escaped.txt`，`withinSave = False`。API 运行期：以 `audit_u1` 上传该 `.torrent` 后 `POST /api/v1/torrents/file` 返回 `{"success":true,"taskId":"48557e22-..."}`。 |
| 影响 | 攻击者用自己的种子做种，可让服务进程在下载根之外创建/覆盖文件，内容完全由攻击者控制（分片数据）。可达目标包括数据库文件、应用配置、启动目录脚本、其他用户文件；以容器/服务账户权限执行，构成任意文件写与后续持久化风险。 |
| 修复方向 | 不信任 BT 元数据：在 `TorrentService` 组装前，遍历 `torrent.Files` 逐个 `Path.GetFullPath(Path.Combine(savePath, file.Path))` 并校验 `IsWithinRoot`，拒绝绝对路径/`..`/盘符/UNC；或升级到已修复版本（需另行核验）；同时把端点收进管理员或下载管理权限。 |
| 置信度 | 路径解析与写盘调用：**事实（运行期探针 + 源码）**；实际写入字节：**推断**（需攻击者作为 peer 提供分片，属 BitTorrent 正常能力，本实验未完成端到端取数）。 |
| 验证方式 | 已运行：库探针 + API 建任务。未完成：真实 peer 下载落盘。 |

---

## 4. P1 清单

### P1-1 文件名大小写/尾随点碰撞 → 静默覆盖与误删（Windows）

| 字段 | 内容 |
|------|------|
| 位置 | `backend/src/Nexus.Core/Services/FileService.cs:190,208,214-221,1273-1295`；`backend/src/Nexus.Infrastructure/Data/FileRepository.cs:296-310`；`backend/src/Nexus.API/Extensions/DatabaseMigrationExtensions.cs:68-75`；`backend/src/Nexus.Infrastructure/Storage/LocalStorageProvider.cs:29-40` |
| 触发路径 | `POST /api/v1/files/upload` → `SanitizeFileName`（只剔 `Path.GetInvalidFileNameChars()`）→ `GenerateUniqueFileNameAsync` → `ExistsByNameInParentAsync`（`Name = {0}`，SQLite TEXT 默认 BINARY，区分大小写）→ 物理路径 `users/{userId}/{name}` → `LocalStorageProvider.SaveAsync` 用 `FileMode.Create`。Windows 文件系统不区分大小写，`Report.txt` 与 `report.txt`（以及尾随点/空格变体）指向同一物理文件。 |
| 证据 | 运行期实测：先传 `CaseTest.txt`（10 字节，内容 `AAAA-FIRST`），再传 `casetest.txt`（11 字节，内容 `BBBB-SECOND`）。结果：物理目录只有一个 `CaseTest.txt`（11 字节）；列表返回两条活跃记录（`CaseTest.txt|10`、`casetest.txt|11`）；下载第一条记录返回 `BBBB-SECOND`。唯一索引 `UX_FileItems_ActiveName(OwnerId, COALESCE(ParentId,''), Name) WHERE IsDeleted = 0` 因 BINARY 比较同样不拦。 |
| 影响 | 静默数据丢失：后上传覆盖前者内容，DB 元数据（大小/哈希/MIME）与物理内容不一致；删除任一记录会删除共享物理文件，另一条变成悬空记录；备份/同步/分享会把错误内容当作原文件交付。 |
| 修复方向 | 名称唯一性改为平台语义（Windows 下 ToUpperInvariant 比较或 `Name COLLATE NOCASE` 唯一索引）；或在 `GetUniqueNameAsync` 中对同组大小写变体统一加后缀；尾随点/空格、`CON/NUL/COM1` 等保留名在 `SanitizeFileName` 归一化。 |
| 置信度 | **事实（运行期复现）** |
| 验证方式 | 已运行。 |

### P1-2 回收站恢复同名冲突 → 覆盖新文件后 DB 更新失败

| 字段 | 内容 |
|------|------|
| 位置 | `backend/src/Nexus.Core/Services/FileService.cs:1112-1145`（恢复无同名检查）；`backend/src/Nexus.Infrastructure/Storage/WindowsRecycleBin.cs:175`（`File.Move(..., overwrite: true)`）；唯一索引 `DatabaseMigrationExtensions.cs:73-74` |
| 触发路径 | 删除文件（默认入回收站，`IsDeleted=1`，物理文件移入系统回收站）→ 上传同名新文件（`ExistsByNameInParentAsync` 只看 `IsDeleted=0`，允许同名）→ `POST /api/v1/files/recycled/{oldId}/restore` → `RestoreFromRecycleBinAsync` 直接 `_storageProvider.RestoreFromRecycleBinAsync(file.PhysicalPath)` → `File.Move(旧文件, 原路径, overwrite:true)` 覆盖新文件 → 随后 `file.IsDeleted=false` 更新触发唯一索引冲突（同名活跃记录已存在）。 |
| 证据 | 恢复流程全程没有 `ExistsByNameInParentAsync`/`EnsurePhysicalPathExclusiveAsync`；`File.Move` 第三参为 `true`。物理覆盖先于 DB 更新，异常发生时旧文件的字节已经写入新文件的路径。 |
| 影响 | 新文件内容不可恢复；接口返回 500，DB 中旧记录仍为 `IsDeleted=1`、新记录指向被覆盖的物理文件，状态与内容同时错误。 |
| 修复方向 | 恢复前做同名活跃记录检查（冲突则要求改名/覆盖确认），并把"物理恢复 + DB 更新"放进可回滚流程：先在临时路径恢复，DB 条件更新成功后再原子替换；`File.Move` 默认不覆盖。 |
| 置信度 | 事实（代码链）；未做运行期（依赖 Windows Shell 回收站，隔离环境不便复现）。 |
| 验证方式 | 静态逐行。 |

### P1-3 文件同步把回收站记录当"物理缺失"永久删除，并级联清掉分享/相册/AI 关联

| 字段 | 内容 |
|------|------|
| 位置 | `backend/src/Nexus.Core/Services/FileSyncService.cs:288,376-397`；`backend/src/Nexus.Infrastructure/Data/FileRepository.cs:DeleteCascadeByFileIdsAsync` |
| 触发路径 | `POST /api/v1/files/sync` → `ExecuteSyncAsync`（`Recursive` 默认 true）→ `GetAllByOwnerAsync(userId, includeDeleted: true)` 把回收站行也纳入 `scopedExisting` → 物理扫描不会包含已移入回收站的文件 → `removalCandidates` 只按 `Recursive`/父路径过滤，**不排除 `IsDeleted`** → `removedIds` 包含回收站记录 → `DeleteCascadeByFileIdsAsync` + `DeleteManyAsync`。 |
| 证据 | `existingAll = ... includeDeleted: true`；`IsRemovalCandidate` 无 `IsDeleted` 判断；级联删除覆盖 `ShareLinks/ShareLinkFiles/MediaMetadata/AlbumPhotos/Faces/ImageEmbeddings/FolderPermissions`（`FileRepository` 级联 SQL）。另：隐藏文件/目录（Linux 下 `.env`、`.git` 等被 .NET 标记 Hidden）在扫描时被跳过，其活跃记录同样进入删除集。 |
| 影响 | 用户点一次"同步"即永久删除回收站内记录的 DB 行（应用内无法再恢复，物理文件仍占系统回收站空间），并连带删除分享链接、相册归属、人脸/向量与文件夹权限。属于静默、不可逆的数据丢失。 |
| 修复方向 | 同步只处理活跃记录；回收站行显式跳过（`f.IsDeleted` → continue）；隐藏项要么纳入扫描要么保留记录并标注；删除前给前端返回影响清单（dry-run）。 |
| 置信度 | 事实（代码链）。 |
| 验证方式 | 静态逐行；`FileSyncEndpointsTests` 无回收站/隐藏项用例。 |

### P1-4 媒体刮削 `apply` 跨用户写他人元数据（IDOR）

| 字段 | 内容 |
|------|------|
| 位置 | `backend/src/Nexus.API/Endpoints/MediaScrapeEndpoints.cs:15-18,99-111`（组仅 `RequireAuthorization`，handler 取 `request.FileId` 直接用）；`backend/src/Nexus.Infrastructure/Media/TmdbService.cs:152,182-198`；`backend/src/Nexus.Infrastructure/Data/MediaRepository.cs:24-31` |
| 触发路径 | 任意登录用户 `POST /api/v1/media/scrape/apply`，body `{"fileId":"<他人文件 ID>","tmdbId":603,"mediaKind":"movie"}` → `ApplyToFileAsync(fileId, ...)` → `GetByFileIdAsync(fileId)`（`WHERE FileId = {0}`，无 OwnerId）→ 写 `TmdbTitle/TmdbOverview/TmdbPosterPath/...` → `UpdateAsync`。`PermissionMiddleware` 无 `/api/v1/media` 映射，普通用户放行。 |
| 证据 | handler 未取当前用户；服务签名无 userId；仓储查询无 OwnerId 条件。同文件 `/batch` 也只按全局待刮削集合处理。 |
| 影响 | 跨租户数据完整性破坏：可改写他人海报墙的标题、简介、海报/背景图、评分；配合 `TmdbPosterPath` 可把他人媒体指向任意图片 URL。 |
| 修复方向 | handler 取 `userId` 并 `GetByFileIdAndOwnerAsync`；批量路径按用户作用域；或端点提升为管理员。 |
| 置信度 | 事实（代码链）。 |
| 验证方式 | 静态逐行；无对应越权测试。 |

### P1-5 `Hangfire:Dashboard:Enabled=false` 时进程启动直接失败

| 字段 | 内容 |
|------|------|
| 位置 | `backend/src/Nexus.API/Extensions/MiddlewarePipelineExtensions.cs:106-115,119-123`；`backend/src/Nexus.API/Extensions/HangfireJobExtensions.cs:30,102` |
| 触发路径 | 启动时（任意环境）把 `Hangfire:Dashboard:Enabled` 设为 `false` → `UseHangfireDashboard` 不执行（它此前顺带初始化了 `JobStorage.Current`）→ 随后无条件调用 `RegisterHangfireJobs` → `HangfireJobCatalog` 静态构造/注册走**静态 API** `RecurringJob.AddOrUpdate` → `JobStorage.Current` 未初始化 → `InvalidOperationException`，进程退出。 |
| 证据 | 运行期实测：`Hangfire__Dashboard__Enabled=false` 启动输出 `FTL 应用程序启动失败 ... Current JobStorage instance has not been initialized yet ... at Nexus.API.Extensions.HangfireJobExtensions.RegisterHangfireJobs(...:102)`，进程退出（`tmp/audit/runtime/server.log` 首轮）。恢复默认（enabled）后启动正常。 |
| 影响 | 关闭后台任务仪表盘是常见的生产加固操作，该配置下服务完全不可用；错误信息指向 Hangfire 静态存储，排障成本高。 |
| 修复方向 | 改用 `IRecurringJobManager`（DI）注册；或在注册前显式 `JobStorage.Current = ...`（不推荐静态）；或把 `RegisterHangfireJobs` 与仪表盘开关解耦，仅在 `AddHangfireServer` 后由 hosted service 注册。 |
| 置信度 | 事实（运行期复现）。 |
| 验证方式 | 已运行（两次启动对照）。 |

### P1-6 Docker 部署的存储卷未生效：文件落在容器可写层，重建即丢

| 字段 | 内容 |
|------|------|
| 位置 | `backend/Dockerfile:60`（`Storage__BasePath=/app/storage`）、`docker-compose.yml:36`（同名变量）、卷挂载 `docker-compose.yml:26-28`；代码读取点 `backend/src/Nexus.Core/Helpers/PathHelper.cs:15-17`（只认 `NEXUS_STORAGE_PATH`，默认 `~/NexusStorage`）；`SettingsService.cs:455-465`（未配置时根目录为 null，回退 `PathHelper.StorageRoot`） |
| 触发路径 | `docker compose up` 首次启动 → 数据库无根目录设置 → `ToPhysicalPathAsync` 回退 `PathHelper.StorageRoot` → 容器用户 `nexus` 的家目录 `/home/nexus/NexusStorage`（不在任何 volume 上）→ 上传/下载/媒体/快照写在该目录。`nexus-storage:/app/storage` 卷永远是空的。`docker compose down && up`（或镜像更新重建容器）后所有用户文件消失，DB 记录仍在。 |
| 证据 | 全仓 grep：`Storage__BasePath` 仅出现在 `Dockerfile` 与 `docker-compose.yml`，后端无任何配置读取（`grep -rn "BasePath" backend/src --include=*.cs` 无命中；无 `GetSection("Storage")`）；`PathHelper.StorageRoot` 只读 `NEXUS_STORAGE_PATH`。运行期佐证：隔离实例显式设置 `Storage__RootPath`（同类未被消费的键）后，上传文件实际落在 `%USERPROFILE%\NexusStorage\users\{id}\`，而非指定目录。同一 grep 还显示部署文件从不设置 `NEXUS_STORAGE_PATH`/`NEXUS_DATA_PATH`，因此 `NEXUS_DATA_PATH` 派生的媒体目录、快照库、WebDAV 根、AI 模型目录同样落在 `/home/nexus/NexusData`；只有两个 SQLite 连接串真正落在 `/app/data` 卷上。 |
| 影响 | 按文档用 compose 部署后，容器重建/升级即静默丢失全部用户文件、快照、WebDAV 内容与 AI 模型（DB 仍有记录，下载 404）；`nexus-storage`、`nexus-backups` 两个声明卷实际为空，备份计划若指向它们备份的是空目录。 |
| 修复方向 | 在 Dockerfile/compose 改设 `NEXUS_STORAGE_PATH=/app/storage`（并让 `NEXUS_DATA_PATH` 指向 `/app/data`），或在代码中消费 `Storage:BasePath` 并作为根目录默认值；启动日志打印实际存储根，便于核对。 |
| 置信度 | 事实（配置键无消费者 + 默认路径推导 + 运行期同构佐证）；"容器重建丢文件"为 Docker 语义的直接推论。 |
| 验证方式 | 静态 grep + 运行期落点实测；未做真实 Docker 重建（本机无 Docker）。 |

---

## 5. P2 / P3 摘要

### P2（按影响面排序）

| ID | 位置 | 问题 | 影响 |
|----|------|------|------|
| P2-1 | `AIService.cs:828-834`；`IAIRepository.cs:99-103` | 重算图像嵌入时 `existing.Embedding = ...` 后无更新调用，仓储也没有 Update 方法 | PalORM 无变更跟踪 → 重新处理的照片 CLIP 向量永远不落库，语义搜索长期用旧向量（静默失效） |
| P2-2 | `AIService.cs:861,876-879`；`DetectFacesAsync` 异常返回空数组 | 处理链任何异常被吞后仍 `IsProcessed = true`，端点返回成功 | 模型/推理瞬时失败被记为"已处理"，人脸/标签/向量永久缺失且不再重试 |
| P2-3 | `OcrService.cs:94-100`；`AIService.cs:748`；单文件限额默认 -1（`DatabaseMigrationExtensions.cs:169`） | 图像解码与 `new Rgba32[W*H]` 无像素/内存上限 | 登录用户上传解压炸弹图触发数 GB 分配，拖垮共享进程（OCR/人脸两条路径） |
| P2-4 | `AIService.cs:1510,1528`；`AIEndpoints.cs:272-297` | 重聚类用 `GetAllPersonsWithEmbeddingAsync()`（全库）匹配人物，新人物 `OwnerId="system"`；人物照片查询只按 PersonId 取文件、无 Owner 过滤 | 管理员触发重聚类可把自己的脸并入他人 Person（反之亦然），该用户随后能看到他人照片的文件名/尺寸/GPS/拍摄时间；新人物成为无人可见的孤儿 |
| P2-5 | `FileService.cs:1443-1456`（`text/html`、`image/svg+xml` 可预览）；`FileEndpoints.cs:468-470`（`Content-Disposition: inline`）；`SecurityHeadersMiddleware.cs:35`（CSP 仅 `frame-ancestors`） | 自有 HTML/SVG 在 API 源内联渲染，API 源无 `script-src`/`sandbox` | 自持型 XSS：脚本可在 API 源上以当前用户 Cookie 发起同源请求（分享下载是 attachment，故未发现跨用户投递链） |
| P2-6 | `FileService.cs:99`；`FileRepository.cs:266-282` | `GetBreadcrumbsAsync(request.FolderId)` 无 OwnerId 过滤 | 任意登录用户可按 folderId 枚举他人文件夹的 ID 与名称（祖先链） |
| P2-7 | `ShareEndpoints.cs:60,153,165`；全仓仅 auth/anonymous 两种命名限流 | 分享密码校验/`GetShareByTokenAsync` 无专用限流与失败计数，仅全局 50 次/秒/IP | 已知 token 时可高速穷举弱口令（BCrypt 计算是 CPU 消耗点） |
| P2-8 | `StorageAnalyzerService.cs:889`；`FileService.cs:1635` | 清理缓存扫 `{root}/.thumbnails`，真实缩略图缓存在 `%TEMP%/nexus-thumbnails` | `cleanCacheFiles` 永远 0 命中（静默 no-op），缩略图临时文件无上限增长 |
| P2-9 | `StorageAnalyzerService.cs:835-865`；`StorageEndpoints.cs:180-200` | `tempFilePaths` 只校验"在用户根内"，不查 FileItems、不入回收站，直接 `File.Delete` | 运行期实测：对一条活跃文件记录传其物理路径 → 物理文件被永久删除，DB 记录仍在（列表 200、下载 404）。用户可永久删除自己有记录的文件并留下悬空记录 |
| P2-10 | `DownloadService.cs:115,461`；`FileService` 配额检查仅在 upload/merge | 下载中心写盘 `FileMode.Create`，不查同名记录、不校验配额/单文件上限 | 覆盖既有文件内容而 DB 大小/MIME 不变；下载写入完全绕过配额与单文件限制 |
| P2-11 | `FileRepository.cs:545-549` | `CalculateStorageUsedAsync` 只统计 `IsDeleted=0` | 删除即释放配额但字节仍占磁盘（回收站），可循环上传/删除无限占用磁盘；无回收站过期清理 Job |
| P2-12 | `BackupPathPolicy.cs:64-78`；`BackupService.cs:44-57`；`BackupEndpoints.cs` | 允许根 = 整个存储根 + 备份目录；计划列表/详情/历史无 userId | 被授予 `BackupCreate` 的委托角色可备份、列名、恢复全部用户数据（默认 Power 无该权限，需管理员显式授予） |
| P2-13 | `TorrentService.cs:87` | 种子文件只校验在 `PathHelper.StorageRoot`（整棵）内，不是调用者 `users/{id}` 子树 | 普通用户可把他人子树内的文件当种子加载，读取其名称/大小并作存在性探测 |
| P2-14 | `EnvironmentManager.cs:112-127`；`ComposeEnvironment.cs:32-34` | 实体注释称"敏感值加密存储"，实际明文写入 SQLite 与工作目录 `.env` | 容器凭据明文落库/落盘，与声明不符 |
| P2-15 | `MediaRepository.cs:46,330`；`MediaService.cs:137` | `albumId` 参数被丢弃、`Faces LIKE %personId%` 与写入的 JSON 结构不匹配 | 按相册/人物筛选静默失效，返回空集或全部照片且无报错 |
| P2-16 | `ComposeService.cs:179-190,355-363`；`ComposeExecutor.cs:58-66` | 运行中项目改名后 `down` 用新名字；工作目录在 `%TEMP%/nexus-compose` | 旧项目名容器变孤儿；临时目录被清理后无法再 down/删除记录 |
| P2-17 | `TerminalHub.cs:135-175,238-327`；`TerminalService.cs:445-452`；`TerminalSessionManager.cs` | 会话操作无 `UserId` 归属校验；断开按 userId 清理全部会话；EOF 后不注销；超时回调从未赋值 | 管理员之间可互相注入 stdin/关闭会话；同用户多标签页被误清理；已退出会话残留最多 35 分钟 |
| P2-18 | `AIService.cs:113-117,861` | `DetectFacesAsync` 失败返回空数组，与"无人脸"不可区分 | 与 P2-2 同根因，静默失效不可观测 |
| P2-19 | `AIEndpoints.cs:807-859` | 模型下载 `File.Exists` 即跳过、无哈希/大小校验、HttpClient 默认跟随重定向 | 截断/损坏/被替换的 ONNX 被当作完整模型加载（管理员操作） |
| P2-20 | `AIEndpoints.cs:663-672` | `/ai/models/status` 返回 `modelManager.ModelsPath` 绝对路径 | 服务端数据目录路径泄露 |

### P3

- Debug 构建 26 条警告：`PALORM005`（循环内数据库调用）、测试项目 `CS8620/CS8602`、`xUnit1031/xUnit1013`（`tmp/audit/backend-debug-2026-10-24.log`）。
- `start.ps1:36`、`start.bat:12` 提示"请安装 .NET 10 SDK"，目标框架为 `net11.0`。
- `OcrService.cs:40` `IsAvailableAsync` 返回 `_engineTask is not null`（恒真），全仓无调用方。
- 前端 Jest 有 `act(...)` 警告（测试卫生）。
- MonoTorrent 引擎默认缓存目录为进程当前目录：运行期在仓库根生成过 `cache/fastresume`、`cache/metadata`（本次审计已清理）；容器内会落在 `/app/cache`（可写层），功能无影响，建议显式设置 `CacheDirectory` 到数据卷。
- 未使用的后端路由（契约 B 类 43 条）多为脚本漏检（Compose 经 hook、`<img src>` 直连、`/media/stream` 播放器直连），不构成功能缺口。

---

## 6. 入口与危险原语台账

### 6.1 端点鉴权总表（28 个文件）

| 文件 | 组鉴权 | 归属/权限校验 | 结论 |
|------|--------|----------------|------|
| AuthEndpoints | 匿名(login/register/refresh)+登录(logout) | 注册固定 User，注册开关生效；Cookie httpOnly | 前次 P0 已修复（运行期验证 role=user） |
| WebAuthnEndpoints | 登录+匿名(passkey 登录) | 账号状态/2FA/会话登记（前次修复） | 未发现新问题 |
| FileEndpoints | RequireAuthorization + FileRead/Write | 各操作 OwnerId；物理路径排他 | P1-1（名称碰撞）、P2-5/6/9 |
| ShareEndpoints | 写需登录，token 端点匿名 | 文件 owner；token 32 字节；原子占用次数 | P2-7（密码无限流） |
| DownloadEndpoints | RequireAuthorization | 按 userId；存储根内 | P2-10（配额/覆盖） |
| SnapshotEndpoints | RequireAuthorization | 非管理员用户根 + CreatedBy（前次修复） | 未发现越权 |
| StorageEndpoints | RequireAuthorization | 清理按 owner + 用户根（前次修复） | P2-8/9 |
| SettingsEndpoints | 登录读；写 AdminOnly（前次修复） | 三重校验 | 未发现越权 |
| MediaEndpoints | RequireAuthorization | 目录按 owner + 根包含；照片按 userId | P2-15（筛选失效） |
| MediaScrapeEndpoints | 仅 RequireAuthorization | **apply 无 owner** | **P1-4** |
| TorrentEndpoints | 仅 RequireAuthorization | 任务 OwnerId；种子仅 StorageRoot | **P0-1**、P2-13 |
| User/Permission/Quota/Backup/Audit | 登录 + 权限位 | 服务层 Admin/owner | P2-12（委托角色跨用户） |
| Docker/Compose/Scheduler/RemoteAccess/DatabaseConfig | AdminOnly/内联 Admin | 管理员 | P2-14/16 |
| SecurityEndpoints | 登录 + SettingsView（self 端点例外） | 会话按 UserId | 未发现越权 |
| AIEndpoints | RequireAuthorization | 文件/人物按 owner；模型/重聚类 AdminOnly | P2-1/2/3/4/19/20 |
| Search/FullTextSearch | RequireAuthorization | Lucene userId 过滤；reindex AdminOnly | 未发现越权 |
| Notification/System/Health | 登录；health 匿名 | 通知按 userId；健康只返回聚合状态 | 未发现越权 |
| Hubs | Notification/Backup/AI/Compose 登录；Terminal AdminOnly | Compose 订阅不校验角色（潜伏） | P2-17 |

### 6.2 危险原语命中计数（排除 bin/obj/node_modules/.next）

| 模式 | 命中 | 结论 |
|------|------|------|
| `Process.Start｜ProcessStartInfo｜UseShellExecute` | 18 | 全部为固定命令或 `ArgumentList`（ComposeExecutor、RemoteAccessService、Docker）；未发现用户参数拼进命令行 |
| `ZipFile｜ExtractTo｜ZipArchive` | 13 | 备份解压段级 `..` + 根包含；分享打包只生成不落盘解压；未发现 Zip Slip |
| `eval(｜new Function｜dangerouslySetInnerHTML` | 3 | GlobalSearch（后端已 HTML 编码）、ComposeServiceLogs（ANSI→HTML 前 `escapeHtml`）、测试文件；未发现跨用户 XSS |
| `FromSql｜ExecuteSql｜QueryAsync｜FormattableString` | 230+ | PalORM `FormattableString` 参数化；动态排序白名单；未发现拼接入 SQL 的用户值 |
| `catch (Exception)｜catch {` | 237 | 空 catch 仅清理失败容忍；P2-2/P2-18 属"吞异常后写成功状态"，已单列 |
| `async void｜.Result｜.Wait()｜Task.Run` | 19 | 无 `async void`；后台任务经 `SafeFireAndForget.Observe`；`TorrentService.Dispose` 的 `GetAwaiter().GetResult()` 在释放路径 |
| `AllowAnonymous｜RequireAuthorization｜PublicPaths` | 53 | 匿名面见 6.3；前缀短路点已从 `/api/v1` 收敛 |
| `Jwt｜SigningKey｜Password｜Secret｜ApiKey` | 224 | 生产拒绝占位密钥（`Program.cs:400-418`）；默认管理员生产随机口令（前次修复） |
| `localStorage｜sessionStorage` | 前端 30+ | 仅 UI 偏好与权限缓存；token 由 httpOnly Cookie 管理，`getAccessToken()` 返回 null |

### 6.3 匿名可达面

`/api/v1/auth/login|register|refresh`（按 IP 限流）、`/api/v1/auth/passkeys/login/*`、`/api/v1/public/settings/*`、`/api/v1/share/{token}*`、`/api/v1/system/client-errors`（anonymous 限流）、`/health*`、`/metrics`（Key/Admin JWT）、`/webdav*`（Basic + 失败计数 + 2FA 拒绝 + 用户根）、`/hangfire`（Admin）、`/api/v1`、Development 下 `/scalar`、`/openapi`。

### 6.4 危险原语人工确认摘录

- **路径写入**：`FileService` 上传/分片/复制/移动/重命名均 `GetFullPath` + 用户根/排他校验；`BackupArchive` 解压双重校验；`WebDavHandler` 段级拒绝 + 根前缀二次校验。缺口在第三方解析器（P0-1）与平台名归一（P1-1）。
- **命令执行**：`ComposeExecutor.cs:247-269`、`RemoteAccessService.cs:191-204` 用 `ArgumentList` + `UseShellExecute=false`；Docker/Systemctl 为固定参数 + AdminOnly。
- **凭据**：生产 `Jwt:Secret` 必须来自 `JWT__SECRET` 且拒绝 `CHANGE-ME`/内置值；开发固定值仅 `appsettings.Development.json`；`DefaultAdmin` 生产随机一次性口令、配置口令 ≥12 字符且拒绝 `admin123`。
- **审计脱敏**：按首个 `=` 切分，`password/token/secret/key/auth` 值替换为 `***`。

### 6.5 部署面

| 项 | 结论 |
|----|------|
| `docker-compose.yml` | JWT 强制注入；4 个数据卷；仅 HTTP 无 TLS；**`Storage__BasePath` 无消费者（P1-6）**；未设置 `NEXUS_STORAGE_PATH`/`NEXUS_DATA_PATH` |
| `.env.example` | JWT 占位已改为空值强制设置（前次修复） |
| `appsettings.json` | 生产 Secret 空 + 校验失败即终止；Access 480 分钟；Hangfire 仪表盘默认开启 |
| `backend/Dockerfile` | 非 root `nexus`；健康检查 `/health/live`；`Storage__BasePath` 无消费者（P1-6） |
| `ci/ci.yml` | 已改 `npm ci`，但 `.github/workflows` 不存在，流水线从未运行 |
| 前端 | `NEXT_PUBLIC_API_URL` 默认相对 `/api/v1`，Next rewrites 用服务端 `BACKEND_URL`（前次修复）；CSP 生产启用，含 `script-src 'self' 'unsafe-inline'` |

### 6.6 前后端契约

后端 294 路由 / 前端 248 调用；A 类唯一命中为 `POST /auth/passkeys/register/complete${nickname}` 的模板字符串误解析（真实调用为查询参数形式，与 `WebAuthnEndpoints` 一致）。B 类 43 条经人工甄别，未发现"前端调用不存在端点"的真缺口。

---

## 7. 运行期实测记录

隔离实例：`ASPNETCORE_ENVIRONMENT=Development`，`ASPNETCORE_URLS=http://127.0.0.1:5199`，独立 DB/数据目录，默认管理员 `admin/admin123`（仅 Development）。日志与请求产物在 `tmp/audit/runtime/`。

| 测试 | 操作 | 结果 |
|------|------|------|
| 启动（默认配置） | `dotnet Nexus.API.dll` | 成功，`/health` 200，`/api/v1` 200 |
| 启动（仪表盘关闭） | `Hangfire__Dashboard__Enabled=false` | **失败**，`JobStorage.Current` 未初始化，进程退出（P1-5） |
| 管理员登录 | `POST /auth/login` | 200，返回 `role:"admin"`，下发 3 个 Cookie（access/refresh/csrf） |
| 注册普通用户 | `POST /auth/register` ×2 | 200，`role:"user"`，`storageQuota` 100GB（注册提权已修复） |
| 普通用户访问管理端点 | `GET /users`、`GET /security/firewall` | 403（权限中间件生效） |
| 跨用户文件下载 | u2 下载 u1 的 fileId | 403；`GET /files/{id}` 404（无信息泄露） |
| 登出后令牌复用 | `POST /auth/logout` 后用旧 access token / 旧 Cookie | 均 401（会话撤销生效） |
| 大小写同名上传 | `CaseTest.txt` → `casetest.txt` | **物理文件被覆盖**，列表两条记录，下载第一条得到第二条内容（P1-1） |
| 清理端点删活跃文件 | `POST /storage/cleanup {tempFilePaths:[自己活跃文件]}` | 物理文件被删，DB 记录仍在，下载 404（P2-9） |
| 种子路径逃逸 | 上传 `name="..\..\probe-escaped.txt"` 的 v1 单文件种子 → `POST /torrents/file` | 任务创建成功；库探针显示 `manager.File` 解析到 `savePath` 之外（P0-1） |
| SSRF（IPv6 映射回环） | `POST /downloads {"url":"http://[::ffff:127.0.0.1]:5299/..."}` | **被拒绝**（`DOWNLOAD_CREATE_FAILED`）；重定向逐跳复检；假设证伪 |
| 输出缓存跨用户 | 未实测 | 相关端点均需认证；默认策略是否入缓存未复核，未列入缺陷 |

未实测：2FA/passkey 端到端、WebDAV 文件管理器客户端、回收站恢复冲突、文件同步删除、Docker 真实重建、AI OCR/聚类端到端。

---

## 8. 未验证假设与残余风险

1. **[未验证假设]** P0-1 的"实际写入字节"依赖攻击者作为 BT peer 供片；本次只验证了路径解析越界与写盘调用（`FileMode.OpenOrCreate`），未完成真实分片下载。
2. **[未验证假设]** 符号链接/junction：用户可写入目录内若存在指向根外的链接，扫描/快照/同步的根包含检查可能被绕过；当前无 API 原语创建链接，未证实可利用。
3. **[未验证假设]** 输出缓存（`CacheOutput` 位于认证之前）对按用户端点是否造成跨用户回放：子代理反编译称默认策略对已认证请求禁用缓存，主代理未复核，未计入缺陷。
4. **残余风险** 备份归档含 `EncryptionPassword` 明文列（计划表）；未在本次审计中验证归档是否真正加密。
5. **残余风险** `PermissionMiddleware` 仍是"未映射即放行"，新增端点默认不带细粒度权限（P0-1/P1-4 的可利用面即由此放大）。
6. **残余风险** Access Token 有效期 480 分钟，虽有 sid 会话撤销，但 `sid` 缺失的旧令牌仍可继续使用至过期。
7. **覆盖缺口** `DockerService` 内部实现、`BackupService` 增量/加密细节、`MediaMetadataExtractor` 解析器细节、`SystemMetricsSampler` 采集细节仅按危险面抽读。

---

## 9. 证伪尝试记录（默认假设存在 P0/P1）

1. **注册提权**：运行期 `POST /auth/register` 带/不带 role 均得到 `role:"user"`，`RegisterRequest` 已无 Role 字段。**排除**。
2. **默认管理员弱口令**：生产分支随机口令且不写日志、配置口令强度校验；Development 固定 `admin123`。**排除（生产）**。
3. **跨用户文件 IDOR**：运行期 u2 访问 u1 文件 403/404；FileService 各操作校验 OwnerId。**排除**（例外：P1-4 媒体刮削、P2-6 面包屑、P2-12 备份委托角色）。
4. **登出后令牌可用**：运行期旧 token 401。**排除**。
5. **SSRF（IPv6/重定向）**：运行期 IPv6 映射回环被拒；重定向每跳复检、DNS 解析后逐地址校验。**排除**（DNS rebinding 未测）。
6. **Zip Slip**：`BackupArchive` 段级 `..` + `IsWithinRoot` 双重校验，删除列表同样校验。**排除**。
7. **SQL 注入**：PalORM `FormattableString` 参数化，排序字段白名单，分页取整。**排除**。
8. **命令注入**：全部 `ProcessStartInfo` 使用 `ArgumentList` 或固定命令。**排除**。
9. **WebDAV 路径穿越/2FA 旁路**：段级拒绝 + 根前缀校验；2FA 账号拒绝 Basic；失败计入锁定。**排除**。
10. **前端 token 落 localStorage**：`getAccessToken/getRefreshToken` 返回 null，token 由 httpOnly Cookie 管理。**排除**。
11. **控制台 XSS**：GlobalSearch 高亮经 `WebUtility.HtmlEncode`；Compose 日志先 `escapeHtml` 再插 ANSI。**排除跨用户 XSS**（自持预览 HTML 为 P2-5）。
12. **契约缺失**：运行期对账仅 1 条已知假阳性。**排除**。
13. **文件同步是否会删活跃记录**：差异比对保留未变化记录、按路径补增；但回收站/隐藏项会被删（P1-3）。**部分证伪**。
14. **分片上传声明小尺寸传大文件**：合并时校验实际大小等于 `TotalSize`；但临时分片不记账（P2 级）。**排除该具体假设**。

---

## 10. 改进建议（不计入缺陷）

1. 把路径安全收敛为单一入口 `PathSafety.ResolveInside(root, relative)`，所有文件系统写入（含第三方库回调）必须经过；对 BT/解压/归档等"内容里带路径"的场景单独建一层校验。
2. 把 `PermissionMiddleware` 改成"未映射即拒绝 + 启动期清单校验"，消除新端点默认无权限的根因。
3. 所有"容器型"资源（媒体、备份、快照、种子、终端会话）统一 `OwnerId` 作用域，并在仓储层用一个可复用的 `OwnedQuery` 包装，而不是每个 service 手写。
4. 文件名/路径归一化按平台语义实现：Windows 下大小写不敏感、去尾随点空格、拦截保留名；唯一索引改为 `COLLATE NOCASE`。
5. 引入静态分析门禁（Roslyn 分析器 + Semgrep）覆盖 `FileMode.Create` 前未查重、`File.Move(..., true)`、PalORM 改属性未落库等模式。
6. 把部署配置键纳入启动期校验：读取后打印生效值；未被任何代码消费的配置键（如 `Storage__BasePath`）应删除或接线，避免"看起来配了"。
7. 为 P0/P1 各补锁定测试（见 11.3 的伪变异缺口）。

---

## 11. 系统性根因

### 11.1 根因归组

| 根因 | 表现 | 涉及 |
|------|------|------|
| R1 第三方解析器输出未做边界校验 | 只校验输入文件位置，不校验库从文件内容解析出的路径 | P0-1 |
| R2 平台语义假设错误（Linux 思维） | 名称唯一性按 BINARY、路径大小写敏感假设 | P1-1、P1-2、P2-13 |
| R3 资源归属校验按功能点手写、无统一层 | 新功能（刮削、备份、面包屑）漏 Owner 过滤 | P1-4、P2-4、P2-6、P2-12 |
| R4 "物理 + DB" 非原子操作 | 先动磁盘再更库，失败留下不一致 | P1-2、P2-9、P2-10 |
| R5 静默失效（吞异常/无变更跟踪/无落库） | 改了对象不保存、失败仍写成功标记、路径写错无人发现 | P2-1、P2-2、P2-8、P2-15 |
| R6 部署配置与代码契约脱节 | 配置键无人消费、启动依赖静态 API | P1-5、P1-6 |

### 11.2 修复优先级

1. **P0-1**：种子内路径校验 + 端点权限收口（先堵任意写）。
2. **P1-1/P1-2/P1-3**：三处静默数据丢失，均需先补回归测试再改。
3. **P1-6/P1-5**：部署形态问题，直接影响交付可用性与数据保全。
4. **P1-4**：跨用户写，补 owner 过滤 + 越权测试。
5. P2 批次：按"数据不可恢复 > 跨用户 > 资源耗尽 > 信息泄露"排序。

### 11.3 伪变异检查（防护被删除后哪个测试会失败）

| 防护点 | 现有锁定测试 | 结论 |
|--------|--------------|------|
| 种子文件必须在存储根内 | `TorrentServiceTests.AddTorrentFileAsync_NonAdmin_OutsideStorageRoot_ShouldBeForbidden` | 只锁种子文件路径；**种子内部路径无任何测试** → P0-1 覆盖缺口 |
| 文件名唯一性 | 无大小写/尾随点用例 | **覆盖缺口**（P1-1） |
| 回收站恢复冲突 | `StorageProviderPropertyTests` 只断言委托调用 | **覆盖缺口**（P1-2） |
| 同步只删物理缺失的活跃记录 | `FileSyncEndpointsTests`（非递归、保留 ID） | 无回收站/隐藏项用例 → **覆盖缺口**（P1-3） |
| 刮削按 owner | `TmdbServiceTests` 仅服务行为 | 无越权用例 → **覆盖缺口**（P1-4） |
| 启动配置开关 | 无 | **覆盖缺口**（P1-5） |
| 文件/下载/删除 owner | 集成测试覆盖 | 有锁定 |
| 权限中间件 403 | `PermissionEnforcementTests` | 有锁定（仅已映射路径） |

### 11.4 静默失效检查

- 删除：回收站恢复覆盖（P1-2）、清理端点删活跃文件（P2-9）、同步删回收站记录（P1-3）：现有测试均不能区分"删对/删错"。
- 写入：AI 嵌入重算不落库（P2-1）、处理失败标已处理（P2-2）：测试只断言接口成功。
- 配额：下载中心不计配额（P2-10）、回收站字节不计配额（P2-11）：无对应断言。
- 备份：`Storage__BasePath` 未生效（P1-6）：备份计划指向空目录也不会报错。

---

## 12. 修复状态

第 1 至 11 节是对快照 `482d4f9` 的只读审计结论，保持不变。本节记录随后的修复。

### 12.1 修复批次与提交

| 批次 | 提交 | 覆盖条目 |
|------|------|----------|
| P0 与种子隔离 | `20b617e` | P0-1、P2-13 |
| Windows 名称归一 | `0645b58` | P1-1 |
| 回收站恢复 | `15495a1` | P1-2 |
| 同步删除语义 | `dd16252` | P1-3 |
| 刮削归属 | `436d9b7` | P1-4（含批量刮削恒 0 命中的附加缺陷） |
| Hangfire DI | `f910cae` | P1-5 |
| 部署路径 | `3a4ea9a` | P1-6 |
| AI 链路 | `480bad6` | P2-1、P2-2、P2-3、P2-4、P2-18、P2-19、P2-20 |
| 文件/下载/分享 | `07879a0` | P2-5、P2-6、P2-7、P2-8、P2-9、P2-10 |
| 备份/媒体/终端/Compose | `74bdfc6` | P2-12、P2-15、P2-16、P2-17（归属部分）、批量删除顺序 |
| 保留期与文案 | `94d0fe9` | P2-11、P3 脚本版本提示、Compose 注释失真 |

### 12.2 修复后验证（本轮实测）

| 检查 | 结果 |
|------|------|
| 后端构建（Debug） | 0 错误；剩余 15 条警告：8 条 PALORM005（逐条写已进事务或属小集合初始化）与 5 条 ImageSharp 许可提示，无 CS/xUnit 代码警告 |
| 后端测试 | **85 + 2197 + 303 = 2585 通过，0 失败，0 跳过**（审计时 2523） |
| 前端类型检查 / lint | 通过，无输出 |
| 前端 Jest | 106 套件 / 2251 用例通过 |
| i18n key 检查 | `I18N_CHECK_PASS` |
| 运行期 | 关闭仪表盘启动成功（P1-5）、`NEXUS_STORAGE_PATH` 落点正确（P1-6） |
| 限流真实拒绝 | 独立工厂显式打开 `RateLimiting:Enabled` 后，登录第 11 次返回 429 且带 Retry-After（P2-7 从“仅接线”变为“已验证拒绝”） |
| 伪变异 | 名称归一、恢复预检、同步过滤、刮削归属、嵌入落库、面包屑归属、清理保护、人物筛选、终端越权、限流开关、解码上限共 11 项，逐项确认去掉修复后对应测试失败 |

新增锁定测试计数：种子路径 4、路径归一 11、恢复冲突 2、同步 2、刮削 2、AI 与嵌入落库 7、预览与面包屑 2、清理 2、下载落点 5、备份作用域 5 与路径策略 2、终端归属与连接隔离 2、媒体筛选 3、保留期清理 3、限流 2。

### 12.3 未修复与已接受残余（含理由）

| 项 | 现状 | 理由 |
|----|------|------|
| P2-14 Compose 环境变量加密 | 仅更正注释，未加密 | 变量值必须原样写进 compose 的 `.env` 交给 docker，落库加密只能保护 DB 文件、保护不了交给运行时的副本；正确做法是引入独立密钥与容器侧解密，属产品决策 |
| Access Token 480 分钟有效期 | 未改 | 已由 sid 会话撤销覆盖（登出/禁用/降权即时生效），缩短有效期会改变既有行为，需产品确认 |
| 「回收站占磁盘不占配额」口径 | 保留现口径，新增保留期清理任务兜底 | 改成回收站占配额会改变用户预期（删除不释放空间），属产品决策 |
| 终端会话 EOF 后不立即注销 | 未改 | 会话在 35 分钟空闲检查时回收；退出码可读，提前注销需要额外会话状态，收益低于改动面 |
| Compose 改名/工作目录、Docker 部署 | 代码已改，未做真实 docker 验证 | 本机无 Docker，需在有 Docker 的环境复跑 |

复跑方式：
1. 门禁：`dotnet build backend/src/Nexus.slnx -c Debug` → `dotnet test ... --no-build`；前端 `npx tsc --noEmit`、`npm run lint`、`npm test -- --watchAll=false`、`node scripts/check-i18n-keys.js`。
2. 运行期：按第 7 节命令以独立 `NEXUS_DATA_PATH`/连接串启动 `Nexus.API.dll`，用 `curl -c/-b` 保存 Cookie，写请求带 `X-CSRF-Token`（值取 `nexus_csrf_token` Cookie）。
3. P0-1 复跑：`tmp/audit/torrent-probe`（`dotnet run`）输出 `withinSave: False`；修复后该种子在 `POST /torrents/file` 处会被 `ValidateDownloadPaths` 以 403 拒绝。
