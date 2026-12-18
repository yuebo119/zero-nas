<h1 align="center">Zero-NAS · Nexus NAS</h1>

<p align="center">
  <strong>物理文件优先的现代化个人云存储与家庭 NAS 平台</strong>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/.NET-11-512BD4?style=flat-square&logo=dotnet" alt=".NET 11" />
  <img src="https://img.shields.io/badge/Next.js-16-000000?style=flat-square&logo=next.js" alt="Next.js 16" />
  <img src="https://img.shields.io/badge/React-19-61DAFB?style=flat-square&logo=react" alt="React 19" />
  <img src="https://img.shields.io/badge/TypeScript-7-3178C6?style=flat-square&logo=typescript" alt="TypeScript 7" />
  <img src="https://img.shields.io/badge/Tailwind_CSS-4-06B6D4?style=flat-square&logo=tailwindcss" alt="Tailwind CSS 4" />
  <img src="https://img.shields.io/badge/SQLite-3-003B57?style=flat-square&logo=sqlite" alt="SQLite 3" />
  <img src="https://img.shields.io/badge/Node.js-24-339933?style=flat-square&logo=node.js" alt="Node.js 24" />
  <img src="https://img.shields.io/badge/Docker-Ready-2496ED?style=flat-square&logo=docker" alt="Docker Ready" />
</p>

<p align="center">
  <a href="https://github.com/yuebo119/zero-nas/actions/workflows/ci.yml"><img src="https://github.com/yuebo119/zero-nas/actions/workflows/ci.yml/badge.svg" alt="CI" /></a>
  <a href="https://github.com/yuebo119/zero-nas/releases"><img src="https://img.shields.io/github/v/release/yuebo119/zero-nas?include_prereleases&sort=semver" alt="Release" /></a>
  <a href="./LICENSE"><img src="https://img.shields.io/github/license/yuebo119/zero-nas" alt="License" /></a>
</p>

<p align="center">
  以真实文件系统为根基，将文件管理、本地 AI 相册、知识库问答、全文检索、容器编排与全栈可观测性集成于一体，<br/>
  为个人与家庭提供可控、可迁移、可审计的私有云存储体验。
</p>

<p align="center">
  <a href="#界面预览">界面预览</a> ·
  <a href="#功能特性">功能特性</a> ·
  <a href="#系统架构">系统架构</a> ·
  <a href="#技术栈">技术栈</a> ·
  <a href="#快速开始">快速开始</a> ·
  <a href="#配置参考">配置参考</a> ·
  <a href="#测试质量与发布">测试与发布</a> ·
  <a href="#文档">文档</a> ·
  <a href="#已知边界与路线图">已知边界</a>
</p>

---

## 界面预览

<table>
  <tr>
    <td width="50%" align="center">
      <img src="./docs/screenshots/dashboard.png" alt="Zero-NAS 仪表盘" width="100%" />
      <br/>
      <sub><strong>仪表盘</strong> — 系统资源、存储分布与最近活动</sub>
    </td>
    <td width="50%" align="center">
      <img src="./docs/screenshots/shares.png" alt="Zero-NAS 分享管理" width="100%" />
      <br/>
      <sub><strong>分享管理</strong> — 链接状态、访问统计与密码保护</sub>
    </td>
  </tr>
</table>

## 项目简介

Zero-NAS（Nexus NAS）是一个面向个人与家庭场景的现代化 NAS 系统。后端基于 **.NET 11 + ASP.NET Core Minimal API**，前端基于 **Next.js 16 + React 19 + TypeScript 7**，以 **SQLite + 本地文件系统** 为核心存储方案。

### 设计原则

| 原则 | 实现 |
|------|------|
| **物理文件优先** | 数据库只保存元数据，文件操作直接作用于本地文件系统；支持系统回收站与差量文件同步 |
| **数据留在本地** | 人脸识别、CLIP 语义搜索与 OCR 均在本地通过 ONNX Runtime / SimdPaddleOCR 推理，模型与数据不出本机 |
| **安全默认开启** | JWT + Refresh Token + CSRF、会话逐请求校验、TOTP / Passkey 多因素认证、IP 防火墙、按 IP 限流与细粒度权限 |
| **全栈可观测** | Serilog 结构化日志、OpenTelemetry Traces/Metrics、Prometheus 指标与四类健康检查探针 |
| **跨平台部署** | Windows / Linux 双平台；提供 Docker Compose、原生运行与 Windows 快捷脚本；按操作系统探测容器运行时 |
| **可扩展的后台任务** | Hangfire 承担定时与后台任务，SignalR 推送通知、处理进度与 Web 终端会话 |

## 功能特性

### 文件与存储

- **文件管理**：多级目录、普通上传与分块上传/合并、批量打包下载、重命名、移动、复制、删除、在线预览与缩略图。
- **系统回收站集成**：删除文件进入系统回收站（Windows 回收站；Linux 遵循 FreeDesktop.org Trash 规范），支持恢复、列表、清空与保留期自动清理。
- **差量文件同步**：按目录扫描物理文件并与数据库元数据做差量同步，保留未变化记录的 ID 与关联，适合外部工具直接写入或修改文件。
- **存储分析**：容量状态、冷热数据分布、大文件/重复文件/临时文件扫描清理，以及按用户配额与告警。
- **分享链接**：单文件与批量分享、密码保护、有效期、最大下载次数、访问统计与匿名下载票据。
- **全文检索**：基于 Lucene.NET 索引文件名、正文与图片 OCR 文字，支持中英文分词、检索器复用与批量索引。
- **WebDAV**：支持 `OPTIONS / PROPFIND / GET / HEAD / PUT / MKCOL / DELETE / COPY / MOVE` 与 Basic 认证，按用户根目录隔离并接入路径权限与登录保护。
- **目录快照**：对指定目录创建硬链接快照（跨卷或不支持硬链接时回退为复制），支持保留期与 WORM 锁定。
- **备份与恢复**：备份计划、手动/自动执行、版本管理、版本文件列表与对比、归档恢复、任务日志与 SignalR 实时进度推送。

### 媒体与 AI

- **媒体中心**：照片墙与视频库，按日期或目录浏览；视频封面优先使用 ffmpeg 抽帧，无 ffmpeg 时使用独立缓存的占位封面。
- **ffmpeg 一键安装**：按 `NEXUS_FFMPEG_PATH` → 项目数据目录 → 系统用户目录 → PATH 解析；缺失时管理员可选择项目目录或系统目录，应用从官方推荐构建源下载、解压、校验，支持进度监控、取消与失败回滚。
- **AI 智能相册（本地推理）**：
  - 人脸检测与识别聚类：YOLOv8n-face + ArcFace（ONNX Runtime）
  - 语义搜索与场景标签：CLIP 图像/文本编码器（中文查询回退到场景标签）
  - 图片 OCR：SimdPaddleOCR PP-OCRv6 中文 tiny 模型
  - 支持人物命名、合并、重新聚类、批量处理、模型下载/重载与 SignalR 进度推送
- **AI 助手（本地知识库问答）**：
  - 基于当前用户可访问文件的 Lucene 全文索引与 OCR 文本检索，生成带引用来源的回答
  - 兼容 OpenAI Chat Completions API（Ollama / llama.cpp / vLLM 或云端兼容服务），管理员可配置端点、模型与 API Key 并测试连接
  - SSE 流式输出、多轮上下文、来源卡片与原文件下载、停止生成；API Key 仅存储于数据库并以掩码返回
- **影视刮削**：接入 TMDB，支持关键词搜索、应用元数据（海报/简介/评分）与批量补刮（需管理员配置 API Key）。

### 容器与运维

- **Docker 管理**：容器、镜像、网络与卷的查看和管理，支持批量操作；通过 Docker.DotNet 接入 Docker Engine API，无引擎时返回优雅空态。
- **容器运行时探测与安装**：按操作系统探测 Docker 与 Windows WSL/wslc，区分 Docker、WSL、仅 wslc 与无运行时状态；管理员可从 Docker / WSL 官方源发起运行时安装，查看进度并支持取消。
- **Compose 编排**：项目管理、部署/停止/重启、服务列表与日志、扩缩容、环境变量导入导出、Compose 文件校验、版本记录与回滚、模板部署。
- **下载中心**：HTTP/HTTPS 下载任务与 BT/PT（磁力链接与种子文件，MonoTorrent 引擎）任务管理、暂停/恢复/取消与进度追踪。
- **外网访问**：内置 frpc 配置生成（`frpc.toml`）与进程启动/停止托管，适用于无公网 IP 场景。
- **系统更新**：自动从 GitHub Releases 检查新版本并按 SemVer 比对（后台定时 + 手动检查，可切换是否包含预发布）；页头角标与设置页「系统更新」提示新版本、展示发布说明，管理员可下载升级包（优先发布附件，其次源码归档）并计算/校验 SHA-256，按 Docker/原生部署生成完整升级步骤与可下载升级脚本。
- **计划任务**：Hangfire 后台任务（审计清理、照片处理、配额重算与告警、存储历史、分块清理、数据库备份、刷新令牌清理、快照清理、全文索引、回收站清理等），支持手动触发与 Cron 调整。
- **通知与实时通信**：SignalR Hub 覆盖通知、备份、AI 处理、Compose 与 Web 终端（xterm.js）。
- **系统设置与用户**：站点配置、注册策略、存储根目录、默认语言与个人偏好；多角色（Admin / Power / User / Guest）、功能权限、目录/文件资源权限与配额。

### 安全与可观测性

- **认证与会话**：JWT Access Token + Refresh Token（httpOnly Cookie + CSRF Double Submit）、会话 `sid` 逐请求校验与撤销（登出/踢会话/禁用/降权即时生效）、登录失败锁定策略。
- **多因素认证**：TOTP 两步验证（Otp.NET）与 Passkey/WebAuthn 无密码登录（Fido2）。
- **访问控制**：按 IP 分区的限流策略、IP 防火墙规则、角色与细粒度功能/资源权限、按用户物理根隔离。
- **安全加固**：安全响应头（CSP、`frame-ancestors`、COOP/CORP、生产环境 HSTS、Referrer-Policy 等）、路径穿越与 Zip Slip 防护、上传类型/大小校验、审计日志脱敏、管理员权限隔离。
- **审计日志**：操作追踪、时间/用户/类型筛选、CSV 导出与自动清理策略。
- **可观测性**：
  - 结构化日志：Serilog（Console / File / OpenTelemetry Sink）
  - 链路与指标：OpenTelemetry Traces/Metrics，支持 OTLP 导出与 Prometheus `/metrics`（管理员 JWT 或 `Observability__MetricsApiKey` 鉴权）
  - 健康检查：`/health`（聚合；管理员返回组件详情）、`/health/live`、`/health/ready`、`/health/startup`

### 界面与国际化

- **18 个功能页面**：仪表盘、文件管理、分享管理、媒体中心、AI 相册、AI 助手、存储管理、Docker、下载中心、备份恢复、健康检查、用户管理、审计日志、计划任务、安全中心、系统设置、回收站、权限拒绝；另提供登录、注册、离线页与公开分享页。
- **主题系统**：SpaceOS / Apple / Minimal 三套主题与明暗模式，基于 CSS Variables 切换。
- **国际化**：简体中文与英文（`zh-CN` / `en`），基于 next-intl。
- **组件与动效**：Radix UI / shadcn 可访问组件、响应式布局与 Framer Motion 动效。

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
| PalORM 7.8（源生成 + SQLite） | ORM 与仓储；启动时校验/补齐表结构 |
| SQLite | 嵌入式元数据存储（唯一数据库） |
| SignalR | 实时通信（通知、进度、日志终端） |
| Hangfire + Hangfire.Storage.SQLite | 定时/后台任务 |
| Serilog / OpenTelemetry / Prometheus | 日志、追踪与指标 |
| FluentValidation | 服务端输入验证 |
| Scalar + OpenAPI | 开发环境交互式 API 文档（`/scalar`） |
| Fido2 / Otp.NET / BCrypt.Net-Next | Passkey、TOTP、密码哈希 |
| SixLabors.ImageSharp 3.1.12 / MetadataExtractor | 图像处理、缩略图与 EXIF |
| Lucene.NET | 全文检索与 OCR 文本索引 |
| SimdPaddleOCR 3.0 / ONNX Runtime | 本地 OCR、人脸与 CLIP 推理 |
| MonoTorrent | BT/PT 下载 |
| Docker.DotNet / YamlDotNet | Docker 与 Compose 管理；按操作系统探测 Docker / WSL+wslc 运行时并支持从官方源安装 |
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
| Node.js 24 | 构建、测试与运行时（最低要求 22.12） |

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
| Node.js | 24（至少 22.12；CI 与 Docker 镜像使用 24） |
| Docker + Docker Compose | 可选；容器部署与 Docker 管理功能需要 |
| ffmpeg | 可选；视频封面与媒体处理，可在应用内一键安装（Windows / Linux） |

### 方式一：Docker Compose（推荐）

```bash
git clone https://github.com/yuebo119/zero-nas.git
cd zero-nas
cp .env.example .env
```

编辑 `.env`：

- `JWT_SECRET`（必填）：至少 32 字符的随机密钥，例如 `openssl rand -base64 48`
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
| API 文档 | http://localhost:5000/scalar | 仅 Development 启用（OpenAPI：`/openapi/v1.json`） |
| 健康检查 | http://localhost:5000/health | 管理员返回组件详情 |
| 指标端点 | http://localhost:5000/metrics | 需管理员 JWT 或配置的 API Key |

**Windows 快捷脚本**：`dev.bat`（`dotnet watch` + Next dev 热重载）、`start.bat` / `start.ps1`（构建并启动前后端）、`stop.bat`（停止占用 5000/3200 端口的服务）。

### 方式三：单文件 exe（Windows，可选）

前端生产构建为纯静态 HTML/CSS/JS 并由后端内嵌托管，最终只生成一个自包含可执行文件（运行时不需要 Node.js 或 .NET 运行时）：

```powershell
node scripts/build-single-exe.mjs win-x64
# 产物: dist/zero-nas-0.1.0-win-x64.exe 与 .sha256 校验文件
```

直接运行即可启动（无需预先配置环境变量）：

```powershell
.\dist\zero-nas-0.1.0-win-x64.exe
```

- 零配置启动：Production 等非 Testing 环境未配置 `Jwt:Secret` 时，首次启动会在数据目录自动生成并持久化随机 JWT 签名密钥（`{NEXUS_DATA_PATH}/jwt-secret.key`，Unix 上仅当前用户可读写），重启继续复用；数据目录不可写时退化为进程内临时密钥并告警（仍可启动）。未设置 `DefaultAdmin__Password` 时首次启动生成一次性管理员口令并输出到启动日志（Production）。
- 需要固定密钥或自定义初始口令时可显式覆盖：

```powershell
$env:JWT__SECRET = "<至少 32 字符的随机密钥>"
$env:DefaultAdmin__Password = "<至少 12 位的初始管理员口令>"
.\dist\zero-nas-0.1.0-win-x64.exe
```

- 默认监听 `http://localhost:5000`：页面、`/api/v1/*`、`/hubs/*`、`/health/*` 全部同源由该 exe 提供。
- 默认 `appsettings.json` 已内嵌，仍可通过同目录外部 `appsettings.json` 或环境变量覆盖（`ConnectionStrings__DefaultConnection`、`NEXUS_DATA_PATH`、`NEXUS_STORAGE_PATH`、`UpdateCheck__*` 等）；数据库、存储、日志与 AI 模型仍在外部数据目录。
- 旧无前缀地址（如 `/files`、`/s/{token}`）与根路径 `/` 会按 `Accept-Language` / `NEXT_LOCALE` Cookie 重定向到 `/zh-CN/...` 或 `/en/...`；分享页 `/s/{token}` 由后端映射到静态占位壳。
- 单文件对应单个平台/RID：Windows 为 `.exe`，Linux 可执行 `node scripts/build-single-exe.mjs linux-x64` 生成 ELF 单文件；Docker Compose 前后端分离部署保持不变。

### 默认管理员

- 用户名：`admin`
- 本地开发 / 测试环境（Development / Testing）：默认口令 `admin123`
- 生产环境（Production）：未配置 `DefaultAdmin__Password` 时，首次启动会生成一次性随机口令并输出到启动日志；也可通过环境变量 `DefaultAdmin__Password`（至少 12 字符，且不能是 `admin123`）指定。首次登录后请立即修改密码。

> **安全提示**：生产环境使用随机 JWT 签名密钥——可显式设置 `JWT__SECRET`，未配置时启动会自动在数据目录生成并持久化随机密钥（多实例部署须统一显式设置）；不要使用仓库内的开发默认值或示例占位值。对外提供服务时请通过 Nginx/Caddy 等反向代理启用 HTTPS，并不要将 5000/3200 端口直接暴露到公网。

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
| `UpdateCheck__Enabled` | `true` | 是否启用 GitHub 发布版本检查与升级包下载 |
| `UpdateCheck__Repository` | `yuebo119/zero-nas` | 检查的 GitHub 仓库（`owner/repo`） |
| `UpdateCheck__IncludePrereleases` | `false` | 是否将预发布版本纳入候选 |
| `UpdateCheck__CheckIntervalMinutes` | `360` | 后台自动检查间隔（分钟） |
| `UpdateCheck__GitHubToken` | 未设置 | 可选 GitHub Token（提高 API 限流额度，不写入日志） |
| `UpdateCheck__DownloadDirectory` | 未设置 | 升级包保存目录；默认 `{NEXUS_DATA_PATH}/updates` |
| `NEXUS_DEPLOYMENT_MODE` | 自动探测 | 覆盖部署模式探测（`docker` / `native`），用于生成升级步骤与脚本 |
| `Frontend__StaticPath` | 未设置 | 本地调试时将后端静态托管指向 `frontend/out`（单文件 exe 自动使用内嵌前端资源） |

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
├── docs/                           # 需求、设计、API、部署、发布、性能与实测文档
├── scripts/                        # 运维脚本（如 stop-services.ps1）
├── docker-compose.yml              # 后端 + 前端编排与数据卷
├── .env.example                    # Compose 环境变量模板
├── VERSION                         # 版本号单一事实源
├── start.bat / start.ps1 / dev.bat / stop.bat
├── test-all.bat / test-all.ps1     # 全量本地测试脚本
└── CHANGELOG.md / CONTRIBUTING.md / SECURITY.md
```

## 测试质量与发布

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
  - 后端 CI 与 Release 镜像构建均使用开源组件，无需额外许可文件或 Secret。
- **Release**（[`.github/workflows/release.yml`](./.github/workflows/release.yml)）：推送 `v*` tag 或手动补发后，复用 CI 验证 → 经 `production` 环境审批 → 构建并推送后端/前端镜像到 GHCR → 创建 GitHub Release。
- **镜像**：`ghcr.io/yuebo119/zero-nas-backend`、`ghcr.io/yuebo119/zero-nas-frontend`（版本标签与 `latest`）。
- **版本规则**：遵循 SemVer 2.0，版本号单一事实源为 [`VERSION`](./VERSION)（后端程序集版本自动同步）；完整检查与发布步骤见 [发布流程](./docs/release-process.md)。
- 变更记录见 [`CHANGELOG.md`](./CHANGELOG.md) 与 [`docs/releases/`](./docs/releases/)。

## 文档

| 文档 | 描述 |
|------|------|
| [01-需求文档](./docs/01-需求文档.md) | 功能与非功能需求 |
| [02-设计方案文档](./docs/02-设计方案文档.md) | 系统架构、数据库设计与 OS 文件操作方案 |
| [06-API 接口文档](./docs/06-API接口文档.md) | 跨端点约定；完整接口以运行时 OpenAPI/Scalar 为准 |
| [07-部署运维文档](./docs/07-部署运维文档.md) | Docker/原生部署、反向代理、HTTPS、监控与运维 |
| [08-错误码规范](./docs/08-错误码规范.md) | 错误码规则（注册表在 `ErrorCodes.cs`） |
| [09-日志规范](./docs/09-日志规范.md) | 日志级别、脱敏与告警阈值 |
| [10-开发规范](./docs/10-开发规范.md) | 分支、提交、审查与验证约定 |
| [12-性能优化与 AI 助手](./docs/12-性能优化与AI助手-2026-12-17.md) | 请求链路优化与 AI 助手引入 |
| [13-第二轮性能优化与 AI 助手 2.0](./docs/13-第二轮性能优化与AI助手2.0-2026-12-17.md) | 全文检索优化与流式多轮问答 |
| [14-ffmpeg 安装与 AI 功能实测](./docs/14-ffmpeg安装与AI功能实测-2026-12-17.md) | ffmpeg 一键安装与全功能运行期实测 |
| [ADR-0001](./docs/adr/0001-palorm-session-setup-sql-adaptation.md) | PalORM 池化会话 PRAGMA 适配决策 |
| [发布流程](./docs/release-process.md) | 版本规则、发布前检查与自动化发布步骤 |
| [发布说明](./docs/releases/) | 各版本更新说明（当前：[v0.1.0](./docs/releases/v0.1.0.md)） |
| [更新日志](./CHANGELOG.md) | 简版累积变更记录 |
| [贡献指南](./CONTRIBUTING.md) | Fork、开发、提交与 PR 流程 |
| [安全策略](./SECURITY.md) | 支持版本与漏洞私密报告方式 |
| [AGENTS.md](./AGENTS.md) | 智能体协作入口与验证命令 |

`docs/` 目录还包含任务分解、测试策略、性能基准、清理记录与评审归档，可按需查阅。

## 已知边界与路线图

当前版本（v0.1.0）的已知边界：

| 领域 | 当前边界 |
|------|----------|
| **版本状态** | 项目处于 `0.x`，公开 HTTP API、配置键与数据库结构仍可能调整；升级前请备份数据库与数据目录 |
| **WebDAV** | 已实现常用读写与目录操作，但不支持 `LOCK / UNLOCK / PROPPATCH`（返回 501），部分 macOS/Windows 原生挂载可能受限；认证仅支持 Basic，生产环境请通过 HTTPS 使用；启用两步验证的账号请改用其他访问方式 |
| **AI 语义搜索** | OpenAI CLIP 模型以英文语义为主，中文查询依赖场景标签兜底；OCR 与 CLIP 模型需分别下载到数据目录 |
| **AI 助手** | 需要配置可用的 OpenAI Chat Completions 兼容端点；知识召回基于 Lucene 词项匹配与 OCR 文本，未引入向量嵌入 |
| **ffmpeg** | 一键安装支持 Windows 与 Linux；macOS 请手动安装 ffmpeg 并通过 `NEXUS_FFMPEG_PATH` 指定 |
| **外部集成** | Docker/Compose、frpc、TMDB 刮削与真实 BT/HTTP 下载任务依赖外部引擎、配置或凭据，未配置时以状态/空态呈现；完整端到端验证需在对应环境中进行。容器管理页会按操作系统探测 Docker 与 Windows WSL/wslc（仅 wslc 时提示其不提供 Docker Engine API），管理员可从 Docker/WSL 官方源触发安装 |
| **硬链接快照** | 与源文件共享 inode，可防误删与改名覆盖，但不防源文件的原地改写 |
| **兼容性验证** | 主要面向 Windows 与 Linux；macOS 路径未在实机验证。E2E 测试当前不纳入 CI，需启动服务后手动运行 |
| **ImageSharp 版本** | 固定 3.1.12（4.x Release 构建需 `sixlabors.lic`，受许可阻断）；NuGet 漏洞库对 3.1.12 仍报告 6 条已知公告（4 High / 2 Moderate），解除许可阻断后应升级 4.1.x 修复 |

后续候选方向：

- WebDAV `LOCK / UNLOCK` 与原生挂载兼容性提升
- 多语言 CLIP（如 M-CLIP）改善中文语义搜索
- AI 助手向量召回与更多对话能力
- 文件版本历史、照片地图、Web Push 通知与匿名上传收集（File Request）
- 更完善的 macOS 与跨平台运行验证

## 贡献

欢迎通过 Issue 报告缺陷或提出建议，也欢迎通过 Pull Request 贡献代码：

1. Fork 本仓库并创建分支（`feat/xxx` 或 `fix/xxx`）
2. 遵循 [开发规范](./docs/10-开发规范.md) 与 [贡献指南](./CONTRIBUTING.md) 提交变更
3. 确保测试通过（后端 `dotnet test backend/src/Nexus.slnx`，前端 `cd frontend && npm run verify && npm test && npm run build`）
4. 创建 Pull Request；`main` 分支受保护，需通过 CI、CODEOWNERS 审查与至少 1 个批准，仅维护者可合并

安全漏洞请勿公开提交 Issue，按 [安全策略](./SECURITY.md) 私密报告。

## 许可证

本项目采用 [MIT](./LICENSE) 许可证。

第三方组件遵循各自许可证。

---

<p align="center">
  <sub>Made with ❤️ for personal cloud storage</sub>
</p>
