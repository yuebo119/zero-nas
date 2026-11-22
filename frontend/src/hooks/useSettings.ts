/**
 * 系统设置相关 Hooks
 * 提供系统配置和用户偏好设置的数据获取和更新功能
 */

import { useQuery, useMutation, useQueryClient } from "@tanstack/react-query";
import { get, put, post } from "@/lib/api";
import type {
  SystemSettingsResponse,
  UpdateSystemSettingsRequest,
  UserPreferencesResponse,
  UpdateUserPreferencesRequest,
  PublicSiteSettingsResponse,
  MaintenanceStatusResponse,
  RootDirectoryResponse,
  SetRootDirectoryRequest,
  DirectorySettingsResponse,
  UpdateDirectorySettingsRequest,
  ValidatePathRequest,
  ValidatePathResponse,
  BrowseDirectoryRequest,
  BrowseDirectoryResponse,
  DatabaseConfigResponse,
  UpdateDatabaseConfigRequest,
  UpdateDatabaseConfigResponse,
  ValidateConnectionStringRequest,
  ValidateConnectionStringResponse,
} from "@/types/settings";

// 查询键
const QUERY_KEYS = {
  systemSettings: ["system-settings"] as const,
  userPreferences: ["user-preferences"] as const,
  publicSiteSettings: ["public-site-settings"] as const,
  maintenanceStatus: ["maintenance-status"] as const,
  rootDirectory: ["root-directory"] as const,
  directories: ["directories"] as const,
  databaseConfig: ["database-config"] as const,
};

/**
 * 获取系统设置（管理员）
 */
export function useSystemSettings() {
  return useQuery({
    queryKey: QUERY_KEYS.systemSettings,
    queryFn: () => get<SystemSettingsResponse>("/system/settings"),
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
    mutationFn: (request: UpdateSystemSettingsRequest) =>
      put<SystemSettingsResponse>("/system/settings", request),
    onSuccess: (data) => {
      queryClient.setQueryData(QUERY_KEYS.systemSettings, data);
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
    queryFn: () => get<UserPreferencesResponse>("/users/me/preferences"),
    staleTime: 5 * 60 * 1000, // 5 分钟
  });
}

/**
 * 更新用户偏好设置
 */
export function useUpdateUserPreferences() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (request: UpdateUserPreferencesRequest) =>
      put<UserPreferencesResponse>("/users/me/preferences", request),
    onSuccess: (data) => {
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
    queryFn: () => get<PublicSiteSettingsResponse>("/public/settings/site"),
    staleTime: 10 * 60 * 1000, // 10 分钟
  });
}

/**
 * 获取维护状态（无需认证）
 */
export function useMaintenanceStatus() {
  return useQuery({
    queryKey: QUERY_KEYS.maintenanceStatus,
    queryFn: () => get<MaintenanceStatusResponse>("/public/settings/maintenance"),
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
    queryFn: () => get<RootDirectoryResponse>("/settings/root-directory"),
    staleTime: 5 * 60 * 1000, // 5 分钟
  });
}

/**
 * 设置根目录
 */
export function useSetRootDirectory() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (request: SetRootDirectoryRequest) =>
      post<RootDirectoryResponse>("/settings/root-directory", request),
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
    mutationFn: (request: ValidatePathRequest) =>
      post<ValidatePathResponse>("/settings/validate-path", request),
  });
}

/**
 * 获取各模块目录配置（存储/下载/备份/AI 模型）
 */
export function useDirectories() {
  return useQuery({
    queryKey: QUERY_KEYS.directories,
    queryFn: () => get<DirectorySettingsResponse>("/settings/directories"),
    staleTime: 5 * 60 * 1000, // 5 分钟
  });
}

/**
 * 更新各模块目录配置
 */
export function useUpdateDirectories() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (request: UpdateDirectorySettingsRequest) =>
      put<DirectorySettingsResponse>("/settings/directories", request),
    onSuccess: (data) => {
      queryClient.setQueryData(QUERY_KEYS.directories, data);
    },
  });
}

/**
 * 浏览目录
 */
export function useBrowseDirectory() {
  return useMutation({
    mutationFn: (request: BrowseDirectoryRequest) =>
      post<BrowseDirectoryResponse>("/settings/browse-directory", request),
  });
}

/**
 * 获取数据库配置（管理员）
 */
export function useDatabaseConfig() {
  return useQuery({
    queryKey: QUERY_KEYS.databaseConfig,
    queryFn: () => get<DatabaseConfigResponse>("/system/database"),
    staleTime: 30 * 1000,
    retry: 1,
  });
}

/**
 * 更新数据库配置（管理员）
 */
export function useUpdateDatabaseConfig() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (request: UpdateDatabaseConfigRequest) =>
      put<UpdateDatabaseConfigResponse>("/system/database", request),
    onSuccess: (data) => {
      queryClient.setQueryData(QUERY_KEYS.databaseConfig, data.config);
    },
  });
}

/**
 * 验证数据库连接串（管理员）
 */
export function useValidateDatabaseConnection() {
  return useMutation({
    mutationFn: (request: ValidateConnectionStringRequest) =>
      post<ValidateConnectionStringResponse>("/system/database/validate-connection", request),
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
