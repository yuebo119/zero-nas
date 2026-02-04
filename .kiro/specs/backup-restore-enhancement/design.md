# 设计文档

## 概述

本设计文档描述了 Nexus NAS 备份恢复页面增强功能的技术实现方案。该增强将通过新增组件、扩展API和引入SignalR实时通信来实现更详细的状态显示、执行进度和操作日志等功能。

## 架构

### 整体架构

```mermaid
graph TB
    subgraph Frontend["前端 (Next.js 15)"]
        BP[BackupPage] --> SC[StatsCards]
        BP --> PL[PlanList]
        BP --> HL[HistoryList]
        BP --> PD[PlanDetailPanel]
        BP --> PP[ProgressPanel]
        BP --> TL[ExecutionTimeline]
        BP --> VM[VersionManager]
        BP --> RD[RestoreDialog]
        BP --> HS[HealthStatus]
        
        SH[SignalR Hub Client] --> PP
        SH --> TL
    end
    
    subgraph Backend["后端 (.NET 10)"]
        API[Minimal API] --> BS[BackupService]
        BS --> DB[(SQLite)]
        BS --> FS[FileSystem]
        
        HUB[SignalR Hub] --> BS
        HUB --> Frontend
        
        BG[Hangfire Jobs] --> BS
        BG --> HUB
    end
```

### 数据流

```mermaid
sequenceDiagram
    participant U as 用户
    participant F as 前端
    participant H as SignalR Hub
    participant A as API
    participant S as BackupService
    
    U->>F: 点击执行备份
    F->>A: POST /backup/plans/{id}/run
    A->>S: StartBackup()
    S-->>A: BackupTaskId
    A-->>F: TaskId
    
    loop 实时进度
        S->>H: SendProgress(progress)
        H->>F: OnProgressUpdate(progress)
        F->>U: 更新进度UI
    end
    
    S->>H: SendCompleted(result)
    H->>F: OnBackupCompleted(result)
    F->>U: 显示完成状态
```

## 组件和接口

### 前端组件

#### 1. EnhancedStatsCards 组件

增强版统计卡片，显示更多统计信息。

```typescript
interface EnhancedStatsCardsProps {
  stats: BackupStats | undefined;
  isLoading: boolean;
}

// 扩展 BackupStats 类型
interface BackupStats {
  // 现有字段
  totalPlans: number;
  activePlans: number;
  totalBackups: number;
  totalBackupSize: number;
  successfulBackups: number;
  failedBackups: number;
  lastBackupTime: string | null;
  nextScheduledBackup: string | null;
  // 新增字段
  successRate: number;           // 成功率百分比
  storageUsed: number;           // 已使用存储空间
  storageAvailable: number;      // 可用存储空间
}
```

#### 2. BackupPlanDetailPanel 组件

备份计划详情面板，展开显示详细信息。

```typescript
interface BackupPlanDetailPanelProps {
  plan: BackupPlan;
  isExpanded: boolean;
  onToggle: () => void;
}

interface PlanDetailData {
  plan: BackupPlan;
  recentHistory: BackupHistory[];  // 最近5次执行
  versions: BackupVersion[];       // 所有版本
  nextRunTime: string | null;
}
```

#### 3. BackupProgressPanel 组件

实时备份进度面板。

```typescript
interface BackupProgressPanelProps {
  taskId: string;
  planName: string;
  onCancel: () => void;
  onComplete: () => void;
}

interface BackupProgress {
  taskId: string;
  planId: string;
  status: BackupStatus;
  totalFiles: number;
  processedFiles: number;
  totalSize: number;
  processedSize: number;
  progress: number;
  currentFile: string | null;
  speed: number;                   // 字节/秒
  estimatedTimeRemaining: number;  // 秒
  startTime: string;
  errors: string[];
}
```

#### 4. ExecutionTimeline 组件

执行日志时间线。

```typescript
interface ExecutionTimelineProps {
  taskId: string;
  taskType: 'backup' | 'restore';
}

interface ExecutionLogEntry {
  id: string;
  taskId: string;
  timestamp: string;
  level: 'info' | 'warning' | 'error';
  message: string;
  details: string | null;
}
```

#### 5. VersionManager 组件

备份版本管理器。

```typescript
interface VersionManagerProps {
  planId: string;
  versions: BackupVersion[];
  maxVersions: number;
  onRestore: (versionId: string) => void;
  onDelete: (versionId: string) => void;
  onCompare: (versionId1: string, versionId2: string) => void;
}

interface VersionComparison {
  addedFiles: string[];
  removedFiles: string[];
  modifiedFiles: string[];
  addedSize: number;
  removedSize: number;
}
```

#### 6. EnhancedRestoreDialog 组件

增强版恢复对话框。

```typescript
interface EnhancedRestoreDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  backupId: string;
  versionId?: string;
}

interface BackupFileTree {
  name: string;
  path: string;
  type: 'file' | 'directory';
  size: number;
  children?: BackupFileTree[];
}

interface RestoreOptions {
  backupId: string;
  versionId?: string;
  targetPath?: string;
  selectedPaths: string[];
  conflictResolution: 'overwrite' | 'skip' | 'rename';
}
```

#### 7. HealthStatusIndicator 组件

健康状态指示器。

```typescript
interface HealthStatusIndicatorProps {
  onRefresh: () => void;
}

interface HealthStatus {
  overall: 'healthy' | 'warning' | 'error';
  checks: HealthCheck[];
  lastCheckTime: string;
}

interface HealthCheck {
  name: string;
  status: 'pass' | 'warning' | 'fail';
  message: string;
  suggestion?: string;
}
```

#### 8. RunningTasksPanel 组件

正在执行的任务面板。

```typescript
interface RunningTasksPanelProps {
  tasks: RunningTask[];
  onCancel: (taskId: string) => void;
}

interface RunningTask {
  taskId: string;
  type: 'backup' | 'restore';
  planName: string;
  progress: number;
  startTime: string;
}
```

### 后端API扩展

#### 新增API端点

```csharp
// 备份进度相关
GET  /api/backup/tasks/{taskId}/progress     // 获取任务进度
POST /api/backup/tasks/{taskId}/cancel       // 取消任务

// 执行日志相关
GET  /api/backup/tasks/{taskId}/logs         // 获取执行日志
GET  /api/backup/tasks/{taskId}/logs/export  // 导出日志

// 版本管理相关
GET  /api/backup/plans/{planId}/versions                    // 获取版本列表
GET  /api/backup/versions/{versionId}/files                 // 获取版本文件树
DELETE /api/backup/versions/{versionId}                     // 删除版本
GET  /api/backup/versions/compare?v1={id1}&v2={id2}        // 比较版本

// 健康检查相关
GET  /api/backup/health                      // 获取健康状态
POST /api/backup/health/check                // 触发健康检查

// 正在执行的任务
GET  /api/backup/tasks/running               // 获取运行中的任务
```

### SignalR Hub

```csharp
public interface IBackupHubClient
{
    // 备份进度更新
    Task OnBackupProgressUpdate(BackupProgress progress);
    Task OnBackupCompleted(BackupResult result);
    Task OnBackupFailed(BackupError error);
    
    // 恢复进度更新
    Task OnRestoreProgressUpdate(RestoreProgress progress);
    Task OnRestoreCompleted(RestoreResult result);
    Task OnRestoreFailed(RestoreError error);
    
    // 日志更新
    Task OnLogEntry(ExecutionLogEntry entry);
}

public class BackupHub : Hub<IBackupHubClient>
{
    // 订阅任务进度
    public async Task SubscribeToTask(string taskId);
    public async Task UnsubscribeFromTask(string taskId);
}
```

## 数据模型

### 新增数据库表

```sql
-- 执行日志表
CREATE TABLE ExecutionLogs (
    Id TEXT PRIMARY KEY,
    TaskId TEXT NOT NULL,
    TaskType TEXT NOT NULL,  -- 'backup' | 'restore'
    Timestamp TEXT NOT NULL,
    Level TEXT NOT NULL,     -- 'info' | 'warning' | 'error'
    Message TEXT NOT NULL,
    Details TEXT,
    FOREIGN KEY (TaskId) REFERENCES BackupHistory(Id)
);

-- 健康检查记录表
CREATE TABLE HealthCheckRecords (
    Id TEXT PRIMARY KEY,
    CheckTime TEXT NOT NULL,
    OverallStatus TEXT NOT NULL,
    CheckResults TEXT NOT NULL  -- JSON格式存储检查结果
);
```

### 扩展现有模型

```typescript
// 扩展 BackupHistory
interface BackupHistory {
  // 现有字段...
  // 新增字段
  speed: number;                   // 平均速度
  peakSpeed: number;               // 峰值速度
  warningCount: number;            // 警告数量
  errorCount: number;              // 错误数量
}

// 扩展 BackupVersion
interface BackupVersion {
  // 现有字段...
  // 新增字段
  parentVersionId: string | null;  // 父版本ID（增量备份）
  changesSummary: {
    addedFiles: number;
    modifiedFiles: number;
    deletedFiles: number;
  };
}
```


## 正确性属性

*正确性属性是一种应该在系统所有有效执行中保持为真的特征或行为——本质上是关于系统应该做什么的形式化陈述。属性作为人类可读规范和机器可验证正确性保证之间的桥梁。*

### 属性 1：成功率计算正确性

*对于任意* BackupStats 数据，successRate 应等于 (successfulBackups / totalBackups) * 100，当 totalBackups 为 0 时应返回 0。

**验证: 需求 1.3**

### 属性 2：统计卡片渲染完整性

*对于任意* BackupStats 数据，渲染后的统计卡片应包含：下次计划备份时间、最近备份时间、成功率、备份总大小等所有必要字段。

**验证: 需求 1.1, 1.2, 1.3**

### 属性 3：详情面板历史记录限制

*对于任意* 备份计划，详情面板显示的历史记录数量应 <= 5，且按时间倒序排列（最新的在前）。

**验证: 需求 2.3**

### 属性 4：详情面板配置完整性

*对于任意* BackupPlan，详情面板渲染结果应包含：源路径、目标路径、备份类型、调度策略、保留天数、最大版本数等所有配置字段。

**验证: 需求 2.2**

### 属性 5：进度信息完整性

*对于任意* BackupProgress 数据，进度显示应包含：已处理文件数、总文件数、已处理大小、总大小、当前文件名（如果有）。

**验证: 需求 3.2, 3.3**

### 属性 6：预估剩余时间计算正确性

*对于任意* BackupProgress 数据（speed > 0），estimatedTimeRemaining 应等于 (totalSize - processedSize) / speed。

**验证: 需求 3.4**

### 属性 7：日志筛选正确性

*对于任意* 执行日志列表和筛选条件，筛选后的结果应只包含指定 level 类型的日志条目。

**验证: 需求 4.3**

### 属性 8：日志条目完整性

*对于任意* ExecutionLogEntry，渲染结果应包含：时间戳、事件级别、消息内容；当 level='error' 时还应显示 details。

**验证: 需求 4.2, 4.4**

### 属性 9：版本列表完整性

*对于任意* BackupVersion，渲染结果应包含：版本号、创建时间、大小、文件数量。

**验证: 需求 5.2**

### 属性 10：版本删除后列表更新

*对于任意* 版本列表，删除某个版本后，该版本应不再出现在列表中，且列表长度减少 1。

**验证: 需求 5.4**

### 属性 11：版本比较结果正确性

*对于任意* 两个备份版本，比较结果应正确反映：新增文件、删除文件、修改文件的列表和大小变化。

**验证: 需求 5.5**

### 属性 12：超限版本高亮标记

*对于任意* 版本列表，当 versions.length > maxVersions 时，索引 >= maxVersions 的版本应被标记为即将清理。

**验证: 需求 5.6**

### 属性 13：文件树结构正确性

*对于任意* 备份内容，文件树应正确反映目录层级结构，每个节点包含：名称、路径、类型、大小。

**验证: 需求 6.1**

### 属性 14：选择性恢复文件列表

*对于任意* 用户选择的文件路径集合，恢复请求的 selectedPaths 应精确匹配用户选择。

**验证: 需求 6.2**

### 属性 15：恢复文件总大小计算

*对于任意* 选中的文件集合，显示的总大小应等于所有选中文件大小之和。

**验证: 需求 6.3**

### 属性 16：健康状态聚合正确性

*对于任意* 健康检查结果集合，overall 状态应为：所有检查都 pass 时为 'healthy'，存在 warning 时为 'warning'，存在 fail 时为 'error'。

**验证: 需求 7.1**

### 属性 17：存储空间检查正确性

*对于任意* 存储状态，当可用空间 < 阈值时，存储检查应返回 warning 或 fail 状态。

**验证: 需求 7.2**

### 属性 18：备份计划超时检查

*对于任意* 启用的备份计划，当 (当前时间 - lastRunTime) > 预期间隔 * 2 时，应返回 warning 状态。

**验证: 需求 7.3**

### 属性 19：失败任务检查

*对于任意* 备份历史，当最近 N 次执行中存在 Failed 状态时，应返回 warning 状态。

**验证: 需求 7.4**

### 属性 20：任务取消后状态更新

*对于任意* 正在执行的任务，取消操作后任务状态应变为 'Cancelled'。

**验证: 需求 8.2**

### 属性 21：运行中任务列表完整性

*对于任意* 任务集合，运行中任务列表应包含且仅包含 status='Running' 的任务。

**验证: 需求 8.3**



## 错误处理

### 前端错误处理

| 错误场景 | 处理方式 |
|---------|---------|
| API 请求失败 | 显示 toast 错误提示，保留当前数据 |
| SignalR 连接断开 | 自动重连，显示连接状态指示器 |
| 进度数据解析失败 | 显示"数据加载失败"，提供重试按钮 |
| 文件树加载超时 | 显示部分数据，提示用户稍后重试 |
| 恢复操作失败 | 显示详细错误信息，提供重试选项 |

### 后端错误处理

| 错误场景 | HTTP 状态码 | 错误码 | 处理方式 |
|---------|------------|--------|---------|
| 备份计划不存在 | 404 | BACKUP_PLAN_NOT_FOUND | 返回错误信息 |
| 任务不存在 | 404 | BACKUP_TASK_NOT_FOUND | 返回错误信息 |
| 版本不存在 | 404 | BACKUP_VERSION_NOT_FOUND | 返回错误信息 |
| 存储空间不足 | 507 | STORAGE_INSUFFICIENT | 返回错误并建议清理 |
| 文件访问权限不足 | 403 | FILE_ACCESS_DENIED | 返回错误信息 |
| 任务已取消 | 409 | TASK_ALREADY_CANCELLED | 返回当前状态 |
| 并发任务数超限 | 429 | TOO_MANY_TASKS | 返回队列状态 |

### SignalR 错误处理

```typescript
// 前端 SignalR 连接管理
const connection = new HubConnectionBuilder()
  .withUrl('/hubs/backup')
  .withAutomaticReconnect({
    nextRetryDelayInMilliseconds: (retryContext) => {
      // 指数退避：1s, 2s, 4s, 8s, 最大30s
      return Math.min(1000 * Math.pow(2, retryContext.previousRetryCount), 30000);
    }
  })
  .build();

connection.onreconnecting(() => {
  // 显示重连中状态
});

connection.onreconnected(() => {
  // 重新订阅任务进度
});

connection.onclose(() => {
  // 显示连接断开提示
});
```

## 测试策略

### 单元测试

使用 Vitest 进行前端单元测试，xUnit 进行后端单元测试。

**前端测试重点：**
- 统计数据计算函数（成功率、大小格式化等）
- 日志筛选逻辑
- 文件树构建逻辑
- 进度计算逻辑
- 健康状态聚合逻辑

**后端测试重点：**
- 健康检查各项检测逻辑
- 版本比较算法
- 日志记录服务
- 任务状态管理

### 属性测试

使用 fast-check (前端) 和 FsCheck (.NET) 进行属性测试。

**配置要求：**
- 每个属性测试最少运行 100 次迭代
- 每个测试需标注对应的设计属性编号

**测试标签格式：**
```typescript
// Feature: backup-restore-enhancement, Property 1: 成功率计算正确性
```

### 集成测试

**SignalR 集成测试：**
- 验证进度推送正确触发 UI 更新
- 验证连接断开重连后能恢复订阅
- 验证多客户端同时订阅同一任务

**API 集成测试：**
- 验证备份执行全流程
- 验证恢复执行全流程
- 验证版本管理操作

### 测试覆盖率目标

| 模块 | 行覆盖率 | 分支覆盖率 |
|-----|---------|-----------|
| 前端组件 | >= 80% | >= 70% |
| 前端工具函数 | >= 90% | >= 85% |
| 后端服务 | >= 85% | >= 80% |
| 后端 API | >= 80% | >= 75% |
