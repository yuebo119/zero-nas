'use client';

import { useState } from 'react';
import { useTranslations } from 'next-intl';
import { Copy, Trash2, RefreshCw, ChevronDown, ChevronRight } from 'lucide-react';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import { useDuplicateFiles, formatBytes } from '@/hooks/useStorage';
import { Loading } from '@/components/common/Loading';
import type { DuplicateFileGroup } from '@/types/storage';

interface DuplicateFilesListProps {
  onDeleteFiles?: (fileIds: string[]) => void;
}

/**
 * 重复文件组组件
 */
function DuplicateGroup({
  group,
  selectedFiles,
  onToggleSelect,
}: {
  group: DuplicateFileGroup;
  selectedFiles: Set<string>;
  onToggleSelect: (fileId: string) => void;
}) {
  const t = useTranslations('storage.duplicates');
  const [expanded, setExpanded] = useState(false);

  // 格式化日期
  const formatDate = (dateString: string) => {
    return new Date(dateString).toLocaleDateString(undefined, {
      year: 'numeric',
      month: '2-digit',
      day: '2-digit',
    });
  };

  return (
    <div className="border rounded-lg overflow-hidden">
      {/* 组头部 */}
      <div
        className="flex items-center justify-between p-3 bg-muted/50 cursor-pointer hover:bg-muted/70"
        onClick={() => setExpanded(!expanded)}
      >
        <div className="flex items-center gap-3">
          {expanded ? (
            <ChevronDown className="h-4 w-4" />
          ) : (
            <ChevronRight className="h-4 w-4" />
          )}
          <div>
            <p className="font-medium">
              {t('duplicateCount', { count: group.files.length })}
            </p>
            <p className="text-sm text-muted-foreground">
              {t('singleFileSize', { size: formatBytes(group.fileSize) })}
            </p>
          </div>
        </div>
        <div className="text-right">
          <p className="text-sm font-medium text-green-500">
            {t('savable', { size: formatBytes(group.savableSpace) })}
          </p>
          <p className="text-xs text-muted-foreground">
            {t('hash', { hash: group.hash.substring(0, 16) })}
          </p>
        </div>
      </div>

      {/* 文件列表 */}
      {expanded && (
        <div className="divide-y">
          {group.files.map((file, index) => (
            <div
              key={file.id}
              className={`flex items-center gap-3 p-3 ${
                index === 0 ? 'bg-green-500/5' : ''
              }`}
            >
              <Checkbox
                checked={selectedFiles.has(file.id)}
                onCheckedChange={() => onToggleSelect(file.id)}
                disabled={index === 0} // 第一个文件不能删除（保留原件）
              />
              <div className="flex-1 min-w-0">
                <p className="font-medium truncate">
                  {file.name}
                  {index === 0 && (
                    <span className="ml-2 text-xs text-green-500 font-normal">
                      {t('keep')}
                    </span>
                  )}
                </p>
                <p className="text-sm text-muted-foreground truncate">
                  {file.path}
                </p>
              </div>
              <div className="text-right text-sm text-muted-foreground">
                <p>{formatDate(file.modifiedAt)}</p>
                <p>{file.ownerName}</p>
              </div>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}

/**
 * 重复文件列表组件
 */
export function DuplicateFilesList({ onDeleteFiles }: DuplicateFilesListProps) {
  const t = useTranslations('storage.duplicates');
  const _tc = useTranslations('common.actions');

  const [selectedFiles, setSelectedFiles] = useState<Set<string>>(new Set());
  const { data, isLoading, error, refetch } = useDuplicateFiles();

  // 切换选择
  const toggleSelect = (fileId: string) => {
    const newSelected = new Set(selectedFiles);
    if (newSelected.has(fileId)) {
      newSelected.delete(fileId);
    } else {
      newSelected.add(fileId);
    }
    setSelectedFiles(newSelected);
  };

  // 选择所有可删除的重复文件（每组保留第一个）
  const selectAllDuplicates = () => {
    if (!data) return;
    const allDuplicates = new Set<string>();
    data.groups.forEach((group) => {
      // 跳过第一个文件（保留原件）
      group.files.slice(1).forEach((file) => {
        allDuplicates.add(file.id);
      });
    });
    setSelectedFiles(allDuplicates);
  };

  // 清除选择
  const clearSelection = () => {
    setSelectedFiles(new Set());
  };

  // 删除选中的文件
  const handleDelete = () => {
    if (selectedFiles.size > 0 && onDeleteFiles) {
      onDeleteFiles(Array.from(selectedFiles));
      setSelectedFiles(new Set());
    }
  };

  // 计算选中文件的总大小
  const getSelectedSize = () => {
    if (!data) return 0;
    let totalSize = 0;
    data.groups.forEach((group) => {
      group.files.forEach((file) => {
        if (selectedFiles.has(file.id)) {
          totalSize += group.fileSize;
        }
      });
    });
    return totalSize;
  };

  if (isLoading) {
    return (
      <Card>
        <CardHeader>
          <CardTitle className="flex items-center gap-2">
            <Copy className="h-5 w-5" />
            {t('title')}
          </CardTitle>
        </CardHeader>
        <CardContent>
          <Loading text={t('scanning')} />
        </CardContent>
      </Card>
    );
  }

  if (error) {
    return (
      <Card>
        <CardHeader>
          <CardTitle className="flex items-center gap-2">
            <Copy className="h-5 w-5" />
            {t('title')}
          </CardTitle>
        </CardHeader>
        <CardContent>
          <p className="text-destructive">{t('loadFailed', { message: error.message })}</p>
        </CardContent>
      </Card>
    );
  }

  return (
    <Card>
      <CardHeader>
        <div className="flex items-center justify-between">
          <CardTitle className="flex items-center gap-2">
            <Copy className="h-5 w-5" />
            {t('title')}
          </CardTitle>
          <div className="flex items-center gap-2">
            <Button variant="outline" size="sm" onClick={() => refetch()}>
              <RefreshCw className="h-4 w-4 mr-1" />
              {t('rescan')}
            </Button>
            {data && data.groups.length > 0 && (
              <>
                <Button variant="outline" size="sm" onClick={selectAllDuplicates}>
                  {t('selectAll')}
                </Button>
                {selectedFiles.size > 0 && (
                  <>
                    <Button variant="outline" size="sm" onClick={clearSelection}>
                      {t('clearSelection')}
                    </Button>
                    {onDeleteFiles && (
                      <Button variant="destructive" size="sm" onClick={handleDelete}>
                        <Trash2 className="h-4 w-4 mr-1" />
                        {t('delete', { count: selectedFiles.size })}
                      </Button>
                    )}
                  </>
                )}
              </>
            )}
          </div>
        </div>
        {data && (
          <div className="flex items-center gap-4 text-sm text-muted-foreground">
            <span>{t('groupCount', { count: data.groupCount })}</span>
            <span>{t('totalDuplicates', { count: data.totalDuplicates })}</span>
            <span className="text-green-500">
              {t('savableSpace', { size: formatBytes(data.totalSavableSpace) })}
            </span>
            {selectedFiles.size > 0 && (
              <span className="text-primary">
                {t('selected', { size: formatBytes(getSelectedSize()) })}
              </span>
            )}
          </div>
        )}
      </CardHeader>
      <CardContent>
        {data && data.groups.length > 0 ? (
          <div className="space-y-4">
            {data.groups.map((group) => (
              <DuplicateGroup
                key={group.hash}
                group={group}
                selectedFiles={selectedFiles}
                onToggleSelect={toggleSelect}
              />
            ))}
          </div>
        ) : (
          <div className="text-center py-8 text-muted-foreground">
            <Copy className="h-12 w-12 mx-auto mb-4 opacity-50" />
            <p>{t('empty')}</p>
            <p className="text-sm">{t('emptyHint')}</p>
          </div>
        )}
      </CardContent>
    </Card>
  );
}
