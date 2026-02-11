'use client';

/**
 * 终端视图组件
 * 集成 xterm.js 5.x + FitAddon + WebLinksAddon + Unicode11Addon
 * 支持 256 色、TrueColor、文本选择复制、自适应尺寸
 * Requirements: 3.1, 3.4, 8.1, 8.2, 8.6
 */

import {
  useRef,
  useEffect,
  useImperativeHandle,
  forwardRef,
  useCallback,
  type Ref,
} from 'react';
import { Terminal } from '@xterm/xterm';
import { FitAddon } from '@xterm/addon-fit';
import { WebLinksAddon } from '@xterm/addon-web-links';
import { Unicode11Addon } from '@xterm/addon-unicode11';
import '@xterm/xterm/css/xterm.css';
import type { TerminalTheme } from '@/types/terminal';

// ============================================
// 接口定义
// ============================================

export interface TerminalViewProps {
  /** 用户输入回调 */
  onData: (data: string) => void;
  /** 终端尺寸变化回调 */
  onResize: (cols: number, rows: number) => void;
  /** 终端主题 */
  theme?: TerminalTheme;
  /** 是否自动聚焦 */
  autoFocus?: boolean;
}

export interface TerminalViewRef {
  /** 写入输出数据到终端 */
  write: (data: Uint8Array | string) => void;
  /** 清空终端 */
  clear: () => void;
  /** 聚焦终端 */
  focus: () => void;
  /** 获取当前行列数 */
  getDimensions: () => { cols: number; rows: number };
}

// ============================================
// 常量
// ============================================

/** 默认终端配置 */
const DEFAULT_TERMINAL_OPTIONS = {
  fontSize: 14,
  fontFamily: "'JetBrains Mono', 'Fira Code', 'Cascadia Code', Menlo, Monaco, 'Courier New', monospace",
  cursorBlink: true,
  cursorStyle: 'block' as const,
  scrollback: 5000,
  allowProposedApi: true,
  // 支持 256 色和 TrueColor
  allowTransparency: true,
} as const;

/** resize 事件防抖延迟（毫秒） */
const RESIZE_DEBOUNCE_MS = 150;

// ============================================
// 组件实现
// ============================================

function TerminalViewInner(
  { onData, onResize, theme, autoFocus = true }: TerminalViewProps,
  ref: Ref<TerminalViewRef>,
) {
  const containerRef = useRef<HTMLDivElement>(null);
  const terminalRef = useRef<Terminal | null>(null);
  const fitAddonRef = useRef<FitAddon | null>(null);
  const resizeTimerRef = useRef<ReturnType<typeof setTimeout> | null>(null);

  // 使用 ref 保存回调，避免 useEffect 依赖变化导致重建终端
  const onDataRef = useRef(onData);
  onDataRef.current = onData;
  const onResizeRef = useRef(onResize);
  onResizeRef.current = onResize;

  /**
   * 防抖执行 FitAddon.fit() 并通知尺寸变化
   */
  const handleResize = useCallback(() => {
    if (resizeTimerRef.current) {
      clearTimeout(resizeTimerRef.current);
    }
    resizeTimerRef.current = setTimeout(() => {
      const fitAddon = fitAddonRef.current;
      const terminal = terminalRef.current;
      if (!fitAddon || !terminal) return;

      try {
        fitAddon.fit();
        onResizeRef.current(terminal.cols, terminal.rows);
      } catch {
        // FitAddon 在容器不可见时可能抛出异常，安全忽略
      }
    }, RESIZE_DEBOUNCE_MS);
  }, []);

  /**
   * 暴露 ref 方法
   */
  useImperativeHandle(ref, () => ({
    write: (data: Uint8Array | string) => {
      terminalRef.current?.write(data);
    },
    clear: () => {
      terminalRef.current?.clear();
    },
    focus: () => {
      terminalRef.current?.focus();
    },
    getDimensions: () => ({
      cols: terminalRef.current?.cols ?? 120,
      rows: terminalRef.current?.rows ?? 30,
    }),
  }), []);

  /**
   * 初始化 xterm.js Terminal 实例
   */
  useEffect(() => {
    const container = containerRef.current;
    if (!container) return;

    // 创建 Terminal 实例
    const terminal = new Terminal({
      ...DEFAULT_TERMINAL_OPTIONS,
      theme: theme ?? undefined,
    });

    // 加载插件
    const fitAddon = new FitAddon();
    const webLinksAddon = new WebLinksAddon();
    const unicode11Addon = new Unicode11Addon();

    terminal.loadAddon(fitAddon);
    terminal.loadAddon(webLinksAddon);
    terminal.loadAddon(unicode11Addon);

    // 激活 Unicode 11 支持
    terminal.unicode.activeVersion = '11';

    // 挂载到 DOM
    terminal.open(container);

    // 保存引用
    terminalRef.current = terminal;
    fitAddonRef.current = fitAddon;

    // 注册用户输入事件
    const dataDisposable = terminal.onData((data) => {
      onDataRef.current(data);
    });

    // 初始 fit
    try {
      fitAddon.fit();
      onResizeRef.current(terminal.cols, terminal.rows);
    } catch {
      // 初始化时容器可能尚未完全渲染
    }

    // 自动聚焦
    if (autoFocus) {
      terminal.focus();
    }

    // 监听 window resize 事件
    window.addEventListener('resize', handleResize);

    // 清理函数
    return () => {
      window.removeEventListener('resize', handleResize);
      if (resizeTimerRef.current) {
        clearTimeout(resizeTimerRef.current);
      }
      dataDisposable.dispose();
      terminal.dispose();
      terminalRef.current = null;
      fitAddonRef.current = null;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  /**
   * 主题变化时更新终端主题
   */
  useEffect(() => {
    if (theme && terminalRef.current) {
      terminalRef.current.options.theme = theme;
    }
  }, [theme]);

  /**
   * 容器尺寸变化时重新 fit（使用 ResizeObserver）
   */
  useEffect(() => {
    const container = containerRef.current;
    if (!container) return;

    const observer = new ResizeObserver(() => {
      handleResize();
    });
    observer.observe(container);

    return () => {
      observer.disconnect();
    };
  }, [handleResize]);

  return (
    <div
      ref={containerRef}
      className="h-full w-full overflow-hidden"
      style={{ minHeight: '100px' }}
    />
  );
}

/**
 * 终端视图组件
 * 使用 forwardRef 暴露 write/clear/focus/getDimensions 方法
 */
export const TerminalView = forwardRef<TerminalViewRef, TerminalViewProps>(
  TerminalViewInner,
);

TerminalView.displayName = 'TerminalView';
