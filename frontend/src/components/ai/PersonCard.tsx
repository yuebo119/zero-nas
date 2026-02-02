'use client';

import { useState } from 'react';
import { User, Edit2, Image as ImageIcon } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogFooter,
  DialogDescription,
} from '@/components/ui/dialog';
import { getAccessToken } from '@/lib/api';
import { API_BASE_URL } from '@/lib/constants';
import type { Person } from '@/types/ai';

// 生成带认证 token 的缩略图 URL
function getAuthenticatedThumbnailUrl(thumbnailUrl: string): string {
  const token = getAccessToken();
  if (!token) return thumbnailUrl;
  
  const fullUrl = thumbnailUrl.startsWith('/') 
    ? `${API_BASE_URL}${thumbnailUrl.replace('/api/v1', '')}` 
    : thumbnailUrl;
  
  const separator = fullUrl.includes('?') ? '&' : '?';
  return `${fullUrl}${separator}token=${encodeURIComponent(token)}`;
}

interface PersonCardProps {
  person: Person;
  selected?: boolean;
  onSelect?: (id: string) => void;
  onNameChange?: (id: string, name: string) => void;
  onClick?: (id: string) => void;
}

/**
 * 人物卡片组件
 * 展示识别的人物信息，支持命名和选择
 * Requirements: 9.3, 9.4
 */
export function PersonCard({
  person,
  selected,
  onSelect,
  onNameChange,
  onClick,
}: PersonCardProps) {
  const [isEditing, setIsEditing] = useState(false);
  const [newName, setNewName] = useState(person.name || '');
  const [imageError, setImageError] = useState(false);

  const handleSaveName = () => {
    if (onNameChange && newName.trim()) {
      onNameChange(person.id, newName.trim());
    }
    setIsEditing(false);
  };

  const handleCardClick = (e: React.MouseEvent) => {
    // 如果点击的是编辑按钮或选择框，不触发卡片点击
    if ((e.target as HTMLElement).closest('button') || 
        (e.target as HTMLElement).closest('[data-select]')) {
      return;
    }
    onClick?.(person.id);
  };

  return (
    <>
      <div
        className={`group relative rounded-xl overflow-hidden bg-card border transition-all cursor-pointer hover:shadow-lg hover:border-primary/50 ${
          selected ? 'ring-2 ring-primary border-primary' : ''
        }`}
        onClick={handleCardClick}
      >
        {/* 选择复选框 */}
        {onSelect && (
          <div
            data-select
            className="absolute top-2 left-2 z-10"
            onClick={(e) => {
              e.stopPropagation();
              onSelect(person.id);
            }}
          >
            <div
              className={`w-6 h-6 rounded-full border-2 flex items-center justify-center transition-all ${
                selected
                  ? 'bg-primary border-primary scale-110'
                  : 'bg-background/80 border-muted-foreground/50 group-hover:border-primary group-hover:scale-105'
              }`}
            >
              {selected && (
                <svg
                  className="w-3.5 h-3.5 text-primary-foreground"
                  fill="none"
                  viewBox="0 0 24 24"
                  stroke="currentColor"
                >
                  <path
                    strokeLinecap="round"
                    strokeLinejoin="round"
                    strokeWidth={3}
                    d="M5 13l4 4L19 7"
                  />
                </svg>
              )}
            </div>
          </div>
        )}

        {/* 封面图片 */}
        <div className="aspect-square relative bg-muted">
          {person.coverPhotoUrl && !imageError ? (
            <img
              src={getAuthenticatedThumbnailUrl(person.coverPhotoUrl)}
              alt={person.name || '未命名'}
              className="w-full h-full object-cover transition-transform group-hover:scale-105"
              onError={() => setImageError(true)}
            />
          ) : (
            <div className="w-full h-full flex items-center justify-center bg-gradient-to-br from-muted to-muted/50">
              <User className="w-16 h-16 text-muted-foreground/50" />
            </div>
          )}
          
          {/* 照片数量标签 */}
          <div className="absolute bottom-2 right-2 px-2 py-1 rounded-full bg-black/60 text-white text-xs flex items-center gap-1">
            <ImageIcon className="w-3 h-3" />
            {person.photoCount}
          </div>
        </div>

        {/* 信息区域 */}
        <div className="p-3">
          <div className="flex items-center justify-between gap-2">
            <h3 className="font-medium truncate flex-1">
              {person.name || (
                <span className="text-muted-foreground italic">未命名</span>
              )}
            </h3>
            <Button
              variant="ghost"
              size="icon"
              className="h-7 w-7 opacity-0 group-hover:opacity-100 transition-opacity flex-shrink-0"
              onClick={(e) => {
                e.stopPropagation();
                setNewName(person.name || '');
                setIsEditing(true);
              }}
            >
              <Edit2 className="h-4 w-4" />
            </Button>
          </div>
          <p className="text-xs text-muted-foreground mt-1">
            {person.photoCount} 张照片
          </p>
        </div>
      </div>

      {/* 编辑名称对话框 */}
      <Dialog open={isEditing} onOpenChange={setIsEditing}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>为人物命名</DialogTitle>
            <DialogDescription>
              为这个人物设置一个名称，方便您以后查找
            </DialogDescription>
          </DialogHeader>
          <div className="py-4">
            <Input
              value={newName}
              onChange={(e) => setNewName(e.target.value)}
              placeholder="输入名称，如：小明、妈妈、同事张三"
              autoFocus
              onKeyDown={(e) => {
                if (e.key === 'Enter' && newName.trim()) {
                  handleSaveName();
                }
              }}
            />
          </div>
          <DialogFooter>
            <Button variant="outline" onClick={() => setIsEditing(false)}>
              取消
            </Button>
            <Button onClick={handleSaveName} disabled={!newName.trim()}>
              保存
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}
