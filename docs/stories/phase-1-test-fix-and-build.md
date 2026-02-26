# Phase 1: 测试修复与构建完善

## 概述

全面修复项目中所有构建错误和失败的测试用例，确保后端集成测试可编译、前端 5 个失败测试文件全部通过，
达到 **零编译错误 + 零失败测试** 的基线质量。

**复杂度评估：** `simple`（纯修复，无新功能引入）

## 用户画像

| 角色 | 目标 | 痛点 | 频率 | 技术水平 |
|------|------|------|------|----------|
| 开发者 | 确保 CI 绿灯、安全合并代码 | 编译错误阻断集成测试、测试失败无法定位是代码还是测试问题 | 每日 | 高 |
| 运维工程师 | 可信赖的构建产物 | 测试不全覆盖导致生产问题 | 每周 | 中 |

## 用户旅程地图

| 步骤 | 操作 | 页面/命令 | 入口 | 出口 | 风险点 |
|------|------|-----------|------|------|--------|
| 1 | 拉取代码 | git pull | 终端 | 本地仓库 | 无 |
| 2 | 后端构建 | dotnet build | 终端 | 编译结果 | 集成测试 AppDbContext 找不到 |
| 3 | 后端测试 | dotnet test | 终端 | 测试报告 | 集成测试无法运行 |
| 4 | 前端测试 | npm test | 终端 | 测试报告 | 5 个测试文件 28 个用例失败 |
| 5 | CI 流水线 | push→CI | Git | 构建状态 | 红灯阻断合并 |

## 用户故事

### Story 1.1: 后端集成测试编译修复

**作为**开发者，**我想要**集成测试项目能正常编译，**以便**可以运行完整的测试套件

**复杂度：** simple | **优先级：** Must

**根因分析：**
- `RepositoryTestBase.cs` 引用 `AppDbContext`（EF Core 模式），但项目实际使用 SqlSugar ORM
- 需要将集成测试基类改为基于 SqlSugar 的实现

**验收标准：**
- **Given** 执行 `dotnet build` **When** 在 backend/src 目录 **Then** 所有项目（含测试项目）零错误编译
- **Given** 集成测试基类 **When** 使用 SqlSugar 替代 EF Core **Then** 可正常创建内存数据库和测试数据
- **Given** 现有集成测试用例 **When** 执行 `dotnet test` **Then** 全部通过

**边界条件：**
- SQLite 内存数据库需保持连接打开直到测试结束
- SqlSugar 的 InitKeyType 需与主项目一致（Attribute 模式）

**负面场景：**
- 不应该：移除集成测试项目 → 预期：修复而非删除
- 不应该：引入 EF Core 到主项目 → 预期：测试适配主项目 ORM

### Story 1.2: 前端 useAuth 测试修复

**作为**开发者，**我想要** useAuth Hook 测试全部通过，**以便**确认认证逻辑正确

**复杂度：** simple | **优先级：** Must

**根因分析：**
- Token 刷新测试期望 POST body 包含 `{ refreshToken: "..." }`
- 实际代码已迁移到 Cookie 模式，发送空 body `{}`
- 测试断言未同步更新

**验收标准：**
- **Given** useAuth 的 refreshToken 方法 **When** 执行 Token 刷新 **Then** POST `/auth/refresh` 发送空 body（Cookie 模式）
- **Given** 所有 useAuth 测试 **When** 运行 jest **Then** 13/13 通过

### Story 1.3: 前端 useHealth 测试修复

**作为**开发者，**我想要** useHealth Hook 测试全部通过，**以便**确认健康检查逻辑正确

**复杂度：** simple | **优先级：** Must

**根因分析：**
- 测试断言 `mockApi.get('/health')` 被相对路径调用
- 实际 hook 使用绝对 URL `http://localhost:5000/health`（非 api 实例调用）
- 测试 mock 未匹配实际调用方式

**验收标准：**
- **Given** useHealth 的 API 路径断言 **When** 匹配实际调用方式 **Then** 测试通过
- **Given** 所有 useHealth 测试 **When** 运行 jest **Then** 全部通过

### Story 1.4: 前端 SessionManager 测试修复

**作为**开发者，**我想要** SessionManager 组件测试全部通过，**以便**确认会话管理 UI 正确

**复杂度：** simple | **优先级：** Must

**根因分析：**
- 测试渲染 SessionManager 时缺少 `QueryClientProvider` 包装
- 组件内部的 `useActiveSessions()` 调用 `useQuery`，需要 QueryClient 上下文

**验收标准：**
- **Given** SessionManager 测试 wrapper **When** 包含 QueryClientProvider **Then** 10/10 测试通过

### Story 1.5: 前端 UserPreferencesPanel 测试修复

**作为**开发者，**我想要** UserPreferencesPanel 组件测试全部通过，**以便**确认用户偏好设置 UI 正确

**复杂度：** simple | **优先级：** Must

**根因分析：**
- 组件使用 `useRouter()` 来自 `next-intl`，需要 `NextIntlClientProvider` 上下文
- 测试未 mock `@/i18n/navigation` 或未提供 next-intl provider

**验收标准：**
- **Given** UserPreferencesPanel 测试 **When** 正确 mock next-intl 路由 **Then** 16/16 测试通过

### Story 1.6: 前端 HealthPage 空测试文件修复

**作为**开发者，**我想要** HealthPage 测试文件包含有效测试，**以便**不会因空套件而报错

**复杂度：** simple | **优先级：** Must

**根因分析：**
- `HealthPage.test.tsx` 只有 setup 代码（mock + helper），没有任何 `describe/it` 测试块
- Jest 报错 "Your test suite must contain at least one test"
- 功能测试已在 `useHealthPage.test.tsx` 中覆盖（12/12 通过）

**验收标准：**
- **Given** HealthPage.test.tsx **When** 运行 jest **Then** 不报空套件错误
- **方案选择：** 添加有意义的测试用例 或 移除空文件避免混淆

## API 契约草案

本 Phase 无新 API，均为测试层修复。

## 成功指标

| 指标 | 目标 |
|------|------|
| 后端编译 | 0 错误（含测试项目） |
| 后端单元测试 | 1816/1816 通过 |
| 后端集成测试 | 全部通过（当前无法运行） |
| 前端测试 | 2370/2370 通过（当前 2342/2370） |
| CI 状态 | 全绿 |

## 排列优先级

- **Must:** Story 1.1~1.6（全部为阻断性问题）
- **Should:** 无
- **Could:** 无
