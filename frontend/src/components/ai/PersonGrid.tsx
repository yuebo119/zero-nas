'use client';

import { useState, useCallback, useMemo, useRef, useEffect } from 'react';
import { motion, AnimatePresence, LayoutGroup } from 'framer-motion';
import { useVirtualizer } from '@tanstack/react-virtual';
import { useTranslations } from 'next-intl';
import { PersonCard } from './PersonCard';
import { Button } from '@/components/ui/button';
import { Merge, Users, X, AlertCircle, UserPlus, Grid3X3, CheckSquare, Square } from 'lucide-react';
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogFooter,
  DialogDescription,
} from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { cn } from '@/lib/utils';
import { validateMergeRequest, MIN_MERGE_PERSON_IDS } from '@/lib/settings-validation';
import type { Person, Photo } from '@/types/ai';

/**
 * PersonGrid 组件属性接口
 * 
 * @see 设计文档 - PersonGrid 组件优化
 */
export interface PersonGridProps {
  /** 人物列表 */
  persons: Person[];
  /** 人物最近照片映射（可选，用于预览） */
  recentPhotosMap?: Map<string, Photo[]>;
  /** 点击人物卡片时的回调 */
  onPersonClick: (id: string) => void;
  /** 修改人物名称时的回调 */
  onNameChange: (id: string, name: string) => void;
  /** 合并人物时的回调 */
  onMerge: (personIds: string[], name?: string) => void;
  /** 删除人物时的回调 */
  onDelete?: (personId: string) => void;
  /** 是否正在加载 */
  isLoading?: boolean;
  /** 卡片变体 */
  cardVariant?: 'default' | 'compact' | 'detailed';
  /** 是否启用多选模式 */
  multiSelectEnabled?: boolean;
  /** 外部控制的选中 ID 集合 */
  selectedIds?: Set<string>;
  /** 选中状态变化回调 */
  onSelectionChange?: (selectedIds: Set<string>) => void;
  /** 网格密度 */
  gridDensity?: 'compact' | 'normal' | 'spacious';
  /** 是否显示入场动画 */
  enableAnimation?: boolean;
  /** 是否启用虚拟滚动（默认启用，当人物数量 > 50 时自动启用） */
  enableVirtualization?: boolean;
  /** 虚拟滚动容器高度（默认 600px） */
  virtualContainerHeight?: number;
}

/**
 * 网格列数配置
 * 根据视口宽度和密度设置响应式列数
 */
const GRID_COLUMNS = {
  compact: {
    base: 3,    // < 640px
    sm: 4,      // >= 640px
    md: 5,      // >= 768px
    lg: 6,      // >= 1024px
    xl: 7,      // >= 1280px
    '2xl': 8,   // >= 1536px
  },
  normal: {
    base: 2,    // < 640px
    sm: 3,      // >= 640px
    md: 4,      // >= 768px
    lg: 5,      // >= 1024px
    xl: 6,      // >= 1280px
    '2xl': 6,   // >= 1536px
  },
  spacious: {
    base: 2,    // < 640px
    sm: 2,      // >= 640px
    md: 3,      // >= 768px
    lg: 4,      // >= 1024px
    xl: 5,      // >= 1280px
    '2xl': 5,   // >= 1536px
  },
};

/**
 * 网格间距配置
 */
const GRID_GAP = {
  compact: 'gap-2 sm:gap-3',
  normal: 'gap-3 sm:gap-4',
  spacious: 'gap-4 sm:gap-6',
};

/**
 * 网格间距数值配置（用于虚拟滚动计算）
 */
const GRID_GAP_PX = {
  compact: { base: 8, sm: 12 },
  normal: { base: 12, sm: 16 },
  spacious: { base: 16, sm: 24 },
};

/**
 * 卡片高度配置（包含图片和文字区域）
 * 根据卡片变体和密度计算
 */
const CARD_HEIGHT = {
  compact: { base: 160, sm: 180 },
  normal: { base: 200, sm: 240 },
  spacious: { base: 240, sm: 280 },
};

/**
 * 虚拟滚动阈值 - 超过此数量时自动启用虚拟滚动
 */
const VIRTUALIZATION_THRESHOLD = 50;

/**
 * 虚拟滚动 overscan 配置 - 预渲染的额外行数
 */
const VIRTUAL_OVERSCAN = 3;

/**
 * 入场动画变体
 */
const containerVariants = {
  hidden: { opacity: 0 },
  visible: {
    opacity: 1,
    transition: {
      staggerChildren: 0.05,
      delayChildren: 0.1,
    },
  },
} as const;

const itemVariants = {
  hidden: { 
    opacity: 0, 
    y: 20,
    scale: 0.95,
  },
  visible: { 
    opacity: 1, 
    y: 0,
    scale: 1,
    transition: {
      type: 'spring' as const,
      stiffness: 300,
      damping: 24,
    },
  },
  exit: {
    opacity: 0,
    scale: 0.9,
    transition: {
      duration: 0.2,
    },
  },
};

/**
 * 人物网格组件
 * 
 * 展示所有识别的人物，支持选择和合并功能。
 * 
 * 功能特性：
 * - 响应式网格布局（2-8 列，根据密度配置）
 * - 多选模式支持（内部或外部控制）
 * - 人物合并功能（带验证）
 * - 加载状态骨架屏
 * - 空状态友好提示
 * - 入场动画效果
 * - 支持键盘快捷键（Shift+点击范围选择，Ctrl/Cmd+A 全选）
 * 
 * @param props - 组件属性
 * @returns PersonGrid 组件
 * 
 * @see 需求 2.3 - 响应式网格布局
 * @see 需求 4.5 - 多选模式功能
 * @see 需求 8.3 - 入场动画效果
 */
export function PersonGrid({
  persons,
  recentPhotosMap,
  onPersonClick,
  onNameChange,
  onMerge,
  onDelete,
  isLoading,
  cardVariant = 'default',
  multiSelectEnabled = true,
  selectedIds: externalSelectedIds,
  onSelectionChange,
  gridDensity = 'normal',
  enableAnimation = true,
  enableVirtualization,
  virtualContainerHeight = 600,
}: PersonGridProps) {
  // 内部选中状态（当没有外部控制时使用）
  const [internalSelectedIds, setInternalSelectedIds] = useState<Set<string>>(new Set());
  const t = useTranslations('ai');
  
  // 使用外部或内部选中状态
  const selectedIds = externalSelectedIds ?? internalSelectedIds;
  const setSelectedIds = useCallback((newIds: Set<string> | ((prev: Set<string>) => Set<string>)) => {
    if (onSelectionChange) {
      const resolvedIds = typeof newIds === 'function' ? newIds(selectedIds) : newIds;
      onSelectionChange(resolvedIds);
    } else {
      setInternalSelectedIds(newIds);
    }
  }, [onSelectionChange, selectedIds]);

  // 合并对话框状态
  const [isMergeDialogOpen, setIsMergeDialogOpen] = useState(false);
  const [mergeName, setMergeName] = useState('');
  const [mergeError, setMergeError] = useState<string | null>(null);
  
  // 范围选择支持
  const lastSelectedIndexRef = useRef<number | null>(null);
  const gridRef = useRef<HTMLDivElement>(null);
  
  // 虚拟滚动容器引用
  const virtualContainerRef = useRef<HTMLDivElement>(null);
  
  // 响应式列数状态
  const [columnCount, setColumnCount] = useState(2);
  
  // 监听窗口大小变化，更新列数
  useEffect(() => {
    const updateColumnCount = () => {
      const width = window.innerWidth;
      const cols = GRID_COLUMNS[gridDensity];
      
      if (width >= 1536) {
        setColumnCount(cols['2xl']);
      } else if (width >= 1280) {
        setColumnCount(cols.xl);
      } else if (width >= 1024) {
        setColumnCount(cols.lg);
      } else if (width >= 768) {
        setColumnCount(cols.md);
      } else if (width >= 640) {
        setColumnCount(cols.sm);
      } else {
        setColumnCount(cols.base);
      }
    };
    
    updateColumnCount();
    window.addEventListener('resize', updateColumnCount);
    return () => window.removeEventListener('resize', updateColumnCount);
  }, [gridDensity]);

  // 计算是否应该启用虚拟滚动
  const shouldVirtualize = useMemo(() => {
    if (enableVirtualization !== undefined) {
      return enableVirtualization;
    }
    // 当人物数量超过阈值时自动启用虚拟滚动
    return persons.length > VIRTUALIZATION_THRESHOLD;
  }, [enableVirtualization, persons.length]);

  // 计算行数
  const rowCount = useMemo(() => {
    return Math.ceil(persons.length / columnCount);
  }, [persons.length, columnCount]);

  // 计算行高（包含间距）
  const rowHeight = useMemo(() => {
    const isMobile = typeof window !== 'undefined' && window.innerWidth < 640;
    const cardHeight = isMobile ? CARD_HEIGHT[gridDensity].base : CARD_HEIGHT[gridDensity].sm;
    const gap = isMobile ? GRID_GAP_PX[gridDensity].base : GRID_GAP_PX[gridDensity].sm;
    return cardHeight + gap;
  }, [gridDensity]);

  // 虚拟滚动器
  const rowVirtualizer = useVirtualizer({
    count: rowCount,
    getScrollElement: () => virtualContainerRef.current,
    estimateSize: () => rowHeight,
    overscan: VIRTUAL_OVERSCAN,
  });

  // 计算选中的人物数量
  const selectedCount = selectedIds.size;

  // 计算是否可以合并（至少选择 2 个人物）
  const canMerge = useMemo(() => {
    return selectedCount >= MIN_MERGE_PERSON_IDS;
  }, [selectedCount]);

  // 获取选中的人物列表（用于显示预览）
  const selectedPersons = useMemo(() => {
    return persons.filter(p => selectedIds.has(p.id));
  }, [persons, selectedIds]);

  // 获取网格列数类名
  const gridColumnsClass = useMemo(() => {
    const cols = GRID_COLUMNS[gridDensity];
    return `grid-cols-${cols.base} sm:grid-cols-${cols.sm} md:grid-cols-${cols.md} lg:grid-cols-${cols.lg} xl:grid-cols-${cols.xl} 2xl:grid-cols-${cols['2xl']}`;
  }, [gridDensity]);

  /**
   * 处理人物选择/取消选择
   * 支持 Shift 键范围选择
   * 
   * @param id - 人物 ID
   * @param event - 可选的鼠标事件（用于检测 Shift 键）
   */
  const handleSelect = useCallback((id: string, event?: React.MouseEvent) => {
    const currentIndex = persons.findIndex(p => p.id === id);
    
    // Shift + 点击：范围选择
    if (event?.shiftKey && lastSelectedIndexRef.current !== null && multiSelectEnabled) {
      const start = Math.min(lastSelectedIndexRef.current, currentIndex);
      const end = Math.max(lastSelectedIndexRef.current, currentIndex);
      const rangeIds = persons.slice(start, end + 1).map(p => p.id);
      
      setSelectedIds(prev => {
        const newSelected = new Set(prev);
        rangeIds.forEach(rangeId => newSelected.add(rangeId));
        return newSelected;
      });
    } else {
      // 普通点击：切换选择
      setSelectedIds(prev => {
        const newSelected = new Set(prev);
        if (newSelected.has(id)) {
          newSelected.delete(id);
        } else {
          newSelected.add(id);
        }
        return newSelected;
      });
      lastSelectedIndexRef.current = currentIndex;
    }
    
    // 清除之前的错误
    setMergeError(null);
  }, [persons, multiSelectEnabled, setSelectedIds]);

  /**
   * 处理合并操作
   * 
   * 验证合并请求后执行合并，失败时显示错误信息。
   * 
   * @see 需求 4.5 - 用户选择多个人物进行合并
   */
  const handleMerge = useCallback(() => {
    // 构建合并请求
    const mergeRequest = {
      personIds: Array.from(selectedIds),
      name: mergeName.trim() || undefined,
    };

    // 验证合并请求
    const validationResult = validateMergeRequest(mergeRequest);
    
    if (!validationResult.valid) {
      setMergeError(validationResult.error || t('messages.mergeInvalid'));
      return;
    }

    // 执行合并
    onMerge(mergeRequest.personIds, mergeRequest.name);
    
    // 重置状态
    setSelectedIds(new Set());
    setIsMergeDialogOpen(false);
    setMergeName('');
    setMergeError(null);
    lastSelectedIndexRef.current = null;
  }, [selectedIds, mergeName, onMerge, setSelectedIds, t]);

  /**
   * 清除所有选择
   */
  const clearSelection = useCallback(() => {
    setSelectedIds(new Set());
    setMergeError(null);
    lastSelectedIndexRef.current = null;
  }, [setSelectedIds]);

  /**
   * 全选所有人物
   */
  const selectAll = useCallback(() => {
    setSelectedIds(new Set(persons.map(p => p.id)));
    setMergeError(null);
  }, [persons, setSelectedIds]);

  /**
   * 打开合并对话框
   */
  const openMergeDialog = useCallback(() => {
    // 再次验证选择数量
    if (!canMerge) {
      setMergeError(t('personGrid.mergeMinHint', { count: MIN_MERGE_PERSON_IDS }));
      return;
    }
    setMergeError(null);
    setIsMergeDialogOpen(true);
  }, [canMerge, t]);

  /**
   * 关闭合并对话框
   */
  const closeMergeDialog = useCallback(() => {
    setIsMergeDialogOpen(false);
    setMergeName('');
    setMergeError(null);
  }, []);

  // 键盘快捷键支持
  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      // Ctrl/Cmd + A：全选
      if ((e.ctrlKey || e.metaKey) && e.key === 'a' && multiSelectEnabled) {
        // 检查焦点是否在网格内
        if (gridRef.current?.contains(document.activeElement) || 
            document.activeElement === document.body) {
          e.preventDefault();
          selectAll();
        }
      }
      // Escape：取消选择
      if (e.key === 'Escape' && selectedCount > 0) {
        clearSelection();
      }
    };

    document.addEventListener('keydown', handleKeyDown);
    return () => document.removeEventListener('keydown', handleKeyDown);
  }, [multiSelectEnabled, selectAll, clearSelection, selectedCount]);

  // 加载状态 - 显示骨架屏
  if (isLoading) {
    return (
      <div className={cn(
        'grid',
        gridColumnsClass,
        GRID_GAP[gridDensity]
      )}>
        {Array.from({ length: 12 }).map((_, i) => (
          <motion.div 
            key={i} 
            className="space-y-2"
            initial={{ opacity: 0 }}
            animate={{ opacity: 1 }}
            transition={{ delay: i * 0.05 }}
          >
            <div className="aspect-square rounded-xl bg-muted animate-pulse" />
            <div className="h-4 bg-muted rounded animate-pulse w-3/4" />
            <div className="h-3 bg-muted rounded animate-pulse w-1/2" />
          </motion.div>
        ))}
      </div>
    );
  }

  // 空状态 - 显示友好提示
  if (persons.length === 0) {
    return (
      <motion.div 
        className="flex flex-col items-center justify-center py-16 text-center border rounded-xl bg-muted/30"
        initial={{ opacity: 0, y: 20 }}
        animate={{ opacity: 1, y: 0 }}
        transition={{ duration: 0.4 }}
      >
        <motion.div 
          className="w-24 h-24 rounded-full bg-gradient-to-br from-primary/10 to-primary/5 flex items-center justify-center mb-6 shadow-inner"
          initial={{ scale: 0.8 }}
          animate={{ scale: 1 }}
          transition={{ type: 'spring', stiffness: 200, damping: 15 }}
        >
          <Users className="w-12 h-12 text-primary/60" />
        </motion.div>
        <h3 className="text-xl font-semibold mb-3 text-foreground">{t('personGrid.noPersonsTitle')}</h3>
        <p className="text-muted-foreground max-w-md text-sm leading-relaxed mb-6">
          {t('personGrid.noPersonsDesc')}
        </p>
        <div className="flex flex-col sm:flex-row gap-3 text-xs text-muted-foreground">
          <div className="flex items-center gap-2 px-3 py-2 rounded-lg bg-muted/50">
            <UserPlus className="w-4 h-4" />
            <span>{t('personGrid.uploadHint')}</span>
          </div>
          <div className="flex items-center gap-2 px-3 py-2 rounded-lg bg-muted/50">
            <Merge className="w-4 h-4" />
            <span>{t('personGrid.mergeHint')}</span>
          </div>
        </div>
      </motion.div>
    );
  }

  return (
    <>
      {/* 选择工具栏 - 当有选中项时显示 */}
      <AnimatePresence>
        {selectedCount > 0 && multiSelectEnabled && (
          <motion.div 
            className="sticky top-0 z-20 bg-background/95 backdrop-blur supports-[backdrop-filter]:bg-background/60 border rounded-lg py-3 px-4 mb-4 flex items-center justify-between shadow-sm"
            initial={{ opacity: 0, y: -20 }}
            animate={{ opacity: 1, y: 0 }}
            exit={{ opacity: 0, y: -20 }}
            transition={{ type: 'spring', stiffness: 300, damping: 25 }}
          >
            <div className="flex items-center gap-4">
              <div className="flex items-center gap-2">
                <CheckSquare className="w-4 h-4 text-primary" />
                <span className="text-sm font-medium">
                  {t('personGrid.selectedCount', { count: selectedCount })}
                </span>
              </div>
              <Button 
                variant="ghost" 
                size="sm" 
                onClick={selectAll}
                disabled={selectedCount === persons.length}
                className="hidden sm:inline-flex"
              >
                <Square className="w-4 h-4 mr-1" />
                {t('personGrid.selectAllCount', { count: persons.length })}
              </Button>
            </div>
            <div className="flex items-center gap-2">
              <Button variant="ghost" size="sm" onClick={clearSelection}>
                <X className="w-4 h-4 mr-1" />
                <span className="hidden sm:inline">{t('actions.cancelSelect')}</span>
              </Button>
              <Button
                size="sm"
                onClick={openMergeDialog}
                disabled={!canMerge}
                title={!canMerge ? t('personGrid.mergeMinHint', { count: MIN_MERGE_PERSON_IDS }) : t('personGrid.mergePerson')}
              >
                <Merge className="w-4 h-4 sm:mr-2" />
                <span className="hidden sm:inline">{t('personGrid.mergePerson')}</span>
                {canMerge && <span className="ml-1">({selectedCount})</span>}
              </Button>
            </div>
          </motion.div>
        )}
      </AnimatePresence>

      {/* 合并错误提示 */}
      <AnimatePresence>
        {mergeError && !isMergeDialogOpen && (
          <motion.div
            initial={{ opacity: 0, height: 0 }}
            animate={{ opacity: 1, height: 'auto' }}
            exit={{ opacity: 0, height: 0 }}
          >
            <Alert variant="destructive" className="mb-4">
              <AlertCircle className="h-4 w-4" />
              <AlertDescription>{mergeError}</AlertDescription>
            </Alert>
          </motion.div>
        )}
      </AnimatePresence>

      {/* 人物统计信息 */}
      <div className="flex items-center justify-between mb-4">
        <p className="text-sm text-muted-foreground">
          {t('personGrid.totalPersons', { count: persons.length })}
          {selectedCount > 0 && (
            <span className="ml-2 text-primary">
              {t('personGrid.selectedSuffix', { count: selectedCount })}
            </span>
          )}
        </p>
        <div className="flex items-center gap-1 text-muted-foreground">
          <Grid3X3 className="w-4 h-4" />
          <span className="text-xs hidden sm:inline">
            {shouldVirtualize ? t('personGrid.virtualScroll') : t('personGrid.responsiveGrid')}
          </span>
        </div>
      </div>

      {/* 人物网格 - 根据数据量选择虚拟滚动或普通渲染 */}
      {shouldVirtualize ? (
        // 虚拟滚动模式 - 用于大量数据（>50 个人物）
        <div
          ref={virtualContainerRef}
          className="overflow-auto"
          style={{ height: virtualContainerHeight }}
          role="grid"
          aria-label={t('personGrid.gridVirtual')}
          data-testid="virtual-scroll-container"
        >
          <div
            style={{
              height: `${rowVirtualizer.getTotalSize()}px`,
              width: '100%',
              position: 'relative',
            }}
          >
            {rowVirtualizer.getVirtualItems().map((virtualRow) => {
              // 计算当前行的人物索引范围
              const startIndex = virtualRow.index * columnCount;
              const endIndex = Math.min(startIndex + columnCount, persons.length);
              const rowPersons = persons.slice(startIndex, endIndex);

              return (
                <div
                  key={virtualRow.key}
                  ref={gridRef}
                  className={cn(
                    'grid absolute left-0 right-0',
                    'grid-cols-2 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-5 xl:grid-cols-6',
                    GRID_GAP[gridDensity]
                  )}
                  style={{
                    top: `${virtualRow.start}px`,
                    height: `${virtualRow.size}px`,
                  }}
                  role="row"
                  data-testid={`virtual-row-${virtualRow.index}`}
                >
                  {rowPersons.map((person, colIndex) => {
                    const globalIndex = startIndex + colIndex;
                    return (
                      <div
                        key={person.id}
                        role="gridcell"
                        data-testid={`virtual-cell-${globalIndex}`}
                      >
                        <PersonCard
                          person={person}
                          recentPhotos={recentPhotosMap?.get(person.id)}
                          selected={selectedIds.has(person.id)}
                          onSelect={(id) => handleSelect(id)}
                          onNameChange={onNameChange}
                          onClick={onPersonClick}
                          onDelete={onDelete}
                          variant={cardVariant}
                        />
                      </div>
                    );
                  })}
                </div>
              );
            })}
          </div>
        </div>
      ) : (
        // 普通渲染模式 - 用于少量数据，支持完整动画效果
        <LayoutGroup>
          <motion.div 
            ref={gridRef}
            className={cn(
              'grid',
              // 响应式列数：移动端 2 列，平板 3-4 列，桌面 4-6 列
              'grid-cols-2 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-5 xl:grid-cols-6',
              GRID_GAP[gridDensity]
            )}
            variants={enableAnimation ? containerVariants : undefined}
            initial={enableAnimation ? 'hidden' : undefined}
            animate={enableAnimation ? 'visible' : undefined}
            tabIndex={0}
            role="grid"
            aria-label={t('personGrid.grid')}
          >
            <AnimatePresence mode="popLayout">
              {persons.map((person) => (
                <motion.div
                  key={person.id}
                  layout
                  variants={enableAnimation ? itemVariants : undefined}
                  initial={enableAnimation ? 'hidden' : undefined}
                  animate={enableAnimation ? 'visible' : undefined}
                  exit={enableAnimation ? 'exit' : undefined}
                  role="gridcell"
                >
                  <PersonCard
                    person={person}
                    recentPhotos={recentPhotosMap?.get(person.id)}
                    selected={selectedIds.has(person.id)}
                    onSelect={(id) => handleSelect(id)}
                    onNameChange={onNameChange}
                    onClick={onPersonClick}
                    onDelete={onDelete}
                    variant={cardVariant}
                  />
                </motion.div>
              ))}
            </AnimatePresence>
          </motion.div>
        </LayoutGroup>
      )}

      {/* 合并对话框 */}
      <Dialog open={isMergeDialogOpen} onOpenChange={setIsMergeDialogOpen}>
        <DialogContent className="sm:max-w-md">
          <DialogHeader>
            <DialogTitle className="flex items-center gap-2">
              <Merge className="w-5 h-5" />
              {t('personGrid.mergeDialogTitle')}
            </DialogTitle>
            <DialogDescription>
              {t('personGrid.mergeDialogDesc', { count: selectedCount })}
            </DialogDescription>
          </DialogHeader>
          
          <div className="py-4 space-y-4">
            {/* 选中人物预览 */}
            {selectedPersons.length > 0 && (
              <div className="space-y-2">
                <label className="text-sm font-medium text-muted-foreground">
                  {t('personGrid.mergePersonsLabel')}
                </label>
                <div className="flex flex-wrap gap-2">
                  {selectedPersons.slice(0, 5).map(person => (
                    <span 
                      key={person.id}
                      className="inline-flex items-center px-2 py-1 rounded-md bg-muted text-sm"
                    >
                      {person.name || t('personCard.unnamed')}
                      <span className="ml-1 text-xs text-muted-foreground">
                        {t('personGrid.photoCountBrief', { count: person.photoCount })}
                      </span>
                    </span>
                  ))}
                  {selectedPersons.length > 5 && (
                    <span className="inline-flex items-center px-2 py-1 rounded-md bg-muted text-sm text-muted-foreground">
                      {t('personGrid.morePersons', { count: selectedPersons.length - 5 })}
                    </span>
                  )}
                </div>
              </div>
            )}

            {/* 合并名称输入 */}
            <div className="space-y-2">
              <label className="text-sm font-medium">
                {t('personGrid.mergeNameLabel')}
                <span className="text-muted-foreground font-normal ml-1">{t('personGrid.mergeNameOptional')}</span>
              </label>
              <Input
                value={mergeName}
                onChange={(e) => setMergeName(e.target.value)}
                placeholder={t('personGrid.mergeNamePlaceholder')}
                maxLength={50}
              />
              <p className="text-xs text-muted-foreground">
                {t('personGrid.mergeNameHint')}
              </p>
            </div>

            {/* 对话框内的错误提示 */}
            {mergeError && (
              <Alert variant="destructive">
                <AlertCircle className="h-4 w-4" />
                <AlertDescription>{mergeError}</AlertDescription>
              </Alert>
            )}

            {/* 警告提示 */}
            <Alert>
              <AlertCircle className="h-4 w-4" />
              <AlertDescription>
                {t('personGrid.mergeWarning')}
              </AlertDescription>
            </Alert>
          </div>

          <DialogFooter className="gap-2 sm:gap-0">
            <Button
              variant="outline"
              onClick={closeMergeDialog}
            >
              {t('actions.cancel')}
            </Button>
            <Button 
              onClick={handleMerge}
              disabled={!canMerge}
            >
              <Merge className="w-4 h-4 mr-2" />
              {t('personGrid.confirmMerge')}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}
