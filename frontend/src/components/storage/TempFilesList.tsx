'use client';

import { useState } from 'react';
import { useTranslations } from 'next-intl';
import { FileX, Trash2, RefreshCw } from 'lucide-react';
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
import { Badge } from '@/components/ui/badge';
import { useTempFiles, formatBytes } from '@/hooks/useStorage';
import { Loading } from '@/components/common/Loading';

interface TempFilesListProps {
  onDeleteFiles?: (filePaths: string[]) => void;
}

/**
 * 获取文件类型标签颜色
 */
function getFileTypeBadgeVariant(
  fileType: string
): 'default' | 'secondary' | 'destructive' | 'outline' {
  switch (fileType) {
    case 'temp':
      return 'secondary';
    case 'cache':
      return 'outline';
    case 'log':
      return 'default';
    case 'thumbnail':
      return 'outline';
    default:
      return 'secondary';
  }
}

/**
 * 临时文件列表组件
 */
export function TempFilesList({ onDeleteFiles }: TempFilesListProps) {
  const t = useTranslations('storage.tempFiles');
  const tc = useTranslations('common.actions');

  const [selectedFiles, setSelectedFiles] = useState<Set<string>>(new Set());
  const { data, isLoading, error, refetch } = useTempFiles();

  // 获取文件类型中文名称
  const getFileTypeLabel = (fileType: string): string => {
    const typeKey = fileType as 'temp' | 'cache' | 'log' | 'thumbnail';
    if (['temp', 'cache', 'log', 'thumbnail'].includes(fileType)) {
      return t(`fileTypes.${typeKey}`);
    }
    return fileType;
  };

  // 切换选择
  const toggleSelect = (filePath: string) => {
    const newSelected = new Set(selectedFiles);
    if (newSelected.has(filePath)) {
      newSelected.delete(filePath);
    } else {
      newSelected.add(filePath);
    }
    setSelectedFiles(newSelected);
  };

  // 全选/取消全选
  const toggleSelectAll = () => {
    if (!data) return;
    if (selectedFiles.size === data.files.length) {
      setSelectedFiles(new Set());
    } else {
      setSelectedFiles(new Set(data.files.map((f) => f.path)));
    }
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
    return data.files
      .filter((f) => selectedFiles.has(f.path))
      .reduce((sum, f) => sum + f.size, 0);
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
            <FileX className="h-5 w-5" />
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
            <FileX className="h-5 w-5" />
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
            <FileX className="h-5 w-5" />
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
          <div className="flex items-center gap-4 text-sm text-muted-foreground">
            <span>{t('totalCount', { count: data.totalCount })}</span>
            <span>{t('totalSize', { size: formatBytes(data.totalSize) })}</span>
            {data.truncated && (
              <span className="text-amber-600 dark:text-amber-400" title={t('truncatedHint')}>
                {t('truncated')}
              </span>
            )}
            {selectedFiles.size > 0 && (
              <span className="text-primary">
                {t('selected', { size: formatBytes(getSelectedSize()) })}
              </span>
            )}
          </div>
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
                  <TableHead>{t('type')}</TableHead>
                  <TableHead className="text-right">{t('size')}</TableHead>
                  <TableHead>{t('modifiedAt')}</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {data.files.map((file) => (
                  <TableRow key={file.path}>
                    <TableCell>
                      <Checkbox
                        checked={selectedFiles.has(file.path)}
                        onCheckedChange={() => toggleSelect(file.path)}
                      />
                    </TableCell>
                    <TableCell>
                      <div className="max-w-[300px]">
                        <p className="font-medium truncate">{file.name}</p>
                        <p className="text-xs text-muted-foreground truncate">
                          {file.path}
                        </p>
                      </div>
                    </TableCell>
                    <TableCell>
                      <Badge variant={getFileTypeBadgeVariant(file.fileType)}>
                        {getFileTypeLabel(file.fileType)}
                      </Badge>
                    </TableCell>
                    <TableCell className="text-right font-mono">
                      {formatBytes(file.size)}
                    </TableCell>
                    <TableCell className="text-muted-foreground">
                      {formatDate(file.modifiedAt)}
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </div>
        ) : (
          <div className="text-center py-8 text-muted-foreground">
            <FileX className="h-12 w-12 mx-auto mb-4 opacity-50" />
            <p>{t('empty')}</p>
            <p className="text-sm">{t('emptyHint')}</p>
          </div>
        )}
      </CardContent>
    </Card>
  );
}
