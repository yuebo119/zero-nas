# Nexus NAS - 现代化个人云存储系统

<p align="center">
  <img src="https://img.shields.io/badge/.NET-11-512BD4?style=flat-square&logo=dotnet" />
  <img src="https://img.shields.io/badge/Next.js-16-000000?style=flat-square&logo=next.js" />
  <img src="https://img.shields.io/badge/React-19-61DAFB?style=flat-square&logo=react" />
  <img src="https://img.shields.io/badge/SQLite-3-003B57?style=flat-square&logo=sqlite" />
  <img src="https://img.shields.io/badge/TypeScript-7-3178C6?style=flat-square&logo=typescript" />
  <img src="https://img.shields.io/badge/Tailwind_CSS-4-06B6D4?style=flat-square&logo=tailwindcss" />
</p>

<p align="center">
  <b>美观 · 智能 · 安全 · 可观测 · 跨平台</b>
</p>

<p align="center">
  <a href="https://github.com/yuebo119/zero-nas/actions/workflows/ci.yml"><img src="https://github.com/yuebo119/zero-nas/actions/workflows/ci.yml/badge.svg" alt="CI" /></a>
  <a href="https://github.com/yuebo119/zero-nas/releases"><img src="https://img.shields.io/github/v/release/yuebo119/zero-nas?include_prereleases&sort=semver" alt="Release" /></a>
  <a href="./LICENSE"><img src="https://img.shields.io/github/license/yuebo119/zero-nas" alt="License" /></a>
</p>

<p align="center">
  <a href="#-核心亮点">核心亮点</a> •
  <a href="#-功能全景">功能全景</a> •
  <a href="#-技术栈">技术栈</a> •
  <a href="#-快速开始">快速开始</a> •
  <a href="#-项目结构">项目结构</a> •
  <a href="#-测试">测试</a> •
  <a href="#-文档">文档</a>
</p>

---

## ✨ 核心亮点

### 基于操作系统的文件操作
不同于传统 NAS 的虚拟文件系统，Nexus 直接使用操作系统原生 API 管理文件：

- **物理文件优先** - 真实文件存储于磁盘，数据库仅保存元数据
- **系统原生操作** - Copy/Move/Delete 使用 Windows/Linux 原生 API
- **系统回收站集成** - 删除的文件进入系统回收站，可跨工具恢复
- **实时文件监听** - FileSystemWatcher 监听变化，自动同步数据库
- **符号链接支持** - 完整支持软链接/硬链接，节省存储空间
- **跨平台兼容** - Windows、Linux、macOS 统一操作体验

> **为什么选择 OS 原生操作？** 你的文件就是真实的文件，随时可以用资源管理器/Finder 直接访问，零成本迁移。

---

### AI 智能相册（本地推理，隐私优先）

所有 AI 处理在本地完成，照片永远不会离开设备：

| 功能 | 技术 | 效果 |
|------|------|------|
| 人脸识别聚类 | FaceNet/ArcFace + ONNX Runtime | 自动按人物分组 |
| 语义搜索 | CLIP 文本+图像编码器 | 输入英文描述找到对应照片（中文查询走标签兜底，openai CLIP 仅英文语义） |
| 场景分类 | CLIP zero-shot | 人物/风景/美食/宠物/文档等 10 类自动归类 |
| 智能标签 | CLIP zero-shot | 按场景分类结果自动生成中文标签 |

处理进度通过 SignalR 实时推送到前端。

---

### 三种主题一键切换

贴边隐藏式主题切换器，CSS Variables 毫秒级响应：

| 主题 | 风格 | 适用场景 |
|------|------|----------|
| **SpaceOS** | 流体渐变 + 玻璃拟态 + 发光动效 | 桌面环境，科技感 |
| **Apple** | macOS 风格 + 精致圆角 + 弹性动画 | 苹果生态用户 |
| **Minimal** | 纯白极简 + 无动画 + 清爽干净 | 专注工作，低干扰 |

---

### 全栈可观测性

OpenTelemetry 原生集成，生产环境开箱即用：

- **Traces** - OTLP 导出分布式追踪 + 慢请求自动标记
- **Metrics** - Prometheus 端点暴露运行时/HTTP/自定义指标
- **Logs** - Serilog 结构化日志 + OpenTelemetry Sink 关联 TraceId
- **Health** - `/health/live` + `/health/ready` + `/health/detail` 三级健康检查

---

## 🚀 功能全景

### 功能页面

| 模块 | 页面 | 主要功能 |
|------|------|----------|
| **仪表盘** | Dashboard | 系统状态总览、存储分布图表、最近活动 |
| **文件管理** | Files | 上传/下载/预览/移动/复制、拖拽操作、分块上传 |
| **媒体中心** | Media | 照片墙、视频库、按日期/目录浏览；无 ffmpeg 时提示并可一键从官方源下载安装（可选项目默认目录/系统用户目录）
| **AI 相册** | AI Album | 人脸识别、语义搜索、自动标签、SignalR 实时进度 |
| **AI 助手** | AI Assistant | 本地知识库问答（Lucene + OCR 检索引用，OpenAI 兼容 BYOM 模型，流式 SSE 回答与多轮上下文，管理员可配置端点与连接测试） |
| **下载中心** | Download | HTTP/HTTPS 下载任务管理、进度追踪 |
| **分享管理** | Shares | 链接分享、密码保护、有效期、访问统计 |
| **回收站** | Recycle Bin | 已删除文件恢复、永久删除、批量操作 |
| **Docker** | Docker | 容器管理、Compose 编排、实时日志终端 |
| **存储管理** | Storage | 磁盘状态、大文件扫描、重复文件检测、配额管理 |
| **备份恢复** | Backup | 备份计划、手动/自动备份、SignalR 进度推送 |
| **安全中心** | Security | 安全评分、防火墙规则、两步验证、会话管理 |
| **审计日志** | Audit | 操作追踪、时间/用户/类型筛选、CSV 导出、自动清理 |
| **计划任务** | Scheduler | Hangfire 任务管理、手动触发、状态监控 |
| **目录快照** | Snapshots | 硬链接快照、保留期、WORM 锁定（防误删/防改名覆盖） |
| **外网访问** | Remote Access | frpc 反向代理管理（无公网 IP 场景） |
| **BT 下载** | Torrents | 磁力/种子任务、暂停恢复、进度追踪 |
| **用户管理** | Users | 多用户、角色权限、配额分配 |
| **系统设置** | Settings | 站点配置、注册策略、存储路径、安全策略 |
| **健康监控** | Health | 组件健康状态、数据库/SignalR/存储检查 |
| **权限拒绝** | Access Denied | 无权限访问提示 |

### 后端能力

- **认证授权** - JWT + RefreshToken 双令牌、角色权限（Admin/User）
- **输入验证** - FluentValidation 双重校验（客户端 + 服务端）
- **实时通信** - SignalR Hub（文件变更、AI 进度、备份状态、终端日志）
- **后台任务** - Hangfire 定时任务（审计清理、AI 处理、配额计算、Token 清理等）
- **文件操作** - 分块上传、断点续传、缩略图生成、EXIF 提取
- **WebDAV** - /webdav 文件协议端点（PROPFIND/PUT/MKCOL/COPY/MOVE，Basic 认证）
- **Passkey** - FIDO2/WebAuthn 无密码登录（注册/断言两阶段）
- **全文检索** - Lucene.NET 索引文件名与文本内容（中英文分词）
- **AI 知识库问答** - 用户文件（正文/OCR 文字）检索 + OpenAI Chat Completions 兼容模型生成带引用回答（流式 SSE、多轮上下文，支持本地 Ollama/llama.cpp/vLLM）
- **ffmpeg 一键安装** - 视频封面依赖检测；缺失时管理员可选安装目录，后台从官方推荐构建源下载最新版并自动校验配置（默认 `{NEXUS_DATA_PATH}/tools/ffmpeg`）
- **影视刮削** - TMDB 元数据（海报/简介/评分），批量补刮
- **外网访问** - frpc 配置生成与进程托管
- **性能优化** - OutputCache、内存缓存、数据库索引、动态导入
- **安全加固** - HSTS、COOP、CORP、CORS 严格策略、速率限制

---

## 🛠️ 技术栈

### 后端

版本以 `backend/src/*/*.csproj` 为准，下表只列技术选型。

| 技术 | 用途 |
|------|------|
| **.NET** | 运行时 |
| **ASP.NET Core Minimal API** | Web API 框架 |
| **PalORM** | ORM（源码生成 + 运行时补列建表） |
| **SignalR** | 实时双向通信 |
| **Hangfire** | 定时/后台任务调度 |
| **SQLite** | 嵌入式数据库（唯一数据存储；PostgreSQL 适配已决策放弃，见批次说明） |
| **Serilog** | 结构化日志 |
| **OpenTelemetry** | 分布式追踪 + Metrics |
| **Scalar** | 交互式 API 文档 |
| **FluentValidation** | 输入验证 |
| **Docker.DotNet** | Docker 引擎 API |
| **ONNX Runtime** | AI 模型推理 |
| **ImageSharp** | 图像处理/缩略图（Split License：本项目 MIT 开源按 Apache 2.0 授权；Release 构建需 sixlabors.lic，见部署文档） |

### 前端

版本以 `frontend/package.json` 为准，下表只列技术选型。

| 技术 | 用途 |
|------|------|
| **Next.js** | React 全栈框架（App Router + Turbopack） |
| **React** | UI 库 |
| **TypeScript** | 类型安全 |
| **Tailwind CSS** | 原子化样式 |
| **shadcn/ui + Radix** | 无障碍组件库 |
| **Zustand** | 轻量状态管理 |
| **TanStack Query** | 服务端状态管理/缓存 |
| **Framer Motion** | 动画引擎 |
| **Recharts** | 图表可视化 |
| **next-intl** | 国际化 (i18n) |
| **SignalR Client** | 实时通信客户端 |
| **xterm.js** | Web 终端（Docker 日志） |
| **Playwright** | E2E 测试 |
| **Jest** | 单元测试 |

### AI / ML

| 技术 | 用途 |
|------|------|
| ONNX Runtime | 跨平台模型推理引擎 |
| FaceNet | 人脸特征提取 + 聚类 |
| CLIP | 图像-文本语义搜索 |
| MathNet.Numerics | 向量相似度计算 |

---

## 🚀 快速开始

### 环境要求

- [.NET 11 SDK](https://dotnet.microsoft.com/download)
- [Node.js 20+](https://nodejs.org/)
- [Docker](https://www.docker.com/)（可选，用于 Docker 管理功能）

### 1. 克隆项目

```bash
git clone https://github.com/yuebo119/zero-nas.git
cd zero-nas
```

### 2. 一键启动（推荐）

**Windows：**
```bash
start.bat          # 生产模式
dev.bat            # 开发模式（热重载）
```

**PowerShell：**
```powershell
.\start.ps1
```

脚本会自动检查环境、安装依赖、启动前后端服务。

### 3. 手动启动

```bash
# 后端
cd backend/src/Nexus.API
dotnet restore && dotnet run

# 前端（另一个终端）
cd frontend
npm install && npm run dev
```

### 4. Docker Compose

```bash
cp .env.example .env    # 复制并编辑环境变量
docker-compose up -d
```

### 5. 停止服务

```bash
stop.bat                # Windows 一键停止
# 或 docker-compose down
```

### 服务地址

| 服务 | 地址 | 说明 |
|------|------|------|
| 前端应用 | http://localhost:3200 | Next.js（dev 模式） |
| 后端 API | http://localhost:5000 | .NET Minimal API |
| API 文档 | http://localhost:5000/scalar | Scalar 交互式文档 |
| Prometheus | http://localhost:5000/metrics | 指标端点 |
| 健康检查 | http://localhost:5000/health/detail | 详细健康状态 |

> 默认管理员用户名：`admin`。本地开发（Development/Testing）默认口令为 `admin123`；生产（Production）未配置 `DefaultAdmin:Password` 时首次启动会生成一次性随机口令并输出到启动日志，请及时登录修改。

---

## 🏗️ 项目结构

```
zero-nas/
├── backend/                        # .NET 11 后端
│   ├── src/
│   │   ├── Nexus.API/              # API 入口层（端点、中间件、Hub）
│   │   ├── Nexus.Core/             # 核心层（实体、接口、DTO、验证器）
│   │   ├── Nexus.Infrastructure/   # 基础设施（仓储、服务、AI 推理）
│   │   └── Nexus.Shared/          # 共享工具库
│   └── tests/
│       ├── Nexus.Tests.Unit/       # 单元测试
│       ├── Nexus.Tests/            # 补充测试（中间件/Job/服务）
│       └── Nexus.Tests.Integration/ # 集成测试
│
├── frontend/                       # Next.js 16 前端
│   ├── src/
│   │   ├── app/[locale]/           # App Router（i18n 路由）
│   │   │   ├── (auth)/             #   认证页面（登录/注册）
│   │   │   └── (dashboard)/        #   17 个功能页面
│   │   ├── components/             # 18 个组件模块
│   │   ├── hooks/                  # 35 个自定义 Hooks
│   │   ├── stores/                 # Zustand 状态管理
│   │   ├── lib/                    # 工具函数与 API 客户端
│   │   ├── types/                  # TypeScript 类型定义
│   │   └── i18n/                   # 国际化配置
│   └── public/
│
├── .github/                        # GitHub Actions 工作流、Issue/PR 模板与 CODEOWNERS
├── docs/                           # 项目文档
├── scripts/                        # 工具脚本
├── docker-compose.yml              # Docker 编排
├── .env.example                    # 环境变量模板
├── start.bat / start.ps1           # 一键启动脚本
├── dev.bat                         # 开发模式启动
├── stop.bat                        # 一键停止
└── test-all.bat / test-all.ps1     # 全量测试脚本
```

---

## 🧪 测试

### 当前测试状态

用例数量随改动变化，不在此写死；以 `test-all` 输出为准。

| 层级 | 框架 | 状态 |
|------|------|------|
| **单元测试** | xUnit + FluentAssertions | 通过 |
| **集成测试** | WebApplicationFactory | 通过 |
| **E2E 测试** | Playwright | 框架已就绪，需启动服务后手动运行 |
| **前端测试** | Jest + Testing Library | 通过 |

### 运行测试

```bash
# 全量测试（一键）
test-all.bat          # Windows
.\test-all.ps1        # PowerShell

# 后端单元测试
cd backend/tests/Nexus.Tests.Unit
dotnet test

# 后端集成测试
cd backend/tests/Nexus.Tests.Integration
dotnet test

# 前端测试
cd frontend
npm test

# E2E 测试
cd frontend
npm run test:e2e
```

### 测试覆盖范围

- **后端单元测试** - 服务层、仓储层、验证器、DTO 映射、工具类
- **后端集成测试** - Auth、Files、Share、Users、Health、Media、Download、Settings、Search 端点
- **集成测试特性** - 独立 SQLite 测试数据库、测试环境速率限制禁用、Serilog 静默模式

---

## 📚 文档

项目文档位于 `docs/` 目录：

| 文档 | 描述 |
|------|------|
| [01-需求文档](./docs/01-需求文档.md) | 功能需求与非功能需求 |
| [02-设计方案文档](./docs/02-设计方案文档.md) | 系统架构、数据库设计、OS 文件操作方案 |
| [03-任务分解文档](./docs/03-任务分解文档.md) | 详细任务分解与排期 |
| [04-测试策略文档](./docs/04-测试策略文档.md) | 多层级测试策略 |
| [05-项目完善建议清单](./docs/05-项目完善建议清单.md) | 项目审视与改进建议 |
| [06-API 接口文档](./docs/06-API接口文档.md) | 跨端点约定；接口清单以运行时 OpenAPI/Scalar 为准 |
| [07-部署运维文档](./docs/07-部署运维文档.md) | Docker 部署、监控、运维 |
| [08-错误码规范](./docs/08-错误码规范.md) | 错误码规则；注册表在 `ErrorCodes.cs` |
| [09-日志规范](./docs/09-日志规范.md) | 日志级别、脱敏与告警阈值 |
| [10-开发规范](./docs/10-开发规范.md) | 分支、提交、审查与验证 |
| [AGENTS.md](./AGENTS.md) | 智能体常驻指令与验证入口 |
| [迁移方案](./docs/plans/net11-palorm-migration-plan.md) | .NET 11 升级与 PalORM 替换执行方案（含三态性能基准设计） |
| [性能基准基线](./docs/performance/benchmark-baseline-net10-sqlsugar.md) | R1 基线（net10 + SqlSugar）微基准与负载测试报告 |
| [功能完善批次说明](./docs/11-功能完善批次-2026-10-18.md) | 2026-10-18 对标主流 NAS 的 13 项功能与已知边界 |
| [性能优化与 AI 助手](./docs/12-性能优化与AI助手-2026-12-17.md) | 2026-12-17 请求链路/缩略图性能优化、功能取舍与 Ask AI 知识库问答 |
| [第二轮性能优化与 AI 助手 2.0](./docs/13-第二轮性能优化与AI助手2.0-2026-12-17.md) | 2026-12-17 全文检索缓存/批量索引、搜索链路优化、视频封面占位与流式多轮 AI 问答 |
| [ffmpeg 安装与 AI 功能实测](./docs/14-ffmpeg安装与AI功能实测-2026-12-17.md) | 2026-12-17 ffmpeg 一键安装、全部 AI 功能实测（CLIP/人脸/OCR/流式问答）与全功能运行期检查 |
| [发布流程](./docs/release-process.md) | 版本规则、发布前检查与自动化发布步骤 |
| [发布说明](./docs/releases/) | 各版本面向用户的更新说明 |
| [贡献指南](./CONTRIBUTING.md) | Fork、开发、提交与 PR 流程 |
| [安全策略](./SECURITY.md) | 支持的版本与漏洞私密报告方式 |

---

## 🤝 贡献指南

1. Fork 项目并创建功能分支 (`git checkout -b feat/amazing-feature`)
2. 提交更改 (`git commit -m 'feat: 添加某功能'`)，确保测试通过
3. 推送到分支 (`git push origin feat/amazing-feature`)
4. 创建 Pull Request，等待 CI 通过并接受维护者审查（`main` 仅维护者可合并）

请阅读 [贡献指南](./CONTRIBUTING.md) 与 [开发规范](./docs/10-开发规范.md) 了解完整流程。

---

## 📄 许可证

本项目采用 [MIT](LICENSE) 许可证

---

<p align="center">
  Made with ❤️ for personal cloud storage
</p>
