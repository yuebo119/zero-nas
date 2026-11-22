'use client';

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api';

/**
 * 媒体中心相关的自定义 Hook
 * 提供照片、视频、相册管理功能
 */

// 照片类型（对应后端 PhotoDto：ThumbnailUrl/FullUrl，无 url 字段）
interface Photo {
  id: string;
  name: string;
  fullUrl: string;
  thumbnailUrl: string;
  width: number;
  height: number;
  takenAt?: string;
  location?: {
    lat: number;
    lng: number;
    name?: string;
  };
  tags?: string[];
  createdAt: string;
}

// 视频类型（对应后端 VideoDto：ThumbnailUrl/StreamUrl，无 url 字段）
interface Video {
  id: string;
  name: string;
  streamUrl: string;
  thumbnailUrl: string;
  duration: number;
  width: number;
  height: number;
  createdAt: string;
}

// 相册类型
interface Album {
  id: string;
  name: string;
  coverUrl?: string;
  photoCount: number;
  createdAt: string;
  updatedAt: string;
}

// 分页响应
interface PagedResponse<T> {
  items: T[];
  pagination: {
    page: number;
    pageSize: number;
    total: number;
    totalPages: number;
  };
}

interface GetPhotosParams {
  page?: number;
  pageSize?: number;
  albumId?: string;
  startDate?: string;
  endDate?: string;
}

interface GetVideosParams {
  page?: number;
  pageSize?: number;
}

interface CreateAlbumParams {
  name: string;
  photoIds?: string[];
}

// 查询键
const QUERY_KEYS = {
  photos: (params: GetPhotosParams) => ['photos', params] as const,
  videos: (params: GetVideosParams) => ['videos', params] as const,
  albums: () => ['albums'] as const,
  album: (id: string) => ['album', id] as const,
};

export function usePhotos(params: GetPhotosParams = {}) {
  return useQuery({
    queryKey: QUERY_KEYS.photos(params),
    queryFn: async (): Promise<PagedResponse<Photo>> => {
      const response = await api.get<{ data: PagedResponse<Photo> }>('/media/photos', { params });
      return response.data.data;
    },
  });
}

export function useVideos(params: GetVideosParams = {}) {
  return useQuery({
    queryKey: QUERY_KEYS.videos(params),
    queryFn: async (): Promise<PagedResponse<Video>> => {
      const response = await api.get<{ data: PagedResponse<Video> }>('/media/videos', { params });
      return response.data.data;
    },
  });
}

export function useAlbums() {
  return useQuery({
    queryKey: QUERY_KEYS.albums(),
    queryFn: async (): Promise<Album[]> => {
      const response = await api.get<{ data: Album[] }>('/media/albums');
      return response.data.data;
    },
  });
}

export function useCreateAlbum() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (data: CreateAlbumParams): Promise<Album> => {
      const response = await api.post<{ data: Album }>('/media/albums', data);
      return response.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: QUERY_KEYS.albums() });
    },
  });
}

export function useSemanticSearch() {
  return useMutation({
    mutationFn: async (query: string): Promise<Photo[]> => {
      const response = await api.post<{ data: Photo[] }>('/media/photos/search', { query });
      return response.data.data;
    },
  });
}

// 获取缩略图 URL
export function getThumbnailUrl(fileId: string, size: 'small' | 'medium' | 'large' = 'medium'): string {
  const baseUrl = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:5000/api/v1';
  return `${baseUrl}/files/${fileId}/thumbnail?size=${size}`;
}


// ==================== 媒体目录管理 ====================

/**
 * 媒体目录类型
 */
export interface MediaDirectory {
  /** 目录 ID */
  id: string;
  /** 目录路径 */
  path: string;
  /** 目录类型：photos, videos, all */
  type: 'photos' | 'videos' | 'all';
  /** 最后扫描时间 */
  lastScannedAt?: string;
  /** 创建时间 */
  createdAt: string;
}

/**
 * 媒体目录列表响应
 */
export interface MediaDirectoriesResponse {
  /** 是否已配置 */
  isConfigured: boolean;
  /** 目录列表 */
  directories: MediaDirectory[];
}

/**
 * 添加媒体目录请求
 */
export interface AddMediaDirectoryRequest {
  /** 目录路径 */
  path: string;
  /** 目录类型 */
  type: 'photos' | 'videos' | 'all';
}

/**
 * 更新媒体目录请求（路径与类型均为可选，只传要改的字段）
 */
export interface UpdateMediaDirectoryRequest {
  /** 目录路径 */
  path?: string;
  /** 目录类型 */
  type?: 'photos' | 'videos' | 'all';
}

/**
 * 验证路径响应
 */
export interface ValidatePathResponse {
  /** 路径是否有效 */
  isValid: boolean;
  /** 路径是否可访问 */
  isAccessible: boolean;
  /** 错误消息 */
  errorMessage?: string;
}

// 媒体目录查询键
const MEDIA_DIRECTORY_KEYS = {
  directories: () => ['media', 'directories'] as const,
};

/**
 * 获取媒体目录列表
 */
export function useMediaDirectories() {
  return useQuery({
    queryKey: MEDIA_DIRECTORY_KEYS.directories(),
    queryFn: async (): Promise<MediaDirectoriesResponse> => {
      const response = await api.get<{ data: MediaDirectoriesResponse }>('/media/directories');
      return response.data.data;
    },
  });
}

/**
 * 添加媒体目录
 */
export function useAddMediaDirectory() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (data: AddMediaDirectoryRequest): Promise<MediaDirectory> => {
      const response = await api.post<{ data: MediaDirectory }>('/media/directories', data);
      return response.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: MEDIA_DIRECTORY_KEYS.directories() });
    },
  });
}

/**
 * 删除媒体目录
 */
export function useDeleteMediaDirectory() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (id: string): Promise<void> => {
      await api.delete(`/media/directories/${id}`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: MEDIA_DIRECTORY_KEYS.directories() });
    },
  });
}

/**
 * 更新媒体目录（路径与类型可改）
 */
export function useUpdateMediaDirectory() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async ({ id, data }: { id: string; data: UpdateMediaDirectoryRequest }): Promise<MediaDirectory> => {
      const response = await api.put<{ data: MediaDirectory }>(`/media/directories/${id}`, data);
      return response.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: MEDIA_DIRECTORY_KEYS.directories() });
    },
  });
}

/**
 * 验证媒体目录路径
 */
export function useValidateMediaDirectoryPath() {
  return useMutation({
    mutationFn: async (path: string): Promise<ValidatePathResponse> => {
      const response = await api.post<{ data: ValidatePathResponse }>('/media/directories/validate', { path });
      return response.data.data;
    },
  });
}

/**
 * 媒体扫描状态
 */
export interface MediaScanStatus {
  /** 任务 ID */
  taskId: string;
  /** 状态：pending, running, completed, failed */
  status: 'pending' | 'running' | 'completed' | 'failed';
  /** 总文件数 */
  totalFiles: number;
  /** 已处理文件数 */
  processedFiles: number;
  /** 发现的照片数 */
  photosFound: number;
  /** 发现的视频数 */
  videosFound: number;
  /** 错误列表 */
  errors: string[];
  /** 开始时间 */
  startedAt?: string;
  /** 完成时间 */
  completedAt?: string;
}

/**
 * 启动媒体扫描
 */
export function useStartMediaScan() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (directoryId?: string): Promise<{ taskId: string; message: string }> => {
      const response = await api.post<{ data: { taskId: string; message: string } }>('/media/scan', { directoryId });
      return response.data.data;
    },
    onSuccess: () => {
      // 扫描完成后刷新目录列表
      queryClient.invalidateQueries({ queryKey: MEDIA_DIRECTORY_KEYS.directories() });
    },
  });
}

/**
 * 获取媒体扫描状态
 */
export function useMediaScanStatus(taskId: string | null) {
  return useQuery({
    queryKey: ['media', 'scan', 'status', taskId],
    queryFn: async (): Promise<MediaScanStatus> => {
      const response = await api.get<{ data: MediaScanStatus }>(`/media/scan/status/${taskId}`);
      return response.data.data;
    },
    enabled: !!taskId,
    refetchInterval: (query) => {
      // 如果扫描正在进行中，每 2 秒刷新一次
      const data = query.state.data;
      if (data && (data.status === 'pending' || data.status === 'running')) {
        return 2000;
      }
      return false;
    },
  });
}


// ==================== 媒体分组 ====================

/**
 * 媒体分组项
 */
export interface MediaGroupItem {
  /** 分组键（日期或文件夹路径） */
  key: string;
  /** 分组标签（显示名称） */
  label: string;
  /** 照片列表 */
  photos: Array<{
    id: string;
    name: string;
    thumbnailUrl: string;
    fullUrl: string;
    width: number;
    height: number;
    takenAt?: string;
    location?: string;
    tags: string[];
  }>;
  /** 视频列表 */
  videos: Array<{
    id: string;
    name: string;
    thumbnailUrl: string;
    streamUrl: string;
    width: number;
    height: number;
    duration: number;
    createdAt: string;
  }>;
}

/**
 * 分组媒体响应
 */
export interface GroupedMediaResponse {
  /** 分组方式 */
  groupBy: 'date' | 'folder';
  /** 分组列表 */
  groups: MediaGroupItem[];
}

/**
 * 获取分组媒体参数
 */
export interface GetGroupedMediaParams {
  /** 分组方式：date（按日期）或 folder（按文件夹） */
  groupBy: 'date' | 'folder';
  /** 页码 */
  page?: number;
  /** 每页数量 */
  pageSize?: number;
}

// 分组媒体查询键
const GROUPED_MEDIA_KEYS = {
  grouped: (params: GetGroupedMediaParams) => ['media', 'grouped', params] as const,
};

/**
 * 获取分组媒体列表
 */
export function useGroupedMedia(params: GetGroupedMediaParams) {
  return useQuery({
    queryKey: GROUPED_MEDIA_KEYS.grouped(params),
    queryFn: async (): Promise<GroupedMediaResponse> => {
      const response = await api.get<{ data: GroupedMediaResponse }>('/media/grouped', { params });
      return response.data.data;
    },
  });
}

/**
 * 使分组媒体缓存失效
 */
export function useInvalidateGroupedMedia() {
  const queryClient = useQueryClient();
  
  return () => {
    queryClient.invalidateQueries({ queryKey: ['media', 'grouped'] });
    queryClient.invalidateQueries({ queryKey: ['photos'] });
    queryClient.invalidateQueries({ queryKey: ['videos'] });
  };
}
