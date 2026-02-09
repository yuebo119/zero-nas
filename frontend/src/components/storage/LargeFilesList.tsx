'use client';

import { useState } from 'react';
import { useTranslations } from 'next-intl';
import { FileIcon, Trash2, RefreshCw } from 'lucide-react';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { Checkbox } from '@/components/ui/checkbox';
import { useLargeFiles, formatBytes } from '@/hooks/useStorage';
import { Loading } from '@/components/common/Loading';

interface LargeFilesListProps {
  onDeleteFiles?: (fileIds: string[]) => void;
}

/**
 * 大文件列表组件
 */
export function LargeFilesList({ onDeleteFiles }: LargeFilesListProps) {
  const t = useTranslations('storage.largeFiles');
  const tc = useTranslations('common.actions');

  const [selectedFiles, setSelectedFiles] = useState<Set<string>>(new Set());
  const { data, isLoading, error, refetch } = useLargeFiles();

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

  // 全选/取消全选
  const toggleSelectAll = () => {
    if (!data) return;
    if (selectedFiles.size === data.files.length) {
      setSelectedFiles(new Set());
    } else {
      setSelectedFiles(new Set(data.files.map((f) => f.id)));
    }
  };

  // 删除选中的文件
  const handleDelete = () => {
    if (selectedFiles.size > 0 && onDeleteFiles) {
      onDeleteFiles(Array.from(selectedFiles));
      setSelectedFiles(new Set());
    }
  };

  // 格式化日期
  const formatDate = (dateString: string) => {
    return new Date(dateString).toLocaleDateString(undefined, {
      year: 'numeric',
      month: '2-digit',
      day: '2-digit',
    });
  };

  if (isLoading) {
    return (
      <Card>
        <CardHeader>
          <CardTitle className="flex items-center gap-2">
            <FileIcon className="h-5 w-5" />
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
            <FileIcon className="h-5 w-5" />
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
            <FileIcon className="h-5 w-5" />
            {t('title')}
          </CardTitle>
          <div className="flex items-center gap-2">
            <Button variant="outline" size="sm" onClick={() => refetch()}>
              <RefreshCw className="h-4 w-4 mr-1" />
              {tc('refresh')}
            </Button>
            {selectedFiles.size > 0 && onDeleteFiles && (
              <Button variant="destructive" size="sm" onClick={handleDelete}>
                <Trash2 className="h-4 w-4 mr-1" />
                {t('deleteSelected', { count: selectedFiles.size })}
              </Button>
            )}
          </div>
        </div>
        {data && (
          <p className="text-sm text-muted-foreground">
            {t('totalCount', { count: data.totalCount, size: formatBytes(data.totalSize) })}
          </p>
        )}
      </CardHeader>
      <CardContent>
        {data && data.files.length > 0 ? (
          <div className="rounded-md border">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead className="w-12">
                    <Checkbox
                      checked={
                        data.files.length > 0 &&
                        selectedFiles.size === data.files.length
                      }
                      onCheckedChange={toggleSelectAll}
                    />
                  </TableHead>
                  <TableHead>{t('fileName')}</TableHead>
                  <TableHead>{t('path')}</TableHead>
                  <TableHead className="text-right">{t('size')}</TableHead>
                  <TableHead>{t('modifiedAt')}</TableHead>
                  <TableHead>{t('owner')}</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {data.files.map((file) => (
                  <TableRow key={file.id}>
                    <TableCell>
                      <Checkbox
                        checked={selectedFiles.has(file.id)}
                        onCheckedChange={() => toggleSelect(file.id)}
                      />
                    </TableCell>
                    <TableCell className="font-medium max-w-[200px] truncate">
                      {file.name}
                    </TableCell>
                    <TableCell className="text-muted-foreground max-w-[200px] truncate">
                      {file.path}
                    </TableCell>
                    <TableCell className="text-right font-mono">
                      {formatBytes(file.size)}
                    </TableCell>
                    <TableCell className="text-muted-foreground">
                      {formatDate(file.modifiedAt)}
                    </TableCell>
                    <TableCell>{file.ownerName}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </div>
        ) : (
          <div className="text-center py-8 text-muted-foreground">
            <FileIcon className="h-12 w-12 mx-auto mb-4 opacity-50" />
            <p>{t('empty')}</p>
            <p className="text-sm">{t('emptyHint')}</p>
          </div>
        )}
      </CardContent>
    </Card>
  );
}
