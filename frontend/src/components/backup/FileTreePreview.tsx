'use client';

/**
 * 文件树预览组件
 * 
 * 显示备份内容的文件树结构，支持：
 * - 显示文件/文件夹层级结构
 * - 支持选择文件/文件夹进行恢复
 * - 显示选中文件的总大小
 * - 支持展开/折叠目录
 * - 支持全选/取消全选
 * 
 * Feature: backup-restore-enhancement
 * 需求: 6.1, 6.2, 6.3
 * **Validates: Requirements 6.1, 6.2, 6.3**
 */

import { useState, useMemo, useCallback } from 'react';
import { motion, AnimatePresence } from 'framer-motion';
import {
  Folder,
  FolderOpen,
  File,
  ChevronRight,
  ChevronDown,
  CheckSquare,
  Square,
  MinusSquare,
  HardDrive,
  FileText,
  Loader2,
} from 'lucide-react';
import { useTranslations } from 'next-intl';
import { Button } from '@/components/ui/button';
import { ScrollArea } from '@/components/ui/scroll-area';
import {
  Tooltip,
  TooltipContent,
  TooltipProvider,
  TooltipTrigger,
} from '@/components/ui/tooltip';
import { cn } from '@/lib/utils';
import { formatStorageSize } from '@/lib/utils';
import type { BackupFileTree } from '@/types/backup';

/**
 * FileTreePreview 组件 Props
 */
export interface FileTreePreviewProps {
  /** 文件树数据 */
  fileTree: BackupFileTree;
  /** 已选中的路径列表 */
  selectedPaths: string[];
  /** 选择变化回调 */
  onSelectionChange: (paths: string[]) => void;
  /** 是否正在加载 */
  isLoading?: boolean;
  /** 自定义类名 */
  className?: string;
}

/**
 * 文件树节点 Props
 */
interface TreeNodeProps {
  /** 节点数据 */
  node: BackupFileTree;
  /** 当前层级深度 */
  depth: number;
  /** 已选中的路径集合 */
  selectedPaths: Set<string>;
  /** 展开的路径集合 */
  expandedPaths: Set<string>;
  /** 选择变化回调 */
  onToggleSelect: (path: string, node: BackupFileTree) => void;
  /** 展开/折叠回调 */
  onToggleExpand: (path: string) => void;
  /** 所有路径到节点的映射 */
  pathToNodeMap: Map<string, BackupFileTree>;
}

/**
 * 获取文件图标
 * 
 * @param filename - 文件名
 * @returns 对应的图标组件
 */
function getFileIcon(filename: string): React.ReactNode {
  const ext = filename.split('.').pop()?.toLowerCase() || '';
  
  // 根据扩展名返回不同图标
  const iconClass = 'h-4 w-4 flex-shrink-0';
  
  // 文档类型
  if (['txt', 'md', 'doc', 'docx', 'pdf'].includes(ext)) {
    return <FileText className={cn(iconClass, 'text-blue-500')} />;
  }
  
  // 默认文件图标
  return <File className={cn(iconClass, 'text-muted-foreground')} />;
}

/**
 * 收集节点下所有文件路径
 * 
 * @param node - 文件树节点
 * @returns 所有文件路径数组
 */
export function collectAllFilePaths(node: BackupFileTree): string[] {
  const paths: string[] = [];
  
  if (node.type === 'file') {
    paths.push(node.path);
  } else if (node.children) {
    for (const child of node.children) {
      paths.push(...collectAllFilePaths(child));
    }
  }
  
  return paths;
}

/**
 * 构建路径到节点的映射
 * 
 * @param node - 文件树节点
 * @param map - 映射对象
 */
function buildPathToNodeMap(
  node: BackupFileTree,
  map: Map<string, BackupFileTree>
): void {
  map.set(node.path, node);
  if (node.children) {
    for (const child of node.children) {
      buildPathToNodeMap(child, map);
    }
  }
}

/**
 * 计算选中文件的总大小
 * 
 * 属性 15：恢复文件总大小计算
 * 对于任意选中的文件集合，显示的总大小应等于所有选中文件大小之和
 * 
 * @param selectedPaths - 选中的路径集合
 * @param pathToNodeMap - 路径到节点的映射
 * @returns 总大小（字节）
 */
export function calculateSelectedSize(
  selectedPaths: Set<string>,
  pathToNodeMap: Map<string, BackupFileTree>
): number {
  let totalSize = 0;
  
  for (const path of selectedPaths) {
    const node = pathToNodeMap.get(path);
    if (node && node.type === 'file') {
      totalSize += node.size;
    }
  }
  
  return totalSize;
}

/**
 * 计算选中的文件数量
 * 
 * @param selectedPaths - 选中的路径集合
 * @param pathToNodeMap - 路径到节点的映射
 * @returns 文件数量
 */
export function calculateSelectedFileCount(
  selectedPaths: Set<string>,
  pathToNodeMap: Map<string, BackupFileTree>
): number {
  let count = 0;
  
  for (const path of selectedPaths) {
    const node = pathToNodeMap.get(path);
    if (node && node.type === 'file') {
      count++;
    }
  }
  
  return count;
}

/**
 * 获取节点的选中状态
 * 
 * @param node - 文件树节点
 * @param selectedPaths - 选中的路径集合
 * @returns 'checked' | 'unchecked' | 'indeterminate'
 */
function getNodeCheckState(
  node: BackupFileTree,
  selectedPaths: Set<string>
): 'checked' | 'unchecked' | 'indeterminate' {
  if (node.type === 'file') {
    return selectedPaths.has(node.path) ? 'checked' : 'unchecked';
  }
  
  // 目录：检查所有子文件
  const allFilePaths = collectAllFilePaths(node);
  if (allFilePaths.length === 0) {
    return 'unchecked';
  }
  
  const selectedCount = allFilePaths.filter(p => selectedPaths.has(p)).length;
  
  if (selectedCount === 0) {
    return 'unchecked';
  } else if (selectedCount === allFilePaths.length) {
    return 'checked';
  } else {
    return 'indeterminate';
  }
}

/**
 * 树节点动画变体
 */
const nodeVariants = {
  hidden: { opacity: 0, height: 0 },
  visible: { 
    opacity: 1, 
    height: 'auto',
    transition: { duration: 0.2, ease: 'easeOut' as const }
  },
  exit: { 
    opacity: 0, 
    height: 0,
    transition: { duration: 0.15, ease: 'easeIn' as const }
  },
};

/**
 * 树节点组件
 */
function TreeNode({
  node,
  depth,
  selectedPaths,
  expandedPaths,
  onToggleSelect,
  onToggleExpand,
  pathToNodeMap,
}: TreeNodeProps) {
  const t = useTranslations('backup');
  const isExpanded = expandedPaths.has(node.path);
  const checkState = getNodeCheckState(node, selectedPaths);
  const isDirectory = node.type === 'directory';
  const hasChildren = isDirectory && node.children && node.children.length > 0;
  
  // 处理复选框点击
  const handleCheckboxChange = useCallback(() => {
    onToggleSelect(node.path, node);
  }, [node, onToggleSelect]);
  
  // 处理展开/折叠点击
  const handleExpandClick = useCallback(() => {
    if (hasChildren) {
      onToggleExpand(node.path);
    }
  }, [hasChildren, node.path, onToggleExpand]);
  
  return (
    <div>
      {/* 节点行 */}
      <div
        className={cn(
          'flex items-center gap-2 py-1.5 px-2 rounded-md',
          'hover:bg-accent/50 transition-colors cursor-pointer',
          'group'
        )}
        style={{ paddingLeft: `${depth * 20 + 8}px` }}
      >
        {/* 展开/折叠按钮 */}
        <button
          type="button"
          onClick={handleExpandClick}
          className={cn(
            'p-0.5 rounded hover:bg-accent',
            !hasChildren && 'invisible'
          )}
          aria-label={isExpanded ? t('fileTree.collapse') : t('fileTree.expand')}
        >
          {isExpanded ? (
            <ChevronDown className="h-4 w-4 text-muted-foreground" />
          ) : (
            <ChevronRight className="h-4 w-4 text-muted-foreground" />
          )}
        </button>
        
        {/* 复选框 */}
        <div onClick={handleCheckboxChange} className="cursor-pointer">
          {checkState === 'checked' ? (
            <CheckSquare className="h-4 w-4 text-primary" />
          ) : checkState === 'indeterminate' ? (
            <MinusSquare className="h-4 w-4 text-primary" />
          ) : (
            <Square className="h-4 w-4 text-muted-foreground group-hover:text-foreground" />
          )}
        </div>
        
        {/* 图标 */}
        {isDirectory ? (
          isExpanded ? (
            <FolderOpen className="h-4 w-4 text-yellow-500 flex-shrink-0" />
          ) : (
            <Folder className="h-4 w-4 text-yellow-500 flex-shrink-0" />
          )
        ) : (
          getFileIcon(node.name)
        )}
        
        {/* 名称 */}
        <span 
          className="flex-1 truncate text-sm"
          onClick={handleCheckboxChange}
        >
          {node.name}
        </span>
        
        {/* 大小 */}
        <span className="text-xs text-muted-foreground flex-shrink-0">
          {formatStorageSize(node.size)}
        </span>
      </div>
      
      {/* 子节点 */}
      <AnimatePresence>
        {isExpanded && hasChildren && (
          <motion.div
            variants={nodeVariants}
            initial="hidden"
            animate="visible"
            exit="exit"
          >
            {node.children!.map((child) => (
              <TreeNode
                key={child.path}
                node={child}
                depth={depth + 1}
                selectedPaths={selectedPaths}
                expandedPaths={expandedPaths}
                onToggleSelect={onToggleSelect}
                onToggleExpand={onToggleExpand}
                pathToNodeMap={pathToNodeMap}
              />
            ))}
          </motion.div>
        )}
      </AnimatePresence>
    </div>
  );
}

/**
 * 空状态组件
 */
function EmptyState() {
  const t = useTranslations('backup');
  return (
    <div className="flex flex-col items-center justify-center py-12 text-muted-foreground">
      <Folder className="h-12 w-12 mb-4 opacity-50" />
      <p className="text-lg font-medium">{t('fileTree.noFiles')}</p>
      <p className="text-sm mt-1">{t('fileTree.noFilesDesc')}</p>
    </div>
  );
}

/**
 * 加载状态组件
 */
function LoadingState() {
  const t = useTranslations('backup');
  return (
    <div className="flex items-center justify-center py-12">
      <Loader2 className="h-8 w-8 animate-spin text-muted-foreground" />
      <span className="ml-3 text-muted-foreground">{t('fileTree.loadingTree')}</span>
    </div>
  );
}

/**
 * 文件树预览组件
 * 
 * 显示备份内容的文件树结构，支持选择文件/文件夹进行恢复。
 * 
 * 功能：
 * - 显示文件树结构（需求 6.1）
 * - 支持选择文件/文件夹（需求 6.2）
 * - 显示选中文件的总大小（需求 6.3）
 */
export function FileTreePreview({
  fileTree,
  selectedPaths,
  onSelectionChange,
  isLoading = false,
  className,
}: FileTreePreviewProps) {
  // 展开的路径集合
  const [expandedPaths, setExpandedPaths] = useState<Set<string>>(
    () => new Set([fileTree.path]) // 默认展开根目录
  );
  
  // 选中的路径集合
  const selectedPathsSet = useMemo(
    () => new Set(selectedPaths),
    [selectedPaths]
  );
  
  // 构建路径到节点的映射
  const pathToNodeMap = useMemo(() => {
    const map = new Map<string, BackupFileTree>();
    buildPathToNodeMap(fileTree, map);
    return map;
  }, [fileTree]);
  
  // 翻译函数（必须在任何 early return 之前调用，遵守 Hook 顺序规则）
  const t = useTranslations('backup');

  // 收集所有文件路径
  const allFilePaths = useMemo(
    () => collectAllFilePaths(fileTree),
    [fileTree]
  );
  
  // 计算选中的总大小
  const selectedSize = useMemo(
    () => calculateSelectedSize(selectedPathsSet, pathToNodeMap),
    [selectedPathsSet, pathToNodeMap]
  );
  
  // 计算选中的文件数量
  const selectedFileCount = useMemo(
    () => calculateSelectedFileCount(selectedPathsSet, pathToNodeMap),
    [selectedPathsSet, pathToNodeMap]
  );
  
  // 处理节点选择切换
  const handleToggleSelect = useCallback(
    (path: string, node: BackupFileTree) => {
      const newSelectedPaths = new Set(selectedPathsSet);
      
      if (node.type === 'file') {
        // 文件：直接切换选中状态
        if (newSelectedPaths.has(path)) {
          newSelectedPaths.delete(path);
        } else {
          newSelectedPaths.add(path);
        }
      } else {
        // 目录：切换所有子文件的选中状态
        const childFilePaths = collectAllFilePaths(node);
        const allSelected = childFilePaths.every(p => newSelectedPaths.has(p));
        
        if (allSelected) {
          // 全部取消选中
          for (const p of childFilePaths) {
            newSelectedPaths.delete(p);
          }
        } else {
          // 全部选中
          for (const p of childFilePaths) {
            newSelectedPaths.add(p);
          }
        }
      }
      
      onSelectionChange(Array.from(newSelectedPaths));
    },
    [selectedPathsSet, onSelectionChange]
  );
  
  // 处理展开/折叠切换
  const handleToggleExpand = useCallback((path: string) => {
    setExpandedPaths(prev => {
      const newSet = new Set(prev);
      if (newSet.has(path)) {
        newSet.delete(path);
      } else {
        newSet.add(path);
      }
      return newSet;
    });
  }, []);
  
  // 全选
  const handleSelectAll = useCallback(() => {
    onSelectionChange(allFilePaths);
  }, [allFilePaths, onSelectionChange]);
  
  // 取消全选
  const handleDeselectAll = useCallback(() => {
    onSelectionChange([]);
  }, [onSelectionChange]);
  
  // 展开全部
  const handleExpandAll = useCallback(() => {
    const allPaths = new Set<string>();
    const collectPaths = (node: BackupFileTree) => {
      if (node.type === 'directory') {
        allPaths.add(node.path);
        node.children?.forEach(collectPaths);
      }
    };
    collectPaths(fileTree);
    setExpandedPaths(allPaths);
  }, [fileTree]);
  
  // 折叠全部
  const handleCollapseAll = useCallback(() => {
    setExpandedPaths(new Set([fileTree.path])); // 只保留根目录展开
  }, [fileTree.path]);
  
  // 加载状态
  if (isLoading) {
    return (
      <div className={className}>
        <LoadingState />
      </div>
    );
  }
  
  // 空状态
  if (!fileTree.children || fileTree.children.length === 0) {
    return (
      <div className={className}>
        <EmptyState />
      </div>
    );
  }
  
  // 判断是否全选
  const isAllSelected = allFilePaths.length > 0 &&
    allFilePaths.every(p => selectedPathsSet.has(p));
  const _isNoneSelected = selectedPathsSet.size === 0;

  return (
    <TooltipProvider>
      <div className={cn('space-y-3', className)}>
        {/* 工具栏 */}
        <div className="flex items-center justify-between gap-2 pb-2 border-b">
          <div className="flex items-center gap-2">
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="outline"
                  size="sm"
                  onClick={isAllSelected ? handleDeselectAll : handleSelectAll}
                >
                  {isAllSelected ? (
                    <>
                      <Square className="h-4 w-4 mr-1" />
                      {t('fileTree.deselectAll')}
                    </>
                  ) : (
                    <>
                      <CheckSquare className="h-4 w-4 mr-1" />
                      {t('fileTree.selectAll')}
                    </>
                  )}
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                {isAllSelected ? t('fileTree.deselectAllTooltip') : t('fileTree.selectAllTooltip')}
              </TooltipContent>
            </Tooltip>
            
            <div className="h-4 w-px bg-border" />
            
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={handleExpandAll}
                >
                  {t('fileTree.expandAll')}
                </Button>
              </TooltipTrigger>
              <TooltipContent>{t('fileTree.expandAllTooltip')}</TooltipContent>
            </Tooltip>
            
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={handleCollapseAll}
                >
                  {t('fileTree.collapseAll')}
                </Button>
              </TooltipTrigger>
              <TooltipContent>{t('fileTree.collapseAllTooltip')}</TooltipContent>
            </Tooltip>
          </div>
        </div>
        
        {/* 文件树 */}
        <ScrollArea className="h-[300px] border rounded-md">
          <div className="p-2">
            <TreeNode
              node={fileTree}
              depth={0}
              selectedPaths={selectedPathsSet}
              expandedPaths={expandedPaths}
              onToggleSelect={handleToggleSelect}
              onToggleExpand={handleToggleExpand}
              pathToNodeMap={pathToNodeMap}
            />
          </div>
        </ScrollArea>
        
        {/* 选中统计 */}
        <div className="flex items-center justify-between pt-2 border-t text-sm">
          <div className="flex items-center gap-4 text-muted-foreground">
            <span className="flex items-center gap-1">
              <FileText className="h-4 w-4" />
              {t('fileTree.selected', { selected: selectedFileCount, total: allFilePaths.length })}
            </span>
          </div>
          <div className="flex items-center gap-1 font-medium">
            <HardDrive className="h-4 w-4 text-muted-foreground" />
            <span>{t('fileTree.totalSize', { size: formatStorageSize(selectedSize) })}</span>
          </div>
        </div>
      </div>
    </TooltipProvider>
  );
}

