'use client';

import Link from 'next/link';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { cn } from '@/lib/utils';
import {
  Upload,
  FolderPlus,
  Search,
  Settings,
  Share2,
  HardDrive,
  Users,
  Shield,
  LucideIcon,
} from 'lucide-react';

/**
 * 快捷操作项
 */
interface QuickActionItem {
  icon: LucideIcon;
  label: string;
  href: string;
  description?: string;
}

/**
 * 默认快捷操作
 */
const defaultActions: QuickActionItem[] = [
  { icon: Upload, label: '上传文件', href: '/files?action=upload', description: '上传新文件' },
  { icon: FolderPlus, label: '新建文件夹', href: '/files?action=new-folder', description: '创建文件夹' },
  { icon: Search, label: '搜索文件', href: '/files?action=search', description: '全局搜索' },
  { icon: Share2, label: '我的分享', href: '/shares', description: '管理分享' },
  { icon: HardDrive, label: '存储管理', href: '/storage', description: '查看存储' },
  { icon: Users, label: '用户管理', href: '/users', description: '管理用户' },
  { icon: Shield, label: '安全中心', href: '/security', description: '安全设置' },
  { icon: Settings, label: '系统设置', href: '/settings', description: '系统配置' },
];

/**
 * 快捷操作属性
 */
interface QuickActionsProps {
  /** 自定义操作列表 */
  actions?: QuickActionItem[];
  /** 显示数量 */
  limit?: number;
  /** 自定义类名 */
  className?: string;
}

/**
 * 快捷操作组件
 * 提供常用功能的快捷入口
 */
export function QuickActions({
  actions = defaultActions,
  limit = 8,
  className,
}: QuickActionsProps) {
  const displayActions = actions.slice(0, limit);

  return (
    <Card className={className}>
      <CardHeader>
        <CardTitle>快捷操作</CardTitle>
        <CardDescription>常用功能入口</CardDescription>
      </CardHeader>
      <CardContent>
        <div className="grid gap-3 grid-cols-2 sm:grid-cols-4">
          {displayActions.map((action) => (
            <QuickActionButton key={action.href} action={action} />
          ))}
        </div>
      </CardContent>
    </Card>
  );
}

/**
 * 快捷操作按钮
 */
function QuickActionButton({ action }: { action: QuickActionItem }) {
  const Icon = action.icon;

  return (
    <Link
      href={action.href}
      className={cn(
        'flex flex-col items-center gap-2 p-4 rounded-lg',
        'border border-border hover:border-primary/50',
        'hover:bg-accent transition-all duration-200',
        'group'
      )}
    >
      <div className="p-2 rounded-full bg-primary/10 group-hover:bg-primary/20 transition-colors">
        <Icon className="h-5 w-5 text-primary" />
      </div>
      <span className="text-sm font-medium text-center">{action.label}</span>
    </Link>
  );
}
