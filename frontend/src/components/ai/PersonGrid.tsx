'use client';

import { useState } from 'react';
import { PersonCard } from './PersonCard';
import { Button } from '@/components/ui/button';
import { Merge, Users, X } from 'lucide-react';
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogFooter,
  DialogDescription,
} from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import type { Person } from '@/types/ai';

interface PersonGridProps {
  persons: Person[];
  onPersonClick: (id: string) => void;
  onNameChange: (id: string, name: string) => void;
  onMerge: (personIds: string[], name?: string) => void;
  isLoading?: boolean;
}

/**
 * 人物网格组件
 * 展示所有识别的人物，支持选择和合并
 * Requirements: 9.3, 9.4
 */
export function PersonGrid({
  persons,
  onPersonClick,
  onNameChange,
  onMerge,
  isLoading,
}: PersonGridProps) {
  const [selectedIds, setSelectedIds] = useState<Set<string>>(new Set());
  const [isMergeDialogOpen, setIsMergeDialogOpen] = useState(false);
  const [mergeName, setMergeName] = useState('');

  const handleSelect = (id: string) => {
    const newSelected = new Set(selectedIds);
    if (newSelected.has(id)) {
      newSelected.delete(id);
    } else {
      newSelected.add(id);
    }
    setSelectedIds(newSelected);
  };

  const handleMerge = () => {
    if (selectedIds.size >= 2) {
      onMerge(Array.from(selectedIds), mergeName || undefined);
      setSelectedIds(new Set());
      setIsMergeDialogOpen(false);
      setMergeName('');
    }
  };

  const clearSelection = () => {
    setSelectedIds(new Set());
  };

  const selectAll = () => {
    setSelectedIds(new Set(persons.map(p => p.id)));
  };

  if (isLoading) {
    return (
      <div className="grid grid-cols-2 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-5 xl:grid-cols-6 gap-4">
        {Array.from({ length: 12 }).map((_, i) => (
          <div key={i} className="space-y-2">
            <div className="aspect-square rounded-xl bg-muted animate-pulse" />
            <div className="h-4 bg-muted rounded animate-pulse w-3/4" />
            <div className="h-3 bg-muted rounded animate-pulse w-1/2" />
          </div>
        ))}
      </div>
    );
  }

  if (persons.length === 0) {
    return (
      <div className="flex flex-col items-center justify-center py-16 text-center border rounded-xl bg-muted/30">
        <div className="w-24 h-24 rounded-full bg-muted flex items-center justify-center mb-4">
          <Users className="w-10 h-10 text-muted-foreground" />
        </div>
        <h3 className="text-lg font-medium mb-2">暂无识别的人物</h3>
        <p className="text-muted-foreground max-w-md text-sm">
          上传照片后，系统会自动识别照片中的人脸并进行分类。
          您也可以手动触发 AI 处理来加速识别过程。
        </p>
      </div>
    );
  }

  return (
    <>
      {/* 选择工具栏 */}
      {selectedIds.size > 0 && (
        <div className="sticky top-0 z-20 bg-background/95 backdrop-blur supports-[backdrop-filter]:bg-background/60 border rounded-lg py-3 px-4 mb-4 flex items-center justify-between shadow-sm">
          <div className="flex items-center gap-4">
            <span className="text-sm font-medium">
              已选择 <span className="text-primary">{selectedIds.size}</span> 个人物
            </span>
            <Button variant="ghost" size="sm" onClick={selectAll}>
              全选
            </Button>
          </div>
          <div className="flex items-center gap-2">
            <Button variant="ghost" size="sm" onClick={clearSelection}>
              <X className="w-4 h-4 mr-1" />
              取消
            </Button>
            <Button
              size="sm"
              onClick={() => setIsMergeDialogOpen(true)}
              disabled={selectedIds.size < 2}
            >
              <Merge className="w-4 h-4 mr-2" />
              合并人物
            </Button>
          </div>
        </div>
      )}

      {/* 人物统计 */}
      <div className="flex items-center justify-between mb-4">
        <p className="text-sm text-muted-foreground">
          共 <span className="font-medium text-foreground">{persons.length}</span> 个识别的人物
        </p>
      </div>

      {/* 人物网格 */}
      <div className="grid grid-cols-2 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-5 xl:grid-cols-6 gap-4">
        {persons.map((person) => (
          <PersonCard
            key={person.id}
            person={person}
            selected={selectedIds.has(person.id)}
            onSelect={handleSelect}
            onNameChange={onNameChange}
            onClick={onPersonClick}
          />
        ))}
      </div>

      {/* 合并对话框 */}
      <Dialog open={isMergeDialogOpen} onOpenChange={setIsMergeDialogOpen}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>合并人物</DialogTitle>
            <DialogDescription>
              将选中的 {selectedIds.size} 个人物合并为一个。
              合并后，所有照片将归属到同一个人物下。此操作不可撤销。
            </DialogDescription>
          </DialogHeader>
          <div className="py-4">
            <label className="text-sm font-medium mb-2 block">
              合并后的名称（可选）
            </label>
            <Input
              value={mergeName}
              onChange={(e) => setMergeName(e.target.value)}
              placeholder="输入合并后的名称"
            />
            <p className="text-xs text-muted-foreground mt-2">
              如果不填写，将使用第一个人物的名称
            </p>
          </div>
          <DialogFooter>
            <Button
              variant="outline"
              onClick={() => setIsMergeDialogOpen(false)}
            >
              取消
            </Button>
            <Button onClick={handleMerge}>确认合并</Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}
