/**
 * 用户管理页面状态管理
 * 使用 Zustand 管理用户管理页面的 UI 状态
 * 
 * Requirements: 1.2, 6.1
 */

import { create } from "zustand";
import type { UserViewMode } from "@/types/user";

// ============================================================================
// 状态接口定义
// ============================================================================

/**
 * 用户管理页面状态接口
 */
interface UserManagementState {
  // 视图状态
  /** 当前视图模式（卡片/表格） */
  viewMode: UserViewMode;

  // 选择状态
  /** 已选中的用户 ID 集合 */
  selectedUserIds: Set<string>;

  // 详情面板状态
  /** 详情面板显示的用户 ID */
  detailPanelUserId: string | null;

  // 模态框状态
  /** 创建用户模态框是否打开 */
  createModalOpen: boolean;
  /** 编辑用户模态框的用户 ID */
  editModalUserId: string | null;
  /** 重置密码模态框的用户 ID */
  resetPasswordModalUserId: string | null;
}

/**
 * 用户管理页面操作接口
 */
interface UserManagementActions {
  // 视图操作
  /**
   * 设置视图模式
   * @param mode - 目标视图模式
   */
  setViewMode: (mode: UserViewMode) => void;

  // 选择操作
  /**
   * 选中用户
   * @param userId - 用户 ID
   */
  selectUser: (userId: string) => void;

  /**
   * 取消选中用户
   * @param userId - 用户 ID
   */
  deselectUser: (userId: string) => void;

  /**
   * 全选用户
   * @param userIds - 用户 ID 列表
   */
  selectAll: (userIds: string[]) => void;

  /**
   * 清除所有选择
   */
  clearSelection: () => void;

  /**
   * 切换用户选中状态
   * @param userId - 用户 ID
   */
  toggleUserSelection: (userId: string) => void;

  /**
   * 检查用户是否被选中
   * @param userId - 用户 ID
   * @returns 是否被选中
   */
  isUserSelected: (userId: string) => boolean;

  // 详情面板操作
  /**
   * 打开详情面板
   * @param userId - 用户 ID
   */
  openDetailPanel: (userId: string) => void;

  /**
   * 关闭详情面板
   */
  closeDetailPanel: () => void;

  // 模态框操作
  /**
   * 打开创建用户模态框
   */
  openCreateModal: () => void;

  /**
   * 关闭创建用户模态框
   */
  closeCreateModal: () => void;

  /**
   * 打开编辑用户模态框
   * @param userId - 用户 ID
   */
  openEditModal: (userId: string) => void;

  /**
   * 关闭编辑用户模态框
   */
  closeEditModal: () => void;

  /**
   * 打开重置密码模态框
   * @param userId - 用户 ID
   */
  openResetPasswordModal: (userId: string) => void;

  /**
   * 关闭重置密码模态框
   */
  closeResetPasswordModal: () => void;

  /**
   * 重置所有状态
   */
  reset: () => void;
}

/**
 * 用户管理 Store 类型
 */
type UserManagementStore = UserManagementState & UserManagementActions;

// ============================================================================
// 初始状态
// ============================================================================

/**
 * 初始状态
 */
const initialState: UserManagementState = {
  // 视图状态 - 默认卡片视图
  viewMode: "card",

  // 选择状态 - 初始为空集合
  selectedUserIds: new Set<string>(),

  // 详情面板状态 - 初始关闭
  detailPanelUserId: null,

  // 模态框状态 - 初始全部关闭
  createModalOpen: false,
  editModalUserId: null,
  resetPasswordModalUserId: null,
};

// ============================================================================
// Store 创建
// ============================================================================

/**
 * 用户管理页面状态 Store
 * 
 * 功能：
 * - 视图模式切换（卡片/表格）
 * - 用户多选管理
 * - 详情面板状态
 * - 模态框状态管理
 */
export const useUserManagementStore = create<UserManagementStore>()((set, get) => ({
  ...initialState,

  // ========== 视图操作 ==========

  setViewMode: (mode) => {
    set({ viewMode: mode });
  },

  // ========== 选择操作 ==========

  selectUser: (userId) => {
    set((state) => {
      const newSelectedIds = new Set(state.selectedUserIds);
      newSelectedIds.add(userId);
      return { selectedUserIds: newSelectedIds };
    });
  },

  deselectUser: (userId) => {
    set((state) => {
      const newSelectedIds = new Set(state.selectedUserIds);
      newSelectedIds.delete(userId);
      return { selectedUserIds: newSelectedIds };
    });
  },

  selectAll: (userIds) => {
    set({ selectedUserIds: new Set(userIds) });
  },

  clearSelection: () => {
    set({ selectedUserIds: new Set<string>() });
  },

  toggleUserSelection: (userId) => {
    const { selectedUserIds } = get();
    if (selectedUserIds.has(userId)) {
      get().deselectUser(userId);
    } else {
      get().selectUser(userId);
    }
  },

  isUserSelected: (userId) => {
    return get().selectedUserIds.has(userId);
  },

  // ========== 详情面板操作 ==========

  openDetailPanel: (userId) => {
    set({ detailPanelUserId: userId });
  },

  closeDetailPanel: () => {
    set({ detailPanelUserId: null });
  },

  // ========== 模态框操作 ==========

  openCreateModal: () => {
    set({ createModalOpen: true });
  },

  closeCreateModal: () => {
    set({ createModalOpen: false });
  },

  openEditModal: (userId) => {
    set({ editModalUserId: userId });
  },

  closeEditModal: () => {
    set({ editModalUserId: null });
  },

  openResetPasswordModal: (userId) => {
    set({ resetPasswordModalUserId: userId });
  },

  closeResetPasswordModal: () => {
    set({ resetPasswordModalUserId: null });
  },

  // ========== 重置操作 ==========

  reset: () => {
    set(initialState);
  },
}));

// ============================================================================
// 选择器
// ============================================================================

/**
 * 选择器：获取视图模式
 */
export const selectViewMode = (state: UserManagementStore) => state.viewMode;

/**
 * 选择器：获取选中的用户 ID 集合
 */
export const selectSelectedUserIds = (state: UserManagementStore) => state.selectedUserIds;

/**
 * 选择器：获取选中用户数量
 */
export const selectUserSelectedCount = (state: UserManagementStore) => state.selectedUserIds.size;

/**
 * 选择器：检查是否有选中的用户
 */
export const selectHasSelection = (state: UserManagementStore) => state.selectedUserIds.size > 0;

/**
 * 选择器：获取详情面板用户 ID
 */
export const selectDetailPanelUserId = (state: UserManagementStore) => state.detailPanelUserId;

/**
 * 选择器：检查详情面板是否打开
 */
export const selectIsDetailPanelOpen = (state: UserManagementStore) => state.detailPanelUserId !== null;

/**
 * 选择器：获取创建模态框状态
 */
export const selectCreateModalOpen = (state: UserManagementStore) => state.createModalOpen;

/**
 * 选择器：获取编辑模态框用户 ID
 */
export const selectEditModalUserId = (state: UserManagementStore) => state.editModalUserId;

/**
 * 选择器：检查编辑模态框是否打开
 */
export const selectIsEditModalOpen = (state: UserManagementStore) => state.editModalUserId !== null;

/**
 * 选择器：获取重置密码模态框用户 ID
 */
export const selectResetPasswordModalUserId = (state: UserManagementStore) => state.resetPasswordModalUserId;

/**
 * 选择器：检查重置密码模态框是否打开
 */
export const selectIsResetPasswordModalOpen = (state: UserManagementStore) => state.resetPasswordModalUserId !== null;

/**
 * 选择器：检查是否有任何模态框打开
 */
export const selectHasOpenModal = (state: UserManagementStore) =>
  state.createModalOpen ||
  state.editModalUserId !== null ||
  state.resetPasswordModalUserId !== null;
