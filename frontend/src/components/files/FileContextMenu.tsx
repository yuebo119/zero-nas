'use client';

import { useEffect, useRef } from 'react';
import { useTranslations } from 'next-intl';
import { cn } from '@/lib/utils';
import {
  Download,
  Pencil,
  Copy,
  Scissors,
  Clipboard,
  Trash2,
  Share2,
  FolderOpen,
  Info,
  ShieldCheck,
} from 'lucide-react';
import type { FileItem } from '@/types/file';

/**
 * 文件右键菜单组件
 * 提供文件操作的快捷菜单
 */

export interface ContextMenuPosition {
  x: number;
  y: number;
}

interface FileContextMenuProps {
  /** 菜单位置 */
  position: ContextMenuPosition;
  /** 选中的文件 */
  selectedFile: FileItem | null;
  /** 选中的文件数量 */
  selectedCount: number;
  /** 剪贴板是否有内容 */
  hasClipboard: boolean;
  /** 关闭菜单回调 */
  onClose: () => void;
  /** 打开文件/文件夹 */
  onOpen: () => void;
  /** 下载文件 */
  onDownload: () => void;
  /** 重命名 */
  onRename: () => void;
  /** 复制 */
  onCopy: () => void;
  /** 剪切 */
  onCut: () => void;
  /** 粘贴 */
  onPaste: () => void;
  /** 删除 */
  onDelete: () => void;
  /** 分享 */
  onShare: () => void;
  /** 设置文件夹访问权限 */
  onManagePermission?: () => void;
  /** 查看详情 */
  onViewDetails: () => void;
}

interface MenuItemProps {
  icon: React.ComponentType<{ className?: string }>;
  label: string;
  onClick: () => void;
  disabled?: boolean;
  danger?: boolean;
  shortcut?: string;
}

function MenuItem({
  icon: Icon,
  label,
  onClick,
  disabled = false,
  danger = false,
  shortcut,
}: MenuItemProps) {
  return (
    <button
      className={cn(
        'flex w-full items-center gap-3 rounded-md px-3 py-2 text-sm transition-colors',
        'hover:bg-accent',
        disabled && 'opacity-50 cursor-not-allowed',
        danger && 'text-destructive hover:bg-destructive/10'
      )}
      onClick={onClick}
      disabled={disabled}
    >
      <Icon className="h-4 w-4" />
      <span className="flex-1 text-left">{label}</span>
      {shortcut && (
        <span className="text-xs text-muted-foreground">{shortcut}</span>
      )}
    </button>
  );
}

function MenuDivider() {
  return <div className="my-1 border-t" />;
}

export function FileContextMenu({
  position,
  selectedFile,
  selectedCount,
  hasClipboard,
  onClose,
  onOpen,
  onDownload,
  onRename,
  onCopy,
  onCut,
  onPaste,
  onDelete,
  onShare,
  onManagePermission,
  onViewDetails,
}: FileContextMenuProps) {
  const t = useTranslations('files.contextMenu');
  const menuRef = useRef<HTMLDivElement>(null);

  // 点击外部关闭菜单
  useEffect(() => {
    function handleClickOutside(event: MouseEvent) {
      if (menuRef.current && !menuRef.current.contains(event.target as Node)) {
        onClose();
      }
    }

    function handleEscape(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        onClose();
      }
    }

    document.addEventListener('mousedown', handleClickOutside);
    document.addEventListener('keydown', handleEscape);

    return () => {
      document.removeEventListener('mousedown', handleClickOutside);
      document.removeEventListener('keydown', handleEscape);
    };
  }, [onClose]);

  // 调整菜单位置，确保不超出视口
  useEffect(() => {
    if (menuRef.current) {
      const menu = menuRef.current;
      const rect = menu.getBoundingClientRect();
      const viewportWidth = window.innerWidth;
      const viewportHeight = window.innerHeight;

      let adjustedX = position.x;
      let adjustedY = position.y;

      // 如果菜单超出右边界
      if (position.x + rect.width > viewportWidth) {
        adjustedX = viewportWidth - rect.width - 8;
      }

      // 如果菜单超出下边界
      if (position.y + rect.height > viewportHeight) {
        adjustedY = viewportHeight - rect.height - 8;
      }

      menu.style.left = `${adjustedX}px`;
      menu.style.top = `${adjustedY}px`;
    }
  }, [position]);

  const isFolder = selectedFile?.type === 'folder';
  const hasSelection = selectedCount > 0;
  const isSingleSelection = selectedCount === 1;

  return (
    <div
      ref={menuRef}
      className={cn(
        'fixed z-50 min-w-[200px] rounded-lg border bg-popover p-1 shadow-lg',
        'animate-in fade-in-0 zoom-in-95'
      )}
      style={{ left: position.x, top: position.y }}
      role="menu"
    >
      {/* 打开 */}
      {isSingleSelection && (
        <MenuItem
          icon={FolderOpen}
          label={isFolder ? t('openFolder') : t('open')}
          onClick={onOpen}
          shortcut="Enter"
        />
      )}

      {/* 下载 */}
      {hasSelection && !isFolder && (
        <MenuItem
          icon={Download}
          label={selectedCount > 1 ? t('downloadCount', { count: selectedCount }) : t('download')}
          onClick={onDownload}
        />
      )}

      {hasSelection && <MenuDivider />}

      {/* 重命名 */}
      {isSingleSelection && (
        <MenuItem
          icon={Pencil}
          label={t('rename')}
          onClick={onRename}
          shortcut="F2"
        />
      )}

      {/* 复制 */}
      {hasSelection && (
        <MenuItem
          icon={Copy}
          label={selectedCount > 1 ? t('copyCount', { count: selectedCount }) : t('copy')}
          onClick={onCopy}
          shortcut="Ctrl+C"
        />
      )}

      {/* 剪切 */}
      {hasSelection && (
        <MenuItem
          icon={Scissors}
          label={selectedCount > 1 ? t('cutCount', { count: selectedCount }) : t('cut')}
          onClick={onCut}
          shortcut="Ctrl+X"
        />
      )}

      {/* 粘贴 */}
      <MenuItem
        icon={Clipboard}
        label={t('paste')}
        onClick={onPaste}
        disabled={!hasClipboard}
        shortcut="Ctrl+V"
      />

      <MenuDivider />

      {/* 分享 */}
      {isSingleSelection && !isFolder && (
        <MenuItem icon={Share2} label={t('share')} onClick={onShare} />
      )}

      {/* 文件夹访问权限 */}
      {isSingleSelection && isFolder && onManagePermission && (
        <MenuItem
          icon={ShieldCheck}
          label={t('managePermission')}
          onClick={onManagePermission}
        />
      )}

      {/* 查看详情 */}
      {isSingleSelection && (
        <MenuItem icon={Info} label={t('viewDetails')} onClick={onViewDetails} />
      )}

      {(isSingleSelection || hasSelection) && <MenuDivider />}

      {/* 删除 */}
      {hasSelection && (
        <MenuItem
          icon={Trash2}
          label={selectedCount > 1 ? t('deleteCount', { count: selectedCount }) : t('delete')}
          onClick={onDelete}
          danger
          shortcut="Delete"
        />
      )}
    </div>
  );
}
