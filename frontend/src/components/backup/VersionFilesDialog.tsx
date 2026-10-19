'use client';

/**
 * 备份版本文件浏览对话框
 *
 * 展示某个备份版本包含的文件目录树，支持按名过滤、展开收起。
 * 数据来自 GET /backup/versions/{versionId}/files（嵌套树，无需再组装）。
 */

import { useMemo, useState, useEffect } from 'react';
import { useTranslations } from 'next-intl';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { Loader2, Folder, File, ChevronRight, ChevronDown, FolderOpen } from 'lucide-react';
import { useVersionFiles } from '@/hooks/useBackup';
import type { BackupFileTree } from '@/types/backup';

/** 目录树渲染节点：聚合含子孙的汇总大小 */
interface RenderNode {
  name: string;
  path: string;
  size: number;
  children: RenderNode[];
}

function formatBytes(bytes: number): string {
  if (bytes <= 0) return '0 B';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return `${parseFloat((bytes / Math.pow(k, i)).toFixed(1))} ${sizes[i]}`;
}

/** 把后端嵌套树转成渲染节点，目录 size 自底向上汇总 */
function toRenderNode(node: BackupFileTree, parentPath: string): RenderNode {
  const path = parentPath ? `${parentPath}/${node.name}` : node.name;
  const children = (node.children ?? []).map((c) => toRenderNode(c, path));
  const size = node.type === 'directory'
    ? children.reduce((sum, c) => sum + c.size, 0)
    : node.size;
  return { name: node.name, path, size, children };
}

/** 按关键字过滤，保留命中节点的祖先链 */
function filterNode(node: RenderNode, keyword: string): RenderNode | null {
  if (!keyword) return node;
  const lower = keyword.toLowerCase();
  const children = node.children
    .map((c) => filterNode(c, lower))
    .filter((c): c is RenderNode => c !== null);
  const selfMatch = node.name.toLowerCase().includes(lower);
  if (children.length === 0 && !selfMatch) return null;
  const keptChildren = selfMatch ? node.children : children;
  return {
    ...node,
    children: keptChildren,
    size: keptChildren.reduce((sum, c) => sum + c.size, 0),
  };
}

interface TreeRowProps {
  node: RenderNode;
  depth: number;
  expanded: Set<string>;
  onToggle: (path: string) => void;
}

function TreeRow({ node, depth, expanded, onToggle }: TreeRowProps) {
  const entries = [...node.children].sort((a, b) => a.name.localeCompare(b.name));

  return (
    <>
      {entries.map((child) => {
        const isDir = child.children.length > 0;
        const isOpen = expanded.has(child.path);
        return (
          <div key={child.path}>
            <button
              type="button"
              className="flex w-full items-center gap-1.5 rounded px-2 py-1 text-left text-sm hover:bg-accent/50"
              style={{ paddingLeft: `${depth * 16 + 8}px` }}
              onClick={() => isDir && onToggle(child.path)}
            >
              {isDir ? (
                isOpen ? (
                  <ChevronDown className="h-3.5 w-3.5 shrink-0 text-muted-foreground" />
                ) : (
                  <ChevronRight className="h-3.5 w-3.5 shrink-0 text-muted-foreground" />
                )
              ) : (
                <span className="w-3.5 shrink-0" />
              )}
              {isDir ? (
                isOpen ? (
                  <FolderOpen className="h-4 w-4 shrink-0 text-muted-foreground" />
                ) : (
                  <Folder className="h-4 w-4 shrink-0 text-muted-foreground" />
                )
              ) : (
                <File className="h-4 w-4 shrink-0 text-muted-foreground" />
              )}
              <span className="flex-1 truncate">{child.name}</span>
              <span className="shrink-0 text-xs text-muted-foreground tabular-nums">
                {formatBytes(child.size)}
              </span>
            </button>
            {isDir && isOpen && (
              <TreeRow node={child} depth={depth + 1} expanded={expanded} onToggle={onToggle} />
            )}
          </div>
        );
      })}
    </>
  );
}

interface VersionFilesDialogProps {
  versionId: string | null;
  versionNumber?: number;
  open: boolean;
  onOpenChange: (open: boolean) => void;
}

/**
 * 版本文件浏览对话框
 * 展示备份版本内的目录树、各级目录汇总大小，支持按文件名过滤
 */
export function VersionFilesDialog({
  versionId,
  versionNumber,
  open,
  onOpenChange,
}: VersionFilesDialogProps) {
  const t = useTranslations('backup.versionFiles');
  const { data: tree, isLoading, error } = useVersionFiles(open && versionId ? versionId : '');
  const [keyword, setKeyword] = useState('');
  const [expanded, setExpanded] = useState<Set<string>>(new Set());

  useEffect(() => {
    if (!open) {
      setKeyword('');
      setExpanded(new Set());
    }
  }, [open]);

  const root = useMemo(() => (tree ? toRenderNode(tree, '') : null), [tree]);
  const visibleTree = useMemo(
    () => (root ? filterNode(root, keyword.trim()) : null),
    [root, keyword]
  );

  const handleToggle = (path: string) => {
    setExpanded((prev) => {
      const next = new Set(prev);
      if (next.has(path)) {
        next.delete(path);
      } else {
        next.add(path);
      }
      return next;
    });
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-2xl">
        <DialogHeader>
          <DialogTitle>{t('title')}</DialogTitle>
          <DialogDescription>
            {versionNumber !== undefined
              ? t('descriptionNamed', { version: versionNumber })
              : t('description')}
          </DialogDescription>
        </DialogHeader>

        <div className="space-y-3">
          <Input
            value={keyword}
            onChange={(e) => setKeyword(e.target.value)}
            placeholder={t('filterPlaceholder')}
          />

          {isLoading ? (
            <div className="flex items-center justify-center py-16">
              <Loader2 className="h-8 w-8 animate-spin text-muted-foreground" />
            </div>
          ) : error ? (
            <p className="py-12 text-center text-sm text-destructive">{t('loadFailed')}</p>
          ) : !tree ? (
            <div className="flex flex-col items-center justify-center py-16 text-muted-foreground">
              <Folder className="h-12 w-12 mb-3 opacity-50" />
              <p className="text-sm">{t('empty')}</p>
            </div>
          ) : (
            <>
              <p className="text-xs text-muted-foreground">
                {t('summary', { size: formatBytes(root?.size ?? 0) })}
              </p>
              <div className="max-h-[50vh] overflow-y-auto rounded-md border p-2">
                {visibleTree && visibleTree.children.length > 0 ? (
                  <TreeRow node={visibleTree} depth={0} expanded={expanded} onToggle={handleToggle} />
                ) : (
                  <p className="py-8 text-center text-sm text-muted-foreground">
                    {t('noMatch', { keyword: keyword.trim() })}
                  </p>
                )}
              </div>
            </>
          )}
        </div>
      </DialogContent>
    </Dialog>
  );
}
