'use client';

/**
 * 终端工具栏组件
 * 包含会话标签页、Shell 选择、新建/关闭按钮、连接状态指示器
 * Requirements: 8.3
 */

import { useCallback } from 'react';
import {
  Plus,
  X,
  Terminal as TerminalIcon,
  ChevronDown,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu';
import {
  Tooltip,
  TooltipContent,
  TooltipTrigger,
} from '@/components/ui/tooltip';
import type { TerminalSessionInfo } from '@/types/terminal';
import type { ConnectionState } from '@/hooks/useTerminalHub';

// ============================================
// 接口定义
// ============================================

export interface TerminalToolbarProps {
  /** 会话列表 */
  sessions: TerminalSessionInfo[];
  /** 当前活跃会话 ID */
  activeSessionId: string | null;
  /** 切换会话回调 */
  onSessionSelect: (sessionId: string) => void;
  /** 新建终端回调 */
  onNewTerminal: (shell?: string) => void;
  /** 关闭会话回调 */
  onCloseSession: (sessionId: string) => void;
  /** 连接状态 */
  connectionState: ConnectionState;
}

// ============================================
// 常量
// ============================================

/** 可选 Shell 类型列表 */
const SHELL_OPTIONS = [
  { value: '/bin/bash', label: 'Bash' },
  { value: '/bin/sh', label: 'Shell' },
  { value: '/bin/zsh', label: 'Zsh' },
] as const;

/** 连接状态配色映射 */
const CONNECTION_STATE_CONFIG: Record<
  ConnectionState,
  { color: string; label: string }
> = {
  connected: { color: 'bg-green-500', label: '已连接' },
  connecting: { color: 'bg-yellow-500', label: '连接中' },
  reconnecting: { color: 'bg-yellow-500', label: '重连中' },
  disconnected: { color: 'bg-red-500', label: '已断开' },
};

// ============================================
// 子组件：连接状态指示器
// ============================================

function ConnectionIndicator({
  connectionState,
}: {
  connectionState: ConnectionState;
}) {
  const config = CONNECTION_STATE_CONFIG[connectionState];

  return (
    <Tooltip>
      <TooltipTrigger asChild>
        <div className="flex items-center gap-1.5 px-2">
          <span
            className={`h-2 w-2 rounded-full ${config.color} ${
              connectionState === 'connecting' || connectionState === 'reconnecting'
                ? 'animate-pulse'
                : ''
            }`}
          />
          <span className="text-xs text-muted-foreground">{config.label}</span>
        </div>
      </TooltipTrigger>
      <TooltipContent side="bottom">
        <p>连接状态：{config.label}</p>
      </TooltipContent>
    </Tooltip>
  );
}

// ============================================
// 子组件：会话标签页
// ============================================

function SessionTab({
  session,
  isActive,
  onSelect,
  onClose,
}: {
  session: TerminalSessionInfo;
  isActive: boolean;
  onSelect: () => void;
  onClose: (e: React.MouseEvent) => void;
}) {
  // 从 shell 路径提取简短名称
  const shellName = session.shell.split('/').pop() ?? 'sh';

  return (
    <button
      type="button"
      onClick={onSelect}
      className={`group flex items-center gap-1.5 rounded-md px-2.5 py-1 text-xs transition-colors ${
        isActive
          ? 'bg-accent text-accent-foreground'
          : 'text-muted-foreground hover:bg-accent/50 hover:text-foreground'
      }`}
    >
      <TerminalIcon className="h-3 w-3 shrink-0" />
      <span className="max-w-[100px] truncate">
        {session.containerName}
      </span>
      <span className="text-[10px] opacity-60">({shellName})</span>
      <button
        type="button"
        onClick={onClose}
        className="ml-0.5 rounded p-0.5 opacity-0 transition-opacity hover:bg-destructive/20 group-hover:opacity-100"
        aria-label={`关闭终端会话 ${session.containerName}`}
      >
        <X className="h-3 w-3" />
      </button>
    </button>
  );
}

// ============================================
// 主组件
// ============================================

export function TerminalToolbar({
  sessions,
  activeSessionId,
  onSessionSelect,
  onNewTerminal,
  onCloseSession,
  connectionState,
}: TerminalToolbarProps) {
  /**
   * 处理关闭会话（阻止事件冒泡到标签页选择）
   */
  const handleCloseSession = useCallback(
    (sessionId: string) => (e: React.MouseEvent) => {
      e.stopPropagation();
      onCloseSession(sessionId);
    },
    [onCloseSession],
  );

  return (
    <div className="flex items-center gap-1 border-b bg-muted/30 px-2 py-1">
      {/* 会话标签页列表 */}
      <div className="flex flex-1 items-center gap-0.5 overflow-x-auto">
        {sessions.map((session) => (
          <SessionTab
            key={session.sessionId}
            session={session}
            isActive={session.sessionId === activeSessionId}
            onSelect={() => onSessionSelect(session.sessionId)}
            onClose={handleCloseSession(session.sessionId)}
          />
        ))}

        {sessions.length === 0 && (
          <span className="px-2 text-xs text-muted-foreground">
            暂无终端会话
          </span>
        )}
      </div>

      {/* 右侧操作区 */}
      <div className="flex items-center gap-1">
        {/* 连接状态指示器 */}
        <ConnectionIndicator connectionState={connectionState} />

        {/* Shell 选择 + 新建终端下拉菜单 */}
        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <Button
              variant="ghost"
              size="sm"
              className="h-7 gap-1 px-2 text-xs"
              disabled={connectionState !== 'connected'}
            >
              <Plus className="h-3.5 w-3.5" />
              <span>新建</span>
              <ChevronDown className="h-3 w-3" />
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end" className="w-40">
            {/* 自动检测（默认） */}
            <DropdownMenuItem onClick={() => onNewTerminal()}>
              <TerminalIcon className="mr-2 h-4 w-4" />
              自动检测
            </DropdownMenuItem>
            {/* 指定 Shell */}
            {SHELL_OPTIONS.map((shell) => (
              <DropdownMenuItem
                key={shell.value}
                onClick={() => onNewTerminal(shell.value)}
              >
                <TerminalIcon className="mr-2 h-4 w-4" />
                {shell.label}
              </DropdownMenuItem>
            ))}
          </DropdownMenuContent>
        </DropdownMenu>
      </div>
    </div>
  );
}
