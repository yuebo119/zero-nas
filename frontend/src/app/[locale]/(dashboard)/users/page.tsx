'use client';

import { useState, useMemo, useCallback } from 'react';
import { useTranslations } from 'next-intl';
import { motion, AnimatePresence } from 'framer-motion';
import { toast } from 'sonner';
import {
  useUsers,
  useDeleteUser,
  useUpdateUserStatus,
  useUnlockUser,
  useRecalculateStorage,
  useBatchUserOperation,
} from '@/hooks/useUsers';
import { useAuthStore } from '@/stores/authStore';
import { useUserManagementStore } from '@/stores/userManagementStore';
import type { UserRole, GetUsersRequest, UserStats } from '@/types/user';
import {
  PageHeader,
  SearchFilterBar,
  UserListView,
  UserListSkeleton,
  EmptyState,
  QuotaWarningsPanel,
  SystemQuotaStatsBar,
  UserDetailPanel,
  UserBatchToolbar,
  EditUserDialog,
  ResetPasswordDialog,
  CreateUserDialog,
  type UserQuickAction,
} from '@/components/users';
import { Pagination } from '@/components/common';
import { AlertCircle } from 'lucide-react';
import { PermissionGuard } from '@/components/auth';

/**
 * 用户管理页面
 * 
 * 现代化的用户管理界面，支持：
 * - 卡片/表格双视图切换
 * - 搜索和筛选
 * - 批量操作
 * - 侧边详情面板
 * - 响应式布局
 * - 三种主题适配
 */
function UsersPageContent() {
  const t = useTranslations('users');
  const { user: currentUser } = useAuthStore();
  
  // 使用 Zustand store 管理 UI 状态
  const {
    viewMode,
    setViewMode,
    selectedUserIds,
    selectUser,
    deselectUser,
    selectAll,
    clearSelection,
    detailPanelUserId,
    openDetailPanel,
    closeDetailPanel,
    createModalOpen,
    openCreateModal,
    closeCreateModal,
    editModalUserId,
    openEditModal,
    closeEditModal,
    resetPasswordModalUserId,
    openResetPasswordModal,
    closeResetPasswordModal,
  } = useUserManagementStore();

  // 搜索和筛选状态
  const [searchQuery, setSearchQuery] = useState('');
  const [roleFilter, setRoleFilter] = useState<UserRole | ''>('');
  const [statusFilter, setStatusFilter] = useState<boolean | ''>('');
  const [page, setPage] = useState(1);
  const pageSize = 20;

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

  // 计算用户统计数据
  const userStats: UserStats | null = useMemo(() => {
    if (!data?.items) return null;
    const items = data.items;
    return {
      totalUsers: data.total,
      activeUsers: items.filter(u => u.isActive).length,
      adminCount: items.filter(u => u.role === 'admin').length,
      disabledCount: items.filter(u => !u.isActive).length,
      lockedCount: 0, // UserListItem 不包含锁定状态，需要从详情 API 获取
      totalStorageUsed: items.reduce((sum, u) => sum + u.storageUsed, 0),
      totalStorageQuota: items.reduce((sum, u) => sum + u.storageQuota, 0),
    };
  }, [data]);

  // 删除用户
  const deleteUserMutation = useDeleteUser();

  // 更新用户状态
  const updateStatusMutation = useUpdateUserStatus();

  // 解锁被锁定的账号
  const unlockUserMutation = useUnlockUser();

  // 重新统计已用存储
  const recalculateStorageMutation = useRecalculateStorage();

  // 批量操作
  const batchOperation = useBatchUserOperation();

  // 获取详情面板用户
  const detailPanelUser = useMemo(() => {
    if (!detailPanelUserId || !data?.items) return null;
    return data.items.find(u => u.id === detailPanelUserId) || null;
  }, [detailPanelUserId, data?.items]);

  // 获取编辑用户
  const editUser = useMemo(() => {
    if (!editModalUserId || !data?.items) return null;
    return data.items.find(u => u.id === editModalUserId) || null;
  }, [editModalUserId, data?.items]);

  // 获取重置密码用户
  const resetPasswordUser = useMemo(() => {
    if (!resetPasswordModalUserId || !data?.items) return null;
    return data.items.find(u => u.id === resetPasswordModalUserId) || null;
  }, [resetPasswordModalUserId, data?.items]);

  // 处理用户选择
  const handleSelectUser = useCallback((userId: string, selected: boolean) => {
    if (selected) {
      selectUser(userId);
    } else {
      deselectUser(userId);
    }
  }, [selectUser, deselectUser]);

  // 处理全选
  const handleSelectAll = useCallback((selected: boolean) => {
    if (selected && data?.items) {
      const selectableIds = data.items
        .filter(u => u.id !== currentUser?.id)
        .map(u => u.id);
      selectAll(selectableIds);
    } else {
      clearSelection();
    }
  }, [data?.items, currentUser?.id, selectAll, clearSelection]);

  // 处理快捷操作
  const handleQuickAction = useCallback(async (userId: string, action: UserQuickAction) => {
    const user = data?.items.find(u => u.id === userId);
    if (!user) return;

    switch (action) {
      case 'edit':
        openEditModal(userId);
        break;
      case 'resetPassword':
        openResetPasswordModal(userId);
        break;
      case 'toggleStatus':
        if (confirm(t('confirm.toggleStatus', { action: user.isActive ? t('confirm.disable') : t('confirm.enable'), username: user.username }))) {
          try {
            await updateStatusMutation.mutateAsync({
              id: userId,
              data: { isActive: !user.isActive },
            });
          } catch (error) {
            console.error('更新用户状态失败:', error);
          }
        }
        break;
      case 'delete':
        if (confirm(t('confirm.delete', { username: user.username }))) {
          try {
            await deleteUserMutation.mutateAsync(userId);
            // 如果删除的是详情面板中的用户，关闭面板
            if (detailPanelUserId === userId) {
              closeDetailPanel();
            }
          } catch (error) {
            console.error('删除用户失败:', error);
          }
        }
        break;
      case 'unlock':
        try {
          await unlockUserMutation.mutateAsync(userId);
          toast.success(t('messages.unlockSuccess', { username: user.username }));
        } catch (error) {
          console.error('解锁用户失败:', error);
          toast.error(t('messages.unlockFailed'));
        }
        break;
      case 'recalculate':
        try {
          await recalculateStorageMutation.mutateAsync(userId);
          toast.success(t('messages.recalculateSuccess', { username: user.username }));
        } catch (error) {
          console.error('重算存储失败:', error);
          toast.error(t('messages.recalculateFailed'));
        }
        break;
    }
  }, [data?.items, openEditModal, openResetPasswordModal, updateStatusMutation, deleteUserMutation, detailPanelUserId, closeDetailPanel, unlockUserMutation, recalculateStorageMutation, t]);

  // 处理详情面板操作
  const handleDetailEdit = useCallback(() => {
    if (detailPanelUserId) {
      openEditModal(detailPanelUserId);
    }
  }, [detailPanelUserId, openEditModal]);

  const handleDetailResetPassword = useCallback(() => {
    if (detailPanelUserId) {
      openResetPasswordModal(detailPanelUserId);
    }
  }, [detailPanelUserId, openResetPasswordModal]);

  const handleDetailToggleStatus = useCallback(async () => {
    if (!detailPanelUser) return;
    if (confirm(t('confirm.toggleStatus', { action: detailPanelUser.isActive ? t('confirm.disable') : t('confirm.enable'), username: detailPanelUser.username }))) {
      try {
        await updateStatusMutation.mutateAsync({
          id: detailPanelUser.id,
          data: { isActive: !detailPanelUser.isActive },
        });
      } catch (error) {
        console.error('更新用户状态失败:', error);
      }
    }
  }, [detailPanelUser, updateStatusMutation, t]);

  const handleDetailUnlock = useCallback(async () => {
    if (!detailPanelUser) return;
    try {
      await unlockUserMutation.mutateAsync(detailPanelUser.id);
      toast.success(t('messages.unlockSuccess', { username: detailPanelUser.username }));
    } catch (error) {
      console.error('解锁用户失败:', error);
      toast.error(t('messages.unlockFailed'));
    }
  }, [detailPanelUser, unlockUserMutation, t]);

  const handleDetailRecalculate = useCallback(async () => {
    if (!detailPanelUser) return;
    try {
      await recalculateStorageMutation.mutateAsync(detailPanelUser.id);
      toast.success(t('messages.recalculateSuccess', { username: detailPanelUser.username }));
    } catch (error) {
      console.error('重算存储失败:', error);
      toast.error(t('messages.recalculateFailed'));
    }
  }, [detailPanelUser, recalculateStorageMutation, t]);

  const handleDetailDelete = useCallback(async () => {
    if (!detailPanelUser) return;
    if (confirm(t('confirm.delete', { username: detailPanelUser.username }))) {
      try {
        await deleteUserMutation.mutateAsync(detailPanelUser.id);
        closeDetailPanel();
      } catch (error) {
        console.error('删除用户失败:', error);
      }
    }
  }, [detailPanelUser, deleteUserMutation, closeDetailPanel, t]);

  // 批量操作处理
  const handleBatchEnable = async () => {
    await batchOperation.mutateAsync({
      userIds: Array.from(selectedUserIds),
      operation: 'enable',
    });
    clearSelection();
  };

  const handleBatchDisable = async () => {
    await batchOperation.mutateAsync({
      userIds: Array.from(selectedUserIds),
      operation: 'disable',
    });
    clearSelection();
  };

  const handleBatchDelete = async () => {
    await batchOperation.mutateAsync({
      userIds: Array.from(selectedUserIds),
      operation: 'delete',
    });
    clearSelection();
  };

  const handleBatchChangeRole = async (role: UserRole) => {
    await batchOperation.mutateAsync({
      userIds: Array.from(selectedUserIds),
      operation: 'change-role',
      newRole: role,
    });
    clearSelection();
  };

  // 清除所有筛选
  const handleClearFilters = useCallback(() => {
    setSearchQuery('');
    setRoleFilter('');
    setStatusFilter('');
    setPage(1);
  }, []);

  // 检查是否为管理员（由 PermissionGuard 在外层统一拦截，这里不再重复判断）
  return (
    <motion.div
      initial={{ opacity: 0, y: 20 }}
      animate={{ opacity: 1, y: 0 }}
      transition={{ duration: 0.3 }}
      className="p-6 space-y-6"
    >
      {/* 页面头部 */}
      <PageHeader
        stats={userStats}
        statsLoading={isLoading}
        onCreateUser={openCreateModal}
      />

      {/* 系统配额统计总览（管理员） */}
      <SystemQuotaStatsBar />

      {/* 配额预警：接近或已达存储上限的用户 */}
      <QuotaWarningsPanel
        onAdjustQuota={openEditModal}
        resolveName={(userId) => data?.items.find((u) => u.id === userId)?.username}
      />

      {/* 搜索筛选栏 */}
      <SearchFilterBar
        searchQuery={searchQuery}
        onSearchChange={(query) => {
          setSearchQuery(query);
          setPage(1);
        }}
        roleFilter={roleFilter}
        onRoleFilterChange={(role) => {
          setRoleFilter(role);
          setPage(1);
        }}
        statusFilter={statusFilter}
        onStatusFilterChange={(status) => {
          setStatusFilter(status);
          setPage(1);
        }}
        viewMode={viewMode}
        onViewModeChange={setViewMode}
        onClearFilters={handleClearFilters}
        users={data?.items}
      />

      {/* 用户列表 */}
      <div className="min-h-[400px]">
        {isLoading ? (
          <UserListSkeleton viewMode={viewMode} count={8} />
        ) : error ? (
          <div className="flex flex-col items-center justify-center py-20 text-center">
            <AlertCircle className="h-12 w-12 text-destructive mb-4" />
            <p className="text-destructive">{t('page.loadFailed')}</p>
            <p className="text-sm text-muted-foreground mt-1">{t('page.retryLater')}</p>
          </div>
        ) : !data?.items.length ? (
          <EmptyState
            type={searchQuery || roleFilter || statusFilter !== '' ? 'no-results' : 'no-users'}
            onCreateUser={openCreateModal}
            onClearFilters={handleClearFilters}
          />
        ) : (
          <UserListView
            users={data.items}
            viewMode={viewMode}
            selectedUserIds={selectedUserIds}
            currentUserId={currentUser?.id || ''}
            onSelectUser={handleSelectUser}
            onSelectAll={handleSelectAll}
            onUserClick={openDetailPanel}
            onQuickAction={handleQuickAction}
          />
        )}
      </div>

      {/* 分页 */}
      {data && data.totalPages > 1 && (
        <Pagination
          page={data.page}
          totalPages={data.totalPages}
          total={data.total}
          onPageChange={setPage}
        />
      )}

      {/* 批量操作工具栏 */}
      <AnimatePresence>
        {selectedUserIds.size > 0 && (
          <UserBatchToolbar
            selectedCount={selectedUserIds.size}
            selectedUserIds={Array.from(selectedUserIds)}
            currentUserId={currentUser?.id || ''}
            onBatchEnable={handleBatchEnable}
            onBatchDisable={handleBatchDisable}
            onBatchDelete={handleBatchDelete}
            onBatchChangeRole={handleBatchChangeRole}
            onClearSelection={clearSelection}
          />
        )}
      </AnimatePresence>

      {/* 用户详情面板 */}
      <UserDetailPanel
        user={detailPanelUser}
        isOpen={!!detailPanelUserId}
        isCurrentUser={detailPanelUserId === currentUser?.id}
        onClose={closeDetailPanel}
        onEdit={handleDetailEdit}
        onResetPassword={handleDetailResetPassword}
        onToggleStatus={handleDetailToggleStatus}
        onUnlock={handleDetailUnlock}
        onRecalculate={handleDetailRecalculate}
        onDelete={handleDetailDelete}
      />

      {/* 创建用户对话框 */}
      <CreateUserDialog
        isOpen={createModalOpen}
        onClose={closeCreateModal}
        onSuccess={() => {
          refetch();
          closeCreateModal();
        }}
      />

      {/* 编辑用户对话框 */}
      <EditUserDialog
        isOpen={!!editModalUserId}
        user={editUser}
        onClose={closeEditModal}
        onSuccess={() => {
          refetch();
          closeEditModal();
        }}
      />

      {/* 重置密码对话框 */}
      <ResetPasswordDialog
        isOpen={!!resetPasswordModalUserId}
        user={resetPasswordUser}
        onClose={closeResetPasswordModal}
      />
    </motion.div>
  );
}

/** 无管理员权限时的占位面板 */
function UsersAccessDenied() {
  const t = useTranslations('users');
  return (
    <div className="flex flex-col items-center justify-center h-[60vh] text-center">
      <AlertCircle className="h-16 w-16 text-muted-foreground mb-4" />
      <h2 className="text-xl font-semibold mb-2">{t('accessDenied.title')}</h2>
      <p className="text-muted-foreground">{t('accessDenied.description')}</p>
    </div>
  );
}

export default function UsersPage() {
  return (
    <PermissionGuard roles={['admin']} fallback={<UsersAccessDenied />}>
      <UsersPageContent />
    </PermissionGuard>
  );
}
