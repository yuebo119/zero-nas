'use client';

/**
 * 容器终端主面板组件
 * 整合 TerminalToolbar + TerminalView + TerminalStatusBar
 * 支持多会话管理、可拖拽调整高度、会话缓冲区保留
 * Requirements: 4.3, 8.4
 */

import {
  useRef,
  useEffect,
  useCallback,
  useState,
  useMemo,
} from 'react';
import { X, GripHorizontal } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { useTerminalStore } from '@/stores/terminalStore';
import { useThemeStore } from '@/stores/themeStore';
import { useTerminalHub } from '@/hooks/useTerminalHub';
import type { TerminalSessionInfo } from '@/types/terminal';
import type { TerminalViewRef } from './TerminalView';
import { TerminalView } from './TerminalView';
import { TerminalToolbar } from './TerminalToolbar';
import { TerminalStatusBar } from './TerminalStatusBar';
import { getTerminalTheme } from './terminalThemes';

// ============================================
// 接口定义
// ============================================

export interface ContainerTerminalPanelProps {
  /** 容器 ID */
  containerId: string;
  /** 容器名称 */
  containerName: string;
  /** 面板是否可见 */
  isOpen: boolean;
  /** 关闭面板回调 */
  onClose: () => void;
}

// ============================================
// 常量
// ============================================

/** 面板最小高度（像素） */
const MIN_PANEL_HEIGHT = 200;
/** 面板最大高度（像素） */
const MAX_PANEL_HEIGHT = 800;
/** 面板默认高度（像素） */
const DEFAULT_PANEL_HEIGHT = 400;

// ============================================
// 组件实现
// ============================================

export function ContainerTerminalPanel({
  containerId,
  containerName: _containerName,
  isOpen,
  onClose,
}: ContainerTerminalPanelProps) {
  // ---- Store ----
  const {
    sessions,
    activeSessionId,
    addSession,
    removeSession,
    setActiveSession,
    updateSessionStatus,
  } = useTerminalStore();
  const theme = useThemeStore((s) => s.theme);

  // ---- 本地状态 ----
  const [panelHeight, setPanelHeight] = useState(DEFAULT_PANEL_HEIGHT);
  const [idleWarnings, setIdleWarnings] = useState<
    Record<string, number>
  >({});

  // ---- Refs ----
  // 每个会话对应一个 TerminalViewRef
  const terminalRefs = useRef<Map<string, TerminalViewRef>>(new Map());
  const isDraggingRef = useRef(false);
  const dragStartYRef = useRef(0);
  const dragStartHeightRef = useRef(0);

  // ---- 终端主题 ----
  const terminalTheme = useMemo(() => getTerminalTheme(theme), [theme]);

  // ---- 当前容器的会话列表 ----
  const containerSessions = useMemo(
    () => sessions.filter((s) => s.containerId === containerId),
    [sessions, containerId],
  );

  // ---- 当前活跃会话 ----
  const activeSession = useMemo(
    () => containerSessions.find((s) => s.sessionId === activeSessionId) ?? null,
    [containerSessions, activeSessionId],
  );

  // ---- SignalR Hub ----
  const {
    connectionState,
    createSession,
    sendInput,
    resizeTerminal,
    closeSession: hubCloseSession,
    connect,
    disconnect,
  } = useTerminalHub({
    onOutput: useCallback((sessionId: string, data: Uint8Array) => {
      const termRef = terminalRefs.current.get(sessionId);
      termRef?.write(data);
    }, []),

    onSessionCreated: useCallback(
      (session: TerminalSessionInfo) => {
        addSession(session);
      },
      [addSession],
    ),

    onSessionClosed: useCallback(
      (sessionId: string) => {
        removeSession(sessionId);
        terminalRefs.current.delete(sessionId);
      },
      [removeSession],
    ),

    onSessionError: useCallback(
      (sessionId: string) => {
        updateSessionStatus(sessionId, 'disconnected');
      },
      [updateSessionStatus],
    ),

    onIdleWarning: useCallback(
      (sessionId: string, remainingSeconds: number) => {
        setIdleWarnings((prev) => ({
          ...prev,
          [sessionId]: remainingSeconds,
        }));
      },
      [],
    ),

    onHistory: useCallback((sessionId: string, data: Uint8Array) => {
      const termRef = terminalRefs.current.get(sessionId);
      termRef?.write(data);
    }, []),
  });

  // ---- 面板打开时自动连接 ----
  useEffect(() => {
    if (isOpen) {
      connect();
    }
    return () => {
      // 面板关闭时不断开连接，保持后台会话
    };
  }, [isOpen, connect]);

  // ---- 连接状态同步到 Store ----
  useEffect(() => {
    const status =
      connectionState === 'connected'
        ? 'connected'
        : connectionState === 'reconnecting'
          ? 'reconnecting'
          : connectionState === 'connecting'
            ? 'connecting'
            : 'disconnected';

    containerSessions.forEach((s) => {
      updateSessionStatus(s.sessionId, status);
    });
  }, [connectionState, containerSessions, updateSessionStatus]);

  // ============================================
  // 事件处理
  // ============================================

  /**
   * 新建终端会话
   */
  const handleNewTerminal = useCallback(
    async (shell?: string) => {
      try {
        await createSession(containerId, shell);
      } catch (error) {
        console.error('创建终端会话失败:', error);
      }
    },
    [containerId, createSession],
  );

  /**
   * 关闭终端会话
   */
  const handleCloseSession = useCallback(
    async (sessionId: string) => {
      try {
        await hubCloseSession(sessionId);
      } catch {
        // Hub 可能已断开，直接从 Store 移除
        removeSession(sessionId);
      }
      terminalRefs.current.delete(sessionId);
      // 清除空闲警告
      setIdleWarnings((prev) => {
        const next = { ...prev };
        delete next[sessionId];
        return next;
      });
    },
    [hubCloseSession, removeSession],
  );

  /**
   * 用户输入回调
   */
  const handleTerminalData = useCallback(
    (data: string) => {
      if (!activeSessionId) return;
      const encoder = new TextEncoder();
      sendInput(activeSessionId, encoder.encode(data)).catch(() => {
        // 发送失败时静默处理，状态栏会显示断开状态
      });
    },
    [activeSessionId, sendInput],
  );

  /**
   * 终端尺寸变化回调
   */
  const handleTerminalResize = useCallback(
    (cols: number, rows: number) => {
      if (!activeSessionId) return;
      resizeTerminal(activeSessionId, cols, rows).catch(() => {
        // resize 失败时静默处理
      });
    },
    [activeSessionId, resizeTerminal],
  );

  /**
   * 保存 TerminalView ref
   */
  const setTerminalRef = useCallback(
    (sessionId: string) => (ref: TerminalViewRef | null) => {
      if (ref) {
        terminalRefs.current.set(sessionId, ref);
      }
    },
    [],
  );

  /**
   * 手动重连
   */
  const handleReconnect = useCallback(async () => {
    await disconnect();
    await connect();
  }, [disconnect, connect]);

  /**
   * 关闭面板
   */
  const handleClose = useCallback(() => {
    onClose();
  }, [onClose]);

  // ============================================
  // 拖拽调整高度
  // ============================================

  const handleDragStart = useCallback(
    (e: React.MouseEvent) => {
      e.preventDefault();
      isDraggingRef.current = true;
      dragStartYRef.current = e.clientY;
      dragStartHeightRef.current = panelHeight;

      const handleDragMove = (moveEvent: MouseEvent) => {
        if (!isDraggingRef.current) return;
        // 向上拖拽增加高度
        const delta = dragStartYRef.current - moveEvent.clientY;
        const newHeight = Math.min(
          MAX_PANEL_HEIGHT,
          Math.max(MIN_PANEL_HEIGHT, dragStartHeightRef.current + delta),
        );
        setPanelHeight(newHeight);
      };

      const handleDragEnd = () => {
        isDraggingRef.current = false;
        document.removeEventListener('mousemove', handleDragMove);
        document.removeEventListener('mouseup', handleDragEnd);
      };

      document.addEventListener('mousemove', handleDragMove);
      document.addEventListener('mouseup', handleDragEnd);
    },
    [panelHeight],
  );

  // ============================================
  // 渲染
  // ============================================

  if (!isOpen) return null;

  return (
    <div
      className="flex flex-col border-t bg-background"
      style={{ height: `${panelHeight}px` }}
    >
      {/* 拖拽手柄 */}
      <div
        className="flex cursor-row-resize items-center justify-center border-b py-0.5 hover:bg-accent/30"
        onMouseDown={handleDragStart}
        role="separator"
        aria-orientation="horizontal"
        aria-label="拖拽调整终端面板高度"
      >
        <GripHorizontal className="h-3 w-3 text-muted-foreground" />
      </div>

      {/* 工具栏 */}
      <div className="flex items-center">
        <div className="flex-1">
          <TerminalToolbar
            sessions={containerSessions}
            activeSessionId={activeSessionId}
            onSessionSelect={setActiveSession}
            onNewTerminal={handleNewTerminal}
            onCloseSession={handleCloseSession}
            connectionState={connectionState}
          />
        </div>
        {/* 关闭面板按钮 */}
        <Button
          variant="ghost"
          size="sm"
          className="mr-1 h-7 w-7 p-0"
          onClick={handleClose}
          aria-label="关闭终端面板"
        >
          <X className="h-4 w-4" />
        </Button>
      </div>

      {/* 终端视图区域 - 多会话通过显示/隐藏切换 */}
      <div className="relative flex-1 overflow-hidden">
        {containerSessions.map((session) => (
          <div
            key={session.sessionId}
            className="absolute inset-0"
            style={{
              visibility:
                session.sessionId === activeSessionId ? 'visible' : 'hidden',
              zIndex: session.sessionId === activeSessionId ? 1 : 0,
            }}
          >
            <TerminalView
              ref={setTerminalRef(session.sessionId)}
              onData={handleTerminalData}
              onResize={handleTerminalResize}
              theme={terminalTheme}
              autoFocus={session.sessionId === activeSessionId}
            />
          </div>
        ))}

        {/* 无会话时的占位提示 */}
        {containerSessions.length === 0 && (
          <div className="flex h-full items-center justify-center text-muted-foreground">
            <div className="text-center">
              <p className="text-sm">暂无终端会话</p>
              <p className="mt-1 text-xs">
                点击工具栏的"新建"按钮创建终端会话
              </p>
            </div>
          </div>
        )}
      </div>

      {/* 状态栏 */}
      <TerminalStatusBar
        connectionState={connectionState}
        containerName={activeSession?.containerName}
        shell={activeSession?.shell}
        onReconnect={handleReconnect}
        idleWarningSeconds={
          activeSessionId ? (idleWarnings[activeSessionId] ?? null) : null
        }
      />
    </div>
  );
}
