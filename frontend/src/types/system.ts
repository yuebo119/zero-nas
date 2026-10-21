/**
 * 系统相关类型定义
 */

/**
 * 系统健康状态
 */
export type HealthStatus = "healthy" | "warning" | "error";

/**
 * 组件连接状态
 */
export type ConnectionStatus = "connected" | "disconnected";

/**
 * 服务运行状态
 */
export type ServiceStatus = "running" | "stopped";

/**
 * CPU 资源信息
 */
export interface CpuInfo {
  /** CPU 使用率（百分比） */
  usage: number;
  /** CPU 核心数 */
  cores: number;
}

/**
 * 内存资源信息
 */
export interface MemoryInfo {
  /** 已使用内存（字节） */
  used: number;
  /** 总内存（字节） */
  total: number;
  /** 使用百分比 */
  usagePercent: number;
}

/**
 * 磁盘资源信息
 */
export interface DiskInfo {
  /** 已使用空间（字节） */
  used: number;
  /** 总空间（字节） */
  total: number;
  /** 使用百分比 */
  usagePercent: number;
}

/**
 * 网络资源信息
 */
export interface NetworkInfo {
  /** 上传速度（字节/秒） */
  uploadSpeed: number;
  /** 下载速度（字节/秒） */
  downloadSpeed: number;
}

/**
 * 系统资源信息
 */
export interface SystemResources {
  /** CPU 信息 */
  cpu: CpuInfo;
  /** 内存信息 */
  memory: MemoryInfo;
  /** 磁盘信息 */
  disk: DiskInfo;
  /** 网络信息 */
  network?: NetworkInfo;
}

/**
 * 系统组件状态
 */
export interface SystemComponents {
  /** 数据库状态 */
  database: ConnectionStatus;
  /** 存储状态 */
  storage: "available" | "unavailable";
  /** AI 服务状态 */
  aiService: ServiceStatus;
}

/**
 * 系统状态
 */
export interface SystemStatus {
  /** 系统版本 */
  version: string;
  /** 运行时间（秒） */
  uptime: number;
  /** 健康状态 */
  status: HealthStatus;
  /** 组件状态 */
  components: SystemComponents;
  /** 资源信息 */
  resources: SystemResources;
}

/**
 * 系统统计信息
 */
export interface SystemStats {
  /** 用户总数 */
  totalUsers: number;
  /** 文件总数 */
  totalFiles: number;
  /** 文件夹总数 */
  totalFolders: number;
  /** 总存储使用量（字节） */
  totalStorageUsed: number;
  /** 今日上传数 */
  todayUploads: number;
  /** 今日下载数 */
  todayDownloads: number;
}

/**
 * 活动日志项
 * 与后端 RecentActivity 记录对应（SystemDTOs.cs）：用户名是平铺字符串，时间字段名是 timestamp
 */
export interface ActivityItem {
  /** 活动 ID */
  id: string;
  /** 活动类型 */
  type: "upload" | "download" | "delete" | "share" | "login" | "logout" | "file_uploaded" | "folder_created" | "create_folder" | "rename";
  /** 活动描述 */
  description: string;
  /** 用户名 */
  username: string;
  /** 活动时间（ISO 字符串，无时区后缀按本地时间解析） */
  timestamp: string;
  /** 涉及的文件/文件夹名，供按语言重组描述文案；缺失时回退 description */
  fileName?: string | null;
}

/**
 * 系统设置
 */
export interface SystemSettings {
  /** 站点名称 */
  siteName: string;
  /** 站点描述 */
  siteDescription?: string;
  /** 是否允许注册 */
  allowRegistration: boolean;
  /** 默认存储配额（字节） */
  defaultStorageQuota: number;
  /** 最大文件大小（字节） */
  maxFileSize: number;
  /** 允许的文件类型 */
  allowedFileTypes: string[];
  /** 是否维护模式 */
  maintenanceMode: boolean;
}

/**
 * 通知消息
 */
export interface Notification {
  /** 通知 ID */
  id: string;
  /** 通知类型 */
  type: "info" | "success" | "warning" | "error";
  /** 通知标题 */
  title: string;
  /** 通知内容 */
  message: string;
  /** 是否已读 */
  isRead: boolean;
  /** 创建时间 */
  createdAt: string;
}
