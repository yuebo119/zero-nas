/**
 * 用户管理相关 Hooks
 * 提供用户 CRUD、角色权限、存储配额管理等功能
 */

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { get, post, put, api, ApiResponse } from '@/lib/api';
import type {
  UserDetail,
  UserListResponse,
  GetUsersRequest,
  CreateUserRequest,
  UpdateUserRequest,
  UpdateQuotaRequest,
  UpdateUserStatusRequest,
  UpdateUserRoleRequest,
  ResetPasswordRequest,
  ChangePasswordRequest,
  StorageQuotaCheckResult,
} from '@/types/user';

/**
 * 用户查询键
 */
export const userKeys = {
  all: ['users'] as const,
  lists: () => [...userKeys.all, 'list'] as const,
  list: (params: GetUsersRequest) => [...userKeys.lists(), params] as const,
  details: () => [...userKeys.all, 'detail'] as const,
  detail: (id: string) => [...userKeys.details(), id] as const,
  me: () => [...userKeys.all, 'me'] as const,
  quota: (id: string) => [...userKeys.all, 'quota', id] as const,
};

/**
 * 获取用户列表
 */
async function getUsers(params: GetUsersRequest): Promise<UserListResponse> {
  return get<UserListResponse>('/users', {
    page: params.page || 1,
    pageSize: params.pageSize || 20,
    search: params.search,
    role: params.role,
    isActive: params.isActive,
  });
}

/**
 * 获取当前用户信息
 */
async function getCurrentUser(): Promise<UserDetail> {
  return get<UserDetail>('/users/me');
}

/**
 * 获取用户详情
 */
async function getUserById(id: string): Promise<UserDetail> {
  return get<UserDetail>(`/users/${id}`);
}

/**
 * 创建用户
 */
async function createUser(data: CreateUserRequest): Promise<UserDetail> {
  return post<UserDetail>('/users', data);
}

/**
 * 更新用户信息
 */
async function updateUser(id: string, data: UpdateUserRequest): Promise<UserDetail> {
  return put<UserDetail>(`/users/${id}`, data);
}

/**
 * 更新当前用户信息
 */
async function updateCurrentUser(data: UpdateUserRequest): Promise<UserDetail> {
  return put<UserDetail>('/users/me', data);
}

/**
 * 更新用户配额
 */
async function updateUserQuota(id: string, data: UpdateQuotaRequest): Promise<UserDetail> {
  return put<UserDetail>(`/users/${id}/quota`, data);
}

/**
 * 更新用户状态
 */
async function updateUserStatus(id: string, data: UpdateUserStatusRequest): Promise<UserDetail> {
  return put<UserDetail>(`/users/${id}/status`, data);
}

/**
 * 更新用户角色
 */
async function updateUserRole(id: string, data: UpdateUserRoleRequest): Promise<UserDetail> {
  return put<UserDetail>(`/users/${id}/role`, data);
}

/**
 * 解锁用户
 */
async function unlockUser(id: string): Promise<UserDetail> {
  return post<UserDetail>(`/users/${id}/unlock`, {});
}

/**
 * 重置用户密码
 */
async function resetPassword(id: string, data: ResetPasswordRequest): Promise<void> {
  const response = await api.post<ApiResponse<null>>(`/users/${id}/reset-password`, data);
  if (!response.data.success) {
    throw response.data.error || new Error('重置密码失败');
  }
}

/**
 * 修改当前用户密码
 */
async function changePassword(data: ChangePasswordRequest): Promise<void> {
  const response = await api.put<ApiResponse<null>>('/users/me/password', data);
  if (!response.data.success) {
    throw response.data.error || new Error('修改密码失败');
  }
}

/**
 * 删除用户
 */
async function deleteUser(id: string): Promise<void> {
  const response = await api.delete<ApiResponse<null>>(`/users/${id}`);
  if (!response.data.success) {
    throw response.data.error || new Error('删除用户失败');
  }
}

/**
 * 获取用户存储配额
 */
async function getUserQuota(id: string): Promise<StorageQuotaCheckResult> {
  return get<StorageQuotaCheckResult>(`/users/${id}/quota`);
}

/**
 * 重新计算用户存储使用量
 */
async function recalculateStorage(id: string): Promise<number> {
  return post<number>(`/users/${id}/recalculate-storage`, {});
}

// ============ Hooks ============

/**
 * 获取用户列表 Hook
 */
export function useUsers(params: GetUsersRequest = {}) {
  return useQuery({
    queryKey: userKeys.list(params),
    queryFn: () => getUsers(params),
    staleTime: 30 * 1000, // 30 秒
  });
}

/**
 * 获取当前用户 Hook
 */
export function useCurrentUser() {
  return useQuery({
    queryKey: userKeys.me(),
    queryFn: getCurrentUser,
    staleTime: 60 * 1000, // 1 分钟
  });
}

/**
 * 获取用户详情 Hook
 */
export function useUser(id: string) {
  return useQuery({
    queryKey: userKeys.detail(id),
    queryFn: () => getUserById(id),
    enabled: !!id,
    staleTime: 30 * 1000,
  });
}

/**
 * 创建用户 Hook
 */
export function useCreateUser() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: createUser,
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: userKeys.lists() });
    },
  });
}

/**
 * 更新用户 Hook
 */
export function useUpdateUser() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: UpdateUserRequest }) =>
      updateUser(id, data),
    onSuccess: (_, { id }) => {
      queryClient.invalidateQueries({ queryKey: userKeys.detail(id) });
      queryClient.invalidateQueries({ queryKey: userKeys.lists() });
    },
  });
}

/**
 * 更新当前用户 Hook
 */
export function useUpdateCurrentUser() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: updateCurrentUser,
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: userKeys.me() });
    },
  });
}

/**
 * 更新用户配额 Hook
 */
export function useUpdateUserQuota() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: UpdateQuotaRequest }) =>
      updateUserQuota(id, data),
    onSuccess: (_, { id }) => {
      queryClient.invalidateQueries({ queryKey: userKeys.detail(id) });
      queryClient.invalidateQueries({ queryKey: userKeys.quota(id) });
      queryClient.invalidateQueries({ queryKey: userKeys.lists() });
    },
  });
}

/**
 * 更新用户状态 Hook
 */
export function useUpdateUserStatus() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: UpdateUserStatusRequest }) =>
      updateUserStatus(id, data),
    onSuccess: (_, { id }) => {
      queryClient.invalidateQueries({ queryKey: userKeys.detail(id) });
      queryClient.invalidateQueries({ queryKey: userKeys.lists() });
    },
  });
}

/**
 * 更新用户角色 Hook
 */
export function useUpdateUserRole() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: UpdateUserRoleRequest }) =>
      updateUserRole(id, data),
    onSuccess: (_, { id }) => {
      queryClient.invalidateQueries({ queryKey: userKeys.detail(id) });
      queryClient.invalidateQueries({ queryKey: userKeys.lists() });
    },
  });
}

/**
 * 解锁用户 Hook
 */
export function useUnlockUser() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: unlockUser,
    onSuccess: (_, id) => {
      queryClient.invalidateQueries({ queryKey: userKeys.detail(id) });
      queryClient.invalidateQueries({ queryKey: userKeys.lists() });
    },
  });
}

/**
 * 重置密码 Hook
 */
export function useResetPassword() {
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: ResetPasswordRequest }) =>
      resetPassword(id, data),
  });
}

/**
 * 修改密码 Hook
 */
export function useChangePassword() {
  return useMutation({
    mutationFn: changePassword,
  });
}

/**
 * 删除用户 Hook
 */
export function useDeleteUser() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: deleteUser,
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: userKeys.lists() });
    },
  });
}

/**
 * 获取用户配额 Hook
 */
export function useUserQuota(id: string) {
  return useQuery({
    queryKey: userKeys.quota(id),
    queryFn: () => getUserQuota(id),
    enabled: !!id,
    staleTime: 30 * 1000,
  });
}

/**
 * 重新计算存储 Hook
 */
export function useRecalculateStorage() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: recalculateStorage,
    onSuccess: (_, id) => {
      queryClient.invalidateQueries({ queryKey: userKeys.detail(id) });
      queryClient.invalidateQueries({ queryKey: userKeys.quota(id) });
      queryClient.invalidateQueries({ queryKey: userKeys.lists() });
    },
  });
}

// ============ 批量操作 ============

/**
 * 批量操作请求
 */
interface BatchUserOperationRequest {
  userIds: string[];
  operation: 'enable' | 'disable' | 'delete' | 'change-role';
  newRole?: string;
}

/**
 * 批量操作响应
 */
interface BatchOperationResponse {
  successCount: number;
  failureCount: number;
  errors: Array<{
    userId: string;
    username: string;
    errorMessage: string;
  }>;
}

/**
 * 批量用户操作
 */
async function batchUserOperation(data: BatchUserOperationRequest): Promise<BatchOperationResponse> {
  const response = await api.post<ApiResponse<BatchOperationResponse>>('/users/batch', data);
  if (!response.data.success) {
    throw response.data.error || new Error('批量操作失败');
  }
  return response.data.data!;
}

/**
 * 批量用户操作 Hook
 */
export function useBatchUserOperation() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: batchUserOperation,
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: userKeys.lists() });
    },
  });
}
