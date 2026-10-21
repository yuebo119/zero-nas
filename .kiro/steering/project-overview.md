---
inclusion: always
---

# Nexus NAS 项目概览

## 项目定位

Nexus NAS 是一个现代化个人云存储系统，核心差异化特性：

1. **基于操作系统的文件操作** - 直接使用 OS 原生 API，文件存于真实磁盘，支持系统回收站
2. **三种主题一键切换** - SpaceOS（流体渐变）/ Apple（macOS风格）/ Minimal（极简）
3. **AI 智能相册** - 本地 ONNX 模型，人脸识别、语义搜索、自动标签
4. **PWA 离线可用** - 桌面安装、后台同步、推送通知

## 技术栈速查

### 后端 (.NET 11)
- **API**: ASP.NET Core Minimal API
- **ORM**: PalORM 6.5（SQLite 方言 + SourceGenerator 映射）
- **数据库**: SQLite
- **实时通信**: SignalR
- **后台任务**: Hangfire
- **日志**: Serilog
- **API文档**: Scalar

### 前端 (Next.js 16)
- **框架**: React 19 + TypeScript 6
- **组件库**: shadcn/ui
- **样式**: Tailwind CSS 4
- **状态管理**: Zustand 5
- **数据获取**: TanStack Query 5
- **动画**: Framer Motion 14
- **图表**: Recharts 3
- **国际化**: next-intl 4

### AI/ML
- **推理引擎**: ONNX Runtime
- **人脸识别**: FaceNet / YOLO
- **图像搜索**: CLIP

## 项目结构

```
nexus-nas/
├── backend/src/
│   ├── Nexus.API/          # Minimal API 入口
│   ├── Nexus.Core/         # 核心业务逻辑
│   ├── Nexus.Infrastructure/ # 基础设施（数据访问、存储、AI）
│   └── Nexus.Shared/       # 共享类型和工具
├── frontend/src/
│   ├── app/                # Next.js App Router
│   ├── components/         # React 组件
│   ├── hooks/              # 自定义 Hooks
│   ├── stores/             # Zustand 状态
│   └── types/              # TypeScript 类型
├── docs/                   # 项目文档
└── prototypes/             # HTML 原型
```

## 关键文档索引

| 文档 | 用途 |
|------|------|
| `docs/01-需求文档.md` | 功能需求和非功能需求 |
| `docs/02-设计方案文档.md` | 系统架构、数据库、OS文件操作设计 |
| `docs/06-API接口文档.md` | OpenAPI 3.0 完整接口定义 |
| `docs/08-错误码规范.md` | 前后端统一错误码 |
| `docs/09-日志规范.md` | 结构化日志格式 |
| `docs/10-开发规范.md` | Git工作流、代码规范 |
