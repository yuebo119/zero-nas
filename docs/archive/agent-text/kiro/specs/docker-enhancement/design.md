# 设计文档：Docker 管理页面增强

## 概述

本设计文档描述 Docker 管理页面的增强功能实现方案，包括容器终端、Docker Compose 支持、创建容器向导等功能。

## 架构

### 组件架构

```
Docker 管理页面
├── DockerStatsCards (统计卡片)
├── Tabs
│   ├── ContainerTab (容器标签页)
│   │   ├── ContainerToolbar (工具栏：搜索、筛选、批量操作)
│   │   ├── ContainerList (容器列表)
│   │   │   └── ContainerDetailPanel (容器详情面板)
│   │   └── ContainerTerminalDialog (容器终端对话框)
│   ├── ImageTab (镜像标签页)
│   │   ├── ImageToolbar (工具栏：搜索、拉取)
│   │   └── ImageList (镜像列表)
│   ├── NetworkTab (网络标签页)
│   │   └── NetworkList (网络列表)
│   └── VolumeTab (卷标签页)
│       └── VolumeList (卷列表)
├── CreateContainerDialog (创建容器对话框)
├── PullImageDialog (拉取镜像对话框 - 增强版)
└── ComposeDeployDialog (Compose 部署对话框)
```

### 后端 API 扩展

```
/api/v1/docker
├── /status                    GET    检查 Docker 状态
├── /stats                     GET    获取统计概览
├── /containers                GET    获取容器列表
├── /containers                POST   创建容器
├── /containers/{id}           GET    获取容器详情
├── /containers/{id}/start     POST   启动容器
├── /containers/{id}/stop      POST   停止容器
├── /containers/{id}/restart   POST   重启容器
├── /containers/{id}           DELETE 删除容器
├── /containers/{id}/logs      GET    获取容器日志
├── /containers/{id}/exec      POST   创建执行实例 (新增)
├── /containers/{id}/stats     GET    获取容器资源使用
├── /containers/batch          POST   批量操作容器 (新增)
├── /images                    GET    获取镜像列表
├── /images/pull               POST   拉取镜像
├── /images/search             GET    搜索镜像 (新增)
├── /images/{id}               DELETE 删除镜像
├── /images/prune              POST   清理未使用镜像
├── /networks                  GET    获取网络列表 (新增)
├── /networks                  POST   创建网络 (新增)
├── /networks/{id}             GET    获取网络详情 (新增)
├── /networks/{id}             DELETE 删除网络 (新增)
├── /volumes                   GET    获取卷列表 (新增)
├── /volumes                   POST   创建卷 (新增)
├── /volumes/{id}              GET    获取卷详情 (新增)
├── /volumes/{id}              DELETE 删除卷 (新增)
└── /compose/deploy            POST   部署 Compose 文件 (新增)
```

### SignalR Hub (容器终端)

```csharp
public class DockerTerminalHub : Hub
{
    // 连接到容器终端
    Task ConnectToContainer(string containerId, string shell = "/bin/sh");
    
    // 发送输入到容器
    Task SendInput(string input);
    
    // 调整终端大小
    Task ResizeTerminal(int cols, int rows);
    
    // 断开连接
    Task Disconnect();
}
```

## 组件设计

### 1. ContainerTerminalDialog 组件

```typescript
interface ContainerTerminalDialogProps {
  containerId: string;
  containerName: string;
  open: boolean;
  onOpenChange: (open: boolean) => void;
}
```

使用 xterm.js 库实现终端 UI，通过 SignalR 与后端通信。

### 2. CreateContainerDialog 组件

```typescript
interface CreateContainerFormData {
  name: string;
  image: string;
  ports: PortMapping[];
  environment: EnvironmentVariable[];
  volumes: VolumeMount[];
  autoStart: boolean;
  networkMode?: string;
  restartPolicy?: string;
}
```

分步表单：基本信息 → 端口映射 → 环境变量 → 卷挂载 → 确认

### 3. ContainerDetailPanel 组件

可展开的详情面板，显示：
- 基本信息（ID、镜像、状态、创建时间）
- 端口映射
- 环境变量
- 卷挂载
- 网络配置
- 资源限制

### 4. ComposeDeployDialog 组件

```typescript
interface ComposeDeployDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
}
```

支持上传文件或粘贴 YAML 内容，预览服务列表后部署。

### 5. NetworkList 组件

```typescript
interface Network {
  id: string;
  name: string;
  driver: string;
  scope: string;
  containers: number;
  created: string;
}
```

### 6. VolumeList 组件

```typescript
interface Volume {
  name: string;
  driver: string;
  mountpoint: string;
  size: number;
  created: string;
  inUse: boolean;
}
```

## 数据模型扩展

### 前端类型

```typescript
// 容器详情
interface ContainerDetail extends Container {
  config: {
    hostname: string;
    user: string;
    workingDir: string;
    entrypoint: string[];
    cmd: string[];
    env: string[];
  };
  networkSettings: {
    networks: Record<string, NetworkInfo>;
    ports: Record<string, PortBinding[]>;
  };
  mounts: Mount[];
  hostConfig: {
    memory: number;
    cpuShares: number;
    restartPolicy: RestartPolicy;
  };
}

// 网络
interface DockerNetwork {
  id: string;
  name: string;
  driver: string;
  scope: string;
  ipam: {
    driver: string;
    config: { subnet: string; gateway: string }[];
  };
  containers: Record<string, { name: string; ipv4Address: string }>;
  created: string;
}

// 卷
interface DockerVolume {
  name: string;
  driver: string;
  mountpoint: string;
  labels: Record<string, string>;
  scope: string;
  created: string;
  status?: { size: number };
}

// 镜像搜索结果
interface ImageSearchResult {
  name: string;
  description: string;
  starCount: number;
  isOfficial: boolean;
  isAutomated: boolean;
}

// Compose 部署请求
interface ComposeDeployRequest {
  content: string;
  projectName?: string;
}
```

### 后端 DTO

```csharp
// 容器详情 DTO
public record ContainerDetailDto(
    string Id,
    string Name,
    string Image,
    string State,
    string Status,
    DateTime Created,
    ContainerConfigDto Config,
    NetworkSettingsDto NetworkSettings,
    IReadOnlyList<MountDto> Mounts,
    HostConfigDto HostConfig
);

// 网络 DTO
public record NetworkDto(
    string Id,
    string Name,
    string Driver,
    string Scope,
    int ContainerCount,
    DateTime Created
);

// 卷 DTO
public record VolumeDto(
    string Name,
    string Driver,
    string Mountpoint,
    long Size,
    DateTime Created,
    bool InUse
);

// 镜像搜索结果 DTO
public record ImageSearchResultDto(
    string Name,
    string Description,
    int StarCount,
    bool IsOfficial,
    bool IsAutomated
);

// 批量操作请求
public record BatchContainerOperationRequest(
    IReadOnlyList<string> ContainerIds,
    string Operation // start, stop, restart, remove
);
```

## 正确性属性

### Property 1: 容器终端连接稳定性

*对于任意* 有效的容器 ID，建立终端连接后，用户输入的命令应在 500ms 内得到响应。

**Validates: Requirements 1.2, 1.3**

### Property 2: 创建容器配置完整性

*对于任意* 有效的容器配置，创建的容器应包含所有指定的端口映射、环境变量和卷挂载。

**Validates: Requirements 2.3, 2.4, 2.5**

### Property 3: 容器详情数据一致性

*对于任意* 容器，详情面板显示的配置信息应与实际容器配置完全一致。

**Validates: Requirements 3.2, 3.3, 3.4, 3.5**

### Property 4: Compose 部署完整性

*对于任意* 有效的 Compose 文件，部署后应创建文件中定义的所有服务。

**Validates: Requirements 4.5**

### Property 5: 镜像搜索结果相关性

*对于任意* 搜索关键词，返回的镜像列表应包含名称或描述中包含该关键词的镜像。

**Validates: Requirements 5.1, 5.2**

### Property 6: 批量操作原子性

*对于任意* 批量操作请求，操作应对所有指定的容器执行，并返回每个容器的操作结果。

**Validates: Requirements 8.6**
