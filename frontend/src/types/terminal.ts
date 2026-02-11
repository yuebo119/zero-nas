/**
 * 容器终端相关类型定义
 * 用于 WebTerminal 功能的前端类型
 */

/**
 * 终端会话连接状态
 */
export type TerminalSessionStatus =
  | 'connecting'
  | 'connected'
  | 'disconnected'
  | 'reconnecting';

/**
 * 终端会话信息
 * 对应后端 TerminalSessionDto
 */
export interface TerminalSessionInfo {
  /** 会话唯一标识 */
  sessionId: string;
  /** 容器 ID */
  containerId: string;
  /** 容器名称 */
  containerName: string;
  /** Shell 类型（如 /bin/bash、/bin/sh） */
  shell: string;
  /** 连接状态 */
  status: TerminalSessionStatus;
  /** 创建时间（ISO 8601 格式） */
  createdAt: string;
  /** 用户 ID */
  userId: string;
  /** 用户名 */
  userName: string;
}

/**
 * 创建终端会话请求
 * 对应后端 CreateTerminalSessionRequest
 */
export interface CreateTerminalSessionRequest {
  /** 目标容器 ID */
  containerId: string;
  /** Shell 类型，不指定时自动检测 */
  shell?: string;
  /** 终端列数，默认 120 */
  cols?: number;
  /** 终端行数，默认 30 */
  rows?: number;
}

/**
 * 终端主题配置
 * 包含终端前景色、背景色和 ANSI 16 色
 */
export interface TerminalTheme {
  /** 背景色 */
  background: string;
  /** 前景色 */
  foreground: string;
  /** 光标颜色 */
  cursor: string;
  /** 光标强调色 */
  cursorAccent: string;
  /** 选中文本背景色 */
  selectionBackground: string;
  /** 选中文本前景色 */
  selectionForeground: string;
  // ANSI 标准 8 色
  black: string;
  red: string;
  green: string;
  yellow: string;
  blue: string;
  magenta: string;
  cyan: string;
  white: string;
  // ANSI 高亮 8 色
  brightBlack: string;
  brightRed: string;
  brightGreen: string;
  brightYellow: string;
  brightBlue: string;
  brightMagenta: string;
  brightCyan: string;
  brightWhite: string;
}
