'use client';

import { useTranslations } from 'next-intl';
import { AnimatePresence } from 'framer-motion';
import { Checkbox } from '@/components/ui/checkbox';
import {
  Table,
  TableBody,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { UserTableRow } from './UserTableRow';
import { cn } from '@/lib/utils';
import type { UserListItem } from '@/types/user';
import type { UserQuickAction } from './UserCard';

/**
 * 用户表格组件 Props
 */
interface UserTableProps {
  /** 用户列表 */
  users: UserListItem[];
  /** 已选中的用户 ID 集合 */
  selectedUserIds: Set<string>;
  /** 当前登录用户 ID */
  currentUserId: string;
  /** 选择用户回调 */
  onSelectUser: (userId: string, selected: boolean) => void;
  /** 全选回调 */
  onSelectAll: (selected: boolean) => void;
  /** 点击用户回调（打开详情面板） */
  onUserClick: (userId: string) => void;
  /** 快捷操作回调 */
  onQuickAction: (userId: string, action: UserQuickAction) => void;
  /** 自定义类名 */
  className?: string;
}

/**
 * 用户表格组件
 * 
 * 包含表头和表体，支持全选功能
 * 
 * Requirements: 1.5
 */
export function UserTable({
  users,
  selectedUserIds,
  currentUserId,
  onSelectUser,
  onSelectAll,
  onUserClick,
  onQuickAction,
  className,
}: UserTableProps) {
  const t = useTranslations('users');
  // 计算全选状态
  const isAllSelected = users.length > 0 && users.every((user) => selectedUserIds.has(user.id));
  const isPartialSelected = users.some((user) => selectedUserIds.has(user.id)) && !isAllSelected;

  // 处理全选
  const handleSelectAll = (checked: boolean) => {
    onSelectAll(checked);
  };

  return (
    <div className={cn('rounded-md border', className)}>
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead className="w-[50px]">
              <Checkbox
                checked={isAllSelected}
                // @ts-expect-error - indeterminate 是有效的 HTML 属性
                indeterminate={isPartialSelected}
                onCheckedChange={handleSelectAll}
                aria-label={t('table.selectAll')}
              />
            </TableHead>
            <TableHead>{t('table.user')}</TableHead>
            <TableHead>{t('table.role')}</TableHead>
            <TableHead>{t('table.statusCol')}</TableHead>
            <TableHead>{t('table.storageUsage')}</TableHead>
            <TableHead>{t('table.lastLogin')}</TableHead>
            <TableHead className="w-[80px]">{t('table.operations')}</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          <AnimatePresence mode="popLayout">
            {users.map((user) => (
              <UserTableRow
                key={user.id}
                user={user}
                isSelected={selectedUserIds.has(user.id)}
                isCurrentUser={user.id === currentUserId}
                onSelect={(selected) => onSelectUser(user.id, selected)}
                onClick={() => onUserClick(user.id)}
                onQuickAction={(action) => onQuickAction(user.id, action)}
              />
            ))}
          </AnimatePresence>
        </TableBody>
      </Table>
    </div>
  );
}
