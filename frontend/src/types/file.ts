/**
 * 文件相关类型定义
 */

/**
 * 文件项接口
 */
export interface FileItem {
  /** 文件唯一标识 */
  id: string;
  /** 文件名 */
  name: string;
  /** 文件类型：文件或文件夹 */
  type: "file" | "folder";
  /** MIME 类型 */
  mimeType?: string;
  /** 文件大小（字节） */
  size: number;
  /** 文件扩展名 */
  extension?: string;
  /** 父文件夹 ID */
  parentId?: string;
  /** 虚拟路径 */
  path: string;
  /** 缩略图 URL */
  thumbnailUrl?: string;
  /** 是否已分享 */
  isShared: boolean;
  /** 是否已删除（在回收站中） */
  isDeleted?: boolean;
  /** 删除时间 */
  deletedAt?: string;
  /** 创建时间 */
  createdAt: string;
  /** 更新时间 */
  updatedAt: string;
  /** 创建者信息 */
  createdBy?: {
    id: string;
    username: string;
    avatar?: string;
  };
}

/**
 * 面包屑导航项
 */
export interface Breadcrumb {
  /** 文件夹 ID */
  id: string;
  /** 文件夹名称 */
  name: string;
}

/**
 * 分页信息
 */
export interface Pagination {
  /** 当前页码 */
  page: number;
  /** 每页数量 */
  pageSize: number;
  /** 总数量 */
  total: number;
  /** 总页数 */
  totalPages: number;
}

/**
 * 文件列表响应
 */
export interface FileListResponse {
  /** 文件列表 */
  items: FileItem[];
  /** 面包屑导航 */
  breadcrumbs: Breadcrumb[];
  /** 分页信息 */
  pagination: Pagination;
}

/**
 * 获取文件列表请求参数
 */
export interface GetFilesRequest {
  /** 文件夹 ID */
  folderId?: string;
  /** 搜索关键词 */
  search?: string;
  /** 文件类型筛选 */
  type?: string;
  /** 排序字段 */
  sortBy?: "name" | "size" | "createdAt" | "updatedAt";
  /** 排序方向 */
  sortOrder?: "asc" | "desc";
  /** 页码 */
  page?: number;
  /** 每页数量 */
  pageSize?: number;
}

/**
 * 分享链接信息
 */
export interface ShareLink {
  /** 分享链接 ID */
  id: string;
  /** 文件 ID */
  fileId: string;
  /** 分享 Token */
  token: string;
  /** 分享 URL */
  url: string;
  /** 是否需要密码 */
  hasPassword: boolean;
  /** 过期时间 */
  expiresAt?: string;
  /** 最大下载次数 */
  maxDownloads?: number;
  /** 已下载次数 */
  downloadCount: number;
  /** 创建时间 */
  createdAt: string;
}

/**
 * 创建分享链接请求
 */
export interface CreateShareRequest {
  /** 文件 ID */
  fileId: string;
  /** 访问密码（可选） */
  password?: string;
  /** 过期时间（可选） */
  expiresAt?: string;
  /** 最大下载次数（可选） */
  maxDownloads?: number;
}

/**
 * 上传进度信息
 */
export interface UploadProgress {
  /** 文件名 */
  fileName: string;
  /** 已上传字节数 */
  loaded: number;
  /** 总字节数 */
  total: number;
  /** 上传百分比 */
  percent: number;
  /** 上传状态 */
  status: "pending" | "uploading" | "paused" | "completed" | "error";
  /** 错误信息 */
  error?: string;
}

/**
 * 文件视图模式
 */
export type ViewMode = "list" | "grid";

/**
 * 文件排序选项
 */
export interface SortOption {
  /** 排序字段 */
  field: "name" | "size" | "createdAt" | "updatedAt";
  /** 排序方向 */
  order: "asc" | "desc";
}


/**
 * 分页 DTO（与后端一致）
 */
export interface PaginationDto {
  /** 当前页码 */
  page: number;
  /** 每页数量 */
  pageSize: number;
  /** 总数量 */
  total: number;
  /** 总页数 */
  totalPages: number;
}

/**
 * 分享文件项（用于批量分享时显示文件列表）
 */
export interface ShareFileItem {
  /** 文件 ID */
  id: string;
  /** 文件名（包含路径） */
  name: string;
  /** 类型：file 或 folder */
  type: "file" | "folder";
  /** 文件大小 */
  size: number;
  /** MIME 类型 */
  mimeType?: string;
}

/**
 * 分享信息（用于访问分享链接时返回）
 */
export interface ShareInfo {
  /** 分享 Token */
  token: string;
  /** 文件名 */
  fileName: string;
  /** 文件类型 */
  fileType: "file" | "folder" | "batch";
  /** 文件大小 */
  fileSize: number;
  /** MIME 类型 */
  mimeType?: string;
  /** 是否需要密码 */
  requiresPassword: boolean;
  /** 过期时间 */
  expiresAt?: string;
  /** 是否已过期 */
  isExpired: boolean;
  /** 是否已达最大下载次数 */
  isMaxDownloadsReached: boolean;
  /** 是否为批量分享 */
  isBatch?: boolean;
  /** 文件列表（批量分享或文件夹分享时） */
  files?: ShareFileItem[];
}

/**
 * 更新分享请求
 */
export interface UpdateShareRequest {
  /** 过期时间 */
  expiresAt?: string;
  /** 访问密码 */
  password?: string;
  /** 最大下载次数 */
  maxDownloads?: number;
  /** 是否移除密码 */
  removePassword?: boolean;
}

/**
 * 分享链接 DTO（与后端一致）
 */
export interface ShareLinkDto {
  /** 分享链接 ID */
  id: string;
  /** 分享 Token */
  token: string;
  /** 分享 URL */
  url: string;
  /** 过期时间 */
  expiresAt?: string;
  /** 是否有密码 */
  hasPassword: boolean;
  /** 最大下载次数 */
  maxDownloads?: number;
  /** 访问次数 */
  accessCount: number;
  /** 创建时间 */
  createdAt: string;
  /** 文件名 */
  fileName?: string;
  /** 文件类型 */
  fileType?: string;
  /** 文件大小 */
  fileSize?: number;
  /** 是否为批量分享 */
  isBatch?: boolean;
}


/**
 * 文件同步请求
 */
export interface SyncRequest {
  /** 要同步的目录路径（可选，为空则同步根目录） */
  directoryPath?: string;
  /** 是否递归同步子目录 */
  recursive?: boolean;
}

/**
 * 同步任务启动响应
 */
export interface SyncStartResponse {
  /** 同步任务 ID */
  taskId: string;
  /** 消息 */
  message: string;
}

/**
 * 同步状态响应
 */
export interface SyncStatusResponse {
  /** 同步任务 ID */
  taskId: string;
  /** 同步状态：pending, running, completed, failed */
  status: 'pending' | 'running' | 'completed' | 'failed';
  /** 总文件数 */
  totalFiles: number;
  /** 已处理文件数 */
  processedFiles: number;
  /** 新增文件数 */
  addedFiles: number;
  /** 删除文件数 */
  removedFiles: number;
  /** 更新文件数 */
  updatedFiles: number;
  /** 错误列表 */
  errors: string[];
  /** 开始时间 */
  startedAt?: string;
  /** 完成时间 */
  completedAt?: string;
}


/**
 * 批量操作错误详情
 */
export interface BatchOperationError {
  /** 文件 ID */
  fileId: string;
  /** 文件名 */
  fileName?: string;
  /** 错误代码 */
  errorCode: string;
  /** 错误消息 */
  errorMessage: string;
}

/**
 * 批量操作结果
 */
export interface BatchOperationResult {
  /** 成功数量 */
  successCount: number;
  /** 失败数量 */
  failureCount: number;
  /** 错误详情列表 */
  errors: BatchOperationError[];
}

/**
 * 批量下载请求
 */
export interface BatchDownloadRequest {
  /** 要下载的文件 ID 列表 */
  fileIds: string[];
}

/**
 * 批量删除请求
 */
export interface BatchDeleteRequest {
  /** 要删除的文件 ID 列表 */
  fileIds: string[];
  /** 是否永久删除（默认移动到回收站） */
  permanent?: boolean;
}

/**
 * 批量移动请求
 */
export interface BatchMoveRequest {
  /** 要移动的文件 ID 列表 */
  fileIds: string[];
  /** 目标文件夹 ID（为空表示根目录） */
  targetFolderId?: string | null;
}

/**
 * 批量复制请求
 */
export interface BatchCopyRequest {
  /** 要复制的文件 ID 列表 */
  fileIds: string[];
  /** 目标文件夹 ID（为空表示根目录） */
  targetFolderId?: string | null;
}
