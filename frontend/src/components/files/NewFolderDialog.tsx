'use client';

import { useState, useEffect, useRef } from 'react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { cn } from '@/lib/utils';
import { FolderPlus, X } from 'lucide-react';

/**
 * 新建文件夹对话框组件
 */

interface NewFolderDialogProps {
  /** 是否显示对话框 */
  isOpen: boolean;
  /** 是否正在创建 */
  isCreating: boolean;
  /** 关闭对话框回调 */
  onClose: () => void;
  /** 创建文件夹回调 */
  onCreate: (name: string) => void;
}

export function NewFolderDialog({
  isOpen,
  isCreating,
  onClose,
  onCreate,
}: NewFolderDialogProps) {
  const [folderName, setFolderName] = useState('');
  const [error, setError] = useState('');
  const inputRef = useRef<HTMLInputElement>(null);

  // 打开对话框时聚焦输入框
  useEffect(() => {
    if (isOpen) {
      setFolderName('');
      setError('');
      setTimeout(() => inputRef.current?.focus(), 100);
    }
  }, [isOpen]);

  // 验证文件夹名称
  const validateName = (name: string): string => {
    if (!name.trim()) {
      return '请输入文件夹名称';
    }
    if (name.length > 255) {
      return '文件夹名称不能超过 255 个字符';
    }
    // 检查非法字符
    const invalidChars = /[<>:"/\\|?*\x00-\x1f]/;
    if (invalidChars.test(name)) {
      return '文件夹名称包含非法字符';
    }
    return '';
  };

  // 处理创建
  const handleCreate = () => {
    const validationError = validateName(folderName);
    if (validationError) {
      setError(validationError);
      return;
    }
    onCreate(folderName.trim());
  };

  // 处理键盘事件
  const handleKeyDown = (e: React.KeyboardEvent) => {
    if (e.key === 'Enter' && !isCreating) {
      handleCreate();
    } else if (e.key === 'Escape') {
      onClose();
    }
  };

  if (!isOpen) return null;

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center">
      {/* 遮罩层 */}
      <div
        className="absolute inset-0 bg-black/50 backdrop-blur-sm"
        onClick={onClose}
      />

      {/* 对话框 */}
      <div
        className={cn(
          'relative z-10 w-full max-w-md rounded-lg border bg-card p-6 shadow-lg',
          'animate-in fade-in-0 zoom-in-95'
        )}
        role="dialog"
        aria-labelledby="new-folder-title"
      >
        {/* 关闭按钮 */}
        <button
          className="absolute right-4 top-4 rounded-sm opacity-70 hover:opacity-100"
          onClick={onClose}
          aria-label="关闭"
        >
          <X className="h-4 w-4" />
        </button>

        {/* 标题 */}
        <div className="flex items-center gap-3 mb-6">
          <div className="flex h-10 w-10 items-center justify-center rounded-full bg-primary/10">
            <FolderPlus className="h-5 w-5 text-primary" />
          </div>
          <h2 id="new-folder-title" className="text-lg font-semibold">
            新建文件夹
          </h2>
        </div>

        {/* 表单 */}
        <div className="space-y-4">
          <div className="space-y-2">
            <Label htmlFor="folder-name">文件夹名称</Label>
            <Input
              ref={inputRef}
              id="folder-name"
              type="text"
              placeholder="输入文件夹名称"
              value={folderName}
              onChange={(e) => {
                setFolderName(e.target.value);
                setError('');
              }}
              onKeyDown={handleKeyDown}
              className={cn(error && 'border-destructive')}
              disabled={isCreating}
            />
            {error && (
              <p className="text-sm text-destructive">{error}</p>
            )}
          </div>

          {/* 操作按钮 */}
          <div className="flex justify-end gap-2 pt-2">
            <Button
              variant="outline"
              onClick={onClose}
              disabled={isCreating}
            >
              取消
            </Button>
            <Button
              onClick={handleCreate}
              disabled={isCreating || !folderName.trim()}
            >
              {isCreating ? '创建中...' : '创建'}
            </Button>
          </div>
        </div>
      </div>
    </div>
  );
}
