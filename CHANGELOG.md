# 更新日志

格式参考 [Keep a Changelog](https://keepachangelog.com/zh-CN/)，版本号遵循 [SemVer 2.0](https://semver.org/lang/zh-CN/)。本文件记录简版累积变化；每个版本的面向用户说明见 [docs/releases/](./docs/releases/)。

## 未发布

暂无。

## v0.1.0（2026-12-18）

首个公开版本：基于 .NET 11 与 Next.js 16 的现代化个人云存储系统（Nexus NAS）。

### 新功能

- 文件管理：OS 原生文件操作、分块上传、回收站、预览、缩略图与文件监听同步。
- 媒体中心与 AI 相册：本地 ONNX 推理（人脸识别聚类、CLIP 语义搜索/场景标签、OCR）、ffmpeg 一键安装。
- AI 助手：本地知识库检索 + OpenAI Chat Completions 兼容模型（流式 SSE、多轮上下文）。
- 全文检索：Lucene.NET 文件名/正文/OCR 内容索引与中英文检索。
- 分享链接、WebDAV、Passkey/WebAuthn、两步验证、防火墙与会话管理。
- Docker 容器/Compose 管理与日志终端、容器运行时跨平台探测（Docker 与 Windows WSL/wslc，附官方源一键安装）、HTTP/HTTPS 下载、BT 下载、备份恢复、目录快照、外网访问（frpc）。
- 系统更新：自动检查 GitHub Releases 新版本并按 SemVer 比对（后台定时 + 手动检查，可切换预发布）；页头角标与设置页展示发布说明，管理员可下载升级包（SHA-256 校验）并获取按 Docker/原生部署生成的完整升级步骤与升级脚本。
- 单文件部署：支持前端静态导出（HTML/CSS/JS）内嵌进后端自包含单文件 exe，一个可执行文件同时提供页面与 API，无需 Node.js 或 .NET 运行时；`npm run build:static` 产出静态前端，`node scripts/build-single-exe.mjs win-x64` 生成 `dist/zero-nas-{version}-win-x64.exe`（约 194MB）与 `.sha256`，Release 自动附加该资产；Docker Compose 前后端分离部署保持不变。
- 多用户/角色权限/配额、审计日志、计划任务、系统设置与可观测性（Serilog / OpenTelemetry / Prometheus / 健康检查）。
- 三套主题（SpaceOS / Apple / Minimal）与中英文国际化。

### 优化

- 后端图像处理库保持 SixLabors.ImageSharp 3.1.12：4.x 起 Release 构建需要 `sixlabors.lic` 许可文件，受许可阻断固定 3.1.12，无需许可即可执行 Release / Docker 构建。

### 问题修复

- 修复生产模式未配置 JWT 密钥导致启动失败的问题：所有非 Testing 环境缺少 `Jwt:Secret` 时自动在数据目录生成并持久化随机签名密钥（`jwt-secret.key`，重启复用；数据目录不可写时退化为临时密钥并告警），服务照常启动供 Web 页面使用；显式 `JWT__SECRET` / 配置始终优先，多实例部署建议统一设置。
- 跨平台统一文件名校验与路径检查：Windows 保留字符（`< > : " | ? *` 等）在各平台一致拒绝/清理，Linux 拒绝 `.`/`..` 文件名，BT 种子路径校验在 Linux 同样拦截 Windows 风格越界路径。
- 修复并发刷新令牌时新签发 Token 可能逃过家族撤销的问题：同一令牌家族的刷新在进程内串行轮换。

完整说明见 [docs/releases/v0.1.0.md](./docs/releases/v0.1.0.md)。
