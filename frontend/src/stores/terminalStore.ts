/**
 * 终端状态管理
 * 使用 Zustand 管理终端会话状态
 * 不使用 persist —— 终端会话是临时的，刷新页面后不保留
 */

import { create } from 'zustand';
import type {
  TerminalSessionInfo,
  TerminalSessionStatus,
} from '@/types/terminal';

/**
 * 终端状态接口
 */
interface TerminalState {
  /** 所有终端会话列表 */
  sessions: TerminalSessionInfo[];
  /** 当前活跃会话 ID */
  activeSessionId: string | null;
}

/**
 * 终端操作接口
 */
interface TerminalActions {
  /**
   * 添加终端会话
   * @param session - 终端会话信息
   */
  addSession: (session: TerminalSessionInfo) => void;

  /**
   * 移除终端会话
   * 如果移除的是当前活跃会话，自动切换到最后一个会话或置空
   * @param sessionId - 会话 ID
   */
  removeSession: (sessionId: string) => void;

  /**
   * 设置活跃会话
   * @param sessionId - 会话 ID，传 null 取消选中
   */
  setActiveSession: (sessionId: string | null) => void;

  /**
   * 更新会话连接状态
   * @param sessionId - 会话 ID
   * @param status - 新的连接状态
   */
  updateSessionStatus: (
    sessionId: string,
    status: TerminalSessionStatus,
  ) => void;

  /**
   * 清空所有会话
   */
  clearSessions: () => void;
}

/**
 * 终端 Store 类型
 */
type TerminalStore = TerminalState & TerminalActions;

/**
 * 初始状态
 */
const initialState: TerminalState = {
  sessions: [],
  activeSessionId: null,
};

/**
 * 终端状态 Store
 */
export const useTerminalStore = create<TerminalStore>()((set, get) => ({
  ...initialState,

  addSession: (session) => {
    set((state) => {
      const exists = state.sessions.some((item) => item.sessionId === session.sessionId);
      return {
        sessions: exists
          ? state.sessions.map((item) => item.sessionId === session.sessionId ? session : item)
          : [...state.sessions, session],
        // 新会话默认激活，避免其他容器的活跃 ID 让当前容器会话全部隐藏。
        activeSessionId: session.sessionId,
      };
    });
  },

  removeSession: (sessionId) => {
    const { sessions, activeSessionId } = get();
    const filtered = sessions.filter((s) => s.sessionId !== sessionId);

    // 如果移除的是活跃会话，切换到最后一个会话
    const newActiveId =
      activeSessionId === sessionId
        ? (filtered[filtered.length - 1]?.sessionId ?? null)
        : activeSessionId;

    set({
      sessions: filtered,
      activeSessionId: newActiveId,
    });
  },

  setActiveSession: (sessionId) => {
    set({ activeSessionId: sessionId });
  },

  updateSessionStatus: (sessionId, status) => {
    set((state) => ({
      sessions: state.sessions.map((s) =>
        s.sessionId === sessionId ? { ...s, status } : s,
      ),
    }));
  },

  clearSessions: () => {
    set(initialState);
  },
}));

// ============================================
// 选择器
// ============================================

/**
 * 选择器：获取所有会话
 */
export const selectSessions = (state: TerminalStore) => state.sessions;

/**
 * 选择器：获取活跃会话 ID
 */
export const selectActiveSessionId = (state: TerminalStore) =>
  state.activeSessionId;

/**
 * 选择器：获取活跃会话信息
 */
export const selectActiveSession = (state: TerminalStore) =>
  state.sessions.find((s) => s.sessionId === state.activeSessionId) ?? null;

/**
 * 选择器：获取指定容器的会话列表
 */
export const selectSessionsByContainer =
  (containerId: string) => (state: TerminalStore) =>
    state.sessions.filter((s) => s.containerId === containerId);

/**
 * 选择器：获取会话数量
 */
export const selectSessionCount = (state: TerminalStore) =>
  state.sessions.length;
