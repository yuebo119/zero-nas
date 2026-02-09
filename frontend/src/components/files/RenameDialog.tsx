'use client';

import { useState, useEffect, useRef } from 'react';
import { useTranslations } from 'next-intl';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { cn } from '@/lib/utils';
import { Pencil, X } from 'lucide-react';
import type { FileItem } from '@/types/file';

/**
 * 重命名对话框组件
 */

interface RenameDialogProps {
  /** 是否显示对话框 */
  isOpen: boolean;
  /** 要重命名的文件 */
  file: FileItem | null;
  /** 是否正在重命名 */
  isRenaming: boolean;
  /** 关闭对话框回调 */
  onClose: () => void;
  /** 重命名回调 */
  onRename: (newName: string) => void;
}

export function RenameDialog({
  isOpen,
  file,
  isRenaming,
  onClose,
  onRename,
}: RenameDialogProps) {
  const t = useTranslations('files');
  const tc = useTranslations('common');
  const [newName, setNewName] = useState('');
  const [error, setError] = useState('');
  const inputRef = useRef<HTMLInputElement>(null);

  // 打开对话框时初始化名称
  useEffect(() => {
    if (isOpen && file) {
      setNewName(file.name);
      setError('');
      // 延迟聚焦并选中文件名（不含扩展名）
      setTimeout(() => {
        if (inputRef.current) {
          inputRef.current.focus();
          // 如果是文件，选中不含扩展名的部分
          if (file.type === 'file' && file.extension) {
            const nameWithoutExt = file.name.slice(
              0,
              file.name.length - file.extension.length - 1
            );
            inputRef.current.setSelectionRange(0, nameWithoutExt.length);
          } else {
            inputRef.current.select();
          }
        }
      }, 100);
    }
  }, [isOpen, file]);

  // 验证文件名
  const validateName = (name: string): string => {
    if (!name.trim()) {
      return t('rename.validation.nameRequired');
    }
    if (name.length > 255) {
      return t('rename.validation.nameTooLong');
    }
    // 检查非法字符
    const invalidChars = /[<>:"/\\|?*\x00-\x1f]/;
    if (invalidChars.test(name)) {
      return t('rename.validation.invalidChars');
    }
    if (name === file?.name) {
      return t('rename.validation.nameUnchanged');
    }
    return '';
  };

  // 处理重命名
  const handleRename = () => {
    const validationError = validateName(newName);
    if (validationError) {
      setError(validationError);
      return;
    }
    onRename(newName.trim());
  };

  // 处理键盘事件
  const handleKeyDown = (e: React.KeyboardEvent) => {
    if (e.key === 'Enter' && !isRenaming) {
      handleRename();
    } else if (e.key === 'Escape') {
      onClose();
    }
  };

  if (!isOpen || !file) return null;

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
        aria-labelledby="rename-title"
      >
        {/* 关闭按钮 */}
        <button
          className="absolute right-4 top-4 rounded-sm opacity-70 hover:opacity-100"
          onClick={onClose}
          aria-label={tc('actions.close')}
        >
          <X className="h-4 w-4" />
        </button>

        {/* 标题 */}
        <div className="flex items-center gap-3 mb-6">
          <div className="flex h-10 w-10 items-center justify-center rounded-full bg-primary/10">
            <Pencil className="h-5 w-5 text-primary" />
          </div>
          <h2 id="rename-title" className="text-lg font-semibold">
            {t('rename.title')}
          </h2>
        </div>

        {/* 表单 */}
        <div className="space-y-4">
          <div className="space-y-2">
            <Label htmlFor="new-name">{t('rename.newNameLabel')}</Label>
            <Input
              ref={inputRef}
              id="new-name"
              type="text"
              placeholder={t('rename.newNamePlaceholder')}
              value={newName}
              onChange={(e) => {
                setNewName(e.target.value);
                setError('');
              }}
              onKeyDown={handleKeyDown}
              className={cn(error && 'border-destructive')}
              disabled={isRenaming}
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
              disabled={isRenaming}
            >
              {tc('actions.cancel')}
            </Button>
            <Button
              onClick={handleRename}
              disabled={isRenaming || !newName.trim() || newName === file.name}
            >
              {isRenaming ? t('rename.renaming') : t('rename.confirm')}
            </Button>
          </div>
        </div>
      </div>
    </div>
  );
}
