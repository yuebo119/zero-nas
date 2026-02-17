---
description: 全局强制规则，所有项目必须遵守
version: 1.0.0
---

# 全局强制规则

以下规则在所有项目、所有对话中必须强制执行，不可跳过。

## 1. 使用中文

- 所有交流、注释、文档、提交信息均使用中文。

## 2. 使用最新版技术栈

- **前端**：使用 npm 中最新版的包或库
- **后端（.NET）**：使用 NuGet 中最新版的库
- **其他语言/平台**：同样使用对应包管理器中最新版的库
- 创建新项目时，依赖版本必须是当前最新稳定版
- 升级现有项目时，优先升级到最新稳定版

### 默认技术栈（无特殊要求时使用）

基于 IZone / Z-Zone 实战项目总结，新项目默认采用以下技术栈（始终使用最新稳定版）：

#### 前端

| 分类 | 技术 | 说明 |
|------|------|------|
| **框架** | Next.js (App Router) | React 全栈框架，SSR/SSG/ISR |
| **语言** | TypeScript | 强类型，与后端 DTO 对齐 |
| **UI 库** | React | 函数式组件 + Hooks |
| **样式** | Tailwind CSS v4 | 原子化 CSS，支持暗色模式 |
| **状态管理** | Zustand | 轻量全局状态 |
| **数据请求** | TanStack Query (React Query) | 缓存 + 乐观更新 + 自动重试 |
| **图标** | Lucide React | 统一图标库 |
| **工具** | clsx | 条件类名拼接 |
| **单元测试** | Vitest + Testing Library | 组件 + Hook 测试 |
| **E2E 测试** | Playwright | 端到端自动化测试 |
| **代码规范** | ESLint | 代码质量检查 |

#### 后端

| 分类 | 技术 | 说明 |
|------|------|------|
| **框架** | ASP.NET Core (Minimal API) | 轻量高性能，每模块一个 Endpoints 文件 |
| **语言** | C# / .NET (最新 LTS) | 强类型 |
| **ORM** | SqlSugarCore | 链式查询，支持多数据库 |
| **认证** | JWT Bearer + Refresh Token | 无状态认证，支持 Token 刷新与撤销 |
| **密码** | BCrypt.Net-Next | 密码哈希 |
| **日志** | Serilog | 结构化日志 |
| **API 文档** | Scalar + OpenAPI | 交互式 API 文档 |
| **单元测试** | xUnit + Moq | 单元 + 集成测试 |
| **集成测试** | WebApplicationFactory | ASP.NET Core 内存测试服务器 |
| **覆盖率** | Coverlet | 代码覆盖率收集 |

#### 项目结构

| 层 | 目录 | 说明 |
|----|------|------|
| **前端** | `web/` | Next.js 项目 |
| **后端** | `server/{项目名}.Api/` | Minimal API 项目 |
| **测试** | `server/{项目名}.Tests/` | 后端测试项目 |
| **E2E** | `tests/e2e/` | Playwright 测试 |
| **文档** | `docs/` | stories / adr / reviews / prototypes |

#### 开发规范

- **后端**：Minimal API，cursor-based 分页，DTO 与实体分离
- **前端**：函数式组件，页面文件不超过 300 行，暗色模式全覆盖
- **API 风格**：RESTful，统一错误响应格式
- **数据库**：SQLite（开发）/ PostgreSQL（生产）

## 3. 给出最优建议和最优方案

- 每次回答都必须给出最优建议、最优方案
- 优先考虑性能、可维护性、安全性和最佳实践
- 如果存在多种方案，直接推荐最优解，并简要说明理由
