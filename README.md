# Zero-NAS（Nexus NAS）

<p align="center">
  <img src="https://img.shields.io/badge/.NET-11-512BD4?style=flat-square&logo=dotnet" alt=".NET 11" />
  <img src="https://img.shields.io/badge/Next.js-16-000000?style=flat-square&logo=next.js" alt="Next.js 16" />
  <img src="https://img.shields.io/badge/React-19-61DAFB?style=flat-square&logo=react" alt="React 19" />
  <img src="https://img.shields.io/badge/SQLite-3-003B57?style=flat-square&logo=sqlite" alt="SQLite 3" />
  <img src="https://img.shields.io/badge/TypeScript-7-3178C6?style=flat-square&logo=typescript" alt="TypeScript 7" />
  <img src="https://img.shields.io/badge/Tailwind_CSS-4-06B6D4?style=flat-square&logo=tailwindcss" alt="Tailwind CSS 4" />
  <img src="https://img.shields.io/badge/Docker-Ready-2496ED?style=flat-square&logo=docker" alt="Docker Ready" />
</p>

<p align="center">
  <a href="https://github.com/yuebo119/zero-nas/actions/workflows/ci.yml"><img src="https://github.com/yuebo119/zero-nas/actions/workflows/ci.yml/badge.svg" alt="CI" /></a>
  <a href="https://github.com/yuebo119/zero-nas/releases"><img src="https://img.shields.io/github/v/release/yuebo119/zero-nas?include_prereleases&sort=semver" alt="Release" /></a>
  <a href="./LICENSE"><img src="https://img.shields.io/github/license/yuebo119/zero-nas" alt="License" /></a>
</p>

<p align="center">
  <b>物理文件优先 · 本地 AI 推理 · 全栈可观测 · 安全加固 · Windows / Linux 跨平台</b>
</p>

<p align="center">
  <a href="#功能特性">功能特性</a> ·
  <a href="#系统架构">系统架构</a> ·
  <a href="#技术栈">技术栈</a> ·
  <a href="#快速开始">快速开始</a> ·
  <a href="#配置参考">配置参考</a> ·
  <a href="#项目结构">项目结构</a> ·
  <a href="#测试与质量">测试与质量</a> ·
  <a href="#文档">文档</a> ·
  <a href="#已知边界与路线图">已知边界</a>
</p>

---

## 简介

Zero-NAS（Nexus NAS）是一个面向个人与家庭场景的现代化 NAS 系统：后端使用 **.NET 11 + ASP.NET Core Minimal API**，前端使用 **Next.js 16 + React 19 + TypeScript**，数据存储以 **SQLite + 本地文件系统**为核心。

它不构建封闭的虚拟文件系统：文件以真实路径落在磁盘上，数据库只保存元数据。你可以直接用资源管理器或 Finder 访问、迁移或备份这些文件；同时获得网页端的文件管理、媒体与 AI 相册、AI 知识库助手、全文检索、WebDAV、Docker 管理、备份快照与安全审计等能力。

项目当前处于 `0.x` 阶段（版本号见 [`VERSION`](./VERSION)），持续迭代中。

## 功能特性

### 文件与存储

- **物理文件优先**：用户文件存放在 `{NEXUS_STORAGE_PATH}/users/{userId}`，数据库仅记录元数据；复制、移动、删除等操作直接作用于本地文件系统。
- **文件管理**：多级目录、上传（普通上传与分块上传/合并）、批量下载（打包 ZIP）、重命名、移动、复制、删除、在线预览与缩略图。
- **系统回收站集成**：删除的文件进入系统回收站（Windows 系统回收站，Linux 遵循 FreeDesktop.org Trash 规范），支持恢复、列表、清空与保留期自动清理。
- **差量文件同步**：按目录扫描物理文件并与数据库元数据做差量同步（保留未变化记录的 ID 与关联），用于处理直接通过文件系统新增/修改的文件。
- **存储分析**：容量状态、冷热数据分布、大文件/重复文件/临时文件扫描与清理，以及按用户配额。
- **分享链接**：单文件与批量分享、密码保护、有效期、最大下载次数、访问统计与匿名下载票据。
- **全文检索**：基于 Lucene.NET 索引文件名、正文与图片 OCR 文字，支持中英文分词、检索器缓存与批量索引。
- **WebDAV**：`/webdav` 端点支持 `OPTIONS / PROPFIND / GET / HEAD / PUT / MKCOL / DELETE / COPY / MOVE` 与 Basic 认证，按用户根目录隔离并接入路径权限与登录保护。
- **目录快照**：对指定目录创建硬链接快照（跨卷或不支持硬链接时回退为复制），支持保留期与 WORM 锁定，降低误删与改名覆盖风险。
- **备份与恢复**：备份计划、手动/自动执行、版本管理、版本文件列表与对比、归档恢复、任务日志与健康检查（SignalR 实时推送进度）。

### 媒体与 AI

- **媒体中心**：照片墙与视频库、按日期或目录浏览；视频封面优先通过 ffmpeg 抽帧，无 ffmpeg 时使用占位封面并独立缓存。
- **ffmpeg 一键安装**：检测本地 ffmpeg（`NEXUS_FFMPEG_PATH` → 项目数据目录 → 系统用户目录 → PATH），缺失时管理员可选择安装位置，后台从官方推荐构建源下载、解压、校验并支持取消与失败回滚。
- **AI 智能相册（本地推理，隐私优先）**：
  - 人脸检测与识别聚类：YOLOv8n-face + ArcFace（ONNX Runtime）
  - 语义搜索与场景标签：CLIP 图像/文本编码器（中文查询回退到场景标签）
  - 图片 OCR：SimdPaddleOCR（PP-OCRv6 中文 tiny 模型）
  - 支持人物命名、合并、重新聚类、批量处理、模型下载/重载与 SignalR 进度推送
- **AI 助手（本地知识库问答）**：
  - 基于当前用户可访问文件的 Lucene 全文索引与 OCR 文本检索，生成带引用来源的回答
  - 支持 OpenAI Chat Completions 兼容端点（Ollama / llama.cpp / vLLM 或云端兼容服务），管理员可配置端点、模型与 API Key 并测试连接
  - SSE 流式回答、多轮上下文、来源卡片与原文件下载，前端支持停止生成；API Key 仅存数据库并以掩码返回
- **影视刮削**：接入 TMDB，支持关键词搜索、应用元数据（海报/简介/评分）与批量补刮（需管理员配置 API Key）。

### 运维与扩展

- **Docker 管理**：容器、镜像、网络、卷的查看与管理，支持批量操作；通过 Docker.DotNet 接入 Docker 引擎，无引擎时返回空态而非崩溃。
- **Compose 编排**：项目管理、部署/停止/重启、服务列表与日志、扩缩容、环境变量导入/导出、Compose 文件校验、版本记录与回滚、模板部署。
- **下载中心**：HTTP/HTTPS 下载任务与 BT/PT（磁力链接与种子文件，MonoTorrent 引擎）任务管理、暂停/恢复/取消与进度追踪。
- **外网访问**：内置 frpc 配置生成（生成 `frpc.toml`）与进程启动/停止托管，用于无公网 IP 场景。
- **计划任务**：Hangfire 后台任务（审计清理、照片处理、配额重算与告警、存储历史、分块清理、数据库备份、刷新令牌清理、快照清理、全文索引、回收站清理等），支持手动触发与 Cron 调整。
- **通知与实时通信**：SignalR Hub 覆盖通知、备份、AI 处理、Compose 与 Web 终端（xterm.js）。
- **系统设置与用户**：站点配置、注册策略、存储根目录、默认语言与个人偏好；多角色（Admin / Power / User / Guest）、功能权限、目录/文件资源权限与配额。

### 安全与可观测性

- **认证与会话**：JWT Access Token + Refresh Token（httpOnly Cookie + CSRF Double Submit）、会话 `sid` 逐请求校验与撤销（登出/踢会话/禁用/降权即时生效）、登录失败锁定策略。
- **多因素认证**：TOTP 两步验证（Otp.NET）与 Passkey/WebAuthn 无密码登录（Fido2）。
- **访问控制**：按 IP 分区的限流策略、IP 防火墙规则、角色与细粒度功能/资源权限、按用户物理根隔离。
- **安全加固**：安全响应头（CSP `frame-ancestors`、COOP/CORP、生产环境 HSTS、Referrer-Policy 等）、路径穿越与 Zip Slip 防护、上传类型/大小校验、审计日志脱敏、管理员权限隔离（Docker/外网访问/系统设置等）。
- **审计日志**：操作追踪、时间/用户/类型筛选、CSV 导出与自动清理策略。
- **可观测性**：
  - 结构化日志：Serilog（Console / File / OpenTelemetry Sink）
  - 链路与指标：OpenTelemetry Traces/Metrics，支持 OTLP 导出与 Prometheus `/metrics`（管理员 JWT 或 `Observability__MetricsApiKey` 鉴权）
  - 健康检查：`/health`（聚合，管理员返回组件详情）、`/health/live`、`/health/ready`、`/health/startup`

### 界面体验

- 18 个功能页面（仪表盘、文件、分享、媒体、AI 相册、AI 助手、存储、Docker、下载、备份、健康、用户、审计、计划任务、安全、设置、回收站、权限拒绝）以及登录、注册与公开分享页。
- 三套主题（SpaceOS / Apple / Minimal）与明暗模式，CSS Variables 切换。
- 简体中文与英文（`zh-CN` / `en`）界面，基于 next-intl。
- 基于 Radix UI / shadcn 的可访问组件、响应式布局与 Framer Motion 动效。

---

## 系统架构

```mermaid
flowchart LR
  Browser["浏览器 / 文件管理器"] --> Next["Next.js 16 前端<br/>App Router · next-intl · Zustand · TanStack Query"]
  Next -->|/api/v1 · SignalR| API["ASP.NET Core Minimal API (.NET 11)<br/>端点 · 中间件 · SignalR Hub"]
  WebDAV["WebDAV 中间件"] --> Svc
  Next -.->|/webdav| WebDAV
  API --> Svc["Core 服务层<br/>业务规则 · 权限 · 配额"]
  Svc --> Repo["Infrastructure 数据访问<br/>PalORM 源生成仓储"]
  Repo --> DB[("SQLite<br/>元数据 / 会话 / 审计")]
  Svc --> FS["本地文件系统<br/>用户文件根 · 回收站"]
  Svc --> Lucene["Lucene.NET<br/>全文索引 / OCR 文本"]
  Svc --> AI["本地 AI 推理<br/>ONNX Runtime · CLIP · ArcFace · PaddleOCR"]
  API --> HF["Hangfire<br/>后台任务调度"]
  API --> Ext["外部集成<br/>Docker Engine · frpc · TMDB · LLM 端点"]
```

- 后端按 `Nexus.API`（入口与协议）→ `Nexus.Core`（领域与业务）→ `Nexus.Infrastructure`（数据、存储、AI、外部集成）分层；`Nexus.Shared` 提供共享常量与错误码。
- 前端通过 Next.js rewrites 将浏览器 `/api/v1` 代理到后端，默认同源部署；SignalR 连接同主机后端端口。
- 元数据、会话、审计与全文索引位于数据目录；用户文件位于独立存储根目录，二者可分别挂载与备份。

## 技术栈

### 后端

版本以 `backend/src/*/*.csproj` 为准。

| 技术 | 用途 |
|------|------|
| .NET 11 / ASP.NET Core Minimal API | 运行时与 Web API |
| PalORM 7.7（源生成 + SQLite） | ORM 与仓储；启动时校验/补齐表结构 |
| SQLite | 嵌入式元数据存储（唯一数据库） |
| SignalR | 实时通信（通知、进度、日志终端） |
| Hangfire + Hangfire.Storage.SQLite | 定时/后台任务 |
| Serilog / OpenTelemetry / Prometheus | 日志、追踪与指标 |
| FluentValidation | 服务端输入验证 |
| Scalar + OpenAPI | 开发环境交互式 API 文档（`/scalar`） |
| Fido2 / Otp.NET / BCrypt.Net-Next | Passkey、TOTP、密码哈希 |
| SixLabors.ImageSharp 4.1.4 / MetadataExtractor | 图像处理、缩略图与 EXIF |
| Lucene.NET | 全文检索与 OCR 文本索引 |
| SimdPaddleOCR 3.0 / ONNX Runtime | 本地 OCR、人脸与 CLIP 推理 |
| MonoTorrent | BT/PT 下载 |
| Docker.DotNet / YamlDotNet | Docker 与 Compose 管理 |
| MathNet.Numerics | 向量相似度计算 |

### 前端

版本以 `frontend/package.json` 为准。

| 技术 | 用途 |
|------|------|
| Next.js 16（App Router + Turbopack） | 全栈框架与路由 |
| React 19 / TypeScript 7 | UI 与类型安全 |
| Tailwind CSS 4 / shadcn + Radix UI | 样式与无障碍组件 |
| Zustand / TanStack Query | 客户端与服务端状态管理 |
| next-intl | 国际化（zh-CN / en） |
| Framer Motion / Recharts | 动效与图表 |
| xterm.js / SignalR Client | Web 终端与实时通信 |
| Jest + Testing Library / Playwright / oxlint | 单元测试、E2E 与静态检查 |

### AI 模型

| 能力 | 模型 / 组件 | 说明 |
|------|-------------|------|
| 人脸检测 | YOLOv8n-face | ONNX Runtime 本地推理 |
| 人脸识别与聚类 | ArcFace | 生成人脸嵌入并按距离聚类 |
| 语义搜索 / 场景标签 | CLIP（图像 + 文本编码器） | OpenAI CLIP 仅英文语义，中文查询走标签兜底 |
| 图片 OCR | SimdPaddleOCR PP-OCRv6（中文 tiny） | 零额外原生依赖，OCR 文本进入全文索引与 AI 助手知识库 |

---

## 快速开始

### 环境要求

| 组件 | 版本 / 说明 |
|------|-------------|
| .NET SDK | 11.0 |
| Node.js | 20+（CI 使用 22） |
| Docker + Docker Compose | 可选；容器部署与 Docker 管理功能需要 |
| ffmpeg | 可选；视频封面与媒体处理，可在应用内一键安装（Windows / Linux） |
| ImageSharp 许可 | 仅 Release / Docker 构建需要 `sixlabors.lic`（开源项目可免费申请，见 [部署运维文档](./docs/07-部署运维文档.md)） |

### 方式一：Docker Compose（推荐）

```bash
git clone https://github.com/yuebo119/zero-nas.git
cd zero-nas
cp .env.example .env
```

编辑 `.env`：

- `JWT_SECRET`（必填）：至少 32 字符的随机密钥，例如 `openssl rand -base64 48`
- `SIXLABORS_LICENSE_KEY`：ImageSharp 4.x 社区许可的完整内容。**Docker 镜像使用 Release 构建，未提供许可时后端镜像构建会失败**；申请与配置方式见 [docs/07-部署运维文档.md](./docs/07-部署运维文档.md)
- 按需调整 `FRONTEND_URL`、`FRONTEND_PORT`、`BACKEND_PORT` 等

```bash
docker compose up -d --build
```

默认访问地址：

| 服务 | 地址 | 说明 |
|------|------|------|
| 前端应用 | http://localhost:3000 | `FRONTEND_PORT` 可改 |
| 后端 API | http://localhost:5000 | `BACKEND_PORT` 可改 |
| 存活探针 | http://localhost:5000/health/live | 匿名可用 |
| Prometheus 指标 | http://localhost:5000/metrics | 管理员 JWT 或 `MetricsApiKey` 鉴权 |

Compose 数据卷：

| 卷 | 容器路径 | 内容 |
|----|----------|------|
| `nexus-data` | `/app/data` | SQLite 数据库、Hangfire 数据库、全文索引、AI 模型、快照与 WebDAV 等数据 |
| `nexus-storage` | `/app/storage` | 用户文件存储根（`NEXUS_STORAGE_PATH`） |
| `nexus-logs` | `/app/logs` | 后端日志 |
| `nexus-backups` | `/app/backups` | 备份归档目录 |

### 方式二：本地开发

```bash
# 1. 安装依赖
dotnet restore backend/src/Nexus.slnx
cd frontend && npm ci && cd ..

# 2. 启动后端（终端 1）
cd backend/src/Nexus.API
dotnet run

# 3. 启动前端（终端 2）
cd frontend
npm run dev
```

开发环境默认地址：

| 服务 | 地址 | 说明 |
|------|------|------|
| 前端应用 | http://localhost:3200 | `npm run dev`（端口 3200） |
| 后端 API | http://localhost:5000 | `dotnet run` |
| API 文档 | http://localhost:5000/scalar | 仅 Development 环境启用（OpenAPI `/openapi`） |
| 健康检查 | http://localhost:5000/health | 管理员返回组件详情 |
| 指标端点 | http://localhost:5000/metrics | 需管理员 JWT 或配置的 API Key |

**Windows 快捷脚本**：`dev.bat`（`dotnet watch` + Next dev 热重载）、`start.bat` / `start.ps1`（构建并启动前后端）、`stop.bat`（停止占用 5000/3200 端口的服务）。

### 默认管理员

- 用户名：`admin`
- 本地开发 / 测试环境（Development / Testing）：默认口令 `admin123`
- 生产环境（Production）：未配置 `DefaultAdmin__Password` 时，首次启动会生成一次性随机口令并输出到启动日志；也可通过环境变量 `DefaultAdmin__Password`（至少 12 字符，且不能是 `admin123`）指定。首次登录后请立即修改密码。

> **安全提示**：生产环境请务必设置随机 `JWT_SECRET`，不要使用仓库内的开发默认值或示例占位值；对外提供服务时请通过 Nginx/Caddy 等反向代理启用 HTTPS，并不要将 5000/3200 端口直接暴露到公网。

## 配置参考

### Docker Compose 环境变量（`.env`）

| 变量 | 默认值 | 说明 |
|------|--------|------|
| `JWT_SECRET` | 无（必填） | JWT 签名密钥，至少 32 字符；留空时 compose 拒绝启动 |
| `JWT_ISSUER` | `NexusNAS` | JWT 签发者 |
| `JWT_AUDIENCE` | `NexusNAS-Users` | JWT 受众 |
| `BACKEND_PORT` | `5000` | 后端映射端口 |
| `FRONTEND_PORT` | `3000` | 前端映射端口 |
| `FRONTEND_URL` | `http://localhost:3000` | 前端外部地址，用于 CORS |
| `BACKEND_URL` | `http://backend:5000` | Next.js 服务端 rewrites 目标（容器网络内） |
| `NEXT_PUBLIC_API_ORIGIN` | 留空 | 浏览器访问 SignalR 的源站；同源代理部署可留空 |
| `ASPNETCORE_ENVIRONMENT` | `Production` | 运行环境 |
| `SIXLABORS_LICENSE_KEY` | 留空 | 后端镜像 Release 构建所需的 ImageSharp 许可内容 |

### 后端运行时配置

| 变量 | 默认值 | 说明 |
|------|--------|------|
| `ConnectionStrings__DefaultConnection` | `Data Source=nexus.db` | 主 SQLite 连接串；Compose 中为 `/app/data/nexus.db` |
| `Hangfire__Storage__ConnectionString` | `Data Source=hangfire.db` | Hangfire SQLite 存储；Compose 中为 `/app/data/hangfire.db` |
| `NEXUS_STORAGE_PATH` | `~/NexusStorage` | 用户文件存储根（用户文件位于 `{根}/users/{userId}`）；Compose 中为 `/app/storage` |
| `NEXUS_DATA_PATH` | `~/NexusData` | 媒体、快照、全文索引、AI 模型、ffmpeg、WebDAV 等数据根；Compose 中为 `/app/data` |
| `NEXUS_FFMPEG_PATH` | 未设置 | 显式指定 ffmpeg 可执行文件路径（优先级最高） |
| `DefaultAdmin__Password` | 未设置 | 初始管理员口令；生产未设置时生成一次性随机口令并写入启动日志 |
| `DefaultAdmin__Email` | `admin@nexus.local` | 初始管理员邮箱 |
| `Observability__OtlpEndpoint` | 未设置 | OTLP 导出端点（如 Jaeger / Grafana Tempo） |
| `Observability__OtlpProtocol` | `grpc` | OTLP 协议 |
| `Observability__MetricsApiKey` | 未设置 | `/metrics` API Key（`Authorization: Bearer <key>` 或 `?api_key=`）；未配置时仅接受管理员 JWT |

### 前端环境变量

见 [`frontend/.env.example`](./frontend/.env.example)：`NEXT_PUBLIC_API_URL`（默认留空，使用相对 `/api/v1` 经 Next rewrites 代理）、`NEXT_PUBLIC_API_ORIGIN`、`ANALYZE`；服务端 rewrites 目标由 `BACKEND_URL` 控制（默认 `http://localhost:5000`）。

- 后端本地开发配置模板：[`backend/src/Nexus.API/.env.example`](./backend/src/Nexus.API/.env.example)
- 更完整的部署、反向代理、HTTPS、备份与故障排查见 [部署运维文档](./docs/07-部署运维文档.md)

---

## 项目结构

```text
zero-nas/
├── backend/
│   ├── src/
│   │   ├── Nexus.API/              # API 入口：端点、中间件、SignalR Hub、过滤器、OpenAPI
│   │   ├── Nexus.Core/             # 领域层：实体、DTO、接口、服务、验证器、助手
│   │   ├── Nexus.Infrastructure/   # 基础设施：PalORM 仓储、AI/ONNX、存储、Docker、后台任务
│   │   ├── Nexus.Shared/           # 共享常量与错误码
│   │   └── Nexus.slnx
│   └── tests/
│       ├── Nexus.Tests.Unit/       # 单元测试
│       ├── Nexus.Tests/            # 补充测试（中间件/Job/服务）
│       ├── Nexus.Tests.Integration/ # 集成测试（WebApplicationFactory）
│       └── Nexus.Benchmarks/       # BenchmarkDotNet 基准
├── frontend/
│   ├── src/app/[locale]/           # App Router：认证页、(dashboard) 页面、公开分享页 /s/[token]
│   ├── src/components/             # 模块化 UI 组件（文件、媒体、AI、备份、Docker 等）
│   ├── src/hooks/                  # 自定义 Hooks
│   ├── src/stores/                 # Zustand 状态（认证、主题、界面等）
│   ├── src/lib/                    # API 客户端与工具函数
│   ├── src/i18n/                   # next-intl 配置
│   ├── messages/{zh-CN,en}/        # 国际化文案
│   └── e2e/                        # Playwright E2E
├── .github/                        # CI/Release 工作流、Issue/PR 模板、CODEOWNERS、Dependabot
├── docs/                           # 需求、设计、API、部署、发布与性能文档
├── scripts/                        # 运维脚本（如 stop-services.ps1）
├── docker-compose.yml              # 后端 + 前端编排与数据卷
├── .env.example                    # Compose 环境变量模板
├── VERSION                         # 版本号单一事实源
├── start.bat / start.ps1 / dev.bat / stop.bat
├── test-all.bat / test-all.ps1     # 全量本地测试脚本
└── CHANGELOG.md / CONTRIBUTING.md / SECURITY.md
```

## 测试与质量

测试用例数量随改动变化，以 `test-all` 与 CI 输出为准。

| 层级 | 工具 / 位置 | 说明 |
|------|-------------|------|
| 后端单元测试 | xUnit + FluentAssertions（`Nexus.Tests.Unit`、`Nexus.Tests`） | 服务、仓储、验证器、中间件、任务等 |
| 后端集成测试 | WebApplicationFactory（`Nexus.Tests.Integration`） | 真实 SQLite 测试库与 HTTP 端点链路 |
| 后端基准测试 | BenchmarkDotNet（`Nexus.Benchmarks`） | 读写与检索等微基准 |
| 前端静态检查 | `npm run verify` | i18n 键集合 + TypeScript 类型检查 + oxlint |
| 前端单元测试 | Jest + Testing Library | 组件、Hooks、Store 与属性测试 |
| 前端 E2E | Playwright（`frontend/e2e/`） | 需先启动前后端服务后手动运行 |

```bash
# 本地全量（Windows）
.\test-all.ps1        # 或 test-all.bat

# 后端
dotnet test backend/src/Nexus.slnx

# 前端
cd frontend
npm run verify
npm test
npm run build

# E2E（需前后端服务已启动）
npm run test:e2e
```

### CI / CD 与版本发布

- **CI**（[`.github/workflows/ci.yml`](./.github/workflows/ci.yml)）：push / PR 到 `main` 时运行后端 Debug 构建与全量测试、前端 `verify` + Jest + `next build`。
  - 后端 CI 使用 Debug 配置，不依赖 ImageSharp 许可，保证 Fork PR 也能正常验证；Release/Docker 构建在发布流程中单独校验许可。
- **Release**（[`.github/workflows/release.yml`](./.github/workflows/release.yml)）：推送 `v*` tag 或手动补发后，复用 CI 验证 → 经 `production` 环境审批 → 构建并推送后端/前端镜像到 GHCR → 创建 GitHub Release。
- **版本规则**：遵循 SemVer 2.0，版本号单一事实源为 [`VERSION`](./VERSION)（后端程序集版本自动同步）；完整检查与发布步骤见 [发布流程](./docs/release-process.md)。
- 变更记录见 [`CHANGELOG.md`](./CHANGELOG.md) 与 [`docs/releases/`](./docs/releases/)。

## 文档

| 文档 | 描述 |
|------|------|
| [01-需求文档](./docs/01-需求文档.md) | 功能与非功能需求 |
| [02-设计方案文档](./docs/02-设计方案文档.md) | 系统架构、数据库设计与 OS 文件操作方案 |
| [06-API 接口文档](./docs/06-API接口文档.md) | 跨端点约定；完整接口以运行时 OpenAPI/Scalar 为准 |
| [07-部署运维文档](./docs/07-部署运维文档.md) | Docker/原生部署、ImageSharp 许可、反向代理、HTTPS、监控与运维 |
| [08-错误码规范](./docs/08-错误码规范.md) | 错误码规则（注册表在 `ErrorCodes.cs`） |
| [09-日志规范](./docs/09-日志规范.md) | 日志级别、脱敏与告警阈值 |
| [10-开发规范](./docs/10-开发规范.md) | 分支、提交、审查与验证约定 |
| [发布流程](./docs/release-process.md) | 版本规则、发布前检查与自动化发布步骤 |
| [发布说明](./docs/releases/) | 各版本更新说明（当前：[v0.1.0](./docs/releases/v0.1.0.md)） |
| [更新日志](./CHANGELOG.md) | 简版累积变更记录 |
| [贡献指南](./CONTRIBUTING.md) | Fork、开发、提交与 PR 流程 |
| [安全策略](./SECURITY.md) | 支持版本与漏洞私密报告方式 |
| [AGENTS.md](./AGENTS.md) | 智能体协作入口与验证命令 |

`docs/` 目录还包含性能基准、迁移方案、各开发批次说明与评审归档，可按需查阅。

## 已知边界与路线图

当前版本（v0.1.0）的已知边界：

- **开发阶段**：项目处于 `0.x`，公开 HTTP API、配置键与数据库结构仍可能调整；升级前请备份数据库与数据目录。
- **WebDAV**：已实现常用读写与目录操作，但不支持 `LOCK / UNLOCK / PROPPATCH`（返回 501），部分 macOS/Windows 原生挂载可能受限；认证仅支持 Basic，生产环境请通过 HTTPS 使用；启用两步验证的账号请改用其他访问方式。
- **AI 语义搜索**：OpenAI CLIP 模型以英文语义为主，中文查询依赖场景标签兜底；OCR 与 CLIP 模型需分别下载到数据目录。
- **AI 助手**：需要配置可用的 OpenAI Chat Completions 兼容端点；知识召回基于 Lucene 词项匹配与 OCR 文本，未引入向量嵌入。
- **ffmpeg**：一键安装支持 Windows 与 Linux；macOS 请手动安装 ffmpeg 并通过 `NEXUS_FFMPEG_PATH` 指定。
- **外部集成**：Docker/Compose、frpc、TMDB 刮削与真实 BT/HTTP 下载任务依赖外部引擎、配置或凭据，未配置时以状态/空态呈现；完整端到端验证需在对应环境中进行。
- **硬链接快照**：与源文件共享 inode，可防误删与改名覆盖，但不防源文件的原地改写。
- **兼容性验证**：主要面向 Windows 与 Linux；macOS 路径未在实机验证。E2E 测试当前不纳入 CI，需启动服务后手动运行。
- **ImageSharp 许可**：Release 构建与 Docker 镜像构建需要免费开源的社区许可（`sixlabors.lic` / `SIXLABORS_LICENSE_KEY`）。

后续候选方向：

- WebDAV `LOCK / UNLOCK` 与原生挂载兼容性提升
- 多语言 CLIP（如 M-CLIP）改善中文语义搜索
- AI 助手向量召回与更多对话能力
- 文件版本历史、照片地图、Web Push 通知与匿名上传收集（File Request）
- 更完善的 macOS 与跨平台运行验证

## 贡献

欢迎通过 Issue 报告缺陷或提出建议，也欢迎通过 Pull Request 贡献代码：

1. Fork 本仓库并创建分支（`feat/xxx` 或 `fix/xxx`）
2. 按 [开发规范](./docs/10-开发规范.md) 提交，使用 Conventional Commits 提交信息
3. 确保测试通过（后端 `dotnet test backend/src/Nexus.slnx`，前端 `cd frontend && npm run verify && npm test && npm run build`）
4. 创建 Pull Request；`main` 分支受保护，需通过 CI、CODEOWNERS 审查与至少 1 个批准，仅维护者可合并

详细流程见 [贡献指南](./CONTRIBUTING.md)；安全漏洞请勿公开提交 Issue，按 [安全策略](./SECURITY.md) 私密报告。

## 许可证

本项目采用 [MIT](./LICENSE) 许可证。

第三方组件遵循各自许可证；其中 **SixLabors.ImageSharp 4.x** 采用 Six Labors Split License——本项目作为 MIT 开源项目按 Apache License 2.0 使用，无需购买商业许可，但 **Release 构建与 Docker 镜像构建需配置免费的社区许可文件 `sixlabors.lic`**（见 [部署运维文档](./docs/07-部署运维文档.md)）。

---

<p align="center">
  Made with ❤️ for personal cloud storage
</p>
