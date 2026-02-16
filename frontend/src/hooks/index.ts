/**
 * 自定义 Hooks 导出
 */

export { useAuth } from './useAuth';
export { useFiles } from './useFiles';
export { useRecycleBin } from './useRecycleBin';
export { usePhotos, useVideos, useAlbums, useCreateAlbum, useSemanticSearch, getThumbnailUrl, getVideoStreamUrl } from './useMedia';
export { useTheme } from './useTheme';
export type { ThemeType, ColorMode } from './useTheme';
export { useUploadManager } from './useUploadManager';
export { 
  useShareList, 
  useShareInfo, 
  useCreateShare, 
  useVerifySharePassword, 
  useUpdateShare, 
  useDeleteShare,
  getShareDownloadUrl,
  copyShareLink 
} from './useShare';
export {
  useUsers,
  useCurrentUser,
  useUser,
  useCreateUser,
  useUpdateUser,
  useUpdateCurrentUser,
  useUpdateUserQuota as useUpdateUserQuotaFromUsers,
  useUpdateUserStatus,
  useUpdateUserRole,
  useUnlockUser,
  useResetPassword,
  useChangePassword,
  useDeleteUser,
  useUserQuota,
  useRecalculateStorage,
} from './useUsers';
export { useSignalR } from './useSignalR';
export { useAIProcessingSignalR } from './useAIProcessingSignalR';
export type {
  AIProcessingProgress,
  ProcessingStartedNotification,
  NewPersonDetectedNotification,
  ProcessingCompletedNotification,
  ProcessingErrorNotification,
  ModelStatusChangedNotification,
  ConnectionState,
  UseAIProcessingSignalROptions,
} from './useAIProcessingSignalR';
export {
  usePersons,
  usePerson,
  usePersonPhotos,
  useAIStatus,
  useModelStatus,
  usePhotoAIInfo,
  useNamePerson,
  useMergePersons,
  useSemanticSearch as useAISemanticSearch,
  useProcessPhoto,
  useProcessBatch,
  useReclusterFaces,
} from './useAI';

// 存储分析相关 Hooks
export {
  useStorageStatus,
  useLargeFiles,
  useDuplicateFiles,
  useTempFiles,
  useCleanup,
  formatBytes,
  formatSpeed,
  getHealthStatusColor,
  getHealthStatusBgColor,
  getHealthStatusLabel,
} from './useStorage';

// 系统设置相关 Hooks
export {
  useSystemSettings,
  useUpdateSystemSettings,
  useUserPreferences,
  useUpdateUserPreferences,
  usePublicSiteSettings,
  useMaintenanceStatus,
  formatFileSize,
  parseFileSize,
} from './useSettings';

// 审计日志相关 Hooks
export {
  useAuditLogs,
  useAuditLog,
  useAuditStats,
  useActionTypes,
  useEntityTypes,
  useCleanupSettings,
  useUpdateCleanupSettings,
  useExecuteCleanup,
  useExportAuditLogs,
  formatResult,
  formatEntityType,
  getActionColor,
} from './useAudit';

// Docker 管理相关 Hooks
export {
  useDockerStatus,
  useDockerStats,
  useContainers,
  useContainer,
  useContainerLogs,
  useImages,
  useStartContainer,
  useStopContainer,
  useRestartContainer,
  useRemoveContainer,
  useCreateContainer,
  usePullImage,
  useRemoveImage,
  usePruneImages,
} from './useDocker';

// 下载中心相关 Hooks
export {
  useDownloadStats,
  useDownloadTasks,
  useDownloadTask,
  useCreateDownload,
  usePauseDownload,
  useResumeDownload,
  useCancelDownload,
  useRetryDownload,
  useDeleteDownload,
} from './useDownload';

// 备份恢复相关 Hooks
export {
  useBackupPlans,
  useBackupPlan,
  useCreateBackupPlan,
  useUpdateBackupPlan,
  useDeleteBackupPlan,
  useToggleBackupPlan,
  useRunBackup,
  useBackupHistory,
  useDeleteBackupHistory,
  useBackupVersions,
  useRestoreBackup,
  useRestoreProgress,
  useCancelRestore,
  useBackupStats,
} from './useBackup';

// 安全中心相关 Hooks
export {
  useSecurityStatus,
  useFirewallRules,
  useCreateFirewallRule,
  useUpdateFirewallRule,
  useDeleteFirewallRule,
  useLoginProtection,
  useUpdateLoginProtection,
  useTwoFactorSettings,
  useEnableTwoFactor,
  useVerifyTwoFactor,
  useDisableTwoFactor,
  useSecurityEvents,
  useActiveSessions,
  useTerminateSession,
  useTerminateAllSessions,
} from './useSecurity';

// PWA 相关 Hooks
export {
  usePWA,
} from './usePWA';

// 响应式设计相关 Hooks
export {
  useMediaQuery,
  useIsMobile,
  useIsTablet,
  useIsDesktop,
  useIsLargeDesktop,
  useBreakpoint,
} from './useMediaQuery';
export type { Breakpoint } from './useMediaQuery';

// 图片懒加载相关 Hooks
export {
  useLazyImage,
  useLazyImages,
} from './useLazyImage';
export type {
  ImageLoadState,
  UseLazyImageOptions,
  UseLazyImageResult,
  UseLazyImagesOptions,
  LazyImageState,
} from './useLazyImage';

// 权限管理相关 Hooks
export {
  usePermissions,
  useRoles,
  useCheckPermission,
  useFilePermissions,
  useUserManagementPermissions,
  useSettingsPermissions,
  useBackupPermissions,
  useAuditPermissions,
  useDockerPermissions,
  useAIAlbumPermissions,
  useDownloadPermissions,
  useSharePermissions,
  permissionKeys,
} from './usePermissions';

// 配额管理相关 Hooks
export {
  useQuota,
  usePreCheckUpload,
  useBatchPreCheckUpload,
  useStorageTrend,
  useSystemQuotaStats,
  useUpdateUserQuota,
  useRecalculateUserStorage,
  formatStorageSize,
  parseStorageSize,
  getQuotaStatusColor,
  getQuotaStatusBgColor,
  getQuotaStatusLabel,
  quotaKeys,
} from './useQuota';

// 文件夹权限管理相关 Hooks
export {
  useFolderPermissions,
  useSetFolderPermission,
  useRemoveFolderPermission,
  useBatchSetFolderPermissions,
  useCheckFolderPermission,
  useFolderPermissionManager,
  getPermissionDisplayName,
  getPermissionLevel,
  permissionLevelOptions,
  folderPermissionKeys,
} from './useFolderPermissions';

// Docker Compose 项目管理相关 Hooks
export {
  COMPOSE_KEYS,
  useComposeProjects,
  useComposeProject,
  useCreateComposeProject,
  useUpdateComposeProject,
  useDeleteComposeProject,
  useDeployComposeProject,
  useStopComposeProject,
  useRestartComposeProject,
  useComposeServices,
  useComposeServiceLogs as useComposeServiceLogsHistory,
  useScaleComposeService,
  useValidateComposeFile,
  useComposeEnvironment,
  useUpdateComposeEnvironment,
  useImportComposeEnvironment,
  useExportComposeEnvironment,
  useComposeVersions,
  useRollbackComposeVersion,
} from './useCompose';

// Docker Compose 模板相关 Hooks
export {
  useComposeTemplates,
  useDeployFromTemplate,
} from './useComposeTemplates';

// Docker Compose SignalR 实时日志相关 Hooks
export {
  useComposeHub,
  useComposeDeployProgress,
  useComposeServiceLogs,
  useComposeServiceStatus,
} from './useComposeLogs';
export type {
  ComposeConnectionState,
  ComposeDeployError,
  UseComposeHubOptions,
  UseComposeHubReturn,
  UseComposeDeployProgressOptions,
  UseComposeServiceLogsOptions,
  UseComposeServiceStatusOptions,
} from './useComposeLogs';

// 健康检查相关 Hooks
export {
  useHealth,
  getStatusColor,
  detectStatusChanges,
} from './useHealth';
export type { UseHealthOptions } from './useHealth';
