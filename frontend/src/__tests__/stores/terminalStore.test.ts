/**
 * terminalStore 单元测试
 * 测试终端会话状态管理的核心逻辑
 *
 * **Validates: Requirements 4.1, 4.2, 5.1**
 */
import { act } from '@testing-library/react';
import {
  useTerminalStore,
  selectSessions,
  selectActiveSessionId,
  selectActiveSession,
  selectSessionsByContainer,
  selectSessionCount,
} from '@/stores/terminalStore';
import type { TerminalSessionInfo } from '@/types/terminal';

/**
 * 创建测试用终端会话
 */
function createMockSession(
  overrides: Partial<TerminalSessionInfo> = {},
): TerminalSessionInfo {
  return {
    sessionId: 'session-001',
    containerId: 'container-abc',
    containerName: 'my-nginx',
    shell: '/bin/bash',
    status: 'connected',
    createdAt: '2024-06-01T10:00:00Z',
    userId: 'user-001',
    userName: 'admin',
    ...overrides,
  };
}

describe('terminalStore', () => {
  // 每个测试前重置 store
  beforeEach(() => {
    act(() => {
      useTerminalStore.getState().clearSessions();
    });
  });

  describe('初始状态', () => {
    it('初始状态应为空会话列表且无活跃会话', () => {
      const state = useTerminalStore.getState();

      expect(state.sessions).toEqual([]);
      expect(state.activeSessionId).toBeNull();
    });
  });

  describe('addSession 操作', () => {
    /**
     * 测试：添加会话应加入列表
     * Validates: Requirements 4.1
     */
    it('添加会话应加入会话列表', () => {
      const session = createMockSession();

      act(() => {
        useTerminalStore.getState().addSession(session);
      });

      const state = useTerminalStore.getState();
      expect(state.sessions).toHaveLength(1);
      expect(state.sessions[0]).toEqual(session);
    });

    /**
     * 测试：添加第一个会话时应自动设为活跃
     * Validates: Requirements 4.1
     */
    it('添加第一个会话时应自动设为活跃会话', () => {
      const session = createMockSession();

      act(() => {
        useTerminalStore.getState().addSession(session);
      });

      expect(useTerminalStore.getState().activeSessionId).toBe(
        session.sessionId,
      );
    });

    /**
     * 测试：添加后续会话应激活新会话，避免跨容器活跃 ID 隐藏当前容器
     */
    it('添加后续会话应激活新会话', () => {
      const session1 = createMockSession({ sessionId: 'session-001' });
      const session2 = createMockSession({ sessionId: 'session-002' });

      act(() => {
        useTerminalStore.getState().addSession(session1);
        useTerminalStore.getState().addSession(session2);
      });

      const state = useTerminalStore.getState();
      expect(state.sessions).toHaveLength(2);
      expect(state.activeSessionId).toBe('session-002');
    });

    it('重复恢复同一会话应更新而不是追加', () => {
      const session = createMockSession({ sessionId: 'session-001' });
      act(() => {
        useTerminalStore.getState().addSession(session);
        useTerminalStore.getState().addSession({ ...session, status: 'disconnected' });
      });

      expect(useTerminalStore.getState().sessions).toHaveLength(1);
      expect(useTerminalStore.getState().sessions[0].status).toBe('disconnected');
    });

    /**
     * 测试：可以添加多个不同容器的会话
     * Validates: Requirements 4.1
     */
    it('可以添加多个不同容器的会话', () => {
      const session1 = createMockSession({
        sessionId: 'session-001',
        containerId: 'container-a',
      });
      const session2 = createMockSession({
        sessionId: 'session-002',
        containerId: 'container-b',
      });
      const session3 = createMockSession({
        sessionId: 'session-003',
        containerId: 'container-a',
      });

      act(() => {
        useTerminalStore.getState().addSession(session1);
        useTerminalStore.getState().addSession(session2);
        useTerminalStore.getState().addSession(session3);
      });

      expect(useTerminalStore.getState().sessions).toHaveLength(3);
    });
  });

  describe('removeSession 操作', () => {
    /**
     * 测试：移除会话应从列表中删除
     * Validates: Requirements 4.2
     */
    it('移除会话应从列表中删除', () => {
      const session = createMockSession();

      act(() => {
        useTerminalStore.getState().addSession(session);
        useTerminalStore.getState().removeSession(session.sessionId);
      });

      expect(useTerminalStore.getState().sessions).toHaveLength(0);
    });

    /**
     * 测试：移除活跃会话后应自动切换到最后一个会话
     * Validates: Requirements 4.2
     */
    it('移除活跃会话后应自动切换到最后一个剩余会话', () => {
      const session1 = createMockSession({ sessionId: 'session-001' });
      const session2 = createMockSession({ sessionId: 'session-002' });
      const session3 = createMockSession({ sessionId: 'session-003' });

      act(() => {
        useTerminalStore.getState().addSession(session1);
        useTerminalStore.getState().addSession(session2);
        useTerminalStore.getState().addSession(session3);
        // 活跃会话是 session-001（第一个添加的）
        useTerminalStore.getState().removeSession('session-001');
      });

      const state = useTerminalStore.getState();
      expect(state.sessions).toHaveLength(2);
      // 应切换到最后一个剩余会话
      expect(state.activeSessionId).toBe('session-003');
    });

    /**
     * 测试：移除唯一会话后 activeSessionId 应为 null
     */
    it('移除唯一会话后 activeSessionId 应为 null', () => {
      const session = createMockSession();

      act(() => {
        useTerminalStore.getState().addSession(session);
        useTerminalStore.getState().removeSession(session.sessionId);
      });

      expect(useTerminalStore.getState().activeSessionId).toBeNull();
    });

    /**
     * 测试：移除非活跃会话不应改变 activeSessionId
     */
    it('移除非活跃会话不应改变 activeSessionId', () => {
      const session1 = createMockSession({ sessionId: 'session-001' });
      const session2 = createMockSession({ sessionId: 'session-002' });

      act(() => {
        useTerminalStore.getState().addSession(session1);
        useTerminalStore.getState().addSession(session2);
        useTerminalStore.getState().removeSession('session-002');
      });

      const state = useTerminalStore.getState();
      expect(state.sessions).toHaveLength(1);
      expect(state.activeSessionId).toBe('session-001');
    });

    /**
     * 测试：移除不存在的会话应无副作用
     */
    it('移除不存在的会话应无副作用', () => {
      const session = createMockSession();

      act(() => {
        useTerminalStore.getState().addSession(session);
        useTerminalStore.getState().removeSession('non-existent-id');
      });

      const state = useTerminalStore.getState();
      expect(state.sessions).toHaveLength(1);
      expect(state.activeSessionId).toBe(session.sessionId);
    });
  });

  describe('setActiveSession 操作', () => {
    /**
     * 测试：切换活跃会话
     * Validates: Requirements 4.2
     */
    it('应正确切换活跃会话', () => {
      const session1 = createMockSession({ sessionId: 'session-001' });
      const session2 = createMockSession({ sessionId: 'session-002' });

      act(() => {
        useTerminalStore.getState().addSession(session1);
        useTerminalStore.getState().addSession(session2);
        useTerminalStore.getState().setActiveSession('session-002');
      });

      expect(useTerminalStore.getState().activeSessionId).toBe('session-002');
    });

    /**
     * 测试：设置 null 应取消活跃会话
     */
    it('设置 null 应取消活跃会话', () => {
      const session = createMockSession();

      act(() => {
        useTerminalStore.getState().addSession(session);
        useTerminalStore.getState().setActiveSession(null);
      });

      expect(useTerminalStore.getState().activeSessionId).toBeNull();
    });
  });

  describe('updateSessionStatus 操作', () => {
    /**
     * 测试：更新会话连接状态
     * Validates: Requirements 5.1
     */
    it('应正确更新会话连接状态', () => {
      const session = createMockSession({ status: 'connecting' });

      act(() => {
        useTerminalStore.getState().addSession(session);
        useTerminalStore
          .getState()
          .updateSessionStatus(session.sessionId, 'connected');
      });

      const updated = useTerminalStore.getState().sessions[0];
      expect(updated.status).toBe('connected');
    });

    /**
     * 测试：更新状态不应影响其他字段
     */
    it('更新状态不应影响会话的其他字段', () => {
      const session = createMockSession({ status: 'connected' });

      act(() => {
        useTerminalStore.getState().addSession(session);
        useTerminalStore
          .getState()
          .updateSessionStatus(session.sessionId, 'disconnected');
      });

      const updated = useTerminalStore.getState().sessions[0];
      expect(updated.status).toBe('disconnected');
      expect(updated.sessionId).toBe(session.sessionId);
      expect(updated.containerId).toBe(session.containerId);
      expect(updated.containerName).toBe(session.containerName);
      expect(updated.shell).toBe(session.shell);
    });

    /**
     * 测试：更新不存在的会话状态应无副作用
     */
    it('更新不存在的会话状态应无副作用', () => {
      const session = createMockSession({ status: 'connected' });

      act(() => {
        useTerminalStore.getState().addSession(session);
        useTerminalStore
          .getState()
          .updateSessionStatus('non-existent-id', 'disconnected');
      });

      // 原会话状态不变
      expect(useTerminalStore.getState().sessions[0].status).toBe('connected');
    });

    /**
     * 测试：可以在所有状态之间切换
     */
    it('可以在所有状态之间切换', () => {
      const session = createMockSession({ status: 'connecting' });

      act(() => {
        useTerminalStore.getState().addSession(session);
      });

      const statuses = [
        'connected',
        'disconnected',
        'reconnecting',
        'connecting',
      ] as const;

      for (const status of statuses) {
        act(() => {
          useTerminalStore
            .getState()
            .updateSessionStatus(session.sessionId, status);
        });
        expect(useTerminalStore.getState().sessions[0].status).toBe(status);
      }
    });

    /**
     * 测试：更新一个会话状态不应影响其他会话
     */
    it('更新一个会话状态不应影响其他会话', () => {
      const session1 = createMockSession({
        sessionId: 'session-001',
        status: 'connected',
      });
      const session2 = createMockSession({
        sessionId: 'session-002',
        status: 'connected',
      });

      act(() => {
        useTerminalStore.getState().addSession(session1);
        useTerminalStore.getState().addSession(session2);
        useTerminalStore
          .getState()
          .updateSessionStatus('session-001', 'disconnected');
      });

      const sessions = useTerminalStore.getState().sessions;
      expect(sessions[0].status).toBe('disconnected');
      expect(sessions[1].status).toBe('connected');
    });
  });

  describe('clearSessions 操作', () => {
    /**
     * 测试：清空所有会话
     */
    it('应清空所有会话并重置活跃会话', () => {
      const session1 = createMockSession({ sessionId: 'session-001' });
      const session2 = createMockSession({ sessionId: 'session-002' });

      act(() => {
        useTerminalStore.getState().addSession(session1);
        useTerminalStore.getState().addSession(session2);
        useTerminalStore.getState().clearSessions();
      });

      const state = useTerminalStore.getState();
      expect(state.sessions).toEqual([]);
      expect(state.activeSessionId).toBeNull();
    });
  });

  describe('选择器', () => {
    const session1 = createMockSession({
      sessionId: 'session-001',
      containerId: 'container-a',
    });
    const session2 = createMockSession({
      sessionId: 'session-002',
      containerId: 'container-b',
    });
    const session3 = createMockSession({
      sessionId: 'session-003',
      containerId: 'container-a',
    });

    beforeEach(() => {
      act(() => {
        useTerminalStore.getState().addSession(session1);
        useTerminalStore.getState().addSession(session2);
        useTerminalStore.getState().addSession(session3);
      });
    });

    it('selectSessions 应返回所有会话', () => {
      const sessions = selectSessions(useTerminalStore.getState());
      expect(sessions).toHaveLength(3);
    });

    it('selectActiveSessionId 应返回活跃会话 ID', () => {
      const activeId = selectActiveSessionId(useTerminalStore.getState());
      expect(activeId).toBe('session-003');
    });

    it('selectActiveSession 应返回活跃会话信息', () => {
      const active = selectActiveSession(useTerminalStore.getState());
      expect(active).not.toBeNull();
      expect(active?.sessionId).toBe('session-003');
    });

    it('selectActiveSession 无活跃会话时应返回 null', () => {
      act(() => {
        useTerminalStore.getState().setActiveSession(null);
      });

      const active = selectActiveSession(useTerminalStore.getState());
      expect(active).toBeNull();
    });

    it('selectSessionsByContainer 应返回指定容器的会话', () => {
      const containerASessions = selectSessionsByContainer('container-a')(
        useTerminalStore.getState(),
      );
      expect(containerASessions).toHaveLength(2);
      expect(containerASessions[0].sessionId).toBe('session-001');
      expect(containerASessions[1].sessionId).toBe('session-003');
    });

    it('selectSessionsByContainer 无匹配时应返回空数组', () => {
      const sessions = selectSessionsByContainer('non-existent')(
        useTerminalStore.getState(),
      );
      expect(sessions).toEqual([]);
    });

    it('selectSessionCount 应返回会话数量', () => {
      const count = selectSessionCount(useTerminalStore.getState());
      expect(count).toBe(3);
    });
  });
});
