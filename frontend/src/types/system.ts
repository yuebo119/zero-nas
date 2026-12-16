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
type ConnectionStatus = "connected" | "disconnected";

/**
 * 服务运行状态
 */
type ServiceStatus = "running" | "stopped";

/**
 * CPU 资源信息
 */
interface CpuInfo {
  /** CPU 使用率（百分比） */
  usage: number;
  /** CPU 核心数 */
  cores: number;
}

/**
 * 内存资源信息
 */
interface MemoryInfo {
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
interface DiskInfo {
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
interface NetworkInfo {
  /** 上传速度（字节/秒） */
  uploadSpeed: number;
  /** 下载速度（字节/秒） */
  downloadSpeed: number;
}

/**
 * 系统资源信息
 */
interface SystemResources {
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
interface SystemComponents {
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