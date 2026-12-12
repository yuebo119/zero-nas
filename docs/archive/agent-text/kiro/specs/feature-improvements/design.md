# 设计文档

## 概述

本文档描述 Nexus NAS 系统功能改进的技术设计方案，涵盖仪表盘数据加载、文件管理增强、媒体中心改进和用户管理优化四大模块。

## 架构设计

### 系统架构

```
┌─────────────────────────────────────────────────────────────────┐
│                        前端 (Next.js 15)                         │
├─────────────┬─────────────┬─────────────┬─────────────┬─────────┤
│  Dashboard  │ FileExplorer│ MediaCenter │ UserManager │ Settings│
│   仪表盘    │  文件管理   │  媒体中心   │  用户管理   │  设置   │
└──────┬──────┴──────┬──────┴──────┬──────┴──────┬──────┴────┬────┘
       │             │             │             │           │
       ▼             ▼             ▼             ▼           ▼
┌─────────────────────────────────────────────────────────────────┐
│                     API 层 (ASP.NET Core)                        │
├─────────────┬─────────────┬─────────────┬─────────────┬─────────┤
│ SystemAPI   │  FileAPI    │  MediaAPI   │  UserAPI    │SettingsAPI│
└──────┬──────┴──────┬──────┴──────┬──────┴──────┬──────┴────┬────┘
       │             │             │             │           │
       ▼             ▼             ▼             ▼           ▼
┌─────────────────────────────────────────────────────────────────┐
│                      服务层 (Core Services)                      │
├─────────────┬─────────────┬─────────────┬─────────────┬─────────┤
│SystemService│ FileService │MediaService │ UserService │SettingsService│
└──────┬──────┴──────┬──────┴──────┬──────┴──────┬──────┴────┬────┘
       │             │             │             │           │
       ▼             ▼             ▼             ▼           ▼
┌─────────────────────────────────────────────────────────────────┐
│                      数据层 (Infrastructure)                     │
├─────────────────────────────────────────────────────────────────┤
│  SQLite Database  │  File System  │  Settings Repository        │
└─────────────────────────────────────────────────────────────────┘
```

## 模块设计

### 1. 仪表盘数据加载模块

#### 1.1 后端 API 设计

**系统状态 API 增强**

```csharp
// GET /api/v1/system/status
public class SystemStatusResponse
{
    public string Version { get; set; }
    public long Uptime { get; set; }
    public string Status { get; set; }  // healthy, warning, error
    public SystemComponents Components { get; set; }
    public SystemResources Resources { get; set; }
}

public class SystemComponents
{
    public string Database { get; set; }  // connected, disconnected
    public string Storage { get; set; }   // available, unavailable
    public string AiService { get; set; } // running, stopped
}

public class SystemResources
{
    public CpuInfo Cpu { get; set; }
    public MemoryInfo Memory { get; set; }
    public DiskInfo Disk { get; set; }
    public NetworkInfo Network { get; set; }
}
```

**存储分布 API**

```csharp
// GET /api/v1/system/storage-distribution
public class StorageDistributionResponse
{
    public List<StorageCategory> Categories { get; set; }
}

public class StorageCategory
{
    public string Type { get; set; }    // images, videos, documents, others
    public string Label { get; set; }
    public long Size { get; set; }
    public double Percent { get; set; }
}
```

#### 1.2 前端组件设计

- **useSystemStatus Hook**: 封装系统状态 API 调用，支持自动刷新
- **StatsCard 组件**: 显示单个资源指标，支持加载状态和错误状态
- **StorageChart 组件**: 从 API 获取真实数据，移除模拟数据
- **ResourceAlerts 组件**: 根据阈值显示资源告警

### 2. 文件预览模块

#### 2.1 后端 API 设计

```csharp
// GET /api/v1/files/{id}/preview
// 返回文件预览 URL 或流

// GET /api/v1/files/{id}/thumbnail
// 返回缩略图
```

#### 2.2 前端组件设计

**FilePreview 组件增强**

```typescript
interface FilePreviewProps {
  file: FileItem;
  files: FileItem[];  // 用于前后导航
  onClose: () => void;
  onNavigate: (file: FileItem) => void;
  onDownload: (file: FileItem) => void;
}
```

支持的预览类型：
- 图片: jpg, png, gif, webp, svg (使用 img 标签 + 缩放/旋转控制)
- 视频: mp4, webm, mov (使用 video 标签 + 播放控制)
- PDF: 使用 iframe 或 PDF.js
- 文本: txt, md, json, xml (代码高亮显示)

### 3. 文件管理导航栏模块

#### 3.1 面包屑导航组件

```typescript
interface BreadcrumbItem {
  id: string | null;
  name: string;
  path: string;
}

interface BreadcrumbsProps {
  items: BreadcrumbItem[];
  rootName?: string;
  maxVisible?: number;  // 最大可见项数，超出则折叠
  onNavigate: (id: string | null) => void;
}
```

#### 3.2 路径折叠逻辑

当路径层级超过 `maxVisible` 时：
1. 保留第一项（根目录）
2. 显示省略号下拉菜单（包含中间路径）
3. 保留最后两项（当前目录及父目录）

### 4. 可配置根目录模块

#### 4.1 后端 API 设计

```csharp
// GET /api/v1/settings/root-directory
public class RootDirectoryResponse
{
    public string Path { get; set; }
    public bool IsConfigured { get; set; }
}

// POST /api/v1/settings/root-directory
public class SetRootDirectoryRequest
{
    public string Path { get; set; }
}

// POST /api/v1/settings/validate-path
public class ValidatePathRequest
{
    public string Path { get; set; }
}

public class ValidatePathResponse
{
    public bool IsValid { get; set; }
    public bool IsAccessible { get; set; }
    public string ErrorMessage { get; set; }
}
```

#### 4.2 前端组件设计

**RootDirectorySetup 组件**

```typescript
interface RootDirectorySetupProps {
  isOpen: boolean;
  currentPath?: string;
  onSave: (path: string) => void;
  onClose: () => void;
}
```

### 5. 文件同步模块

#### 5.1 后端 API 设计

```csharp
// POST /api/v1/files/sync
public class SyncRequest
{
    public string DirectoryPath { get; set; }
    public bool Recursive { get; set; }
}

// GET /api/v1/files/sync/status/{taskId}
public class SyncStatusResponse
{
    public string TaskId { get; set; }
    public string Status { get; set; }  // pending, running, completed, failed
    public int TotalFiles { get; set; }
    public int ProcessedFiles { get; set; }
    public int AddedFiles { get; set; }
    public int RemovedFiles { get; set; }
    public int UpdatedFiles { get; set; }
    public List<string> Errors { get; set; }
}
```

#### 5.2 同步逻辑

```
1. 扫描物理目录获取文件列表
2. 查询数据库获取已记录的文件列表
3. 对比两个列表：
   - 物理存在但数据库不存在 → 添加到数据库
   - 数据库存在但物理不存在 → 从数据库删除
   - 两者都存在但属性不同 → 更新数据库记录
4. 返回同步结果摘要
```

### 6. 文件分享模块

#### 6.1 数据模型

```csharp
public class ShareLink
{
    public string Id { get; set; }
    public string Token { get; set; }  // 分享链接的唯一标识
    public string FileId { get; set; }
    public string UserId { get; set; }
    public string Password { get; set; }  // 可选，加密存储
    public DateTime? ExpiresAt { get; set; }
    public int? MaxDownloads { get; set; }
    public int DownloadCount { get; set; }
    public DateTime CreatedAt { get; set; }
}
```

#### 6.2 后端 API 设计

```csharp
// POST /api/v1/shares
public class CreateShareRequest
{
    public string FileId { get; set; }
    public int? ExpirationDays { get; set; }  // null = 永不过期
    public string Password { get; set; }
    public int? MaxDownloads { get; set; }
}

// GET /api/v1/shares
// 获取当前用户的所有分享链接

// DELETE /api/v1/shares/{id}
// 删除分享链接

// GET /api/v1/s/{token}
// 访问分享链接（公开接口）

// POST /api/v1/s/{token}/verify
// 验证分享密码

// GET /api/v1/s/{token}/download
// 下载分享文件
```

#### 6.3 前端组件设计

**ShareDialog 组件**

```typescript
interface ShareDialogProps {
  isOpen: boolean;
  file: FileItem;
  onClose: () => void;
  onShare: (options: ShareOptions) => void;
}

interface ShareOptions {
  expirationDays: number | null;
  password?: string;
  maxDownloads?: number;
}
```

### 7. 文件多选与批量操作模块

#### 7.1 状态管理

```typescript
interface FileSelectionState {
  selectedIds: Set<string>;
  selectAll: boolean;
  clipboard: {
    items: FileItem[];
    operation: 'copy' | 'cut' | null;
  };
}
```

#### 7.2 批量下载 API

```csharp
// POST /api/v1/files/batch-download
public class BatchDownloadRequest
{
    public List<string> FileIds { get; set; }
}

// 返回 ZIP 文件流
```

### 8. 媒体中心目录配置模块

#### 8.1 后端 API 设计

```csharp
// GET /api/v1/media/directories
public class MediaDirectoriesResponse
{
    public bool IsConfigured { get; set; }
    public List<MediaDirectory> Directories { get; set; }
}

public class MediaDirectory
{
    public string Id { get; set; }
    public string Path { get; set; }
    public string Type { get; set; }  // photos, videos, all
    public DateTime LastScanned { get; set; }
}

// POST /api/v1/media/directories
public class AddMediaDirectoryRequest
{
    public string Path { get; set; }
    public string Type { get; set; }
}
```

#### 8.2 前端组件设计

**MediaDirectorySetup 组件**

```typescript
interface MediaDirectorySetupProps {
  isOpen: boolean;
  directories: MediaDirectory[];
  onSave: (directories: MediaDirectory[]) => void;
  onClose: () => void;
}
```

### 9. 媒体文件扫描与分组模块

#### 9.1 后端 API 设计

```csharp
// POST /api/v1/media/scan
public class ScanMediaRequest
{
    public string DirectoryId { get; set; }
}

// GET /api/v1/media/scan/status/{taskId}
public class ScanStatusResponse
{
    public string Status { get; set; }
    public int TotalFiles { get; set; }
    public int ProcessedFiles { get; set; }
    public int PhotosFound { get; set; }
    public int VideosFound { get; set; }
}

// GET /api/v1/media?groupBy=date|folder
public class MediaListResponse
{
    public List<MediaGroup> Groups { get; set; }
}

public class MediaGroup
{
    public string Key { get; set; }  // 日期或文件夹名
    public string Label { get; set; }
    public List<MediaItem> Items { get; set; }
}
```

### 10. 用户管理操作按钮模块

#### 10.1 后端 API 设计

```csharp
// PUT /api/v1/users/{id}/status
public class UpdateUserStatusRequest
{
    public bool IsActive { get; set; }
}

// POST /api/v1/users/{id}/reset-password
public class ResetPasswordRequest
{
    public string NewPassword { get; set; }
}
```

#### 10.2 前端组件设计

**UserActionButtons 组件**

```typescript
interface UserActionButtonsProps {
  user: User;
  currentUserId: string;
  onEdit: (user: User) => void;
  onResetPassword: (user: User) => void;
  onToggleStatus: (user: User) => void;
  onDelete: (user: User) => void;
}
```

### 11. 用户管理多选操作模块

#### 11.1 后端 API 设计

```csharp
// POST /api/v1/users/batch
public class BatchUserOperationRequest
{
    public List<string> UserIds { get; set; }
    public string Operation { get; set; }  // enable, disable, delete, change-role
    public string NewRole { get; set; }    // 仅 change-role 时需要
}

public class BatchOperationResponse
{
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
    public List<BatchOperationError> Errors { get; set; }
}
```

#### 11.2 前端组件设计

**UserBatchToolbar 组件**

```typescript
interface UserBatchToolbarProps {
  selectedCount: number;
  currentUserId: string;
  selectedUserIds: string[];
  onBatchEnable: () => void;
  onBatchDisable: () => void;
  onBatchDelete: () => void;
  onBatchChangeRole: (role: string) => void;
  onClearSelection: () => void;
}
```

## 数据流设计

### 仪表盘数据流

```
用户访问仪表盘
    │
    ▼
useSystemStatus Hook 调用 API
    │
    ├─── 成功 ──→ 更新状态 ──→ 渲染组件
    │
    └─── 失败 ──→ 显示错误 ──→ 提供重试按钮
    │
    ▼
每 5 秒自动刷新
```

### 文件同步数据流

```
用户点击同步按钮
    │
    ▼
调用 POST /api/v1/files/sync
    │
    ▼
后端创建同步任务，返回 taskId
    │
    ▼
前端轮询 GET /api/v1/files/sync/status/{taskId}
    │
    ├─── running ──→ 更新进度条
    │
    └─── completed ──→ 显示结果摘要 ──→ 刷新文件列表
```

## 错误处理

### 错误码定义

| 错误码 | 描述 |
|--------|------|
| PATH_NOT_FOUND | 路径不存在 |
| PATH_NOT_ACCESSIBLE | 路径无法访问 |
| SYNC_IN_PROGRESS | 同步任务正在进行中 |
| SHARE_EXPIRED | 分享链接已过期 |
| SHARE_PASSWORD_REQUIRED | 需要输入分享密码 |
| SHARE_MAX_DOWNLOADS | 已达最大下载次数 |
| BATCH_PARTIAL_FAILURE | 批量操作部分失败 |

## 测试策略

### 单元测试

- 文件同步逻辑测试
- 分享链接验证测试
- 批量操作逻辑测试

### 集成测试

- API 端点测试
- 数据库操作测试

### 前端测试

- 组件渲染测试
- 用户交互测试
- 错误状态测试
