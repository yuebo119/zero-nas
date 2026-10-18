'use client';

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
import { useSnapshotFiles, type SnapshotFile } from '@/hooks/useSnapshots';

/** 目录树节点：size/fileCount 是含子孙的汇总值，ownSize/ownCount 只是该节点自身文件 */
interface TreeNode {
  name: string;
  children: Map<string, TreeNode>;
  size: number;
  fileCount: number;
  ownSize: number;
  ownCount: number;
}

function createNode(name: string): TreeNode {
  return { name, children: new Map(), size: 0, fileCount: 0, ownSize: 0, ownCount: 0 };
}

function formatBytes(bytes: number): string {
  if (bytes <= 0) return '0 B';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return `${parseFloat((bytes / Math.pow(k, i)).toFixed(1))} ${sizes[i]}`;
}

/** 把扁平文件列表按路径段组装成目录树 */
function buildTree(files: SnapshotFile[]): TreeNode {
  const root = createNode('');
  for (const file of files) {
    const segments = file.path.split(/[\\/]+/).filter(Boolean);
    let node = root;
    segments.forEach((segment, index) => {
      let child = node.children.get(segment);
      if (!child) {
        child = createNode(segment);
        node.children.set(segment, child);
      }
      node = child;
      if (index === segments.length - 1) {
        node.ownSize += file.size;
        node.ownCount += 1;
      }
    });
  }
  return root;
}

/** 自底向上汇总：目录的 size/fileCount 含全部子孙 */
function aggregate(node: TreeNode): void {
  let size = node.ownSize;
  let count = node.ownCount;
  for (const child of node.children.values()) {
    aggregate(child);
    size += child.size;
    count += child.fileCount;
  }
  node.size = size;
  node.fileCount = count;
}

/** 按关键字过滤目录树，保留命中文件的祖先链 */
function filterTree(node: TreeNode, keyword: string): TreeNode | null {
  if (!keyword) return node;
  const lower = keyword.toLowerCase();
  const filtered = createNode(node.name);
  for (const [key, child] of node.children) {
    const kept = filterTree(child, lower);
    if (kept) filtered.children.set(key, kept);
  }
  const selfMatch = node.name.toLowerCase().includes(lower);
  if (filtered.children.size === 0 && !selfMatch) return null;
  filtered.fileCount = [...filtered.children.values()].reduce((sum, c) => sum + c.fileCount, 0)
    + (selfMatch ? node.fileCount : 0);
  filtered.size = [...filtered.children.values()].reduce((sum, c) => sum + c.size, 0)
    + (selfMatch ? node.size : 0);
  return filtered;
}

interface TreeRowProps {
  node: TreeNode;
  depth: number;
  expanded: Set<string>;
  onToggle: (path: string) => void;
}

function TreeRow({ node, depth, expanded, onToggle }: TreeRowProps) {
  const entries = [...node.children.entries()].sort(([a], [b]) => a.localeCompare(b));

  return (
    <>
      {entries.map(([name, child]) => {
        const path = `${node.name}/${name}`;
        const isDir = child.children.size > 0;
        const isOpen = expanded.has(path);
        return (
          <div key={path}>
            <button
              type="button"
              className="flex w-full items-center gap-1.5 rounded px-2 py-1 text-left text-sm hover:bg-accent/50"
              style={{ paddingLeft: `${depth * 16 + 8}px` }}
              onClick={() => isDir && onToggle(path)}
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
              <span className="flex-1 truncate">{name}</span>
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

interface SnapshotFilesDialogProps {
  snapshotId: string | null;
  snapshotName?: string;
  open: boolean;
  onOpenChange: (open: boolean) => void;
}

/**
 * 快照文件浏览对话框
 * 展示快照内的目录树、各级目录大小，支持按文件名过滤
 */
export function SnapshotFilesDialog({
  snapshotId,
  snapshotName,
  open,
  onOpenChange,
}: SnapshotFilesDialogProps) {
  const t = useTranslations('storage.snapshotFiles');
  const { data: files, isLoading, error } = useSnapshotFiles(open ? snapshotId : null);
  const [keyword, setKeyword] = useState('');
  const [expanded, setExpanded] = useState<Set<string>>(new Set());

  useEffect(() => {
    if (!open) {
      setKeyword('');
      setExpanded(new Set());
    }
  }, [open]);

  const tree = useMemo(() => {
    const built = buildTree(files ?? []);
    aggregate(built);
    return built;
  }, [files]);
  const visibleTree = useMemo(() => filterTree(tree, keyword.trim()), [tree, keyword]);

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
            {snapshotName ? t('descriptionNamed', { name: snapshotName }) : t('description')}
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
          ) : !files || files.length === 0 ? (
            <div className="flex flex-col items-center justify-center py-16 text-muted-foreground">
              <Folder className="h-12 w-12 mb-3 opacity-50" />
              <p className="text-sm">{t('empty')}</p>
            </div>
          ) : (
            <>
              <p className="text-xs text-muted-foreground">
                {t('summary', {
                  count: files.length,
                  size: formatBytes(files.reduce((sum, f) => sum + f.size, 0)),
                })}
              </p>
              <div className="max-h-[50vh] overflow-y-auto rounded-md border p-2">
                {visibleTree ? (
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
