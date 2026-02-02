'use client';

import {
  Folder,
  File,
  FileImage,
  FileVideo,
  FileAudio,
  FileText,
  FileArchive,
  FileCode,
  FileSpreadsheet,
  Presentation,
} from 'lucide-react';
import { cn } from '@/lib/utils';
import { getFileExtension } from '@/lib/utils';

/**
 * 文件图标组件
 * 根据文件类型显示对应的图标
 */

interface FileIconProps {
  /** 文件类型：文件或文件夹 */
  type: 'file' | 'folder';
  /** 文件名（用于判断文件类型） */
  name?: string;
  /** MIME 类型（预留接口） */
  _mimeType?: string;
  /** 图标大小 */
  size?: 'sm' | 'md' | 'lg' | 'xl';
  /** 自定义类名 */
  className?: string;
}

// 图标大小映射
const sizeMap = {
  sm: 'h-4 w-4',
  md: 'h-5 w-5',
  lg: 'h-8 w-8',
  xl: 'h-12 w-12',
};

// 文件夹颜色
const folderColor = 'text-yellow-500';

// 文件类型颜色映射
const fileTypeColors: Record<string, string> = {
  image: 'text-green-500',
  video: 'text-purple-500',
  audio: 'text-pink-500',
  document: 'text-blue-500',
  spreadsheet: 'text-emerald-500',
  presentation: 'text-orange-500',
  archive: 'text-amber-600',
  code: 'text-cyan-500',
  default: 'text-gray-500',
};

/**
 * 根据文件扩展名获取文件类型
 */
function getFileTypeFromExtension(
  extension: string
): keyof typeof fileTypeColors {
  const ext = extension.toLowerCase();

  // 图片
  if (['jpg', 'jpeg', 'png', 'gif', 'webp', 'svg', 'bmp', 'ico'].includes(ext)) {
    return 'image';
  }

  // 视频
  if (['mp4', 'webm', 'mkv', 'avi', 'mov', 'wmv', 'flv', 'm4v'].includes(ext)) {
    return 'video';
  }

  // 音频
  if (['mp3', 'wav', 'ogg', 'flac', 'aac', 'm4a', 'wma'].includes(ext)) {
    return 'audio';
  }

  // 文档
  if (['pdf', 'doc', 'docx', 'txt', 'md', 'rtf', 'odt'].includes(ext)) {
    return 'document';
  }

  // 表格
  if (['xls', 'xlsx', 'csv', 'ods'].includes(ext)) {
    return 'spreadsheet';
  }

  // 演示文稿
  if (['ppt', 'pptx', 'odp'].includes(ext)) {
    return 'presentation';
  }

  // 压缩包
  if (['zip', 'rar', '7z', 'tar', 'gz', 'bz2', 'xz'].includes(ext)) {
    return 'archive';
  }

  // 代码
  if (
    [
      'js',
      'ts',
      'jsx',
      'tsx',
      'html',
      'css',
      'scss',
      'json',
      'xml',
      'yaml',
      'yml',
      'py',
      'java',
      'c',
      'cpp',
      'cs',
      'go',
      'rs',
      'php',
      'rb',
      'swift',
      'kt',
    ].includes(ext)
  ) {
    return 'code';
  }

  return 'default';
}

/**
 * 根据文件类型获取图标组件
 */
function getIconComponent(fileType: string) {
  switch (fileType) {
    case 'image':
      return FileImage;
    case 'video':
      return FileVideo;
    case 'audio':
      return FileAudio;
    case 'document':
      return FileText;
    case 'spreadsheet':
      return FileSpreadsheet;
    case 'presentation':
      return Presentation;
    case 'archive':
      return FileArchive;
    case 'code':
      return FileCode;
    default:
      return File;
  }
}

export function FileIcon({
  type,
  name = '',
  size = 'md',
  className,
}: FileIconProps) {
  const sizeClass = sizeMap[size];

  // 文件夹图标
  if (type === 'folder') {
    return (
      <Folder
        className={cn(sizeClass, folderColor, 'fill-current', className)}
      />
    );
  }

  // 获取文件类型
  const extension = getFileExtension(name);
  const fileType = getFileTypeFromExtension(extension);
  const colorClass = fileTypeColors[fileType];
  const IconComponent = getIconComponent(fileType);

  return <IconComponent className={cn(sizeClass, colorClass, className)} />;
}
