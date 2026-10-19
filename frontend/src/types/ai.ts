/**
 * AI 智能相册类型定义
 */

// 人物
export interface Person {
  id: string;
  name: string | null;
  coverPhotoUrl: string | null;
  photoCount: number;
  createdAt: string;
}

// 人物详情
export interface PersonDetail extends Person {
  photos: Photo[];
}

// 照片（简化版）
export interface Photo {
  id: string;
  name: string;
  thumbnailUrl: string;
  width: number | null;
  height: number | null;
  takenAt: string | null;
}

// 人脸信息
export interface FaceInfo {
  id: string;
  photoId: string;
  x: number;
  y: number;
  width: number;
  height: number;
  confidence: number;
  personId: string | null;
}

// 图像标签
export interface ImageTag {
  tag: string;
  confidence: number;
}

// 照片 AI 信息
export interface PhotoAIInfo {
  photoId: string;
  faces: FaceInfo[];
  tags: ImageTag[];
  isProcessed: boolean;
  /** OCR 识别出的图中文字（未识别或识别不到为 null） */
  ocrText: string | null;
}

// AI 处理状态
export interface AIProcessingStatus {
  totalPhotos: number;
  processedPhotos: number;
  pendingPhotos: number;
  detectedFaces: number;
  identifiedPersons: number;
  isProcessing: boolean;
}

// AI 实时处理进度（来自 SignalR）
export interface AIProcessingProgress {
  photoId: string;
  photoName: string;
  processedCount: number;
  totalCount: number;
  detectedFaces: number;
  newPersonIds: string[];
  status: 'processing' | 'completed' | 'error';
  error?: string;
}

// 模型状态
export interface ModelStatus {
  isInitialized: boolean;
  models: {
    // 后端返回 PascalCase 键名（Dictionary 键名不受 PropertyNamingPolicy 影响）
    FaceDetection?: boolean;
    FaceRecognition?: boolean;
    ClipImage?: boolean;
    ClipText?: boolean;
    SemanticSearch?: boolean;
    // 兼容 camelCase（以防后端配置变更）
    faceDetection?: boolean;
    faceRecognition?: boolean;
    clipImage?: boolean;
    clipText?: boolean;
    semanticSearch?: boolean;
  };
  modelsPath: string;
}

// 模型下载进度（单个模型）
export interface SingleModelDownloadProgress {
  modelKey: string;
  modelName: string;
  isDownloading: boolean;
  progress: number;
  message: string;
  downloadUrl: string;
  currentSourceIndex: number;
  error?: string;
  hasError: boolean;
}

// 所有模型下载进度
export type AllModelsDownloadProgress = Record<string, SingleModelDownloadProgress>;

// 模型下载进度（兼容旧接口）
export interface ModelDownloadProgress {
  isDownloading: boolean;
  currentModel: string;
  progress: number;
  totalModels: number;
  completedModels: number;
  message: string;
  downloadUrl: string;
  error?: string;
  hasError: boolean;
  currentSourceIndex: number;
}

// 语义搜索结果
export interface SemanticSearchResult {
  id: string;
  name: string;
  thumbnailUrl: string;
  score: number;
  takenAt: string;
}

// API 请求类型
export interface NamePersonRequest {
  name: string;
}

export interface MergePersonsRequest {
  personIds: string[];
  name?: string;
}

export interface SemanticSearchRequest {
  query: string;
  limit?: number;
}

// 分页响应
export interface PersonsResponse {
  items: Person[];
  pagination: {
    page: number;
    pageSize: number;
    total: number;
    totalPages: number;
  };
}

export interface PersonPhotosResponse {
  person: Person;
  photos: Photo[];
  pagination: {
    page: number;
    pageSize: number;
    total: number;
    totalPages: number;
  };
}
