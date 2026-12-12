---
inclusion: always
---

# Nexus NAS 项目概览

个人云存储系统。三件与普通 NAS 不同的事：

1. 文件是磁盘上的真实文件，数据库只存元数据；删除进系统回收站，路径必须限制在用户根目录内。
2. AI 推理全部本地完成（ONNX Runtime），模型不可用时降级，不阻塞上传/浏览等主流程。
3. 三套主题（SpaceOS / Apple / Minimal）共享同一套组件，通过 CSS Variables 切换。

后端 `backend/`：ASP.NET Core Minimal API + PalORM + SQLite + Serilog + Hangfire + SignalR。
前端 `frontend/`：Next.js App Router + React + TypeScript + Tailwind + Zustand + TanStack Query。

版本号、目录清单、接口列表以项目文件和代码为准；不要从文档抄版本。验证命令与机械化规则见根目录 `AGENTS.md`。
