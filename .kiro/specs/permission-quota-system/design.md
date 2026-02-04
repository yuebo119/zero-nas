# 设计文档

## 概述

本设计文档描述了 Nexus NAS 权限配额系统的技术实现方案。系统采用分层架构，后端使用 .NET 10 + EF Core 实现，前端使用 Next.js 15 + React 19 + Zustand 实现。核心设计目标是提供高性能、可扩展的权限控制和配额管理能力。

## 架构

### 整体架构图

```mermaid
graph TB
    subgraph Frontend["前端层 (Next.js 15)"]
        UI[用户界面组件]
        PermStore[权限状态 Store]
        QuotaStore[配额状态 Store]
        PermHook[usePermissions Hook]
        QuotaHook[useQuota Hook]
    end
    
    subgraph API["API 层 (ASP.NET Core)"]
        PermEndpoint[权限 API 端点]
        QuotaEndpoint[配额 API 端点]
        AuthMiddleware[权限验证中间件]
    end
    
    subgraph Core["核心业务层"]
        PermService[IPermissionService]
        QuotaService[IQuotaService]
        RoleService[IRoleService]
    end
    
    subgraph Infrastructure["基础设施层"]
        PermRepo[PermissionRepository]
        QuotaRepo[QuotaRepository]
        RoleRepo[RoleRepository]
        Cache[MemoryCache]
    end
    
    subgraph Data["数据层 (SQLite)"]
        RolesTable[(Roles)]
        UserQuotasTable[(UserQuotas)]
        FolderPermsTable[(FolderPermissions)]
        UsersTable[(Users)]
    end
    
    UI --> PermStore
    UI --> QuotaStore
    PermStore --> PermHook
    QuotaStore --> QuotaHook
    PermHook --> PermEndpoint
    QuotaHook --> QuotaEndpoint
    
    PermEndpoint --> AuthMiddleware
    QuotaEndpoint --> AuthMiddleware
    AuthMiddleware --> PermService
    AuthMiddleware --> QuotaService
    
    PermService --> RoleService
    PermService --> PermRepo
    QuotaService --> QuotaRepo
    RoleService --> RoleRepo
    
    PermRepo --> Cache
    QuotaRepo --> Cache
    RoleRepo --> Cache
    
    PermRepo --> FolderPermsTable
    QuotaRepo --> UserQuotasTable
    RoleRepo --> RolesTable
    QuotaRepo --> UsersTable
```

### 权限检查流程

```mermaid
sequenceDiagram
    participant Client as 前端
    participant API as API 端点
    participant Middleware as 权限中间件
    participant PermService as 权限服务
    participant Cache as 缓存
    participant DB as 数据库
    
    Client->>API: 请求资源操作
    API->>Middleware: 验证请求
    Middleware->>PermService: 检查功能权限
    PermService->>Cache: 查询缓存
    alt 缓存命中
        Cache-->>PermService: 返回权限数据
    else 缓存未命中
        PermService->>DB: 查询权限
        DB-->>PermService: 返回权限数据
        PermService->>Cache: 更新缓存
    end
    PermService-->>Middleware: 权限检查结果
    alt 有权限
        Middleware->>PermService: 检查资源权限
        PermService-->>Middleware: 资源权限结果
        alt 资源权限通过
            Middleware-->>API: 允许继续
            API-->>Client: 返回结果
        else 资源权限拒绝
            Middleware-->>Client: 403 权限不足
        end
    else 无权限
        Middleware-->>Client: 403 权限不足
    end
```

## 组件和接口

### 后端组件

#### 1. 角色枚举 (UserRole)

```csharp
/// <summary>
/// 用户角色枚举
/// 定义系统中的四级角色层级
/// </summary>
public enum UserRole
{
    /// <summary>
    /// 管理员 - 拥有所有权限，无存储限制
    /// </summary>
    Admin = 0,

    /// <summary>
    /// 高级用户 - 拥有大部分功能权限，500GB 存储
    /// </summary>
    Power = 1,

    /// <summary>
    /// 普通用户 - 基本功能权限，100GB 存储
    /// </summary>
    User = 2,

    /// <summary>
    /// 访客 - 只读权限，1GB 存储
    /// </summary>
    Guest = 3
}
```

#### 2. 功能权限枚举 (FeaturePermission)

```csharp
/// <summary>
/// 功能权限枚举（位标志）
/// 使用位运算支持权限组合
/// </summary>
[Flags]
public enum FeaturePermission : long
{
    None = 0,
    
    // 文件管理权限
    FileRead = 1 << 0,
    FileWrite = 1 << 1,
    FileDelete = 1 << 2,
    FileShare = 1 << 3,
    
    // 分享管理权限
    ShareCreate = 1 << 4,
    ShareManage = 1 << 5,
    
    // 下载中心权限
    DownloadView = 1 << 6,
    DownloadCreate = 1 << 7,
    DownloadManage = 1 << 8,
    
    // AI 相册权限
    AIAlbumView = 1 << 9,
    AIAlbumManage = 1 << 10,
    
    // Docker 管理权限
    DockerView = 1 << 11,
    DockerManage = 1 << 12,
    
    // 用户管理权限
    UserView = 1 << 13,
    UserCreate = 1 << 14,
    UserEdit = 1 << 15,
    UserDelete = 1 << 16,
    
    // 系统设置权限
    SettingsView = 1 << 17,
    SettingsEdit = 1 << 18,
    
    // 备份恢复权限
    BackupView = 1 << 19,
    BackupCreate = 1 << 20,
    BackupRestore = 1 << 21,
    
    // 审计日志权限
    AuditView = 1 << 22,
    AuditExport = 1 << 23,
    
    // 预定义角色权限组合
    AdminAll = ~None,
    PowerUser = FileRead | FileWrite | FileDelete | FileShare | 
                ShareCreate | ShareManage | 
                DownloadView | DownloadCreate | DownloadManage |
                AIAlbumView | AIAlbumManage,
    StandardUser = FileRead | FileWrite | FileDelete | FileShare |
                   ShareCreate | AIAlbumView,
    GuestUser = FileRead | ShareCreate
}
```

#### 3. 资源权限枚举 (ResourcePermission)

```csharp
/// <summary>
/// 资源权限枚举（位标志）
/// 用于文件/文件夹级别的权限控制
/// </summary>
[Flags]
public enum ResourcePermission
{
    None = 0,
    Read = 1 << 0,      // 读取权限
    Write = 1 << 1,     // 写入权限
    Delete = 1 << 2,    // 删除权限
    Share = 1 << 3,     // 分享权限
    Admin = 1 << 4,     // 管理权限（可授予他人权限）
    
    // 预定义组合
    ReadOnly = Read,
    ReadWrite = Read | Write,
    Full = Read | Write | Delete | Share,
    Owner = Read | Write | Delete | Share | Admin
}
```

#### 4. IPermissionService 接口

```csharp
/// <summary>
/// 权限服务接口
/// 提供功能权限和资源权限的检查与管理
/// </summary>
public interface IPermissionService
{
    /// <summary>
    /// 检查用户是否拥有指定的功能权限
    /// </summary>
    Task<bool> HasFeaturePermissionAsync(string userId, FeaturePermission permission);
    
    /// <summary>
    /// 检查用户是否拥有指定资源的操作权限
    /// </summary>
    Task<bool> HasResourcePermissionAsync(string userId, string resourceId, ResourcePermission permission);
    
    /// <summary>
    /// 获取用户的所有功能权限
    /// </summary>
    Task<FeaturePermission> GetUserFeaturePermissionsAsync(string userId);
    
    /// <summary>
    /// 获取用户对指定资源的权限
    /// </summary>
    Task<ResourcePermission> GetResourcePermissionAsync(string userId, string resourceId);
    
    /// <summary>
    /// 设置用户对指定文件夹的权限
    /// </summary>
    Task SetFolderPermissionAsync(string ownerId, string folderId, string targetUserId, ResourcePermission permission);
    
    /// <summary>
    /// 移除用户对指定文件夹的权限
    /// </summary>
    Task RemoveFolderPermissionAsync(string ownerId, string folderId, string targetUserId);
    
    /// <summary>
    /// 获取文件夹的所有权限设置
    /// </summary>
    Task<IEnumerable<FolderPermissionDto>> GetFolderPermissionsAsync(string folderId);
    
    /// <summary>
    /// 批量设置文件夹权限
    /// </summary>
    Task BatchSetFolderPermissionsAsync(string ownerId, IEnumerable<FolderPermissionRequest> requests);
}
```

#### 5. IQuotaService 接口

```csharp
/// <summary>
/// 配额服务接口
/// 提供存储配额的检查、消费和管理
/// </summary>
public interface IQuotaService
{
    /// <summary>
    /// 获取用户的配额信息
    /// </summary>
    Task<UserQuotaDto> GetUserQuotaAsync(string userId);
    
    /// <summary>
    /// 检查用户是否有足够的存储空间
    /// </summary>
    Task<QuotaCheckResult> CheckStorageQuotaAsync(string userId, long requiredBytes);
    
    /// <summary>
    /// 检查文件大小是否超过单文件限制
    /// </summary>
    Task<QuotaCheckResult> CheckSingleFileLimitAsync(string userId, long fileSize);
    
    /// <summary>
    /// 预检查上传（同时检查存储配额和单文件限制）
    /// </summary>
    Task<QuotaCheckResult> PreCheckUploadAsync(string userId, long fileSize);
    
    /// <summary>
    /// 消费存储空间（上传成功后调用）
    /// </summary>
    Task ConsumeStorageAsync(string userId, long bytes);
    
    /// <summary>
    /// 释放存储空间（删除文件后调用）
    /// </summary>
    Task ReleaseStorageAsync(string userId, long bytes);
    
    /// <summary>
    /// 更新用户配额设置
    /// </summary>
    Task UpdateUserQuotaAsync(string adminId, string userId, UpdateQuotaRequest request);
    
    /// <summary>
    /// 重新计算用户存储使用量
    /// </summary>
    Task<long> RecalculateStorageUsedAsync(string userId);
    
    /// <summary>
    /// 获取用户存储使用趋势（最近 30 天）
    /// </summary>
    Task<IEnumerable<StorageUsageTrendDto>> GetStorageUsageTrendAsync(string userId);
    
    /// <summary>
    /// 获取系统配额统计汇总
    /// </summary>
    Task<SystemQuotaStatsDto> GetSystemQuotaStatsAsync();
    
    /// <summary>
    /// 检查并发送配额警告通知
    /// </summary>
    Task CheckAndNotifyQuotaWarningsAsync();
}
```

#### 6. IRoleService 接口

```csharp
/// <summary>
/// 角色服务接口
/// 提供角色定义和默认配额的管理
/// </summary>
public interface IRoleService
{
    /// <summary>
    /// 获取角色的默认功能权限
    /// </summary>
    Task<FeaturePermission> GetRoleDefaultPermissionsAsync(UserRole role);
    
    /// <summary>
    /// 获取角色的默认配额设置
    /// </summary>
    Task<RoleQuotaDefaults> GetRoleQuotaDefaultsAsync(UserRole role);
    
    /// <summary>
    /// 获取所有角色定义
    /// </summary>
    Task<IEnumerable<RoleDefinitionDto>> GetAllRolesAsync();
    
    /// <summary>
    /// 更新角色定义（仅管理员）
    /// </summary>
    Task UpdateRoleDefinitionAsync(UserRole role, UpdateRoleRequest request);
}
```

### 前端组件

#### 1. 权限状态 Store (permissionStore.ts)

```typescript
interface PermissionState {
  // 当前用户的功能权限
  featurePermissions: FeaturePermission[];
  // 当前用户的角色
  role: UserRole;
  // 权限加载状态
  isLoading: boolean;
  // 权限加载错误
  error: string | null;
  
  // Actions
  loadPermissions: () => Promise<void>;
  hasFeaturePermission: (permission: FeaturePermission) => boolean;
  hasAnyPermission: (permissions: FeaturePermission[]) => boolean;
  hasAllPermissions: (permissions: FeaturePermission[]) => boolean;
  clearPermissions: () => void;
}
```

#### 2. 配额状态 Store (quotaStore.ts)

```typescript
interface QuotaState {
  // 当前用户的配额信息
  quota: UserQuota | null;
  // 配额加载状态
  isLoading: boolean;
  // 配额加载错误
  error: string | null;
  
  // Actions
  loadQuota: () => Promise<void>;
  refreshQuota: () => Promise<void>;
  checkUploadQuota: (fileSize: number) => Promise<QuotaCheckResult>;
  clearQuota: () => void;
}
```

#### 3. usePermissions Hook

```typescript
interface UsePermissionsReturn {
  // 权限数据
  permissions: FeaturePermission[];
  role: UserRole;
  isLoading: boolean;
  error: string | null;
  
  // 权限检查方法
  can: (permission: FeaturePermission) => boolean;
  canAny: (permissions: FeaturePermission[]) => boolean;
  canAll: (permissions: FeaturePermission[]) => boolean;
  
  // 角色检查方法
  isAdmin: boolean;
  isPower: boolean;
  isUser: boolean;
  isGuest: boolean;
}
```

#### 4. useQuota Hook

```typescript
interface UseQuotaReturn {
  // 配额数据
  quota: UserQuota | null;
  isLoading: boolean;
  error: string | null;
  
  // 配额信息
  storageLimit: number;
  storageUsed: number;
  storageAvailable: number;
  usagePercent: number;
  singleFileLimit: number;
  isUnlimited: boolean;
  
  // 配额检查方法
  canUpload: (fileSize: number) => boolean;
  isNearLimit: boolean;  // > 80%
  isAtLimit: boolean;    // > 95%
  
  // 刷新方法
  refresh: () => Promise<void>;
}
```

## 数据模型

### 数据库表设计

#### 1. Roles 表

```sql
CREATE TABLE Roles (
    Id TEXT PRIMARY KEY,
    Name TEXT NOT NULL UNIQUE,
    DisplayName TEXT NOT NULL,
    Description TEXT,
    Permissions INTEGER NOT NULL DEFAULT 0,  -- FeaturePermission 位标志
    DefaultStorageLimit BIGINT NOT NULL,     -- 默认存储配额（字节）
    DefaultSingleFileLimit BIGINT NOT NULL,  -- 默认单文件限制（字节）
    IsSystem BOOLEAN NOT NULL DEFAULT 0,     -- 是否为系统内置角色
    CreatedAt DATETIME DEFAULT CURRENT_TIMESTAMP,
    UpdatedAt DATETIME DEFAULT CURRENT_TIMESTAMP
);

-- 初始化系统角色
INSERT INTO Roles (Id, Name, DisplayName, Description, Permissions, DefaultStorageLimit, DefaultSingleFileLimit, IsSystem) VALUES
('role-admin', 'Admin', '管理员', '系统管理员，拥有所有权限', -1, -1, -1, 1),
('role-power', 'Power', '高级用户', '高级用户，拥有大部分功能权限', 2047, 536870912000, 10737418240, 1),
('role-user', 'User', '普通用户', '普通用户，基本功能权限', 527, 107374182400, 2147483648, 1),
('role-guest', 'Guest', '访客', '访客用户，只读权限', 17, 1073741824, 104857600, 1);
```

#### 2. UserQuotas 表

```sql
CREATE TABLE UserQuotas (
    Id TEXT PRIMARY KEY,
    UserId TEXT NOT NULL UNIQUE REFERENCES Users(Id) ON DELETE CASCADE,
    StorageLimit BIGINT NOT NULL,            -- 存储配额（字节），-1 表示无限
    StorageUsed BIGINT NOT NULL DEFAULT 0,   -- 已用存储（字节）
    SingleFileLimit BIGINT NOT NULL,         -- 单文件限制（字节），-1 表示无限
    FileCountLimit INTEGER,                  -- 文件数量限制，NULL 表示无限
    UnlimitedStorage BOOLEAN NOT NULL DEFAULT 0,  -- 无限存储标志
    LastCalculatedAt DATETIME,               -- 最后计算时间
    CreatedAt DATETIME DEFAULT CURRENT_TIMESTAMP,
    UpdatedAt DATETIME DEFAULT CURRENT_TIMESTAMP
);

-- 索引
CREATE INDEX IX_UserQuotas_UserId ON UserQuotas(UserId);
CREATE INDEX IX_UserQuotas_StorageUsed ON UserQuotas(StorageUsed);
```

#### 3. FolderPermissions 表

```sql
CREATE TABLE FolderPermissions (
    Id TEXT PRIMARY KEY,
    FolderId TEXT NOT NULL REFERENCES FileItems(Id) ON DELETE CASCADE,
    UserId TEXT NOT NULL REFERENCES Users(Id) ON DELETE CASCADE,
    Permission INTEGER NOT NULL DEFAULT 0,   -- ResourcePermission 位标志
    GrantedBy TEXT NOT NULL REFERENCES Users(Id),
    CreatedAt DATETIME DEFAULT CURRENT_TIMESTAMP,
    UpdatedAt DATETIME DEFAULT CURRENT_TIMESTAMP,
    
    UNIQUE(FolderId, UserId)
);

-- 索引
CREATE INDEX IX_FolderPermissions_FolderId ON FolderPermissions(FolderId);
CREATE INDEX IX_FolderPermissions_UserId ON FolderPermissions(UserId);
CREATE INDEX IX_FolderPermissions_FolderUser ON FolderPermissions(FolderId, UserId);
```

#### 4. StorageUsageHistory 表（用于趋势统计）

```sql
CREATE TABLE StorageUsageHistory (
    Id TEXT PRIMARY KEY,
    UserId TEXT NOT NULL REFERENCES Users(Id) ON DELETE CASCADE,
    StorageUsed BIGINT NOT NULL,
    RecordedAt DATE NOT NULL,
    
    UNIQUE(UserId, RecordedAt)
);

-- 索引
CREATE INDEX IX_StorageUsageHistory_UserId ON StorageUsageHistory(UserId);
CREATE INDEX IX_StorageUsageHistory_RecordedAt ON StorageUsageHistory(RecordedAt);
```

### 实体类设计

#### 1. Role 实体

```csharp
public class Role
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public FeaturePermission Permissions { get; set; }
    public long DefaultStorageLimit { get; set; }
    public long DefaultSingleFileLimit { get; set; }
    public bool IsSystem { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
```

#### 2. UserQuota 实体

```csharp
public class UserQuota
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string UserId { get; set; } = string.Empty;
    public long StorageLimit { get; set; }
    public long StorageUsed { get; set; }
    public long SingleFileLimit { get; set; }
    public int? FileCountLimit { get; set; }
    public bool UnlimitedStorage { get; set; }
    public DateTime? LastCalculatedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    
    // 导航属性
    public User User { get; set; } = null!;
    
    // 计算属性
    public long StorageAvailable => UnlimitedStorage || StorageLimit < 0 
        ? long.MaxValue 
        : Math.Max(0, StorageLimit - StorageUsed);
    
    public double UsagePercent => UnlimitedStorage || StorageLimit <= 0 
        ? 0 
        : (double)StorageUsed / StorageLimit * 100;
}
```

#### 3. FolderPermission 实体

```csharp
public class FolderPermission
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string FolderId { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public ResourcePermission Permission { get; set; }
    public string GrantedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    
    // 导航属性
    public FileItem Folder { get; set; } = null!;
    public User User { get; set; } = null!;
    public User Grantor { get; set; } = null!;
}
```

### DTO 设计

#### 1. UserQuotaDto

```csharp
public record UserQuotaDto(
    string UserId,
    long StorageLimit,
    long StorageUsed,
    long StorageAvailable,
    double UsagePercent,
    long SingleFileLimit,
    int? FileCountLimit,
    bool UnlimitedStorage,
    DateTime? LastCalculatedAt
);
```

#### 2. QuotaCheckResult

```csharp
public record QuotaCheckResult(
    bool IsAllowed,
    string? ErrorCode,
    string? ErrorMessage,
    long? RequiredSpace,
    long? AvailableSpace,
    long? MaxAllowedSize
);
```

#### 3. FolderPermissionDto

```csharp
public record FolderPermissionDto(
    string FolderId,
    string FolderName,
    string UserId,
    string Username,
    ResourcePermission Permission,
    string GrantedBy,
    DateTime CreatedAt
);
```



## 正确性属性

*正确性属性是一种特征或行为，应该在系统的所有有效执行中保持为真——本质上是关于系统应该做什么的形式化陈述。属性作为人类可读规范和机器可验证正确性保证之间的桥梁。*

### Property 1: 角色层级完整性

*对于任意* 角色枚举值，系统应该支持且仅支持四种角色：Admin、Power、User、Guest，且角色层级顺序为 Admin < Power < User < Guest（数值递增表示权限递减）。

**验证: 需求 1.1**

### Property 2: 角色默认配置完整性

*对于任意* 角色，系统应该为其定义默认的功能权限集合和存储配额策略，且这些默认值应该是非空的、有效的。

**验证: 需求 1.2, 1.3**

### Property 3: 用户创建时角色配置继承

*对于任意* 新创建的用户和指定的角色，用户的初始功能权限应该等于角色的默认权限，用户的初始配额应该等于角色的默认配额。

**验证: 需求 1.4**

### Property 4: 角色变更时权限更新配额保留

*对于任意* 用户角色变更操作，变更后用户的功能权限应该更新为新角色的默认权限，但用户的自定义配额设置（如果有）应该保持不变。

**验证: 需求 1.5**

### Property 5: 角色权限矩阵正确性

*对于任意* 角色和功能权限组合，权限检查结果应该符合预定义的权限矩阵：
- Admin 拥有所有权限
- Power 拥有文件管理、分享、下载中心、AI相册权限，但没有用户管理、系统设置、备份恢复、审计日志权限
- User 拥有文件管理、分享、AI相册基本权限，但没有下载中心、Docker管理、用户管理、系统设置、备份恢复、审计日志权限
- Guest 仅拥有文件只读和有限分享权限

**验证: 需求 2.2, 2.3, 2.4, 2.5**

### Property 6: 无权限访问拒绝

*对于任意* 用户和其无权限的功能模块，当用户尝试访问该功能时，系统应该返回权限拒绝错误（403），且应该记录审计日志。

**验证: 需求 2.6**

### Property 7: 资源创建者自动获得管理权限

*对于任意* 用户创建的文件或文件夹，创建者应该自动获得该资源的 Admin 权限（包含 Read、Write、Delete、Share、Admin）。

**验证: 需求 3.2**

### Property 8: 资源权限授予正确性

*对于任意* 文件夹所有者（拥有 Admin 权限）和目标用户，所有者应该能够成功授予 Read、Write、Delete、Share 权限给目标用户，且授予后目标用户应该拥有相应权限。

**验证: 需求 3.3**

### Property 9: 资源权限检查正确性

*对于任意* 用户、资源和操作类型，权限检查结果应该正确反映用户对该资源的实际权限：有权限时允许操作，无权限时拒绝操作。

**验证: 需求 3.4, 3.5**

### Property 10: 权限继承正确性

*对于任意* 父文件夹和子文件夹，如果子文件夹没有设置独立权限，则子文件夹的权限应该等于父文件夹的权限。

**验证: 需求 3.6**

### Property 11: 批量权限操作原子性

*对于任意* 批量权限设置或撤销操作，要么所有操作都成功执行，要么所有操作都不执行（事务性）。

**验证: 需求 3.7**

### Property 12: 角色默认配额正确性

*对于任意* 角色，其默认配额应该符合预定义值：
- Admin: 无限存储（-1）、无限单文件（-1）
- Power: 500GB 存储、10GB 单文件
- User: 100GB 存储、2GB 单文件
- Guest: 1GB 存储、100MB 单文件

**验证: 需求 4.2, 4.3, 4.4, 4.5**

### Property 13: 自定义配额覆盖

*对于任意* 管理员设置的自定义配额，该配额应该覆盖用户的角色默认配额，且在后续的配额检查中使用自定义值。

**验证: 需求 4.6**

### Property 14: 无限存储标志正确性

*对于任意* 启用了无限存储标志的用户，配额检查应该始终返回允许，不受存储限制约束。

**验证: 需求 4.7**

### Property 15: 上传预检查正确性

*对于任意* 用户和文件上传请求，预检查应该同时验证：
1. 存储配额是否充足（已用 + 文件大小 <= 配额限制）
2. 单文件大小是否超过限制（文件大小 <= 单文件限制）
只有两个条件都满足时才允许上传。

**验证: 需求 5.1, 5.2**

### Property 16: 配额错误响应完整性

*对于任意* 配额检查失败的情况：
- 存储配额不足时，错误响应应该包含当前使用量和剩余空间
- 单文件过大时，错误响应应该包含允许的最大文件大小

**验证: 需求 5.3, 5.4**

### Property 17: 复制移动配额检查

*对于任意* 文件复制或移动操作，如果目标位置的配额不足以容纳文件，操作应该被拒绝。

**验证: 需求 5.5**

### Property 18: 配额警告阈值正确性

*对于任意* 用户配额使用情况：
- 当使用量达到 80% 时，应该触发警告通知
- 当使用量达到 95% 时，应该触发紧急通知

**验证: 需求 5.7, 5.8**

### Property 19: 配额信息完整性

*对于任意* 配额查询请求，返回的配额信息应该包含：总配额、已用空间、剩余空间、使用百分比、单文件大小限制。

**验证: 需求 6.2, 6.3**

### Property 20: 配置持久化正确性

*对于任意* 角色或权限配置变更，变更后的配置应该被持久化到数据库，且系统重启后配置应该保持不变。

**验证: 需求 7.5**

### Property 21: 登录响应权限完整性

*对于任意* 成功的登录请求，响应应该包含用户的完整权限信息，包括角色、功能权限列表、配额信息。

**验证: 需求 8.1**

### Property 22: 权限变更审计完整性

*对于任意* 权限变更操作（角色修改、配额修改、文件夹权限修改），系统应该记录审计日志，包含：
- 操作者信息
- 目标用户/资源信息
- 变更前后的值
- 操作时间

**验证: 需求 9.1, 9.2, 9.3**

## 错误处理

### 权限相关错误

| 错误码 | 错误名称 | 描述 | HTTP 状态码 |
|--------|----------|------|-------------|
| PERM_001 | PermissionDenied | 用户没有执行该操作的权限 | 403 |
| PERM_002 | ResourcePermissionDenied | 用户没有访问该资源的权限 | 403 |
| PERM_003 | InvalidRole | 指定的角色不存在或无效 | 400 |
| PERM_004 | CannotModifyOwnRole | 用户不能修改自己的角色 | 400 |
| PERM_005 | CannotRevokeOwnerPermission | 不能撤销资源所有者的权限 | 400 |
| PERM_006 | FolderNotFound | 指定的文件夹不存在 | 404 |
| PERM_007 | UserNotFound | 指定的用户不存在 | 404 |

### 配额相关错误

| 错误码 | 错误名称 | 描述 | HTTP 状态码 |
|--------|----------|------|-------------|
| QUOTA_001 | StorageQuotaExceeded | 存储配额不足 | 413 |
| QUOTA_002 | SingleFileLimitExceeded | 单文件大小超过限制 | 413 |
| QUOTA_003 | InvalidQuotaValue | 配额值无效（必须为正数或 -1） | 400 |
| QUOTA_004 | QuotaNotFound | 用户配额记录不存在 | 404 |
| QUOTA_005 | CannotReduceQuotaBelowUsed | 不能将配额设置为低于当前使用量 | 400 |

### 错误响应格式

```json
{
  "success": false,
  "error": {
    "code": "QUOTA_001",
    "message": "存储配额不足",
    "details": {
      "storageLimit": 107374182400,
      "storageUsed": 100000000000,
      "storageAvailable": 7374182400,
      "requiredSpace": 10000000000
    }
  }
}
```

## 测试策略

### 单元测试

单元测试用于验证各个组件的独立功能：

1. **PermissionService 测试**
   - 测试功能权限检查逻辑
   - 测试资源权限检查逻辑
   - 测试权限继承逻辑
   - 测试权限授予和撤销

2. **QuotaService 测试**
   - 测试配额检查逻辑
   - 测试存储消费和释放
   - 测试配额更新逻辑
   - 测试无限存储标志处理

3. **RoleService 测试**
   - 测试角色默认权限获取
   - 测试角色默认配额获取
   - 测试角色定义更新

### 属性测试

使用 FsCheck（.NET）进行属性测试，每个属性测试至少运行 100 次迭代：

1. **角色权限矩阵属性测试**
   - 生成随机角色和权限组合
   - 验证权限检查结果符合预定义矩阵
   - **Feature: permission-quota-system, Property 5: 角色权限矩阵正确性**

2. **配额检查属性测试**
   - 生成随机用户配额和文件大小
   - 验证配额检查结果正确
   - **Feature: permission-quota-system, Property 15: 上传预检查正确性**

3. **权限继承属性测试**
   - 生成随机文件夹层级结构
   - 验证权限继承逻辑正确
   - **Feature: permission-quota-system, Property 10: 权限继承正确性**

4. **配额消费释放属性测试**
   - 生成随机消费和释放操作序列
   - 验证最终使用量等于净消费量
   - **Feature: permission-quota-system, Property 15: 上传预检查正确性**

### 集成测试

集成测试用于验证组件之间的交互：

1. **权限中间件集成测试**
   - 测试 API 端点的权限验证
   - 测试权限拒绝时的响应格式
   - 测试审计日志记录

2. **配额与文件服务集成测试**
   - 测试上传时的配额检查
   - 测试删除时的配额释放
   - 测试复制/移动时的配额检查

3. **用户创建与配额初始化集成测试**
   - 测试用户创建时配额自动初始化
   - 测试角色变更时权限更新

### 前端测试

1. **权限 Hook 测试**
   - 测试 usePermissions Hook 的权限检查方法
   - 测试权限状态的加载和更新

2. **配额 Hook 测试**
   - 测试 useQuota Hook 的配额检查方法
   - 测试配额状态的加载和刷新

3. **组件测试**
   - 测试角色选择下拉框组件
   - 测试配额设置滑块组件
   - 测试存储使用进度条组件
