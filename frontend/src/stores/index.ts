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
