# 设计文档：容器终端 (WebTerminal)

## 概述

容器终端功能为 Nexus NAS 的 Docker 管理模块提供基于 Web 的交互式终端访问能力。整体架构采用三层设计：

1. **前端层**：xterm.js 终端模拟器 + SignalR 客户端，负责终端渲染和用户交互
2. **Hub 层**：SignalR TerminalHub，负责 WebSocket 连接管理和消息路由
3. **服务层**：TerminalService + SessionManager，负责 Docker exec 生命周期管理和会话状态维护

数据流：`xterm.js ↔ SignalR WebSocket ↔ TerminalHub ↔ TerminalService ↔ Docker Engine API (exec)`

## 架构

```mermaid
graph TB
    subgraph 前端 - Next.js
        XTerm[xterm.js Terminal_Component]
        Store[Terminal_Store - Zustand]
        Hook[useTerminalHub Hook]
    end

    subgraph 后端 - ASP.NET Core
        Hub[Terminal_Hub - SignalR]
        Service[Terminal_Service]
        SessionMgr[Session_Manager]
        RingBuf[环形缓冲区 - 历史记录]
    end

    subgraph Docker
        Engine[Docker Engine API]
        Exec[Exec_Instance]
    end

    XTerm <-->|用户输入/终端输出| Hook
    Hook <-->|SignalR WebSocket| Hub
    Store <-->|状态同步| Hook
    Hub <-->|数据转发| Service
    Service <-->|exec attach 流| Exec
    Service -->|exec create/resize| Engine
    SessionMgr -->|会话跟踪| Service
    RingBuf -->|历史缓存| SessionMgr
```

### 消息流序列图

```mermaid
sequenceDiagram
    participant U as 用户 (xterm.js)
    participant H as Terminal_Hub
    participant S as Terminal_Service
    participant M as Session_Manager
    participant D as Docker Engine

    Note over U,D: 创建终端会话
    U->>H: CreateSession(containerId, shell)
    H->>H: 验证 JWT + Admin 角色
    H->>S: CreateSessionAsync(containerId, shell, cols, rows)
    S->>D: ExecCreateAsync(containerId, cmd, tty=true)
    D-->>S: execId
    S->>D: ExecStartAsync(execId, attach stdin/stdout)
    D-->>S: 双向数据流 (Stream)
    S->>M: RegisterSession(session)
    S-->>H: TerminalSession
    H-->>U: SessionCreated(sessionId)

    Note over U,D: 实时输入输出
    U->>H: SendInput(sessionId, data)
    H->>S: WriteAsync(sessionId, data)
    S->>D: 写入 stdin 流
    D-->>S: stdout/stderr 数据
    S->>M: AppendToBuffer(sessionId, data)
    S->>H: 推送输出
    H-->>U: ReceiveOutput(sessionId, data)

    Note over U,D: 终端 Resize
    U->>H: ResizeTerminal(sessionId, cols, rows)
    H->>S: ResizeAsync(sessionId, cols, rows)
    S->>D: ExecResizeAsync(execId, cols, rows)

    Note over U,D: 关闭会话
    U->>H: CloseSession(sessionId)
    H->>S: CloseSessionAsync(sessionId)
    S->>D: 关闭 exec 流
    S->>M: UnregisterSession(sessionId)
    H-->>U: SessionClosed(sessionId)
```

## 组件与接口

### 后端组件

#### 1. ITerminalService 接口

```csharp
/// <summary>
/// 容器终端服务接口
/// </summary>
public interface ITerminalService : IDisposable
{
    /// <summary>
    /// 创建终端会话
    /// </summary>
    Task<TerminalSessionDto> CreateSessionAsync(
        CreateTerminalSessionRequest request,
        Func<string, byte[], Task> onOutput,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 向终端会话写入输入数据
    /// </summary>
    Task WriteInputAsync(string sessionId, byte[] data, CancellationToken cancellationToken = default);

    /// <summary>
    /// 调整终端窗口大小
    /// </summary>
    Task ResizeAsync(string sessionId, int cols, int rows, CancellationToken cancellationToken = default);

    /// <summary>
    /// 关闭终端会话
    /// </summary>
    Task CloseSessionAsync(string sessionId, string reason = "用户关闭");

    /// <summary>
    /// 获取所有活跃会话列表
    /// </summary>
    Task<IReadOnlyList<TerminalSessionDto>> GetActiveSessionsAsync();

    /// <summary>
    /// 获取指定会话信息
    /// </summary>
    Task<TerminalSessionDto?> GetSessionAsync(string sessionId);

    /// <summary>
    /// 检查 exec 实例是否仍然存活
    /// </summary>
    Task<bool> IsSessionAliveAsync(string sessionId);

    /// <summary>
    /// 获取会话的历史输出缓存
    /// </summary>
    byte[] GetSessionHistory(string sessionId);

    /// <summary>
    /// 检测容器中可用的 shell
    /// </summary>
    Task<string> DetectShellAsync(string containerId, CancellationToken cancellationToken = default);
}
```

#### 2. TerminalHub (SignalR Hub)

```csharp
/// <summary>
/// 终端 Hub 客户端接口
/// </summary>
public interface ITerminalHubClient
{
    /// <summary>
    /// 会话创建成功
    /// </summary>
    Task SessionCreated(TerminalSessionDto session);

    /// <summary>
    /// 接收终端输出数据（Base64 编码的二进制数据）
    /// </summary>
    Task ReceiveOutput(string sessionId, string data);

    /// <summary>
    /// 会话已关闭
    /// </summary>
    Task SessionClosed(string sessionId, string reason);

    /// <summary>
    /// 会话错误
    /// </summary>
    Task SessionError(string sessionId, string error);

    /// <summary>
    /// 空闲警告
    /// </summary>
    Task IdleWarning(string sessionId, int remainingSeconds);

    /// <summary>
    /// 接收历史输出数据
    /// </summary>
    Task ReceiveHistory(string sessionId, string data);
}
```

Hub 方法：

```csharp
public class TerminalHub : Hub<ITerminalHubClient>
{
    // 客户端调用的方法
    Task CreateSession(CreateTerminalSessionRequest request);
    Task SendInput(string sessionId, string data);  // Base64 编码
    Task ResizeTerminal(string sessionId, int cols, int rows);
    Task CloseSession(string sessionId);
    Task GetSessions();
}
```

#### 3. SessionManager

```csharp
/// <summary>
/// 终端会话管理器 - 管理会话生命周期、空闲检测、历史缓存
/// </summary>
public interface ITerminalSessionManager : IDisposable
{
    /// <summary>
    /// 注册新会话
    /// </summary>
    void RegisterSession(TerminalSession session);

    /// <summary>
    /// 注销会话
    /// </summary>
    void UnregisterSession(string sessionId);

    /// <summary>
    /// 获取会话
    /// </summary>
    TerminalSession? GetSession(string sessionId);

    /// <summary>
    /// 获取所有活跃会话
    /// </summary>
    IReadOnlyList<TerminalSession> GetAllSessions();

    /// <summary>
    /// 获取用户的所有会话
    /// </summary>
    IReadOnlyList<TerminalSession> GetUserSessions(string userId);

    /// <summary>
    /// 记录会话活动（重置空闲计时器）
    /// </summary>
    void RecordActivity(string sessionId);

    /// <summary>
    /// 追加输出到历史缓冲区
    /// </summary>
    void AppendToHistory(string sessionId, byte[] data);

    /// <summary>
    /// 获取历史缓冲区数据
    /// </summary>
    byte[] GetHistory(string sessionId);

    /// <summary>
    /// 清理用户的所有会话
    /// </summary>
    Task CleanupUserSessionsAsync(string userId);

    /// <summary>
    /// 清理所有会话
    /// </summary>
    Task CleanupAllSessionsAsync();
}
```

### 前端组件

#### 1. Terminal_Store (Zustand)

```typescript
interface TerminalSession {
  sessionId: string;
  containerId: string;
  containerName: string;
  shell: string;
  status: 'connecting' | 'connected' | 'disconnected' | 'reconnecting';
  createdAt: string;
}

interface TerminalState {
  sessions: TerminalSession[];
  activeSessionId: string | null;
}

interface TerminalActions {
  addSession: (session: TerminalSession) => void;
  removeSession: (sessionId: string) => void;
  setActiveSession: (sessionId: string | null) => void;
  updateSessionStatus: (sessionId: string, status: TerminalSession['status']) => void;
}
```

#### 2. useTerminalHub Hook

```typescript
interface UseTerminalHubOptions {
  onOutput?: (sessionId: string, data: Uint8Array) => void;
  onSessionCreated?: (session: TerminalSession) => void;
  onSessionClosed?: (sessionId: string, reason: string) => void;
  onSessionError?: (sessionId: string, error: string) => void;
  onIdleWarning?: (sessionId: string, remainingSeconds: number) => void;
  onHistory?: (sessionId: string, data: Uint8Array) => void;
}

interface UseTerminalHubReturn {
  isConnected: boolean;
  connectionState: ConnectionState;
  createSession: (containerId: string, shell?: string, cols?: number, rows?: number) => Promise<void>;
  sendInput: (sessionId: string, data: Uint8Array) => Promise<void>;
  resizeTerminal: (sessionId: string, cols: number, rows: number) => Promise<void>;
  closeSession: (sessionId: string) => Promise<void>;
  connect: () => Promise<void>;
  disconnect: () => Promise<void>;
}
```

#### 3. Terminal_Component 组件树

```
ContainerTerminalPanel (容器终端面板)
├── TerminalToolbar (工具栏)
│   ├── 会话标签页列表 (可切换)
│   ├── Shell 选择下拉框
│   ├── 新建终端按钮
│   └── 关闭按钮
├── TerminalView (终端视图 - xterm.js)
│   ├── xterm.js Terminal 实例
│   ├── FitAddon (自适应尺寸)
│   ├── WebLinksAddon (链接识别)
│   └── Unicode11Addon (Unicode 支持)
└── TerminalStatusBar (状态栏)
    ├── 连接状态指示器
    ├── 会话信息 (容器名 + shell)
    └── 断开/重连提示
```

## 数据模型

### 后端 DTO

```csharp
/// <summary>
/// 创建终端会话请求
/// </summary>
public record CreateTerminalSessionRequest(
    string ContainerId,
    string? Shell = null,
    int Cols = 120,
    int Rows = 30
);

/// <summary>
/// 终端会话信息
/// </summary>
public record TerminalSessionDto(
    string SessionId,
    string ContainerId,
    string ContainerName,
    string Shell,
    string Status,
    DateTime CreatedAt,
    string UserId,
    string UserName
);
```

### 后端内部模型

```csharp
/// <summary>
/// 终端会话内部模型
/// </summary>
public class TerminalSession
{
    public string SessionId { get; init; } = Guid.NewGuid().ToString("N");
    public string ContainerId { get; init; } = string.Empty;
    public string ContainerName { get; init; } = string.Empty;
    public string ExecId { get; set; } = string.Empty;
    public string Shell { get; init; } = "/bin/sh";
    public string UserId { get; init; } = string.Empty;
    public string UserName { get; init; } = string.Empty;
    public string ConnectionId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public DateTime LastActivityAt { get; set; } = DateTime.UtcNow;
    public int Cols { get; set; } = 120;
    public int Rows { get; set; } = 30;
    public Stream? InputStream { get; set; }
    public Stream? OutputStream { get; set; }
    public CancellationTokenSource CancellationSource { get; } = new();
    public RingBuffer HistoryBuffer { get; } = new(50 * 1024); // 50KB 环形缓冲区
}
```

### 环形缓冲区

```csharp
/// <summary>
/// 固定大小的环形缓冲区，用于存储终端历史输出
/// </summary>
public class RingBuffer
{
    private readonly byte[] _buffer;
    private int _writePosition;
    private int _count;
    private readonly object _lock = new();

    public RingBuffer(int capacity);
    public void Write(ReadOnlySpan<byte> data);
    public byte[] ToArray();
    public void Clear();
    public int Count { get; }
    public int Capacity { get; }
}
```

### 前端类型

```typescript
// 终端会话类型
interface TerminalSessionInfo {
  sessionId: string;
  containerId: string;
  containerName: string;
  shell: string;
  status: 'connecting' | 'connected' | 'disconnected' | 'reconnecting';
  createdAt: string;
  userId: string;
  userName: string;
}

// 创建终端会话请求
interface CreateTerminalSessionRequest {
  containerId: string;
  shell?: string;
  cols?: number;
  rows?: number;
}

// 终端主题配置
interface TerminalTheme {
  background: string;
  foreground: string;
  cursor: string;
  cursorAccent: string;
  selectionBackground: string;
  selectionForeground: string;
  // ANSI 颜色
  black: string;
  red: string;
  green: string;
  yellow: string;
  blue: string;
  magenta: string;
  cyan: string;
  white: string;
  brightBlack: string;
  brightRed: string;
  brightGreen: string;
  brightYellow: string;
  brightBlue: string;
  brightMagenta: string;
  brightCyan: string;
  brightWhite: string;
}
```

### 错误码

| 错误码 | 描述 | HTTP 状态码 |
|--------|------|-------------|
| TERM_001 | 容器未运行，无法创建终端会话 | 400 |
| TERM_002 | Docker 服务不可用 | 503 |
| TERM_003 | 终端会话不存在 | 404 |
| TERM_004 | 终端会话已关闭 | 410 |
| TERM_005 | 指定的 shell 在容器中不可用 | 400 |
| TERM_006 | 权限不足，仅管理员可使用终端 | 403 |
| TERM_007 | 会话因空闲超时被关闭 | 408 |


## 正确性属性

*正确性属性是一种在系统所有有效执行中都应成立的特征或行为——本质上是关于系统应该做什么的形式化陈述。属性作为人类可读规范与机器可验证正确性保证之间的桥梁。*

### Property 1：会话创建注册一致性

*For any* 运行中的容器和有效的 shell 类型，创建终端会话后，Session_Manager 的活跃会话列表中应包含该会话，且会话信息（sessionId、containerId、shell）与创建请求一致。

**Validates: Requirements 1.1, 1.6**

### Property 2：Shell 选择正确性

*For any* 有效的 shell 类型（/bin/bash、/bin/sh、/bin/zsh），当管理员指定该 shell 创建终端会话时，创建的 Exec_Instance 应使用该指定的 shell 作为执行命令。

**Validates: Requirements 1.2**

### Property 3：Shell 自动检测优先级

*For any* 容器中可用的 shell 集合，当未指定 shell 时，DetectShell 应返回优先级最高的可用 shell（/bin/bash 优先于 /bin/sh），且返回的 shell 一定在可用集合中。

**Validates: Requirements 1.3**

### Property 4：终端数据编码 Round-Trip

*For any* 包含任意字节（含 ANSI 转义序列和 UTF-8 多字节字符）的二进制数据，经过 Base64 编码传输后再解码，应得到与原始数据完全相同的字节序列。

**Validates: Requirements 2.3**

### Property 5：会话数据隔离

*For any* 两个不同的活跃终端会话，向会话 A 写入的输入数据不应出现在会话 B 的输出流中，且会话 B 的输出数据不应被路由到会话 A。

**Validates: Requirements 2.4**

### Property 6：多会话注册与查询一致性

*For any* 一组终端会话注册操作序列，Session_Manager 的 GetAllSessions 返回的会话数量应等于已注册且未注销的会话数量，且每个返回的会话应包含完整的 sessionId、containerId、containerName、shell 和 createdAt 信息。

**Validates: Requirements 4.1, 4.2**

### Property 7：会话关闭完整清理

*For any* 活跃的终端会话，关闭该会话后，Session_Manager 的活跃列表中不应包含该会话，且该会话的历史缓冲区应被清空（GetHistory 返回空数组）。

**Validates: Requirements 4.4, 4.5, 7.3**

### Property 8：环形缓冲区不变量

*For any* 写入环形缓冲区的字节序列，缓冲区的 Count 不应超过其 Capacity（50KB），且 ToArray 返回的数据应是最近写入的数据的尾部（即当总写入量超过容量时，保留的是最后写入的 Capacity 字节）。

**Validates: Requirements 7.1, 7.4**

### Property 9：指数退避算法正确性

*For any* 重试次数 n（n >= 0），计算的重连延迟应等于 min(3000 * 2^n, 30000) 毫秒，且延迟值始终在 [3000, 30000] 的范围内。

**Validates: Requirements 5.3**

### Property 10：管理员权限验证

*For any* 用户角色，只有具备 Admin 角色的已认证用户才能成功建立 Terminal_Hub 的 WebSocket 连接，非 Admin 角色或未认证用户的连接请求应被拒绝。

**Validates: Requirements 6.1**

### Property 11：终端操作审计完整性

*For any* 终端会话的创建和关闭操作，审计日志应包含所有必需字段：创建时包含 userId、containerId、shell、操作时间；关闭时包含 userId、sessionId、会话持续时间、关闭原因。

**Validates: Requirements 6.3, 6.4**

### Property 12：空闲超时管理

*For any* 终端会话，如果最后活动时间距当前时间超过 30 分钟，该会话应被标记为空闲；如果超过 35 分钟（30 分钟空闲 + 5 分钟警告期）仍无活动，该会话应被自动关闭。

**Validates: Requirements 9.1, 9.3**

## 错误处理

### 后端错误处理策略

| 场景 | 错误码 | 处理方式 |
|------|--------|----------|
| 容器未运行 | TERM_001 | 返回 400，提示用户先启动容器 |
| Docker 不可用 | TERM_002 | 返回 503，建议检查 Docker 服务状态 |
| 会话不存在 | TERM_003 | 返回 404，可能会话已过期 |
| 会话已关闭 | TERM_004 | 返回 410，提示创建新会话 |
| Shell 不可用 | TERM_005 | 返回 400，回退到 /bin/sh 或提示用户选择其他 shell |
| 权限不足 | TERM_006 | 返回 403，拒绝非管理员访问 |
| 空闲超时 | TERM_007 | 通过 SignalR 通知客户端，自动关闭会话 |

### Docker exec 流异常处理

```
1. exec 流意外断开 → 标记会话为 disconnected → 通知前端 → 等待重连或超时清理
2. Docker Engine 重启 → 所有 exec 实例失效 → 批量通知前端 → 清理所有会话
3. 容器被停止/删除 → 对应 exec 失效 → 通知前端会话已终止 → 清理会话
```

### 前端错误处理策略

```
1. SignalR 连接失败 → 显示连接错误提示 → 自动重试（指数退避）
2. 会话创建失败 → Toast 提示错误信息 → 允许用户重试
3. 数据传输错误 → 在终端中显示错误信息 → 不中断会话
4. 重连失败（超过最大重试次数）→ 显示手动重连按钮
```

## 测试策略

### 测试框架选择

**后端测试**：
- 单元测试框架：xUnit 2.x
- Mock 框架：NSubstitute 5.x
- 属性测试框架：FsCheck 3.x（通过 FsCheck.Xunit 集成）
- 断言库：FluentAssertions 7.x

**前端测试**：
- 单元测试框架：Vitest 3.x
- 组件测试：React Testing Library
- 属性测试框架：fast-check 4.x
- Mock：vitest 内置 mock

### 属性测试配置

- 每个属性测试最少运行 100 次迭代
- 每个属性测试必须通过注释引用设计文档中的属性编号
- 标签格式：**Feature: container-terminal, Property {number}: {property_text}**
- 每个正确性属性对应一个独立的属性测试

### 测试分层

**单元测试（后端）**：
- RingBuffer 的边界条件（空缓冲区、单字节写入、恰好满容量）
- TerminalSession 模型的字段验证
- Shell 检测的边界情况（容器无任何 shell）
- 错误码返回的正确性
- 审计日志字段完整性

**属性测试（后端）**：
- Property 3：Shell 自动检测优先级（FsCheck 生成随机 shell 可用集合）
- Property 4：数据编码 Round-Trip（FsCheck 生成随机字节数组）
- Property 6：多会话注册与查询一致性（FsCheck 生成随机注册/注销操作序列）
- Property 7：会话关闭完整清理（FsCheck 生成随机会话后关闭验证）
- Property 8：环形缓冲区不变量（FsCheck 生成随机字节序列写入）
- Property 11：审计日志完整性（FsCheck 生成随机会话参数）
- Property 12：空闲超时管理（FsCheck 生成随机时间间隔）

**属性测试（前端）**：
- Property 9：指数退避算法正确性（fast-check 生成随机重试次数）

**单元测试（前端）**：
- Terminal_Store 的状态管理（添加/移除/更新会话）
- useTerminalHub Hook 的连接状态管理
- 终端主题适配逻辑

**集成测试**：
- Property 1：会话创建注册一致性（mock DockerClient）
- Property 2：Shell 选择正确性（mock DockerClient）
- Property 5：会话数据隔离（mock DockerClient，多会话并发）
- Property 10：管理员权限验证（mock 认证中间件）
