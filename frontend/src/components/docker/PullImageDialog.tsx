'use client';

// 拉取镜像对话框组件 - 增强版，支持搜索 Docker Hub

import { useState, useEffect, useCallback } from 'react';
import { Download, Loader2, Search, Star, CheckCircle, Building2 } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Badge } from '@/components/ui/badge';
import { ScrollArea } from '@/components/ui/scroll-area';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { useSearchImages } from '@/hooks/useDocker';
import type { ImageSearchResult } from '@/types/docker';

interface PullImageDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onPull: (imageName: string, tag: string) => Promise<void>;
  isPulling: boolean;
}

// 搜索结果项组件
function SearchResultItem({
  result,
  isSelected,
  onSelect,
}: {
  result: ImageSearchResult;
  isSelected: boolean;
  onSelect: () => void;
}) {
  return (
    <div
      className={`p-3 rounded-lg cursor-pointer transition-colors ${
        isSelected ? 'bg-primary/10 border border-primary' : 'bg-muted/50 hover:bg-muted'
      }`}
      onClick={onSelect}
    >
      <div className="flex items-start justify-between gap-2">
        <div className="flex-1 min-w-0">
          <div className="flex items-center gap-2">
            <span className="font-medium truncate">{result.name}</span>
            {result.isOfficial && (
              <Badge variant="default" className="text-xs">
                <CheckCircle className="h-3 w-3 mr-1" />
                官方
              </Badge>
            )}
            {result.isAutomated && (
              <Badge variant="secondary" className="text-xs">
                <Building2 className="h-3 w-3 mr-1" />
                自动构建
              </Badge>
            )}
          </div>
          <p className="text-sm text-muted-foreground line-clamp-2 mt-1">
            {result.description || '暂无描述'}
          </p>
        </div>
        <div className="flex items-center gap-1 text-muted-foreground">
          <Star className="h-4 w-4 text-yellow-500" />
          <span className="text-sm">{result.starCount.toLocaleString()}</span>
        </div>
      </div>
    </div>
  );
}

export function PullImageDialog({
  open,
  onOpenChange,
  onPull,
  isPulling,
}: PullImageDialogProps) {
  const [imageName, setImageName] = useState('');
  const [tag, setTag] = useState('latest');
  const [searchTerm, setSearchTerm] = useState('');
  const [debouncedSearchTerm, setDebouncedSearchTerm] = useState('');
  const [selectedImage, setSelectedImage] = useState<ImageSearchResult | null>(null);

  // 防抖搜索
  useEffect(() => {
    const timer = setTimeout(() => {
      setDebouncedSearchTerm(searchTerm);
    }, 300);
    return () => clearTimeout(timer);
  }, [searchTerm]);

  const { data: searchResults, isLoading: isSearching } = useSearchImages(debouncedSearchTerm, 20);

  // 选择搜索结果
  const handleSelectImage = useCallback((result: ImageSearchResult) => {
    setSelectedImage(result);
    setImageName(result.name);
    setSearchTerm(''); // 清空搜索
  }, []);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!imageName.trim()) return;
    
    await onPull(imageName.trim(), tag.trim() || 'latest');
    setImageName('');
    setTag('latest');
    setSearchTerm('');
    setSelectedImage(null);
    onOpenChange(false);
  };

  // 重置状态当对话框关闭
  useEffect(() => {
    if (!open) {
      setSearchTerm('');
      setSelectedImage(null);
    }
  }, [open]);

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-2xl">
        <DialogHeader>
          <DialogTitle>拉取镜像</DialogTitle>
          <DialogDescription>
            搜索 Docker Hub 或直接输入镜像名称
          </DialogDescription>
        </DialogHeader>
        
        <form onSubmit={handleSubmit}>
          <div className="space-y-4 py-4">
            {/* 搜索框 */}
            <div className="space-y-2">
              <Label>搜索 Docker Hub</Label>
              <div className="relative">
                <Search className="absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
                <Input
                  placeholder="搜索镜像，如 nginx, redis, mysql..."
                  value={searchTerm}
                  onChange={(e) => setSearchTerm(e.target.value)}
                  className="pl-10"
                  disabled={isPulling}
                />
              </div>
            </div>

            {/* 搜索结果 */}
            {searchTerm.length >= 2 && (
              <div className="space-y-2">
                <Label className="text-muted-foreground">
                  搜索结果 {isSearching && <Loader2 className="inline h-3 w-3 animate-spin ml-1" />}
                </Label>
                <ScrollArea className="h-48 rounded-md border p-2">
                  {isSearching ? (
                    <div className="flex items-center justify-center h-full">
                      <Loader2 className="h-6 w-6 animate-spin text-muted-foreground" />
                    </div>
                  ) : searchResults && searchResults.length > 0 ? (
                    <div className="space-y-2">
                      {searchResults.map((result) => (
                        <SearchResultItem
                          key={result.name}
                          result={result}
                          isSelected={selectedImage?.name === result.name}
                          onSelect={() => handleSelectImage(result)}
                        />
                      ))}
                    </div>
                  ) : (
                    <div className="flex items-center justify-center h-full text-muted-foreground">
                      未找到匹配的镜像
                    </div>
                  )}
                </ScrollArea>
              </div>
            )}

            {/* 镜像名称输入 */}
            <div className="space-y-2">
              <Label htmlFor="imageName">镜像名称 *</Label>
              <Input
                id="imageName"
                placeholder="例如: nginx, redis, mysql"
                value={imageName}
                onChange={(e) => {
                  setImageName(e.target.value);
                  setSelectedImage(null);
                }}
                disabled={isPulling}
              />
              {selectedImage && (
                <p className="text-xs text-muted-foreground">
                  已选择: {selectedImage.name}
                  {selectedImage.isOfficial && ' (官方镜像)'}
                </p>
              )}
            </div>

            {/* 标签输入 */}
            <div className="space-y-2">
              <Label htmlFor="tag">标签</Label>
              <Input
                id="tag"
                placeholder="latest"
                value={tag}
                onChange={(e) => setTag(e.target.value)}
                disabled={isPulling}
              />
              <p className="text-xs text-muted-foreground">
                常用标签: latest, alpine, slim, stable
              </p>
            </div>
          </div>
          
          <DialogFooter>
            <Button
              type="button"
              variant="outline"
              onClick={() => onOpenChange(false)}
              disabled={isPulling}
            >
              取消
            </Button>
            <Button type="submit" disabled={!imageName.trim() || isPulling}>
              {isPulling ? (
                <>
                  <Loader2 className="h-4 w-4 mr-2 animate-spin" />
                  拉取中...
                </>
              ) : (
                <>
                  <Download className="h-4 w-4 mr-2" />
                  拉取 {imageName && `${imageName}:${tag || 'latest'}`}
                </>
              )}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
