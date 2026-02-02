/**
 * 实时通知相关类型定义
 */

/**
 * 通知级别
 */
export type NotificationLevel = 'info' | 'success' | 'warning' | 'error';

/**
 * 文件变更类型
 */
export type FileChangeType = 'created' | 'updated' | 'deleted' | 'moved' | 'renamed';

/**
 * 系统通知
 */
export interface SystemNotification {
  /** 通知标题 */
  title: string;
  /** 通知内容 */
  message: string;
  /** 通知级别 */
  level: NotificationLevel;
  /** 时间戳 */
  timestamp: string;
}

/**
 * 文件夹变更通知
 */
export interface FolderChangedNotification {
  /** 文件夹 ID */
  folderId: string | null;
  /** 变更类型 */
  changeType: FileChangeType;
  /** 文件信息 */
  file: {
    id: string;
    name: string;
    type: 'file' | 'folder';
    size?: number;
    mimeType?: string;
  };
  /** 时间戳 */
  timestamp: string;
}

/**
 * 上传进度通知
 */
export interface UploadProgressNotification {
  /** 上传 ID */
  uploadId: string;
  /** 文件名 */
  fileName: string;
  /** 进度百分比 (0-100) */
  progress: number;
  /** 已上传字节数 */
  uploadedBytes: number;
  /** 总字节数 */
  totalBytes: number;
  /** 时间戳 */
  timestamp: string;
}

/**
 * 上传完成通知
 */
export interface UploadCompletedNotification {
  /** 上传 ID */
  uploadId: string;
  /** 文件名 */
  fileName: string;
  /** 文件信息 */
  file: {
    id: string;
    name: string;
    path: string;
  };
  /** 时间戳 */
  timestamp: string;
}

/**
 * 上传失败通知
 */
export interface UploadFailedNotification {
  /** 上传 ID */
  uploadId: string;
  /** 文件名 */
  fileName: string;
  /** 错误信息 */
  error: string;
  /** 时间戳 */
  timestamp: string;
}

/**
 * 订阅确认
 */
export interface SubscriptionConfirmed {
  /** 订阅类型 */
  type: 'folder' | 'user';
  /** 订阅 ID */
  id: string;
  /** 时间戳 */
  timestamp: string;
}

/**
 * SignalR 连接信息
 */
export interface SignalRConnectionInfo {
  /** 连接 ID */
  connectionId: string;
  /** 用户 ID */
  userId: string;
  /** 是否为管理员 */
  isAdmin: boolean;
  /** 连接时间 */
  connectedAt: string;
}

/**
 * SignalR 连接状态
 */
export type HubConnectionState = 
  | 'disconnected'
  | 'connecting'
  | 'connected'
  | 'reconnecting';
