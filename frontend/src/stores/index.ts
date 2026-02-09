/**
 * Stores 统一导出
 * 集中导出所有 Zustand stores
 */

// 认证状态
export {
  useAuthStore,
  selectUser,
  selectIsAuthenticated,
  selectIsLoading,
  selectStorageInfo,
} from "./authStore";

// 主题状态
export {
  useThemeStore,
  themes,
  selectTheme,
  selectColorMode,
  selectResolvedColorMode,
  type ThemeConfig,
  type ThemeVariables,
} from "./themeStore";

// 文件状态
export {
  useFileStore,
  selectCurrentFolderId,
  selectFiles,
  selectSelectedCount,
  selectIsFileSelected,
  selectClipboard,
  selectHasClipboard,
} from "./fileStore";

// 上传状态
export {
  useUploadStore,
  selectIsPanelOpen,
  selectHasActiveUploads,
  selectUploadStats,
  type UploadTask,
  type UploadStatus,
  type UploadStats,
} from "./uploadStore";

// 通知状态
export {
  useNotificationStore,
  type NotificationItem,
} from "./notificationStore";

// 用户管理状态
export {
  useUserManagementStore,
  selectViewMode,
  selectSelectedUserIds,
  selectUserSelectedCount,
  selectHasSelection,
  selectDetailPanelUserId,
  selectIsDetailPanelOpen,
  selectCreateModalOpen,
  selectEditModalUserId,
  selectIsEditModalOpen,
  selectResetPasswordModalUserId,
  selectIsResetPasswordModalOpen,
  selectHasOpenModal,
} from "./userManagementStore";

// 权限状态
export {
  usePermissionStore,
  selectFeaturePermissions,
  selectFeaturePermissionList,
  selectRole,
  selectPermissionLoading,
  selectPermissionError,
  selectIsAdmin,
  selectIsPowerOrAbove,
  selectIsUserOrAbove,
} from "./permissionStore";

// 配额状态
export {
  useQuotaStore,
  selectQuota,
  selectStorageLimit,
  selectStorageUsed,
  selectStorageAvailable,
  selectUsagePercent,
  selectSingleFileLimit,
  selectIsUnlimited,
  selectQuotaLoading,
  selectQuotaError,
  selectIsNearLimit,
  selectIsAtLimit,
  selectStorageSummary,
  QUOTA_WARNING_THRESHOLD,
  QUOTA_CRITICAL_THRESHOLD,
} from "./quotaStore";

// 语言偏好状态
export {
  useLocaleStore,
  selectLocale,
  SUPPORTED_LOCALES,
  DEFAULT_LOCALE,
  LOCALE_NAMES,
  type SupportedLocale,
} from "./localeStore";
