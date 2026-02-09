# 设计文档：Docker Compose 支持

## 概述

本设计文档描述为 Nexus NAS 添加完整 Docker Compose 支持的技术方案。功能基于现有的 Docker 管理基础设施（`DockerService`、`DockerEndpoints`、SignalR Hub）进行扩展，新增 Compose 项目的全生命周期管理能力。

核心设计决策：
- **后端执行方式**：通过调用 `docker compose` CLI 命令执行 Compose 操作（而非 Docker.DotNet SDK，因为 SDK 不直接支持 Compose）
- **文件存储**：Compose 文件内容和环境变量存储在 SQLite 数据库中，部署时写入临时目录执行
- **实时通信**：复用 SignalR 模式，新增 `ComposeHub` 推送部署进度和实时日志
- **版本管理**：每次部署前自动保存当前版本，支持回滚到历史版本

## 架构

### 整体架构

```mermaid
graph TB
    subgraph 前端 ["前端 (Next.js 15)"]
        CP[Compose 页面]
        CL[Compose 项目列表]
        CD[Compose 项目详情]
        CE[Compose 编辑器]
        TL[模板库]
        LV[实时日志查看器]
        EV[环境变量编辑器]
    end

    subgraph API ["后端 API (ASP.NET Core)"]
        EP[ComposeEndpoints]
        HB[ComposeHub - SignalR]
    end

    subgraph Core ["核心层 (Nexus.Core)"]
        ICS[IComposeService]
        ITS[ITemplateService]
    end

    subgraph Infra ["基础设施层 (Nexus.Infrastructure)"]
        CS[ComposeService]
        TS[TemplateService]
        CV[ComposeFileValidator]
        EM[EnvironmentManager]
        CE2[ComposeExecutor - CLI 封装]
    end

    subgraph DB ["数据库 (SQLite)"]
        PT[ComposeProjects 表]
        PV[ComposeVersions 表]
        PE[ComposeEnvironments 表]
        TT[ComposeTemplates 表]
    end

    CP --> EP
    CP --> HB
    EP --> ICS
    EP --> ITS
    ICS --> CS
    ITS --> TS
    CS --> CV
    CS --> EM
    CS --> CE2
    CE2 -->|docker compose CLI| Docker
    CS --> PT
    CS --> PV
    CS --> PE
    TS --> TT
    HB -->|实时日志/进度| LV
```

### API 路由设计

```
/api/v1/docker/compose
├── /projects                          GET    获取所有 Compose 项目列表
├── /projects                          POST   创建 Compose 项目
├── /projects/{id}                     GET    获取项目详情（含服务状态）
├── /projects/{id}                     PUT    更新项目（Compose 文件内容）
├── /projects/{id}                     DELETE 删除项目
├── /projects/{id}/deploy              POST   部署项目（up -d）
├── /projects/{id}/stop                POST   停止项目（down）
├── /projects/{id}/restart             POST   重启项目
├── /projects/{id}/services            GET    获取项目服务列表及状态
├── /projects/{id}/services/{name}/logs GET   获取服务日志
├── /projects/{id}/services/{name}/scale POST 扩缩容服务
├── /projects/{id}/validate            POST   验证 Compose 文件
├── /projects/{id}/env                 GET    获取环境变量
├── /projects/{id}/env                 PUT    更新环境变量
├── /projects/{id}/env/import          POST   导入 .env 文件
├── /projects/{id}/env/export          GET    导出 .env 文件
├── /projects/{id}/versions            GET    获取版本历史
├── /projects/{id}/versions/{versionId}/rollback POST 回滚到指定版本
├── /templates                         GET    获取模板列表
└── /templates/{id}/deploy             POST   从模板部署
```

### SignalR Hub

```
/hubs/compose
├── SubscribeToProject(projectId)      订阅项目事件
├── UnsubscribeFromProject(projectId)  取消订阅
├── SubscribeToServiceLogs(projectId, serviceName)  订阅服务日志流
├── UnsubscribeFromServiceLogs(projectId, serviceName) 取消订阅日志流
│
├── → OnDeployProgress(progress)       部署进度推送
├── → OnDeployCompleted(result)        部署完成推送
├── → OnDeployFailed(error)            部署失败推送
├── → OnServiceLog(logEntry)           服务日志推送
└── → OnServiceStatusChanged(status)   服务状态变更推送
```

## 组件与接口

### 后端接口

```csharp
// Nexus.Core/Interfaces/IComposeService.cs
public interface IComposeService
{
    // 项目 CRUD
    Task<IReadOnlyList<ComposeProjectDto>> GetProjectsAsync();
    Task<ComposeProjectDetailDto?> GetProjectAsync(string projectId);
    Task<ComposeProjectDto> CreateProjectAsync(CreateComposeProjectRequest request);
    Task<ComposeProjectDto> UpdateProjectAsync(string projectId, UpdateComposeProjectRequest request);
    Task<DockerOperationResult> DeleteProjectAsync(string projectId);

    // 生命周期管理
    Task<DockerOperationResult> DeployProjectAsync(string projectId, CancellationToken cancellationToken = default);
    Task<DockerOperationResult> StopProjectAsync(string projectId);
    Task<DockerOperationResult> RestartProjectAsync(string projectId, CancellationToken cancellationToken = default);

    // 服务管理
    Task<IReadOnlyList<ComposeServiceDto>> GetServicesAsync(string projectId);
    Task<ComposeServiceLogsDto> GetServiceLogsAsync(string projectId, string serviceName, int tail = 100);
    Task<DockerOperationResult> ScaleServiceAsync(string projectId, string serviceName, int replicas);

    // 验证
    Task<ComposeValidationResult> ValidateAsync(string composeContent);

    // 环境变量
    Task<IReadOnlyList<ComposeEnvVarDto>> GetEnvironmentAsync(string projectId);
    Task UpdateEnvironmentAsync(string projectId, IReadOnlyList<ComposeEnvVarDto> variables);
    Task ImportEnvironmentAsync(string projectId, string envFileContent);
    Task<string> ExportEnvironmentAsync(string projectId);

    // 版本管理
    Task<IReadOnlyList<ComposeVersionDto>> GetVersionsAsync(string projectId);
    Task<DockerOperationResult> RollbackAsync(string projectId, string versionId);
}

// Nexus.Core/Interfaces/ITemplateService.cs
public interface ITemplateService
{
    Task<IReadOnlyList<ComposeTemplateDto>> GetTemplatesAsync();
    Task<ComposeProjectDto> DeployFromTemplateAsync(string templateId, DeployFromTemplateRequest request);
}
```

### ComposeExecutor - CLI 封装

```csharp
// Nexus.Infrastructure/Docker/ComposeExecutor.cs
// 封装 docker compose CLI 调用
public class ComposeExecutor : IComposeExecutor
{
    // 在指定工作目录执行 docker compose 命令
    // 通过 Process 启动 CLI，捕获 stdout/stderr 实时输出
    Task<ComposeExecutionResult> ExecuteAsync(
        string workingDirectory,
        string[] arguments,
        Action<string>? onOutput = null,
        CancellationToken cancellationToken = default);
}
```

### 前端组件架构

```
frontend/src/
├── components/docker/compose/
│   ├── index.ts                       # 导出
│   ├── ComposeProjectList.tsx         # 项目列表
│   ├── ComposeProjectDetail.tsx       # 项目详情（服务状态）
│   ├── ComposeEditor.tsx              # Compose 文件编辑器（YAML 高亮）
│   ├── ComposeDeployDialog.tsx        # 部署确认对话框
│   ├── ComposeTemplateGallery.tsx     # 模板库画廊
│   ├── ComposeTemplateDeployDialog.tsx # 模板部署对话框
│   ├── ComposeEnvEditor.tsx           # 环境变量编辑器
│   ├── ComposeServiceLogs.tsx         # 服务日志查看器（实时）
│   ├── ComposeVersionHistory.tsx      # 版本历史列表
│   └── ComposeScaleDialog.tsx         # 扩缩容对话框
├── hooks/
│   ├── useCompose.ts                  # Compose 项目 CRUD hooks
│   ├── useComposeTemplates.ts         # 模板相关 hooks
│   └── useComposeLogs.ts             # SignalR 实时日志 hook
├── stores/
│   └── useComposeStore.ts             # Compose 状态管理
└── types/
    └── compose.ts                     # Compose 相关类型定义
```

## 数据模型

### 数据库表设计

```mermaid
erDiagram
    ComposeProjects {
        string Id PK "GUID"
        string Name "项目名称"
        string Description "项目描述"
        string ComposeContent "YAML 文件内容"
        string Status "running/stopped/partial/error"
        int CurrentVersion "当前版本号"
        datetime CreatedAt "创建时间"
        datetime UpdatedAt "更新时间"
        datetime LastDeployedAt "最后部署时间"
    }

    ComposeVersions {
        string Id PK "GUID"
        string ProjectId FK "关联项目"
        int VersionNumber "版本号"
        string ComposeContent "该版本的 YAML 内容"
        string EnvSnapshot "该版本的环境变量快照 JSON"
        string ChangeSummary "修改摘要"
        datetime CreatedAt "创建时间"
    }

    ComposeEnvironments {
        string Id PK "GUID"
        string ProjectId FK "关联项目"
        string Key "变量名"
        string Value "变量值（加密存储敏感值）"
        bool IsSensitive "是否敏感变量"
        datetime CreatedAt "创建时间"
        datetime UpdatedAt "更新时间"
    }

    ComposeTemplates {
        string Id PK "GUID"
        string Name "模板名称"
        string Description "模板描述"
        string Category "分类"
        string Icon "图标标识"
        string ComposeContent "模板 YAML 内容"
        string DefaultEnv "默认环境变量 JSON"
        string Parameters "可配置参数定义 JSON"
    }

    ComposeProjects ||--o{ ComposeVersions : "版本历史"
    ComposeProjects ||--o{ ComposeEnvironments : "环境变量"
```

### 后端 DTO 定义

```csharp
// 项目列表项
public record ComposeProjectDto(
    string Id,
    string Name,
    string Description,
    string Status,           // running, stopped, partial, error
    int ServiceCount,
    int RunningServiceCount,
    int CurrentVersion,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? LastDeployedAt
);

// 项目详情
public record ComposeProjectDetailDto(
    string Id,
    string Name,
    string Description,
    string ComposeContent,
    string Status,
    int CurrentVersion,
    IReadOnlyList<ComposeServiceDto> Services,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? LastDeployedAt
);

// 服务状态
public record ComposeServiceDto(
    string Name,
    string Image,
    string Status,           // running, stopped, error
    int Replicas,
    int RunningReplicas,
    IReadOnlyList<string> Ports,
    double? CpuPercent,
    long? MemoryUsage
);

// 创建项目请求
public record CreateComposeProjectRequest(
    string Name,
    string? Description,
    string ComposeContent,
    IReadOnlyList<ComposeEnvVarDto>? Environment
);

// 更新项目请求
public record UpdateComposeProjectRequest(
    string? Name,
    string? Description,
    string? ComposeContent
);

// 环境变量
public record ComposeEnvVarDto(
    string Key,
    string Value,
    bool IsSensitive
);

// 验证结果
public record ComposeValidationResult(
    bool IsValid,
    IReadOnlyList<ComposeValidationError> Errors,
    IReadOnlyList<ComposeServicePreview>? ServicePreviews
);

public record ComposeValidationError(
    int Line,
    string Message
);

public record ComposeServicePreview(
    string Name,
    string Image,
    IReadOnlyList<string> Ports,
    IReadOnlyList<string> Volumes,
    IReadOnlyList<string> DependsOn
);

// 版本历史
public record ComposeVersionDto(
    string Id,
    int VersionNumber,
    string ChangeSummary,
    DateTime CreatedAt
);

// 服务日志
public record ComposeServiceLogsDto(
    string ProjectId,
    string ServiceName,
    string Logs,
    DateTime Timestamp
);

// 模板
public record ComposeTemplateDto(
    string Id,
    string Name,
    string Description,
    string Category,
    string Icon,
    string ComposeContent,
    IReadOnlyList<TemplateParameterDto> Parameters
);

public record TemplateParameterDto(
    string Name,
    string Label,
    string Description,
    string DefaultValue,
    string Type           // text, password, number, port
);

// 从模板部署请求
public record DeployFromTemplateRequest(
    string ProjectName,
    IReadOnlyDictionary<string, string> Parameters
);

// 部署进度（SignalR 推送）
public record ComposeDeployProgressDto(
    string ProjectId,
    string Stage,            // pulling, creating, starting, completed, failed
    string Message,
    int ProgressPercent
);

// 服务日志条目（SignalR 推送）
public record ComposeLogEntryDto(
    string ProjectId,
    string ServiceName,
    string Line,
    DateTime Timestamp
);

// 扩缩容请求
public record ScaleServiceRequest(
    int Replicas
);
```

### 前端类型定义

```typescript
// types/compose.ts

// Compose 项目
export interface ComposeProject {
  id: string;
  name: string;
  description: string;
  status: 'running' | 'stopped' | 'partial' | 'error';
  serviceCount: number;
  runningServiceCount: number;
  currentVersion: number;
  createdAt: string;
  updatedAt: string;
  lastDeployedAt: string | null;
}

// Compose 项目详情
export interface ComposeProjectDetail extends ComposeProject {
  composeContent: string;
  services: ComposeService[];
}

// Compose 服务
export interface ComposeService {
  name: string;
  image: string;
  status: 'running' | 'stopped' | 'error';
  replicas: number;
  runningReplicas: number;
  ports: string[];
  cpuPercent: number | null;
  memoryUsage: number | null;
}

// 环境变量
export interface ComposeEnvVar {
  key: string;
  value: string;
  isSensitive: boolean;
}

// 验证结果
export interface ComposeValidationResult {
  isValid: boolean;
  errors: ComposeValidationError[];
  servicePreviews: ComposeServicePreview[] | null;
}

export interface ComposeValidationError {
  line: number;
  message: string;
}

export interface ComposeServicePreview {
  name: string;
  image: string;
  ports: string[];
  volumes: string[];
  dependsOn: string[];
}

// 版本历史
export interface ComposeVersion {
  id: string;
  versionNumber: number;
  changeSummary: string;
  createdAt: string;
}

// 模板
export interface ComposeTemplate {
  id: string;
  name: string;
  description: string;
  category: string;
  icon: string;
  composeContent: string;
  parameters: TemplateParameter[];
}

export interface TemplateParameter {
  name: string;
  label: string;
  description: string;
  defaultValue: string;
  type: 'text' | 'password' | 'number' | 'port';
}

// 部署进度（SignalR）
export interface ComposeDeployProgress {
  projectId: string;
  stage: 'pulling' | 'creating' | 'starting' | 'completed' | 'failed';
  message: string;
  progressPercent: number;
}

// 日志条目（SignalR）
export interface ComposeLogEntry {
  projectId: string;
  serviceName: string;
  line: string;
  timestamp: string;
}

// 请求类型
export interface CreateComposeProjectRequest {
  name: string;
  description?: string;
  composeContent: string;
  environment?: ComposeEnvVar[];
}

export interface UpdateComposeProjectRequest {
  name?: string;
  description?: string;
  composeContent?: string;
}

export interface DeployFromTemplateRequest {
  projectName: string;
  parameters: Record<string, string>;
}

export interface ScaleServiceRequest {
  replicas: number;
}
```


## 正确性属性

*正确性属性是一种在系统所有有效执行中都应成立的特征或行为——本质上是关于系统应该做什么的形式化陈述。属性作为人类可读规范和机器可验证正确性保证之间的桥梁。*

以下属性基于需求文档中的验收标准推导而来，每个属性都包含明确的"对于任意"全称量化声明。

### Property 1: 项目 CRUD round-trip

*对于任意* 有效的 Compose 项目创建请求（包含名称、描述和 Compose 文件内容），创建项目后通过 ID 查询应返回与请求中完全一致的名称、描述和文件内容；更新项目后查询应返回更新后的内容，且 UpdatedAt 时间戳应大于等于更新前的时间戳。

**Validates: Requirements 1.1, 1.2**

### Property 2: 删除运行中项目应被拒绝

*对于任意* 状态为 "running" 或 "partial" 的 Compose 项目，执行删除操作应返回 Success=false 的结果，且项目数据应保持不变。

**Validates: Requirements 1.4**

### Property 3: 自动命名

*对于任意* 包含至少一个服务定义的有效 Compose 文件，当创建项目时不指定名称，生成的项目名称应包含 Compose 文件中定义的首个服务名称。

**Validates: Requirements 1.5**

### Property 4: Compose 文件验证正确性

*对于任意* 字符串输入，如果该字符串是有效的 YAML 且符合 Docker Compose v3.x 规范，验证器应返回 IsValid=true；如果该字符串包含 YAML 语法错误，验证器应返回 IsValid=false 且错误列表非空，每个错误应包含有效的行号（大于 0）和非空的错误描述。

**Validates: Requirements 1.6, 2.1, 2.3**

### Property 5: 服务预览解析正确性

*对于任意* 验证通过的 Compose 文件，解析返回的服务预览列表中的服务数量应等于文件中 `services` 节点下定义的服务数量，且每个服务预览的名称应与文件中的服务名称一一对应。

**Validates: Requirements 2.2**

### Property 6: ComposeExecutor 命令构建正确性

*对于任意* Compose 项目 ID 和操作类型（deploy/stop/restart/scale），ComposeExecutor 构建的命令参数应包含正确的子命令（up -d / down / up -d --scale）和正确的项目目录路径。

**Validates: Requirements 3.1, 3.2, 3.3, 7.1**

### Property 7: 部署后状态更新

*对于任意* 成功完成部署的 Compose 项目，部署完成后项目的 LastDeployedAt 应不为 null 且大于等于部署开始时间。

**Validates: Requirements 3.6**

### Property 8: 环境变量 CRUD round-trip

*对于任意* Compose 项目和任意环境变量列表（键值对集合），添加环境变量后查询应返回与添加时完全一致的键值对；更新某个变量的值后查询应返回更新后的值。

**Validates: Requirements 5.1, 5.3**

### Property 9: .env 文件导入导出 round-trip

*对于任意* 有效的 .env 格式字符串（每行格式为 KEY=VALUE），导入后再导出应生成与原始内容语义等价的 .env 字符串（相同的键值对集合，忽略空行和注释行的顺序差异）。

**Validates: Requirements 5.4, 5.5**

### Property 10: 环境变量注入正确性

*对于任意* Compose 项目及其关联的环境变量集合，部署时生成的 .env 文件应包含所有存储的环境变量，且每个变量的键和值应与存储的一致。

**Validates: Requirements 5.2**

### Property 11: 敏感变量掩码

*对于任意* 变量名包含 PASSWORD、SECRET、KEY 或 TOKEN（不区分大小写）关键词的环境变量，掩码函数应将其值替换为掩码字符串（如 "••••••"）；对于不包含这些关键词的变量名，掩码函数应返回原始值。

**Validates: Requirements 5.6**

### Property 12: 模板数据完整性

*对于任意* 模板，其数据应包含非空的名称、描述、图标和分类字段，且分类应属于预定义的有效分类集合（数据库、Web 服务器、开发工具、应用平台）。

**Validates: Requirements 6.2, 6.5**

### Property 13: 模板参数替换完整性

*对于任意* 模板和任意参数值映射（覆盖模板定义的所有参数），生成的 Compose 文件内容应是有效的 YAML，且不应包含任何未替换的占位符标记（如 `${PARAM_NAME}`），所有参数值应被正确替换到生成的内容中。

**Validates: Requirements 6.3, 6.4**

### Property 14: 扩缩容参数验证

*对于任意* 整数 N，如果 N < 0 或 N > 10，扩缩容操作应返回 Success=false；如果 0 ≤ N ≤ 10，参数验证应通过。

**Validates: Requirements 7.3**

### Property 15: 版本历史创建

*对于任意* Compose 项目，每次成功部署后版本历史记录数应增加 1，且最新版本记录的 ComposeContent 应与部署前的项目 Compose 文件内容一致。

**Validates: Requirements 8.1**

### Property 16: 版本回滚一致性

*对于任意* Compose 项目和任意有效的历史版本 ID，回滚操作完成后项目的 ComposeContent 应与该历史版本记录的 ComposeContent 完全一致。

**Validates: Requirements 8.3**

### Property 17: 版本数量限制

*对于任意* Compose 项目，无论执行多少次部署，版本历史记录数应始终不超过 20 条。当超过 20 条时，最旧的版本应被自动清理。

**Validates: Requirements 8.4**

### Property 18: 项目搜索过滤

*对于任意* 项目列表和任意非空搜索关键词，过滤结果中的每个项目名称应包含该关键词（不区分大小写），且原始列表中名称包含该关键词的项目应全部出现在过滤结果中。

**Validates: Requirements 10.3**

### Property 19: 删除清理完整性

*对于任意* 状态为 "stopped" 的 Compose 项目，删除操作成功后，通过项目 ID 查询项目、环境变量和版本历史应全部返回空结果。

**Validates: Requirements 1.3**

### Property 20: ANSI 颜色代码解析

*对于任意* 包含 ANSI 转义序列的日志字符串，ANSI 解析函数应将转义序列转换为对应的 HTML/CSS 颜色标记，且解析后的纯文本内容（去除标记后）应与原始字符串去除 ANSI 转义序列后的内容一致。

**Validates: Requirements 9.5**

## 错误处理

### 后端错误处理策略

| 错误场景 | 错误码 | HTTP 状态码 | 处理方式 |
|---------|--------|------------|---------|
| Docker 服务不可用 | DOCKER_UNAVAILABLE | 503 | 返回服务不可用提示 |
| Compose 文件 YAML 语法错误 | COMPOSE_INVALID_YAML | 400 | 返回行号和错误描述 |
| Compose 文件不符合规范 | COMPOSE_INVALID_SPEC | 400 | 返回具体的规范违规信息 |
| 项目不存在 | COMPOSE_PROJECT_NOT_FOUND | 404 | 返回项目未找到提示 |
| 删除运行中项目 | COMPOSE_PROJECT_RUNNING | 409 | 返回冲突提示，建议先停止 |
| 部署失败 | COMPOSE_DEPLOY_FAILED | 500 | 返回失败原因和服务状态 |
| 扩缩容参数越界 | COMPOSE_SCALE_OUT_OF_RANGE | 400 | 返回有效范围提示 |
| 版本不存在 | COMPOSE_VERSION_NOT_FOUND | 404 | 返回版本未找到提示 |
| 回滚失败 | COMPOSE_ROLLBACK_FAILED | 500 | 保留当前状态，返回失败原因 |
| 模板不存在 | COMPOSE_TEMPLATE_NOT_FOUND | 404 | 返回模板未找到提示 |
| docker compose CLI 不可用 | COMPOSE_CLI_NOT_FOUND | 503 | 提示安装 Docker Compose |
| 项目名称重复 | COMPOSE_NAME_DUPLICATE | 409 | 返回名称已存在提示 |

### 前端错误处理

- 所有 API 调用通过 TanStack Query 的 `onError` 回调统一处理
- 使用 toast 通知显示操作结果（成功/失败）
- 部署过程中的错误通过 SignalR 的 `OnDeployFailed` 事件实时推送
- 网络断开时 SignalR 自动重连，重连后恢复日志订阅

## 测试策略

### 测试框架选择

**后端测试**：
- 单元测试框架：xUnit 2.9+
- Mock 框架：NSubstitute 5+
- 属性测试框架：FsCheck 3+ (FsCheck.Xunit)
- 断言库：FluentAssertions 7+
- 每个属性测试配置最少 100 次迭代

**前端测试**：
- 单元测试框架：Jest 29+
- 组件测试：React Testing Library
- 属性测试框架：fast-check 3+
- 每个属性测试配置最少 100 次迭代

### 测试分层

**单元测试（Unit Tests）**：
- ComposeFileValidator 的具体验证场景（有效/无效 YAML 示例）
- EnvironmentManager 的 .env 解析边界情况（空行、注释、特殊字符）
- TemplateService 的模板加载和参数替换具体示例
- ComposeExecutor 的命令构建具体场景
- 前端组件渲染和交互测试

**属性测试（Property-Based Tests）**：
- 每个正确性属性对应一个独立的属性测试
- 使用 FsCheck（后端）和 fast-check（前端）生成随机输入
- 每个测试标注对应的属性编号和需求引用
- 标签格式：**Feature: docker-compose-support, Property {number}: {property_text}**

**集成测试（Integration Tests）**：
- ComposeService 与 SQLite 数据库的集成
- ComposeHub SignalR 连接和消息推送
- ComposeExecutor 与 Docker CLI 的集成（需要 Docker 环境）
- API 端点的端到端测试

### 测试覆盖要求

- 所有 20 个正确性属性必须有对应的属性测试
- 关键业务逻辑（验证、解析、参数替换）必须有单元测试覆盖边界情况
- 属性测试和单元测试互补：属性测试覆盖通用规则，单元测试覆盖具体边界
