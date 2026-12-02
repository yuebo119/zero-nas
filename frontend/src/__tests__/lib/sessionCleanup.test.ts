import { resetSessionState } from '@/lib/sessionCleanup';
import { useUploadStore } from '@/stores/uploadStore';
import { useTerminalStore } from '@/stores/terminalStore';
import { useNotificationStore } from '@/stores/notificationStore';

describe('resetSessionState', () => {
  it('应取消上传并清空终端和通知状态', () => {
    const uploadId = useUploadStore.getState().addTask(new File(['a'], 'a.txt'), null);
    const controller = new AbortController();
    const abortSpy = jest.spyOn(controller, 'abort');
    useUploadStore.getState().updateTask(uploadId, { status: 'uploading', abortController: controller });
    useTerminalStore.getState().addSession({
      sessionId: 'session-1', containerId: 'container-1', containerName: 'c', shell: 'sh',
      status: 'connected', createdAt: '', userId: 'user-1', userName: 'u',
    });
    useNotificationStore.getState().addSubscribedFolder('root');

    resetSessionState();

    expect(abortSpy).toHaveBeenCalledTimes(1);
    expect(useUploadStore.getState().tasks.size).toBe(0);
    expect(useTerminalStore.getState().sessions).toEqual([]);
    expect(useNotificationStore.getState().subscribedFolders).toEqual([]);
  });
});
