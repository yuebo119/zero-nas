'use client';

/**
 * 终端状态栏组件
 * 显示连接状态、容器名称、Shell 类型、重连按钮、空闲警告倒计时
 * Requirements: 5.2, 5.7, 8.3, 9.2
 */

import { RefreshCw, Wifi, WifiOff, AlertTriangle } from 'lucide-react';
import { Button } from '@/components/ui/button';
import type { ConnectionState } from '@/hooks/useTerminalHub';

// ============================================
// 接口定义
// ============================================

export interface TerminalStatusBarProps {
  /** 连接状态 */
  connectionState: ConnectionState;
  /** 容器名称 */
  containerName?: string;
  /** Shell 类型 */
  shell?: string;
  /** 手动重连回调 */
  onReconnect?: () => void;
  /** 空闲警告剩余秒数（null 表示无警告） */
  idleWarningSeconds?: number | null;
}

// ============================================
// 辅助函数
// ============================================

/**
 * 格式化空闲倒计时显示
 * @param seconds - 剩余秒数
 * @returns 格式化字符串，如 "4:30"
 */
function formatCountdown(seconds: number): string {
  const mins = Math.floor(seconds / 60);
  const secs = seconds % 60;
  return `${mins}:${secs.toString().padStart(2, '0')}`;
}

/**
 * 获取连接状态图标和文本
 */
function getConnectionDisplay(state: ConnectionState) {
  switch (state) {
    case 'connected':
      return {
        icon: <Wifi className="h-3 w-3 text-green-500" />,
        text: '已连接',
        textClass: 'text-green-500',
      };
    case 'connecting':
      return {
        icon: <Wifi className="h-3 w-3 animate-pulse text-yellow-500" />,
        text: '连接中...',
        textClass: 'text-yellow-500',
      };
    case 'reconnecting':
      return {
        icon: <RefreshCw className="h-3 w-3 animate-spin text-yellow-500" />,
        text: '重连中...',
        textClass: 'text-yellow-500',
      };
    case 'disconnected':
      return {
        icon: <WifiOff className="h-3 w-3 text-red-500" />,
        text: '已断开',
        textClass: 'text-red-500',
      };
  }
}

// ============================================
// 组件实现
// ============================================

export function TerminalStatusBar({
  connectionState,
  containerName,
  shell,
  onReconnect,
  idleWarningSeconds,
}: TerminalStatusBarProps) {
  const display = getConnectionDisplay(connectionState);
  const shellName = shell?.split('/').pop() ?? '';
  const showReconnectButton =
    connectionState === 'disconnected' && onReconnect;
  const showIdleWarning =
    idleWarningSeconds != null && idleWarningSeconds > 0;

  return (
    <div className="flex items-center justify-between border-t bg-muted/30 px-3 py-1 text-xs">
      {/* 左侧：连接状态 + 容器信息 */}
      <div className="flex items-center gap-3">
        {/* 连接状态 */}
        <div className="flex items-center gap-1.5">
          {display.icon}
          <span className={display.textClass}>{display.text}</span>
        </div>

        {/* 容器名称 */}
        {containerName && (
          <span className="text-muted-foreground">
            容器：<span className="text-foreground">{containerName}</span>
          </span>
        )}

        {/* Shell 类型 */}
        {shellName && (
          <span className="text-muted-foreground">
            Shell：<span className="text-foreground">{shellName}</span>
          </span>
        )}
      </div>

      {/* 右侧：警告 + 重连按钮 */}
      <div className="flex items-center gap-2">
        {/* 空闲警告倒计时 */}
        {showIdleWarning && (
          <div className="flex items-center gap-1 text-yellow-500">
            <AlertTriangle className="h-3 w-3" />
            <span>
              空闲超时警告：{formatCountdown(idleWarningSeconds)}
              后自动关闭
            </span>
          </div>
        )}

        {/* 断开时显示重连按钮 */}
        {showReconnectButton && (
          <Button
            variant="ghost"
            size="sm"
            className="h-6 gap-1 px-2 text-xs"
            onClick={onReconnect}
          >
            <RefreshCw className="h-3 w-3" />
            重新连接
          </Button>
        )}
      </div>
    </div>
  );
}
