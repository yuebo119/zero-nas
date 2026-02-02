'use client';

import { useState, useMemo } from 'react';
import { 
  useUsers, 
  useDeleteUser, 
  useUpdateUserStatus, 
  useUnlockUser,
  useBatchUserOperation,
} from '@/hooks/useUsers';
import { useAuthStore } from '@/stores/authStore';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Checkbox } from '@/components/ui/checkbox';
import { cn } from '@/lib/utils';
import type { UserListItem, UserRole, GetUsersRequest } from '@/types/user';
import {
  EditUserDialog,
  ResetPasswordDialog,
  CreateUserDialog,
  UserBatchToolbar,
} from '@/components/users';
import {
  Users,
  Search,
  Plus,
  MoreVertical,
  Shield,
  User as UserIcon,
  Mail,
  HardDrive,
  Calendar,
  Lock,
  Unlock,
  Trash2,
  Edit,
  Key,
  ChevronLeft,
  ChevronRight,
  Loader2,
  AlertCircle,
} from 'lucide-react';

// 格式化存储大小
function formatSize(bytes: number): string {
  if (bytes === 0) return '0 B';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return parseFloat((bytes / Math.pow(k, i)).toFixed(2)) + ' ' + sizes[i];
}

// 格式化日期
function formatDate(dateStr?: string): string {
  if (!dateStr) return '-';
  return new Date(dateStr).toLocaleDateString('zh-CN', {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
  });
}

// 角色标签组件
function RoleBadge({ role }: { role: UserRole }) {
  const isAdmin = role === 'admin';
  return (
    <span
      className={cn(
        'inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-medium',
        isAdmin
          ? 'bg-primary/10 text-primary'
          : 'bg-muted text-muted-foreground'
      )}
    >
      {isAdmin ? <Shield className="h-3 w-3" /> : <UserIcon className="h-3 w-3" />}
      {isAdmin ? '管理员' : '用户'}
    </span>
  );
}

// 状态标签组件
function StatusBadge({ isActive }: { isActive: boolean }) {
  return (
    <span
      className={cn(
        'inline-flex items-center px-2 py-0.5 rounded-full text-xs font-medium',
        isActive
          ? 'bg-green-500/10 text-green-600 dark:text-green-400'
          : 'bg-red-500/10 text-red-600 dark:text-red-400'
      )}
    >
      {isActive ? '正常' : '已禁用'}
    </span>
  );
}

// 用户行组件
function UserRow({
  user,
  isSelected,
  onSelect,
  onEdit,
  onDelete,
  onToggleStatus,
  onUnlock,
  onResetPassword,
  isCurrentUser,
}: {
  user: UserListItem;
  isSelected: boolean;
  onSelect: (checked: boolean) => void;
  onEdit: (user: UserListItem) => void;
  onDelete: (user: UserListItem) => void;
  onToggleStatus: (user: UserListItem) => void;
  onUnlock: (user: UserListItem) => void;
  onResetPassword: (user: UserListItem) => void;
  isCurrentUser: boolean;
}) {
  const [showMenu, setShowMenu] = useState(false);

  return (
    <tr className="border-b border-border hover:bg-muted/50 transition-colors">
      {/* 复选框 */}
      <td className="px-4 py-3 w-12">
        <Checkbox
          checked={isSelected}
          onCheckedChange={onSelect}
          disabled={isCurrentUser}
          aria-label={`选择用户 ${user.username}`}
        />
      </td>

      {/* 用户信息 */}
      <td className="px-4 py-3">
        <div className="flex items-center gap-3">
          <div className="h-10 w-10 rounded-full bg-primary/10 flex items-center justify-center">
            {user.avatar ? (
              <img
                src={user.avatar}
                alt={user.username}
                className="h-10 w-10 rounded-full object-cover"
              />
            ) : (
              <UserIcon className="h-5 w-5 text-primary" />
            )}
          </div>
          <div>
            <p className="font-medium">{user.username}</p>
            <p className="text-sm text-muted-foreground flex items-center gap-1">
              <Mail className="h-3 w-3" />
              {user.email}
            </p>
          </div>
        </div>
      </td>

      {/* 角色 */}
      <td className="px-4 py-3">
        <RoleBadge role={user.role} />
      </td>

      {/* 存储使用 */}
      <td className="px-4 py-3">
        <div className="flex items-center gap-2">
          <HardDrive className="h-4 w-4 text-muted-foreground" />
          <div className="flex-1 min-w-[100px]">
            <div className="flex justify-between text-sm mb-1">
              <span>{formatSize(user.storageUsed)}</span>
              <span className="text-muted-foreground">/ {formatSize(user.storageQuota)}</span>
            </div>
            <div className="h-1.5 bg-muted rounded-full overflow-hidden">
              <div
                className={cn(
                  'h-full rounded-full transition-all',
                  user.storageUsagePercent > 90
                    ? 'bg-red-500'
                    : user.storageUsagePercent > 70
                    ? 'bg-yellow-500'
                    : 'bg-primary'
                )}
                style={{ width: `${Math.min(100, user.storageUsagePercent)}%` }}
              />
            </div>
          </div>
        </div>
      </td>

      {/* 状态 */}
      <td className="px-4 py-3">
        <StatusBadge isActive={user.isActive} />
      </td>

      {/* 最后登录 */}
      <td className="px-4 py-3 text-sm text-muted-foreground">
        <div className="flex items-center gap-1">
          <Calendar className="h-3 w-3" />
          {formatDate(user.lastLoginAt)}
        </div>
      </td>

      {/* 操作 */}
      <td className="px-4 py-3">
        <div className="relative">
          <Button
            variant="ghost"
            size="sm"
            onClick={() => setShowMenu(!showMenu)}
            className="h-8 w-8 p-0"
          >
            <MoreVertical className="h-4 w-4" />
          </Button>

          {showMenu && (
            <>
              <div
                className="fixed inset-0 z-10"
                onClick={() => setShowMenu(false)}
              />
              <div className="absolute right-0 top-full mt-1 w-48 rounded-lg border bg-card shadow-lg z-20">
                <div className="p-1">
                  <button
                    onClick={() => {
                      onEdit(user);
                      setShowMenu(false);
                    }}
                    className="flex w-full items-center gap-2 rounded-md px-3 py-2 text-sm hover:bg-accent"
                  >
                    <Edit className="h-4 w-4" />
                    编辑用户
                  </button>
                  <button
                    onClick={() => {
                      onResetPassword(user);
                      setShowMenu(false);
                    }}
                    className="flex w-full items-center gap-2 rounded-md px-3 py-2 text-sm hover:bg-accent"
                  >
                    <Key className="h-4 w-4" />
                    重置密码
                  </button>
                  {!isCurrentUser && (
                    <>
                      <button
                        onClick={() => {
                          onToggleStatus(user);
                          setShowMenu(false);
                        }}
                        className="flex w-full items-center gap-2 rounded-md px-3 py-2 text-sm hover:bg-accent"
                      >
                        {user.isActive ? (
                          <>
                            <Lock className="h-4 w-4" />
                            禁用用户
                          </>
                        ) : (
                          <>
                            <Unlock className="h-4 w-4" />
                            启用用户
                          </>
                        )}
                      </button>
                      <button
                        onClick={() => {
                          onUnlock(user);
                          setShowMenu(false);
                        }}
                        className="flex w-full items-center gap-2 rounded-md px-3 py-2 text-sm hover:bg-accent"
                      >
                        <Unlock className="h-4 w-4" />
                        解锁账号
                      </button>
                      <hr className="my-1 border-border" />
                      <button
                        onClick={() => {
                          onDelete(user);
                          setShowMenu(false);
                        }}
                        className="flex w-full items-center gap-2 rounded-md px-3 py-2 text-sm text-red-600 hover:bg-red-500/10"
                      >
                        <Trash2 className="h-4 w-4" />
                        删除用户
                      </button>
                    </>
                  )}
                </div>
              </div>
            </>
          )}
        </div>
      </td>
    </tr>
  );
}

export default function UsersPage() {
  const { user: currentUser } = useAuthStore();
  const [searchQuery, setSearchQuery] = useState('');
  const [roleFilter, setRoleFilter] = useState<UserRole | ''>('');
  const [statusFilter, setStatusFilter] = useState<boolean | ''>('');
  const [page, setPage] = useState(1);
  const pageSize = 10;

  // 选中的用户 ID
  const [selectedIds, setSelectedIds] = useState<Set<string>>(new Set());

  // 对话框状态
  const [createDialogOpen, setCreateDialogOpen] = useState(false);
  const [editUser, setEditUser] = useState<UserListItem | null>(null);
  const [resetPasswordUser, setResetPasswordUser] = useState<UserListItem | null>(null);

  // 构建查询参数
  const queryParams: GetUsersRequest = useMemo(
    () => ({
      page,
      pageSize,
      search: searchQuery || undefined,
      role: roleFilter || undefined,
      isActive: statusFilter === '' ? undefined : statusFilter,
    }),
    [page, searchQuery, roleFilter, statusFilter]
  );

  // 获取用户列表
  const { data, isLoading, error, refetch } = useUsers(queryParams);

  // 删除用户
  const deleteUserMutation = useDeleteUser();

  // 更新用户状态
  const updateStatusMutation = useUpdateUserStatus();

  // 解锁用户
  const unlockUserMutation = useUnlockUser();

  // 批量操作
  const batchOperation = useBatchUserOperation();

  // 处理选择
  const handleSelect = (userId: string, checked: boolean) => {
    const newSelected = new Set(selectedIds);
    if (checked) {
      newSelected.add(userId);
    } else {
      newSelected.delete(userId);
    }
    setSelectedIds(newSelected);
  };

  // 全选/取消全选
  const handleSelectAll = (checked: boolean) => {
    if (checked && data?.items) {
      const newSelected = new Set(
        data.items
          .filter(u => u.id !== currentUser?.id)
          .map(u => u.id)
      );
      setSelectedIds(newSelected);
    } else {
      setSelectedIds(new Set());
    }
  };

  // 处理编辑
  const handleEdit = (user: UserListItem) => {
    setEditUser(user);
  };

  // 处理删除
  const handleDelete = async (user: UserListItem) => {
    if (confirm(`确定要删除用户 "${user.username}" 吗？此操作不可恢复。`)) {
      try {
        await deleteUserMutation.mutateAsync(user.id);
      } catch (error) {
        console.error('删除用户失败:', error);
      }
    }
  };

  // 处理状态切换
  const handleToggleStatus = async (user: UserListItem) => {
    const action = user.isActive ? '禁用' : '启用';
    if (confirm(`确定要${action}用户 "${user.username}" 吗？`)) {
      try {
        await updateStatusMutation.mutateAsync({
          id: user.id,
          data: { isActive: !user.isActive },
        });
      } catch (error) {
        console.error(`${action}用户失败:`, error);
      }
    }
  };

  // 处理解锁
  const handleUnlock = async (user: UserListItem) => {
    try {
      await unlockUserMutation.mutateAsync(user.id);
    } catch (error) {
      console.error('解锁用户失败:', error);
    }
  };

  // 处理重置密码
  const handleResetPassword = (user: UserListItem) => {
    setResetPasswordUser(user);
  };

  // 批量操作处理
  const handleBatchEnable = async () => {
    await batchOperation.mutateAsync({
      userIds: Array.from(selectedIds),
      operation: 'enable',
    });
  };

  const handleBatchDisable = async () => {
    await batchOperation.mutateAsync({
      userIds: Array.from(selectedIds),
      operation: 'disable',
    });
  };

  const handleBatchDelete = async () => {
    await batchOperation.mutateAsync({
      userIds: Array.from(selectedIds),
      operation: 'delete',
    });
  };

  const handleBatchChangeRole = async (role: UserRole) => {
    await batchOperation.mutateAsync({
      userIds: Array.from(selectedIds),
      operation: 'change-role',
      newRole: role,
    });
  };

  // 检查是否为管理员
  if (currentUser?.role !== 'admin') {
    return (
      <div className="flex flex-col items-center justify-center h-[60vh] text-center">
        <AlertCircle className="h-16 w-16 text-muted-foreground mb-4" />
        <h2 className="text-xl font-semibold mb-2">权限不足</h2>
        <p className="text-muted-foreground">只有管理员可以访问用户管理页面</p>
      </div>
    );
  }

  // 计算全选状态
  const selectableUsers = data?.items.filter(u => u.id !== currentUser?.id) || [];
  const isAllSelected = selectableUsers.length > 0 && selectableUsers.every(u => selectedIds.has(u.id));
  const isIndeterminate = selectedIds.size > 0 && !isAllSelected;

  return (
    <div className="p-6 space-y-6">
      {/* 页面标题 */}
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-bold flex items-center gap-2">
            <Users className="h-6 w-6" />
            用户管理
          </h1>
          <p className="text-muted-foreground mt-1">
            管理系统用户、角色和存储配额
          </p>
        </div>
        <Button className="gap-2" onClick={() => setCreateDialogOpen(true)}>
          <Plus className="h-4 w-4" />
          创建用户
        </Button>
      </div>

      {/* 批量操作工具栏 */}
      {selectedIds.size > 0 && (
        <UserBatchToolbar
          selectedCount={selectedIds.size}
          selectedUserIds={Array.from(selectedIds)}
          currentUserId={currentUser?.id || ''}
          onBatchEnable={handleBatchEnable}
          onBatchDisable={handleBatchDisable}
          onBatchDelete={handleBatchDelete}
          onBatchChangeRole={handleBatchChangeRole}
          onClearSelection={() => setSelectedIds(new Set())}
        />
      )}

      {/* 筛选栏 */}
      <div className="flex flex-wrap items-center gap-4">
        {/* 搜索框 */}
        <div className="relative flex-1 min-w-[200px] max-w-md">
          <Search className="absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
          <Input
            type="text"
            placeholder="搜索用户名或邮箱..."
            value={searchQuery}
            onChange={(e) => {
              setSearchQuery(e.target.value);
              setPage(1);
            }}
            className="pl-9"
          />
        </div>

        {/* 角色筛选 */}
        <select
          value={roleFilter}
          onChange={(e) => {
            setRoleFilter(e.target.value as UserRole | '');
            setPage(1);
          }}
          className="h-10 px-3 rounded-md border bg-background text-sm"
        >
          <option value="">全部角色</option>
          <option value="admin">管理员</option>
          <option value="user">普通用户</option>
        </select>

        {/* 状态筛选 */}
        <select
          value={statusFilter === '' ? '' : statusFilter.toString()}
          onChange={(e) => {
            const value = e.target.value;
            setStatusFilter(value === '' ? '' : value === 'true');
            setPage(1);
          }}
          className="h-10 px-3 rounded-md border bg-background text-sm"
        >
          <option value="">全部状态</option>
          <option value="true">正常</option>
          <option value="false">已禁用</option>
        </select>
      </div>

      {/* 用户列表 */}
      <div className="rounded-lg border bg-card overflow-hidden">
        {isLoading ? (
          <div className="flex items-center justify-center py-20">
            <Loader2 className="h-8 w-8 animate-spin text-primary" />
          </div>
        ) : error ? (
          <div className="flex flex-col items-center justify-center py-20 text-center">
            <AlertCircle className="h-12 w-12 text-red-500 mb-4" />
            <p className="text-red-500">加载用户列表失败</p>
          </div>
        ) : data?.items.length === 0 ? (
          <div className="flex flex-col items-center justify-center py-20 text-center">
            <Users className="h-12 w-12 text-muted-foreground mb-4" />
            <p className="text-muted-foreground">暂无用户数据</p>
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full">
              <thead className="bg-muted/50">
                <tr className="text-left text-sm text-muted-foreground">
                  <th className="px-4 py-3 w-12">
                    <Checkbox
                      checked={isAllSelected}
                      ref={(el) => {
                        if (el) {
                          (el as HTMLButtonElement & { indeterminate: boolean }).indeterminate = isIndeterminate;
                        }
                      }}
                      onCheckedChange={handleSelectAll}
                      aria-label="全选"
                    />
                  </th>
                  <th className="px-4 py-3 font-medium">用户</th>
                  <th className="px-4 py-3 font-medium">角色</th>
                  <th className="px-4 py-3 font-medium">存储使用</th>
                  <th className="px-4 py-3 font-medium">状态</th>
                  <th className="px-4 py-3 font-medium">最后登录</th>
                  <th className="px-4 py-3 font-medium w-16">操作</th>
                </tr>
              </thead>
              <tbody>
                {data?.items.map((user) => (
                  <UserRow
                    key={user.id}
                    user={user}
                    isSelected={selectedIds.has(user.id)}
                    onSelect={(checked) => handleSelect(user.id, checked)}
                    onEdit={handleEdit}
                    onDelete={handleDelete}
                    onToggleStatus={handleToggleStatus}
                    onUnlock={handleUnlock}
                    onResetPassword={handleResetPassword}
                    isCurrentUser={user.id === currentUser?.id}
                  />
                ))}
              </tbody>
            </table>
          </div>
        )}

        {/* 分页 */}
        {data && data.totalPages > 1 && (
          <div className="flex items-center justify-between px-4 py-3 border-t">
            <p className="text-sm text-muted-foreground">
              共 {data.total} 个用户，第 {data.page} / {data.totalPages} 页
            </p>
            <div className="flex items-center gap-2">
              <Button
                variant="outline"
                size="sm"
                onClick={() => setPage((p) => Math.max(1, p - 1))}
                disabled={page === 1}
              >
                <ChevronLeft className="h-4 w-4" />
                上一页
              </Button>
              <Button
                variant="outline"
                size="sm"
                onClick={() => setPage((p) => Math.min(data.totalPages, p + 1))}
                disabled={page === data.totalPages}
              >
                下一页
                <ChevronRight className="h-4 w-4" />
              </Button>
            </div>
          </div>
        )}
      </div>

      {/* 创建用户对话框 */}
      <CreateUserDialog
        isOpen={createDialogOpen}
        onClose={() => setCreateDialogOpen(false)}
        onSuccess={() => refetch()}
      />

      {/* 编辑用户对话框 */}
      <EditUserDialog
        isOpen={!!editUser}
        user={editUser}
        onClose={() => setEditUser(null)}
        onSuccess={() => refetch()}
      />

      {/* 重置密码对话框 */}
      <ResetPasswordDialog
        isOpen={!!resetPasswordUser}
        user={resetPasswordUser}
        onClose={() => setResetPasswordUser(null)}
      />
    </div>
  );
}
