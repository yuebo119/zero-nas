import { clearAppQueryCache } from '@/providers/QueryProvider';
import { usePermissionStore } from '@/stores/permissionStore';
import { useQuotaStore } from '@/stores/quotaStore';
import { useFileStore } from '@/stores/fileStore';
import { useUploadStore } from '@/stores/uploadStore';
import { useTerminalStore } from '@/stores/terminalStore';
import { useNotificationStore } from '@/stores/notificationStore';

/**
 * 清理当前会话的用户级状态。登出、刷新失败和被动 401 共用同一入口，
 * 避免上一个账号的上传、终端会话或通知延续到下一个账号。
 */
export function resetSessionState(): void {
  useUploadStore.getState().clearAll();
  if (typeof window !== 'undefined') {
    window.dispatchEvent(new CustomEvent('terminal:disconnect'));
  }
  useTerminalStore.getState().clearSessions();
  useNotificationStore.getState().reset();
  clearAppQueryCache();
  usePermissionStore.getState().reset();
  useQuotaStore.getState().reset();
  useFileStore.getState().reset();
}
