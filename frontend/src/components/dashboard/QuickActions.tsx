'use client';

import { useTranslations } from 'next-intl';
import { Link } from '@/i18n/navigation';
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
 * 快捷操作项（内部使用翻译键）
 */
interface QuickActionItem {
  icon: LucideIcon;
  labelKey: string;
  href: string;
  descriptionKey?: string;
}

/**
 * 默认快捷操作（使用翻译键）
 */
const defaultActions: QuickActionItem[] = [
  { icon: Upload, labelKey: 'uploadFile', href: '/files?action=upload', descriptionKey: 'uploadFileDesc' },
  { icon: FolderPlus, labelKey: 'newFolder', href: '/files?action=new-folder', descriptionKey: 'newFolderDesc' },
  { icon: Search, labelKey: 'searchFile', href: '/files?action=search', descriptionKey: 'searchFileDesc' },
  { icon: Share2, labelKey: 'myShares', href: '/shares', descriptionKey: 'mySharesDesc' },
  { icon: HardDrive, labelKey: 'storageManagement', href: '/storage', descriptionKey: 'storageManagementDesc' },
  { icon: Users, labelKey: 'userManagement', href: '/users', descriptionKey: 'userManagementDesc' },
  { icon: Shield, labelKey: 'securityCenter', href: '/security', descriptionKey: 'securityCenterDesc' },
  { icon: Settings, labelKey: 'systemSettings', href: '/settings', descriptionKey: 'systemSettingsDesc' },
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
  const t = useTranslations('dashboard.quickActions');
  const displayActions = actions.slice(0, limit);

  return (
    <Card className={className}>
      <CardHeader>
        <CardTitle>{t('title')}</CardTitle>
        <CardDescription>{t('description')}</CardDescription>
      </CardHeader>
      <CardContent>
        <div className="grid gap-3 grid-cols-2 sm:grid-cols-4">
          {displayActions.map((action) => (
            <QuickActionButton key={action.href} action={action} t={t} />
          ))}
        </div>
      </CardContent>
    </Card>
  );
}

/**
 * 快捷操作按钮
 */
function QuickActionButton({ action, t }: { action: QuickActionItem; t: ReturnType<typeof useTranslations<'dashboard.quickActions'>> }) {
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
      <span className="text-sm font-medium text-center">{t(action.labelKey as Parameters<typeof t>[0])}</span>
    </Link>
  );
}
