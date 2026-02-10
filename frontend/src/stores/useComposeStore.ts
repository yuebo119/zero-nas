/**
 * Docker Compose 页面状态管理
 *
 * 使用 Zustand 管理 Compose 页面的 UI 状态，包括：
 * - 当前选中的项目 ID
 * - 编辑器内容（Compose YAML）
 * - 编辑器未保存修改标记
 * - 当前活动的 Tab
 * - 日志面板展开/折叠状态
 * - 日志自动滚动开关
 * - 搜索关键词
 * - 模板分类筛选
 *
 * Requirements: 10.1
 */

import { create } from "zustand";

// ============================================
// 类型定义
// ============================================

/** Compose 项目详情页的 Tab 类型 */
export type ComposeTab = "editor" | "services" | "environment" | "versions";

/**
 * Compose 页面状态接口
 * 管理 Compose 页面中所有 UI 相关的状态
 */
interface ComposeState {
  /** 当前选中的项目 ID，null 表示未选中任何项目 */
  selectedProjectId: string | null;

  /** 编辑器中的 Compose YAML 内容 */
  editorContent: string;

  /** 编辑器是否有未保存的修改 */
  hasUnsavedChanges: boolean;

  /** 当前活动的 Tab（编辑器/服务/环境变量/版本历史） */
  activeTab: ComposeTab;

  /** 日志面板是否展开 */
  isLogPanelExpanded: boolean;

  /** 日志自动滚动开关 */
  isLogAutoScroll: boolean;

  /** 项目搜索关键词 */
  searchKeyword: string;

  /** 模板分类筛选，null 表示显示所有分类 */
  templateCategoryFilter: string | null;
}

/**
 * Compose 页面操作接口
 * 定义所有可用的状态变更操作
 */
interface ComposeActions {
  /**
   * 选中一个 Compose 项目
   * 切换项目时会重置编辑器内容、未保存标记和活动 Tab
   *
   * @param projectId - 项目 ID，传 null 取消选中
   * @param composeContent - 项目的 Compose YAML 内容（可选）
   */
  selectProject: (projectId: string | null, composeContent?: string) => void;

  /**
   * 更新编辑器内容
   * 同时将 hasUnsavedChanges 标记为 true
   *
   * @param content - 新的 Compose YAML 内容
   */
  setEditorContent: (content: string) => void;

  /**
   * 标记编辑器内容已保存（重置未保存标记）
   */
  markAsSaved: () => void;

  /**
   * 切换活动 Tab
   *
   * @param tab - 目标 Tab
   */
  setActiveTab: (tab: ComposeTab) => void;

  /**
   * 切换日志面板展开/折叠状态
   */
  toggleLogPanel: () => void;

  /**
   * 设置日志面板展开/折叠状态
   *
   * @param expanded - 是否展开
   */
  setLogPanelExpanded: (expanded: boolean) => void;

  /**
   * 切换日志自动滚动开关
   */
  toggleLogAutoScroll: () => void;

  /**
   * 设置日志自动滚动开关
   *
   * @param autoScroll - 是否自动滚动
   */
  setLogAutoScroll: (autoScroll: boolean) => void;

  /**
   * 设置搜索关键词
   *
   * @param keyword - 搜索关键词
   */
  setSearchKeyword: (keyword: string) => void;

  /**
   * 设置模板分类筛选
   *
   * @param category - 分类名称，传 null 显示所有分类
   */
  setTemplateCategoryFilter: (category: string | null) => void;

  /**
   * 重置所有状态到初始值
   */
  reset: () => void;
}

/**
 * Compose Store 完整类型
 */
type ComposeStore = ComposeState & ComposeActions;

// ============================================
// 初始状态
// ============================================

/** 初始状态常量，用于 reset 操作 */
const initialState: ComposeState = {
  selectedProjectId: null,
  editorContent: "",
  hasUnsavedChanges: false,
  activeTab: "editor",
  isLogPanelExpanded: false,
  isLogAutoScroll: true,
  searchKeyword: "",
  templateCategoryFilter: null,
};

// ============================================
// Store 创建
// ============================================

/**
 * Compose 页面状态 Store
 *
 * 管理 Docker Compose 管理页面的所有 UI 状态。
 * 不使用 persist 中间件，因为页面状态不需要跨会话持久化。
 *
 * @example
 * ```tsx
 * // 在组件中使用
 * const selectedProjectId = useComposeStore((s) => s.selectedProjectId);
 * const selectProject = useComposeStore((s) => s.selectProject);
 *
 * // 选中项目
 * selectProject('project-123', 'version: "3"\nservices:\n  web:\n    image: nginx');
 *
 * // 更新编辑器内容
 * const setEditorContent = useComposeStore((s) => s.setEditorContent);
 * setEditorContent('version: "3"\nservices:\n  web:\n    image: nginx:latest');
 * ```
 */
export const useComposeStore = create<ComposeStore>()((set) => ({
  ...initialState,

  selectProject: (projectId, composeContent) => {
    set({
      selectedProjectId: projectId,
      editorContent: composeContent ?? "",
      hasUnsavedChanges: false,
      activeTab: "editor",
    });
  },

  setEditorContent: (content) => {
    set({
      editorContent: content,
      hasUnsavedChanges: true,
    });
  },

  markAsSaved: () => {
    set({ hasUnsavedChanges: false });
  },

  setActiveTab: (tab) => {
    set({ activeTab: tab });
  },

  toggleLogPanel: () => {
    set((state) => ({ isLogPanelExpanded: !state.isLogPanelExpanded }));
  },

  setLogPanelExpanded: (expanded) => {
    set({ isLogPanelExpanded: expanded });
  },

  toggleLogAutoScroll: () => {
    set((state) => ({ isLogAutoScroll: !state.isLogAutoScroll }));
  },

  setLogAutoScroll: (autoScroll) => {
    set({ isLogAutoScroll: autoScroll });
  },

  setSearchKeyword: (keyword) => {
    set({ searchKeyword: keyword });
  },

  setTemplateCategoryFilter: (category) => {
    set({ templateCategoryFilter: category });
  },

  reset: () => {
    set(initialState);
  },
}));

// ============================================
// 选择器（Selectors）
// ============================================

/**
 * 选择器：获取当前选中的项目 ID
 */
export const selectSelectedProjectId = (state: ComposeStore) =>
  state.selectedProjectId;

/**
 * 选择器：获取编辑器内容
 */
export const selectEditorContent = (state: ComposeStore) =>
  state.editorContent;

/**
 * 选择器：获取是否有未保存的修改
 */
export const selectHasUnsavedChanges = (state: ComposeStore) =>
  state.hasUnsavedChanges;

/**
 * 选择器：获取当前活动的 Tab
 */
export const selectActiveTab = (state: ComposeStore) => state.activeTab;

/**
 * 选择器：获取日志面板状态
 */
export const selectLogPanelState = (state: ComposeStore) => ({
  isExpanded: state.isLogPanelExpanded,
  isAutoScroll: state.isLogAutoScroll,
});

/**
 * 选择器：获取搜索关键词
 */
export const selectSearchKeyword = (state: ComposeStore) =>
  state.searchKeyword;

/**
 * 选择器：获取模板分类筛选
 */
export const selectTemplateCategoryFilter = (state: ComposeStore) =>
  state.templateCategoryFilter;
