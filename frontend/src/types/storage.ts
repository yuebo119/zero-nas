/**
 * 存储分析相关类型定义
 */

/**
 * 磁盘状态信息
 */
export interface DiskStatusInfo {
  /** 磁盘名称/挂载点 */
  name: string;
  /** 磁盘型号 */
  model: string;
  /** 总容量（字节） */
  totalCapacity: number;
  /** 已用空间（字节） */
  usedSpace: number;
  /** 可用空间（字节） */
  availableSpace: number;
  /** 使用率（百分比） */
  usagePercent: number;
  /** 文件系统类型 */
  fileSystem: string;
  /** 健康状态: Healthy, Warning, Critical */
  healthStatus: 'Healthy' | 'Warning' | 'Critical';
  /** 磁盘温度（摄氏度），-1 表示无法获取 */
  temperature: number;
  /** 运行时间（小时），-1 表示无法获取 */
  powerOnHours: number;
}

/**
 * 存储状态响应
 */
export interface StorageStatusResponse {
  /** 磁盘信息列表 */
  disks: DiskStatusInfo[];
  /** 总容量（字节） */
  totalCapacity: number;
  /** 已用空间（字节） */
  usedSpace: number;
  /** 可用空间（字节） */
  availableSpace: number;
  /** 使用率（百分比） */
  usagePercent: number;
  /** 整体健康状态 */
  healthStatus: 'Healthy' | 'Warning' | 'Critical';
  /** 实时读取速度（字节/秒） */
  readSpeed: number;
  /** 实时写入速度（字节/秒） */
  writeSpeed: number;
}

/**
 * 大文件信息
 */
export interface LargeFileInfo {
  /** 文件 ID */
  id: string;
  /** 文件名 */
  name: string;
  /** 文件路径 */
  path: string;
  /** 文件大小（字节） */
  size: number;
  /** 文件类型 */
  mimeType: string;
  /** 修改时间 */
  modifiedAt: string;
  /** 所有者用户名 */
  ownerName: string;
}

/**
 * 大文件列表响应
 */
export interface LargeFilesResponse {
  /** 大文件列表 */
  files: LargeFileInfo[];
  /** 总数量 */
  totalCount: number;
  /** 总大小（字节） */
  totalSize: number;
}

/**
 * 重复文件信息
 */
export interface DuplicateFileInfo {
  /** 文件 ID */
  id: string;
  /** 文件名 */
  name: string;
  /** 文件路径 */
  path: string;
  /** 修改时间 */
  modifiedAt: string;
  /** 所有者用户名 */
  ownerName: string;
}

/**
 * 重复文件组
 */
export interface DuplicateFileGroup {
  /** 文件哈希值 */
  hash: string;
  /** 文件大小（字节） */
  fileSize: number;
  /** 重复文件列表 */
  files: DuplicateFileInfo[];
  /** 可节省空间（字节） */
  savableSpace: number;
}

/**
 * 重复文件检测响应
 */
export interface DuplicatesResponse {
  /** 重复文件组列表 */
  groups: DuplicateFileGroup[];
  /** 重复文件组数量 */
  groupCount: number;
  /** 重复文件总数 */
  totalDuplicates: number;
  /** 可节省的总空间（字节） */
  totalSavableSpace: number;
}

/**
 * 临时文件信息
 */
export interface TempFileInfo {
  /** 文件 ID（如果在数据库中） */
  id: string | null;
  /** 文件名 */
  name: string;
  /** 文件路径 */
  path: string;
  /** 文件大小（字节） */
  size: number;
  /** 文件类型: temp, cache, log, thumbnail */
  fileType: 'temp' | 'cache' | 'log' | 'thumbnail';
  /** 修改时间 */
  modifiedAt: string;
}

/**
 * 临时文件响应
 */
export interface TempFilesResponse {
  /** 临时文件列表 */
  files: TempFileInfo[];
  /** 总数量 */
  totalCount: number;
  /** 总大小（字节） */
  totalSize: number;
  /** 是否因扫描预算（数量/耗时上限）被截断：系统临时目录可能有数十万文件 */
  truncated?: boolean;
}

/**
 * 清理请求
 */
export interface CleanupRequest {
  /** 是否清理重复文件 */
  cleanDuplicates?: boolean;
  /** 是否清理临时文件 */
  cleanTempFiles?: boolean;
  /** 是否清理缓存文件 */
  cleanCacheFiles?: boolean;
  /** 要删除的重复文件 ID 列表 */
  duplicateFileIds?: string[];
  /** 要删除的临时文件路径列表 */
  tempFilePaths?: string[];
}

/**
 * 清理详情
 */
export interface CleanupDetail {
  /** 清理类型: duplicate, temp, cache */
  type: 'duplicate' | 'temp' | 'cache';
  /** 清理的文件数量 */
  fileCount: number;
  /** 释放的空间（字节） */
  freedSpace: number;
}

/**
 * 清理结果响应
 */
export interface CleanupResponse {
  /** 是否成功 */
  success: boolean;
  /** 清理的文件数量 */
  cleanedFileCount: number;
  /** 释放的空间（字节） */
  freedSpace: number;
  /** 清理详情 */
  details: CleanupDetail[];
  /** 错误信息（如果有） */
  errors?: string[];
}
