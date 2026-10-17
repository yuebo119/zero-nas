// 下载中心相关类型定义

import type { Pagination } from './file';

// 下载类型
export type DownloadType = 'Http' | 'Https' | 'Torrent' | 'Magnet';

// 下载状态
export type DownloadStatus = 'Pending' | 'Downloading' | 'Paused' | 'Completed' | 'Failed' | 'Cancelled';

// 下载统计
export interface DownloadStats {
  activeDownloads: number;
  completedDownloads: number;
  pausedDownloads: number;
  totalDownloads: number;
  totalDownloadedBytes: number;
  currentSpeed: number;
}

// 下载任务
export interface DownloadTask {
  id: string;
  name: string;
  url: string;
  type: DownloadType;
  status: DownloadStatus;
  totalSize: number;
  downloadedSize: number;
  progress: number;
  speed: number;
  remainingTime: string | null;
  savePath: string;
  createdAt: string;
  completedAt: string | null;
  errorMessage: string | null;
  // BT 特有属性
  seeds: number | null;
  peers: number | null;
  ratio: number | null;
}

// 创建下载请求
export interface CreateDownloadRequest {
  url: string;
  savePath?: string;
  fileName?: string;
}

// 下载操作结果
export interface DownloadOperationResult {
  success: boolean;
  message?: string;
  taskId?: string;
}

// 下载任务分页响应（后端 GET /downloads 返回 PagedResult）
export interface DownloadTasksResponse {
  items: DownloadTask[];
  pagination: Pagination;
}
