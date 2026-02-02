# 设计文档

## 概述

Nexus NAS 是一个现代化个人云存储系统，采用前后端分离架构。后端使用 .NET 10 + ASP.NET Core Minimal API，前端使用 Next.js 15 + React 19。系统核心特性包括基于操作系统的原生文件操作、三种主题风格切换、AI 智能相册和 PWA 离线支持。

## 架构

### 整体架构

```
┌─────────────────────────────────────────────────────────────┐
│                        客户端层                              │
│  ┌──────────┐  ┌──────────┐  ┌──────────┐  ┌──────────┐   │
│  │  Web App │  │  PWA     │  │  Mobile  │  │  Desktop │   │
│  │ (Next.js)│  │ (Chrome) │  │ (Safari) │  │ (Tauri)  │   │
│  └────┬─────┘  └────┬─────┘  └────┬─────┘  └────┬─────┘   │
└───────┼─────────────┼─────────────┼─────────────┼───────────┘
        │             │             │             │
        └─────────────┴──────┬──────┴─────────────┘
                             │ HTTPS/WSS
┌────────────────────────────┼──────────────────────────────┐
│                      API 网关层                            │
│              ┌─────────────┴─────────────┐                │
│              │   ASP.NET Core Minimal API │                │
│              │   - JWT 认证               │                │
│              │   - 请求限流               │                │
│              │   - 路由转发               │                │
│              └───────────────────────────┘                │
└─────────────────────────────────────────────────────────────┘
                             │
        ┌────────────────────┼────────────────────┐
        │                    │                    │
┌───────▼────────┐  ┌────────▼────────┐  ┌──────▼──────┐
│   业务服务层    │  │   实时通信层    │  │   AI 服务层  │
│ ┌────────────┐ │  │ ┌─────────────┐ │  │ ┌─────────┐ │
│ │ FileService│ │  │ │  SignalR    │ │  │ │ Face    │ │
│ │ AuthService│ │  │ │  Hub        │ │  │ │ Recogn  │ │
│ │ MediaSvc   │ │  │ └─────────────┘ │  │ │ Image   │ │
│ │ StorageSvc │ │  └─────────────────┘  │ │ Classify│ │
│ │ BackupSvc  │ │                       │ └─────────┘ │
│ │ DockerSvc  │ │                       └─────────────┘
│ └────────────┘ │
└────────────────┘
        │
┌───────▼──────────────────────────────────────────────────┐
│                    数据访问层                              │
│  ┌────────────┐  ┌────────────┐  ┌────────────────────┐  │
│  │ EF Core 10 │  │ Dapper     │  │ SQLite             │  │
│  │ (CRUD)     │  │ (Query)    │  │ (主数据库)          │  │
│  └────────────┘  └────────────┘  └────────────────────┘  │
│  ┌────────────┐  ┌────────────┐  ┌────────────────────┐  │
│  │ Hangfire   │  │ Serilog    │  │ File System        │  │
│  │ (Job Queue)│  │ (Logging)  │  │ (文件存储)          │  │
│  └────────────┘  └────────────┘  └────────────────────┘  │
└────────────────────────────────────────────────────────────┘
```

### 后端项目结构

```
backend/src/
├── Nexus.API/                  # API 入口层
│   ├── Program.cs              # 应用入口
│   ├── Endpoints/              # Minimal API 端点
│   │   ├── AuthEndpoints.cs
│   │   ├── FileEndpoints.cs
│   │   ├── MediaEndpoints.cs
│   │   ├── UserEndpoints.cs
│   │   ├── SystemEndpoints.cs
│   │   └── DockerEndpoints.cs
│   ├── Hubs/                   # SignalR Hubs
│   │   └── NotificationHub.cs
│   └── Middleware/             # 中间件
│       ├── AuthMiddleware.cs
│       ├── ErrorMiddleware.cs
│       └── AuditMiddleware.cs
│
├── Nexus.Core/                 # 核心业务层
│   ├── Entities/               # 领域实体
│   ├── Interfaces/             # 服务接口
│   ├── Services/               # 业务实现
│   ├── DTOs/                   # 数据传输对象
│   └── Helpers/                # 工具类
│
├── Nexus.Infrastructure/       # 基础设施层
│   ├── Data/                   # 数据访问
│   ├── Storage/                # 文件存储
│   ├── AI/                     # AI 服务
│   └── Jobs/                   # 后台任务
│
└── Nexus.Shared/               # 共享库
    ├── Constants/
    ├── Extensions/
    └── Helpers/
```


### 前端项目结构

```
frontend/src/
├── app/                        # Next.js App Router
│   ├── layout.tsx              # 根布局
│   ├── page.tsx                # 首页重定向
│   ├── globals.css             # 全局样式
│   ├── (auth)/                 # 认证路由组
│   │   ├── login/page.tsx
│   │   └── register/page.tsx
│   ├── (dashboard)/            # 仪表盘路由组
│   │   ├── layout.tsx          # 带侧边栏布局
│   │   ├── page.tsx            # 仪表盘首页
│   │   ├── files/              # 文件管理
│   │   ├── media/              # 媒体中心
│   │   ├── ai-album/           # AI 相册
│   │   ├── storage/            # 存储管理
│   │   ├── docker/             # Docker 管理
│   │   ├── download/           # 下载中心
│   │   ├── backup/             # 备份恢复
│   │   ├── users/              # 用户管理
│   │   ├── audit/              # 审计日志
│   │   ├── security/           # 安全中心
│   │   └── settings/           # 系统设置
│   └── api/                    # API Routes
│
├── components/                 # React 组件
│   ├── ui/                     # shadcn/ui 基础组件
│   ├── layout/                 # 布局组件
│   │   ├── Sidebar.tsx
│   │   ├── Header.tsx
│   │   └── ThemeSwitcher.tsx
│   ├── dashboard/              # 仪表盘组件
│   ├── files/                  # 文件管理组件
│   ├── media/                  # 媒体组件
│   └── common/                 # 通用组件
│       ├── GlobalSearch.tsx
│       └── Loading.tsx
│
├── hooks/                      # 自定义 Hooks
│   ├── useFiles.ts
│   ├── useMedia.ts
│   ├── useAuth.ts
│   └── useTheme.ts
│
├── stores/                     # Zustand 状态管理
│   ├── authStore.ts
│   ├── fileStore.ts
│   ├── themeStore.ts
│   └── uploadStore.ts
│
├── lib/                        # 工具函数
│   ├── api.ts                  # API 客户端
│   ├── utils.ts
│   └── constants.ts
│
└── types/                      # TypeScript 类型
    ├── file.ts
    ├── user.ts
    └── system.ts
```

## 组件和接口

### 后端核心接口

#### IAuthService - 认证服务接口

```csharp
public interface IAuthService
{
    Task<AuthResult> LoginAsync(LoginRequest request);
    Task<AuthResult> RegisterAsync(RegisterRequest request);
    Task<TokenResult> RefreshTokenAsync(string refreshToken);
    Task LogoutAsync(string userId);
    Task<bool> ValidateTokenAsync(string token);
    Task<User> GetCurrentUserAsync();
}

public record LoginRequest(string Username, string Password, bool RememberMe = false);
public record RegisterRequest(string Username, string Email, string Password);
public record AuthResult(User User, TokenResult Tokens);
public record TokenResult(string AccessToken, string RefreshToken, int ExpiresIn);
```

#### IFileService - 文件服务接口

```csharp
public interface IFileService
{
    Task<PagedResult<FileItemDto>> GetFilesAsync(GetFilesRequest request);
    Task<FileItemDto> GetFileByIdAsync(string fileId);
    Task<FileItemDto> UploadAsync(Stream stream, string fileName, string? folderId);
    Task<Stream> DownloadAsync(string fileId);
    Task<FileItemDto> CreateFolderAsync(string name, string? parentId);
    Task<FileItemDto> RenameAsync(string fileId, string newName);
    Task MoveAsync(string[] itemIds, string targetFolderId);
    Task CopyAsync(string[] itemIds, string targetFolderId);
    Task DeleteAsync(string fileId, bool permanent = false);
    Task<ShareLinkDto> CreateShareLinkAsync(CreateShareRequest request);
}

public record GetFilesRequest(
    string? FolderId,
    string? Search,
    string? Type,
    string SortBy = "name",
    string SortOrder = "asc",
    int Page = 1,
    int PageSize = 20
);
```

#### IStorageProvider - 存储提供者接口

```csharp
public interface IStorageProvider
{
    Task SaveAsync(string physicalPath, Stream content);
    Task<Stream> ReadAsync(string physicalPath);
    Task CopyAsync(string source, string dest, IProgress<double>? progress = null);
    Task MoveAsync(string source, string dest);
    Task DeleteAsync(string physicalPath);
    Task MoveToRecycleBinAsync(string physicalPath);
    Task RestoreFromRecycleBinAsync(string originalPath);
    Task CreateSymbolicLinkAsync(string source, string target, LinkType type);
    long GetAvailableFreeSpace(string path);
    long GetTotalSpace(string path);
}

public enum LinkType { SoftLink, HardLink }
```


#### IMediaService - 媒体服务接口

```csharp
public interface IMediaService
{
    Task<PagedResult<PhotoDto>> GetPhotosAsync(GetPhotosRequest request);
    Task<PagedResult<VideoDto>> GetVideosAsync(GetVideosRequest request);
    Task<IEnumerable<AlbumDto>> GetAlbumsAsync();
    Task<AlbumDto> CreateAlbumAsync(string name, string[] photoIds);
    Task<Stream> GetThumbnailAsync(string fileId, ThumbnailSize size);
    Task<Stream> GetVideoStreamAsync(string fileId, long? rangeStart, long? rangeEnd);
    Task<IEnumerable<PhotoDto>> SemanticSearchAsync(string query, int limit = 20);
}

public enum ThumbnailSize { Small = 64, Medium = 128, Large = 256, XLarge = 512 }
```

#### IAIService - AI 服务接口

```csharp
public interface IAIService
{
    Task<FaceDetectionResult[]> DetectFacesAsync(byte[] imageData);
    Task<float[]> ExtractFaceEmbeddingAsync(byte[] faceImage);
    Task<string[]> ClusterFacesAsync(List<FaceEmbedding> faces);
    Task<string[]> ClassifyImageAsync(byte[] imageData);
    Task<float[]> GetImageEmbeddingAsync(byte[] imageData);
    Task ProcessNewPhotoAsync(string fileId);
}

public record FaceDetectionResult(
    Rectangle BoundingBox,
    float Confidence,
    float[] Embedding
);
```

### 前端核心接口

#### API 客户端

```typescript
// lib/api.ts
import axios from 'axios';

const api = axios.create({
  baseURL: process.env.NEXT_PUBLIC_API_URL || 'http://localhost:5000/api/v1',
  timeout: 30000,
});

// 请求拦截器 - 添加 Token
api.interceptors.request.use((config) => {
  const token = localStorage.getItem('accessToken');
  if (token) {
    config.headers.Authorization = `Bearer ${token}`;
  }
  return config;
});

// 响应拦截器 - 处理 Token 刷新
api.interceptors.response.use(
  (response) => response,
  async (error) => {
    if (error.response?.status === 401) {
      // 尝试刷新 Token
      const refreshToken = localStorage.getItem('refreshToken');
      if (refreshToken) {
        const { data } = await api.post('/auth/refresh', { refreshToken });
        localStorage.setItem('accessToken', data.accessToken);
        error.config.headers.Authorization = `Bearer ${data.accessToken}`;
        return api.request(error.config);
      }
    }
    return Promise.reject(error);
  }
);

export { api };
```

#### Zustand Store 示例

```typescript
// stores/authStore.ts
import { create } from 'zustand';
import { persist } from 'zustand/middleware';

interface User {
  id: string;
  username: string;
  email: string;
  avatar?: string;
  role: 'admin' | 'user';
  storageQuota: number;
  storageUsed: number;
}

interface AuthState {
  user: User | null;
  isAuthenticated: boolean;
  login: (user: User, tokens: { accessToken: string; refreshToken: string }) => void;
  logout: () => void;
  updateUser: (user: Partial<User>) => void;
}

export const useAuthStore = create<AuthState>()(
  persist(
    (set) => ({
      user: null,
      isAuthenticated: false,
      login: (user, tokens) => {
        localStorage.setItem('accessToken', tokens.accessToken);
        localStorage.setItem('refreshToken', tokens.refreshToken);
        set({ user, isAuthenticated: true });
      },
      logout: () => {
        localStorage.removeItem('accessToken');
        localStorage.removeItem('refreshToken');
        set({ user: null, isAuthenticated: false });
      },
      updateUser: (updates) =>
        set((state) => ({
          user: state.user ? { ...state.user, ...updates } : null,
        })),
    }),
    { name: 'auth-storage' }
  )
);
```

```typescript
// stores/themeStore.ts
import { create } from 'zustand';
import { persist } from 'zustand/middleware';

type ThemeType = 'spaceos' | 'apple' | 'minimal';
type ColorMode = 'light' | 'dark' | 'system';

interface ThemeState {
  theme: ThemeType;
  colorMode: ColorMode;
  setTheme: (theme: ThemeType) => void;
  setColorMode: (mode: ColorMode) => void;
}

export const useThemeStore = create<ThemeState>()(
  persist(
    (set) => ({
      theme: 'spaceos',
      colorMode: 'dark',
      setTheme: (theme) => set({ theme }),
      setColorMode: (colorMode) => set({ colorMode }),
    }),
    { name: 'theme-storage' }
  )
);
```


## 数据模型

### 数据库 ER 图

```
┌─────────────┐       ┌─────────────┐       ┌─────────────┐
│    Users    │       │  FileItems  │       │ ShareLinks  │
├─────────────┤       ├─────────────┤       ├─────────────┤
│ Id (PK)     │──┐    │ Id (PK)     │──────►│ Id (PK)     │
│ Username    │  │    │ Name        │       │ FileId (FK) │
│ Email       │  │    │ Path        │       │ Token       │
│ PasswordHash│  │    │ PhysicalPath│       │ Password    │
│ Avatar      │  │    │ Size        │       │ ExpiresAt   │
│ Role        │  │    │ MimeType    │       │ MaxDownloads│
│ StorageQuota│  │    │ Extension   │       │ AccessCount │
│ StorageUsed │  │    │ IsDirectory │       │ CreatedAt   │
│ IsActive    │  │    │ ParentId(FK)│       └─────────────┘
│ CreatedAt   │  │    │ OwnerId(FK)─┼───┐
│ UpdatedAt   │  │    │ ThumbnailPath│   │
└─────────────┘  │    │ IsDeleted   │   │
                 │    │ DeletedAt   │   │
                 │    │ CreatedAt   │   │
                 │    │ UpdatedAt   │   │
                 │    └─────────────┘   │
                 │                      │
                 │    ┌─────────────┐   │
                 │    │MediaMetadata│   │
                 │    ├─────────────┤   │
                 │    │ Id (PK)     │   │
                 │    │ FileId (FK) │   │
                 │    │ Type        │   │
                 │    │ Width       │   │
                 │    │ Height      │   │
                 │    │ Duration    │   │
                 │    │ TakenAt     │   │
                 │    │ Location    │   │
                 │    │ Tags (JSON) │   │
                 │    │ Faces (JSON)│   │
                 │    │ IsProcessed │   │
                 │    └─────────────┘   │
                 │                      │
                 │    ┌─────────────┐   │
                 │    │  AuditLogs  │   │
                 │    ├─────────────┤   │
                 └───►│ Id (PK)     │◄──┘
                      │ UserId (FK) │
                      │ Action      │
                      │ EntityType  │
                      │ EntityId    │
                      │ Details     │
                      │ IpAddress   │
                      │ UserAgent   │
                      │ CreatedAt   │
                      └─────────────┘
```

### 核心实体定义

```csharp
// Nexus.Core/Entities/User.cs
public class User
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string? Avatar { get; set; }
    public UserRole Role { get; set; } = UserRole.User;
    public long StorageQuota { get; set; } = 10L * 1024 * 1024 * 1024; // 10GB
    public long StorageUsed { get; set; } = 0;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    
    // 导航属性
    public ICollection<FileItem> Files { get; set; } = new List<FileItem>();
    public ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();
}

public enum UserRole { Admin = 0, User = 1 }

// Nexus.Core/Entities/FileItem.cs
public class FileItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;        // 虚拟路径
    public string PhysicalPath { get; set; } = string.Empty; // 物理路径
    public long Size { get; set; }
    public string? MimeType { get; set; }
    public string? Extension { get; set; }
    public bool IsDirectory { get; set; }
    public string? ParentId { get; set; }
    public string OwnerId { get; set; } = string.Empty;
    public string? ThumbnailPath { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    
    // 导航属性
    public User Owner { get; set; } = null!;
    public FileItem? Parent { get; set; }
    public ICollection<FileItem> Children { get; set; } = new List<FileItem>();
    public MediaMetadata? MediaMetadata { get; set; }
    public ICollection<ShareLink> ShareLinks { get; set; } = new List<ShareLink>();
}

// Nexus.Core/Entities/MediaMetadata.cs
public class MediaMetadata
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string FileId { get; set; } = string.Empty;
    public MediaType Type { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public int? Duration { get; set; } // 秒
    public DateTime? TakenAt { get; set; }
    public string? Location { get; set; } // JSON: { lat, lng, name }
    public string? Tags { get; set; }     // JSON array
    public string? Faces { get; set; }    // JSON array of face embeddings
    public bool IsProcessed { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    // 导航属性
    public FileItem File { get; set; } = null!;
}

public enum MediaType { Photo = 0, Video = 1, Audio = 2 }
```


### 前端类型定义

```typescript
// types/file.ts
export interface FileItem {
  id: string;
  name: string;
  type: 'file' | 'folder';
  mimeType?: string;
  size: number;
  extension?: string;
  parentId?: string;
  path: string;
  thumbnailUrl?: string;
  isShared: boolean;
  createdAt: string;
  updatedAt: string;
  createdBy?: {
    id: string;
    username: string;
    avatar?: string;
  };
}

export interface Breadcrumb {
  id: string;
  name: string;
}

export interface FileListResponse {
  items: FileItem[];
  breadcrumbs: Breadcrumb[];
  pagination: Pagination;
}

export interface Pagination {
  page: number;
  pageSize: number;
  total: number;
  totalPages: number;
}

// types/user.ts
export interface User {
  id: string;
  username: string;
  email: string;
  avatar?: string;
  role: 'admin' | 'user';
  storageQuota: number;
  storageUsed: number;
  storageUsagePercent: number;
  preferences: UserPreferences;
}

export interface UserPreferences {
  theme: 'spaceos' | 'apple' | 'minimal';
  colorMode: 'light' | 'dark' | 'system';
  language: string;
  notifications: boolean;
}

// types/system.ts
export interface SystemStatus {
  version: string;
  uptime: number;
  status: 'healthy' | 'warning' | 'error';
  components: {
    database: 'connected' | 'disconnected';
    storage: 'available' | 'unavailable';
    aiService: 'running' | 'stopped';
  };
  resources: {
    cpu: { usage: number; cores: number };
    memory: { used: number; total: number; usagePercent: number };
    disk: { used: number; total: number; usagePercent: number };
  };
}
```

## 基于操作系统的文件操作设计

### 路径转换规则

```csharp
// Nexus.Core/Helpers/PathHelper.cs
public static class PathHelper
{
    // 存储根目录（可通过环境变量配置）
    public static readonly string StorageRoot = 
        Environment.GetEnvironmentVariable("NEXUS_STORAGE_PATH") 
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "NexusStorage");
    
    /// <summary>
    /// 将用户虚拟路径转换为物理路径
    /// 格式: {StorageRoot}/users/{userId}/{virtualPath}
    /// </summary>
    public static string ToPhysicalPath(string virtualPath, string userId)
    {
        // 安全检查: 防止目录遍历攻击
        var normalized = virtualPath.TrimStart('/').Replace("..", string.Empty);
        if (normalized.Contains(".."))
        {
            throw new SecurityException("检测到目录遍历攻击");
        }
        
        var fullPath = Path.GetFullPath(Path.Combine(StorageRoot, "users", userId, normalized));
        
        // 确保路径在用户目录内
        var userRoot = Path.Combine(StorageRoot, "users", userId);
        if (!fullPath.StartsWith(userRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new SecurityException("路径超出用户目录范围");
        }
        
        return fullPath;
    }
    
    /// <summary>
    /// 将物理路径转换为虚拟路径
    /// </summary>
    public static string ToVirtualPath(string physicalPath, string userId)
    {
        var userRoot = Path.Combine(StorageRoot, "users", userId);
        var relativePath = physicalPath.Replace(userRoot, string.Empty);
        return relativePath.Replace(Path.DirectorySeparatorChar, '/').TrimStart('/');
    }
    
    /// <summary>
    /// 清理文件名中的非法字符
    /// </summary>
    public static string SanitizeFileName(string fileName)
    {
        var invalidChars = Path.GetInvalidFileNameChars();
        return string.Join("_", fileName.Split(invalidChars, StringSplitOptions.RemoveEmptyEntries));
    }
}
```

### 系统回收站集成

```csharp
// Nexus.Infrastructure/Storage/WindowsRecycleBin.cs
public class WindowsRecycleBin : IRecycleBin
{
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);
    
    private const int FO_DELETE = 0x0003;
    private const int FOF_ALLOWUNDO = 0x0040;
    private const int FOF_NOCONFIRMATION = 0x0010;
    
    public async Task MoveToRecycleBinAsync(string physicalPath)
    {
        var fileOp = new SHFILEOPSTRUCT
        {
            wFunc = FO_DELETE,
            pFrom = physicalPath + "\0\0",
            fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION
        };
        
        var result = SHFileOperation(ref fileOp);
        if (result != 0)
        {
            throw new IOException($"移动到回收站失败，错误码: {result}");
        }
        
        await Task.CompletedTask;
    }
}

// Nexus.Infrastructure/Storage/LinuxRecycleBin.cs
public class LinuxRecycleBin : IRecycleBin
{
    private readonly string _trashPath;
    
    public LinuxRecycleBin()
    {
        var home = Environment.GetEnvironmentVariable("HOME") ?? "/tmp";
        _trashPath = Path.Combine(home, ".local/share/Trash");
    }
    
    public async Task MoveToRecycleBinAsync(string physicalPath)
    {
        var fileName = Path.GetFileName(physicalPath);
        var trashFilesPath = Path.Combine(_trashPath, "files");
        var trashInfoPath = Path.Combine(_trashPath, "info");
        
        Directory.CreateDirectory(trashFilesPath);
        Directory.CreateDirectory(trashInfoPath);
        
        // 生成唯一文件名
        var destPath = GetUniqueTrashPath(trashFilesPath, fileName);
        var infoFileName = Path.GetFileName(destPath) + ".trashinfo";
        
        // 移动文件
        File.Move(physicalPath, destPath);
        
        // 创建 .trashinfo 文件
        var infoContent = $"""
            [Trash Info]
            Path={physicalPath}
            DeletionDate={DateTime.Now:yyyy-MM-ddTHH:mm:ss}
            """;
        await File.WriteAllTextAsync(Path.Combine(trashInfoPath, infoFileName), infoContent);
    }
    
    private static string GetUniqueTrashPath(string trashDir, string fileName)
    {
        var destPath = Path.Combine(trashDir, fileName);
        var counter = 1;
        var nameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
        var ext = Path.GetExtension(fileName);
        
        while (File.Exists(destPath) || Directory.Exists(destPath))
        {
            destPath = Path.Combine(trashDir, $"{nameWithoutExt}.{counter++}{ext}");
        }
        
        return destPath;
    }
}
```


## 错误处理

### 统一错误响应格式

```csharp
// Nexus.Shared/Models/ApiResponse.cs
public class ApiResponse<T>
{
    public bool Success { get; set; }
    public T? Data { get; set; }
    public string? Message { get; set; }
    public ApiError? Error { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    
    public static ApiResponse<T> Ok(T data, string? message = null) => new()
    {
        Success = true,
        Data = data,
        Message = message
    };
    
    public static ApiResponse<T> Fail(string code, string message, object? details = null) => new()
    {
        Success = false,
        Error = new ApiError(code, message, details)
    };
}

public record ApiError(string Code, string Message, object? Details = null);
```

### 错误码定义

| 错误码 | HTTP 状态码 | 描述 |
|--------|-------------|------|
| `AUTH_INVALID_CREDENTIALS` | 401 | 用户名或密码错误 |
| `AUTH_TOKEN_EXPIRED` | 401 | Token 已过期 |
| `AUTH_ACCOUNT_LOCKED` | 403 | 账号已锁定 |
| `AUTH_USERNAME_EXISTS` | 409 | 用户名已存在 |
| `AUTH_EMAIL_EXISTS` | 409 | 邮箱已被注册 |
| `AUTH_WEAK_PASSWORD` | 400 | 密码强度不足 |
| `FILE_NOT_FOUND` | 404 | 文件不存在 |
| `FILE_TOO_LARGE` | 413 | 文件超过大小限制 |
| `FILE_TYPE_NOT_ALLOWED` | 415 | 不支持的文件类型 |
| `STORAGE_QUOTA_EXCEEDED` | 507 | 存储空间不足 |
| `PERMISSION_DENIED` | 403 | 权限不足 |
| `PATH_TRAVERSAL_DETECTED` | 400 | 检测到目录遍历攻击 |
| `SHARE_LINK_EXPIRED` | 410 | 分享链接已过期 |
| `SHARE_PASSWORD_REQUIRED` | 401 | 需要访问密码 |
| `SHARE_MAX_DOWNLOADS` | 410 | 已达最大下载次数 |

### 全局异常处理中间件

```csharp
// Nexus.API/Middleware/ErrorMiddleware.cs
public class ErrorMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ErrorMiddleware> _logger;
    
    public ErrorMiddleware(RequestDelegate next, ILogger<ErrorMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }
    
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "未处理的异常: {Message}", ex.Message);
            await HandleExceptionAsync(context, ex);
        }
    }
    
    private static async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var (statusCode, errorCode, message) = exception switch
        {
            UnauthorizedAccessException => (401, "AUTH_UNAUTHORIZED", "未授权访问"),
            SecurityException => (400, "PATH_TRAVERSAL_DETECTED", exception.Message),
            FileNotFoundException => (404, "FILE_NOT_FOUND", "文件不存在"),
            QuotaExceededException => (507, "STORAGE_QUOTA_EXCEEDED", "存储空间不足"),
            _ => (500, "INTERNAL_ERROR", "服务器内部错误")
        };
        
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";
        
        var response = ApiResponse<object>.Fail(errorCode, message);
        await context.Response.WriteAsJsonAsync(response);
    }
}
```

### 前端错误处理

```typescript
// lib/errorHandler.ts
import { toast } from 'sonner';

interface ApiError {
  code: string;
  message: string;
  details?: unknown;
}

const errorMessages: Record<string, string> = {
  AUTH_INVALID_CREDENTIALS: '用户名或密码错误',
  AUTH_TOKEN_EXPIRED: '登录已过期，请重新登录',
  AUTH_ACCOUNT_LOCKED: '账号已被锁定，请稍后再试',
  FILE_NOT_FOUND: '文件不存在',
  FILE_TOO_LARGE: '文件大小超过限制',
  STORAGE_QUOTA_EXCEEDED: '存储空间不足',
  PERMISSION_DENIED: '没有权限执行此操作',
  NETWORK_ERROR: '网络连接失败，请检查网络',
};

export function handleApiError(error: ApiError): void {
  const message = errorMessages[error.code] || error.message || '操作失败';
  toast.error(message);
  
  // 特殊处理：Token 过期跳转登录
  if (error.code === 'AUTH_TOKEN_EXPIRED') {
    window.location.href = '/login';
  }
}
```


## 正确性属性

*正确性属性是系统在所有有效执行中应保持为真的特征或行为。属性作为人类可读规范与机器可验证正确性保证之间的桥梁。*

### Property 1: 文件上传下载往返一致性

*对于任意* 有效的文件内容和文件名，上传文件后下载该文件，下载的内容应与原始上传内容完全一致。

**Validates: Requirements 2.2, 2.4**

### Property 2: 分片上传合并一致性

*对于任意* 大文件，将其分片上传后合并，合并后的文件内容应与原始文件完全一致。

**Validates: Requirements 2.3**

### Property 3: 路径转换双向一致性

*对于任意* 有效的虚拟路径和用户 ID，将虚拟路径转换为物理路径后再转换回虚拟路径，应得到原始虚拟路径。

**Validates: Requirements 3.6**

### Property 4: 路径安全检查

*对于任意* 包含目录遍历字符（如 `../`、`..\\`）的路径，Path_Helper 应拒绝该路径并抛出安全异常。

**Validates: Requirements 3.7, 17.6**

### Property 5: 回收站往返恢复

*对于任意* 文件，删除后从回收站恢复，文件应回到原始位置且内容不变。

**Validates: Requirements 4.1, 4.3**

### Property 6: 文件列表排序正确性

*对于任意* 文件列表和排序字段（名称/大小/修改时间），返回的列表应按指定字段正确排序。

**Validates: Requirements 2.10**

### Property 7: 分享链接唯一性

*对于任意* 两次分享链接创建操作，生成的 Token 应互不相同。

**Validates: Requirements 5.1**

### Property 8: 分享密码验证

*对于任意* 设置了密码的分享链接和任意错误密码，访问应被拒绝。

**Validates: Requirements 5.3**

### Property 9: 分享访问计数

*对于任意* 分享链接，每次成功访问后访问计数应增加 1。

**Validates: Requirements 5.5**

### Property 10: 主题持久化往返

*对于任意* 主题选择，设置主题后刷新页面，应用的主题应与设置的主题一致。

**Validates: Requirements 7.3, 7.4**

### Property 11: 媒体元数据提取

*对于任意* 包含 EXIF 数据的照片，上传后提取的元数据应包含拍摄时间、位置等信息。

**Validates: Requirements 8.2**

### Property 12: 缩略图生成

*对于任意* 图片或视频文件，上传后应自动生成缩略图，且缩略图可访问。

**Validates: Requirements 8.4**

### Property 13: 照片时间线分组

*对于任意* 照片集合，按日期时间线浏览时，同一天的照片应分组在一起。

**Validates: Requirements 8.5**

### Property 14: 人脸聚类一致性

*对于任意* 同一人的多张照片，AI 人脸聚类应将它们分到同一组。

**Validates: Requirements 9.3**

### Property 15: 人物搜索完整性

*对于任意* 已命名的人物，搜索该人物名称应返回包含该人物的所有照片。

**Validates: Requirements 9.5**

### Property 16: 全局搜索覆盖性

*对于任意* 存在的文件名关键词，搜索应返回包含该关键词的所有文件。

**Validates: Requirements 10.2**

### Property 17: 搜索响应时间

*对于任意* 搜索请求，响应时间应在 500ms 以内。

**Validates: Requirements 10.6, 16.3**

### Property 18: 用户权限隔离

*对于任意* 两个不同用户，用户 A 不应能访问用户 B 的私有文件。

**Validates: Requirements 11.6**

### Property 19: 存储配额限制

*对于任意* 已达到存储配额的用户，新的上传请求应被拒绝。

**Validates: Requirements 11.4**

### Property 20: 实时通知推送

*对于任意* 文件变更操作（创建/修改/删除），订阅该文件夹的客户端应在 1 秒内收到通知。

**Validates: Requirements 12.2, 16.4**

### Property 21: 审计日志完整性

*对于任意* 用户操作（登录/文件操作/设置变更），应在审计日志中记录该操作。

**Validates: Requirements 15.1, 15.2**

### Property 22: 密码强度验证

*对于任意* 不满足强度要求的密码（少于8字符或缺少大小写字母和数字），注册应被拒绝。

**Validates: Requirements 1.5**

### Property 23: JWT Token 有效性

*对于任意* 有效的登录凭据，返回的 JWT Token 应能通过验证且包含正确的用户信息。

**Validates: Requirements 1.1**

### Property 24: 文件移动原子性

*对于任意* 文件移动操作，移动后源位置应不存在该文件，目标位置应存在该文件。

**Validates: Requirements 2.7**

### Property 25: 文件复制完整性

*对于任意* 文件复制操作，复制后源文件和目标文件内容应完全一致。

**Validates: Requirements 2.8**


## 测试策略

### 测试框架选择

**后端测试 (.NET)**:
- **单元测试**: xUnit 2.9 + FluentAssertions 7.0
- **Mock 框架**: NSubstitute 5.3
- **假数据生成**: Bogus 35.6
- **属性测试**: FsCheck 3.0
- **集成测试**: Microsoft.AspNetCore.Mvc.Testing

**前端测试 (Next.js)**:
- **单元测试**: Vitest 2.1 + @testing-library/react 16.0
- **属性测试**: fast-check 3.x
- **E2E 测试**: Playwright 1.48
- **API Mock**: MSW 2.4

### 测试分层

```
┌─────────────────────────────────────────────────────────────────┐
│                      测试金字塔                                  │
├─────────────────────────────────────────────────────────────────┤
│                           /\                                    │
│                          /  \   E2E 测试                         │
│                         /    \  ( 关键用户流程 )                  │
│                        /──────\                                  │
│                       /        \                                 │
│                      / 集成测试  \  ( API + 数据库 )              │
│                     /──────────────\                             │
│                    /                \                            │
│                   /    单元测试      \  ( 业务逻辑 )              │
│                  /────────────────────\                          │
│                 /                      \                         │
│                /   属性测试 (PBT)       \ ( 正确性属性 )          │
│               /──────────────────────────\                       │
└─────────────────────────────────────────────────────────────────┘
```

### 属性测试配置

每个属性测试应运行至少 100 次迭代，使用随机生成的输入数据。

**后端属性测试示例**:

```csharp
// 使用 FsCheck 进行属性测试
[Property(MaxTest = 100)]
public Property FileUploadDownloadRoundTrip()
{
    return Prop.ForAll(
        Arb.From<NonEmptyString>(),
        Arb.From<byte[]>().Filter(b => b.Length > 0 && b.Length < 10_000_000),
        async (fileName, content) =>
        {
            // Feature: nexus-nas, Property 1: 文件上传下载往返一致性
            var uploadResult = await _fileService.UploadAsync(
                new MemoryStream(content), 
                fileName.Get, 
                null
            );
            
            var downloadStream = await _fileService.DownloadAsync(uploadResult.Id);
            var downloadedContent = await ReadAllBytesAsync(downloadStream);
            
            return content.SequenceEqual(downloadedContent);
        }
    );
}

[Property(MaxTest = 100)]
public Property PathTraversalDetection()
{
    return Prop.ForAll(
        Gen.Elements("../", "..\\", "/../", "\\..\\")
           .SelectMany(prefix => 
               Arb.From<NonEmptyString>().Generator
                  .Select(s => prefix + s.Get)),
        maliciousPath =>
        {
            // Feature: nexus-nas, Property 4: 路径安全检查
            try
            {
                PathHelper.ToPhysicalPath(maliciousPath, "user123");
                return false; // 应该抛出异常
            }
            catch (SecurityException)
            {
                return true; // 正确拒绝
            }
        }
    );
}
```

**前端属性测试示例**:

```typescript
// 使用 fast-check 进行属性测试
import fc from 'fast-check';
import { describe, it, expect } from 'vitest';

describe('Theme Store Properties', () => {
  it('Property 10: 主题持久化往返', () => {
    // Feature: nexus-nas, Property 10: 主题持久化往返
    fc.assert(
      fc.property(
        fc.constantFrom('spaceos', 'apple', 'minimal'),
        (theme) => {
          // 设置主题
          useThemeStore.getState().setTheme(theme);
          
          // 模拟页面刷新（重新读取 localStorage）
          const stored = JSON.parse(localStorage.getItem('theme-storage') || '{}');
          
          // 验证持久化正确
          return stored.state?.theme === theme;
        }
      ),
      { numRuns: 100 }
    );
  });
  
  it('Property 16: 全局搜索覆盖性', () => {
    // Feature: nexus-nas, Property 16: 全局搜索覆盖性
    fc.assert(
      fc.property(
        fc.array(fc.record({
          id: fc.uuid(),
          name: fc.string({ minLength: 1, maxLength: 100 }),
          type: fc.constantFrom('file', 'folder'),
        }), { minLength: 1, maxLength: 100 }),
        fc.string({ minLength: 1, maxLength: 20 }),
        (files, keyword) => {
          const matchingFiles = files.filter(f => 
            f.name.toLowerCase().includes(keyword.toLowerCase())
          );
          
          const searchResults = searchFiles(files, keyword);
          
          // 所有匹配的文件都应该在搜索结果中
          return matchingFiles.every(f => 
            searchResults.some(r => r.id === f.id)
          );
        }
      ),
      { numRuns: 100 }
    );
  });
});
```

### 单元测试与属性测试的互补

- **单元测试**: 验证具体示例、边界条件、错误处理
- **属性测试**: 验证通用属性、随机输入覆盖

两者结合提供全面的测试覆盖：
- 单元测试捕获具体的 bug
- 属性测试验证通用的正确性保证

### 测试覆盖率目标

| 层级 | 覆盖率目标 |
|------|-----------|
| 单元测试 | 85%+ |
| 集成测试 | 80%+ |
| E2E 测试 | 关键流程 100% |
| 属性测试 | 每个正确性属性 100 次迭代 |
