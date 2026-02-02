/**
 * 系统设置相关 Hooks
 * 提供系统配置和用户偏好设置的数据获取和更新功能
 */

import { useQuery, useMutation, useQueryClient } from "@tanstack/react-query";
import { api } from "@/lib/api";
import type {
  SystemSettingsResponse,
  UpdateSystemSettingsRequest,
  UserPreferencesResponse,
  UpdateUserPreferencesRequest,
  PublicSiteSettingsResponse,
  MaintenanceStatusResponse,
  RootDirectoryResponse,
  SetRootDirectoryRequest,
  ValidatePathRequest,
  ValidatePathResponse,
  BrowseDirectoryRequest,
  BrowseDirectoryResponse,
} from "@/types/settings";

// 查询键
const QUERY_KEYS = {
  systemSettings: ["system-settings"] as const,
  userPreferences: ["user-preferences"] as const,
  publicSiteSettings: ["public-site-settings"] as const,
  maintenanceStatus: ["maintenance-status"] as const,
  rootDirectory: ["root-directory"] as const,
};

/**
 * 获取系统设置（管理员）
 */
export function useSystemSettings() {
  return useQuery({
    queryKey: QUERY_KEYS.systemSettings,
    queryFn: async () => {
      const response = await api.get<{ data: SystemSettingsResponse }>(
        "/system/settings"
      );
      return response.data.data;
    },
    staleTime: 5 * 60 * 1000, // 5 分钟
    retry: 1,
  });
}

/**
 * 更新系统设置（管理员）
 */
export function useUpdateSystemSettings() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (request: UpdateSystemSettingsRequest) => {
      const response = await api.put<{ data: SystemSettingsResponse }>(
        "/system/settings",
        request
      );
      return response.data.data;
    },
    onSuccess: (data) => {
      // 更新缓存
      queryClient.setQueryData(QUERY_KEYS.systemSettings, data);
      // 同时更新公开设置缓存
      queryClient.invalidateQueries({ queryKey: QUERY_KEYS.publicSiteSettings });
      queryClient.invalidateQueries({ queryKey: QUERY_KEYS.maintenanceStatus });
    },
  });
}

/**
 * 获取用户偏好设置
 */
export function useUserPreferences() {
  return useQuery({
    queryKey: QUERY_KEYS.userPreferences,
    queryFn: async () => {
      const response = await api.get<{ data: UserPreferencesResponse }>(
        "/users/me/preferences"
      );
      return response.data.data;
    },
    staleTime: 5 * 60 * 1000, // 5 分钟
  });
}

/**
 * 更新用户偏好设置
 */
export function useUpdateUserPreferences() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (request: UpdateUserPreferencesRequest) => {
      const response = await api.put<{ data: UserPreferencesResponse }>(
        "/users/me/preferences",
        request
      );
      return response.data.data;
    },
    onSuccess: (data) => {
      // 更新缓存
      queryClient.setQueryData(QUERY_KEYS.userPreferences, data);
    },
  });
}

/**
 * 获取公开站点设置（无需认证）
 */
export function usePublicSiteSettings() {
  return useQuery({
    queryKey: QUERY_KEYS.publicSiteSettings,
    queryFn: async () => {
      const response = await api.get<{ data: PublicSiteSettingsResponse }>(
        "/public/settings/site"
      );
      return response.data.data;
    },
    staleTime: 10 * 60 * 1000, // 10 分钟
  });
}

/**
 * 获取维护状态（无需认证）
 */
export function useMaintenanceStatus() {
  return useQuery({
    queryKey: QUERY_KEYS.maintenanceStatus,
    queryFn: async () => {
      const response = await api.get<{ data: MaintenanceStatusResponse }>(
        "/public/settings/maintenance"
      );
      return response.data.data;
    },
    staleTime: 1 * 60 * 1000, // 1 分钟
    refetchInterval: 5 * 60 * 1000, // 每 5 分钟自动刷新
  });
}

/**
 * 获取根目录配置
 */
export function useRootDirectory() {
  return useQuery({
    queryKey: QUERY_KEYS.rootDirectory,
    queryFn: async () => {
      const response = await api.get<{ data: RootDirectoryResponse }>(
        "/settings/root-directory"
      );
      return response.data.data;
    },
    staleTime: 5 * 60 * 1000, // 5 分钟
  });
}

/**
 * 设置根目录
 */
export function useSetRootDirectory() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (request: SetRootDirectoryRequest) => {
      const response = await api.post<{ data: RootDirectoryResponse }>(
        "/settings/root-directory",
        request
      );
      return response.data.data;
    },
    onSuccess: (data) => {
      // 更新缓存
      queryClient.setQueryData(QUERY_KEYS.rootDirectory, data);
      // 刷新文件列表
      queryClient.invalidateQueries({ queryKey: ["files"] });
    },
  });
}

/**
 * 验证路径
 */
export function useValidatePath() {
  return useMutation({
    mutationFn: async (request: ValidatePathRequest) => {
      const response = await api.post<{ data: ValidatePathResponse }>(
        "/settings/validate-path",
        request
      );
      return response.data.data;
    },
  });
}

/**
 * 浏览目录
 */
export function useBrowseDirectory() {
  return useMutation({
    mutationFn: async (request: BrowseDirectoryRequest) => {
      const response = await api.post<{ data: BrowseDirectoryResponse }>(
        "/settings/browse-directory",
        request
      );
      return response.data.data;
    },
  });
}

/**
 * 格式化文件大小
 */
export function formatFileSize(bytes: number): string {
  if (bytes === 0) return "0 B";
  const k = 1024;
  const sizes = ["B", "KB", "MB", "GB", "TB"];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return parseFloat((bytes / Math.pow(k, i)).toFixed(2)) + " " + sizes[i];
}

/**
 * 解析文件大小字符串为字节数
 */
export function parseFileSize(sizeStr: string): number {
  const units: Record<string, number> = {
    B: 1,
    KB: 1024,
    MB: 1024 * 1024,
    GB: 1024 * 1024 * 1024,
    TB: 1024 * 1024 * 1024 * 1024,
  };

  const match = sizeStr.match(/^(\d+(?:\.\d+)?)\s*(B|KB|MB|GB|TB)$/i);
  if (!match) return 0;

  const value = parseFloat(match[1]);
  const unit = match[2].toUpperCase();
  return Math.round(value * (units[unit] || 1));
}
