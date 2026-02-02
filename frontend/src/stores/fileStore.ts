/**
 * 文件状态管理
 * 使用 Zustand 管理文件浏览状态
 */

import { create } from "zustand";
import type {
  FileItem,
  Breadcrumb,
  ViewMode,
  SortOption,
} from "@/types/file";

/**
 * 文件状态接口
 */
interface FileState {
  /** 当前文件夹 ID */
  currentFolderId: string | null;
  /** 当前文件列表 */
  files: FileItem[];
  /** 面包屑导航 */
  breadcrumbs: Breadcrumb[];
  /** 选中的文件 ID 列表 */
  selectedIds: Set<string>;
  /** 视图模式 */
  viewMode: ViewMode;
  /** 排序选项 */
  sortOption: SortOption;
  /** 搜索关键词 */
  searchQuery: string;
  /** 是否正在加载 */
  isLoading: boolean;
  /** 剪贴板（复制/剪切的文件） */
  clipboard: {
    items: FileItem[];
    operation: "copy" | "cut" | null;
  };
  /** 当前预览的文件 */
  previewFile: FileItem | null;
  /** 是否显示预览 */
  isPreviewOpen: boolean;
}

/**
 * 文件操作接口
 */
interface FileActions {
  /**
   * 设置当前文件夹
   * @param folderId - 文件夹 ID
   */
  setCurrentFolder: (folderId: string | null) => void;

  /**
   * 设置文件列表
   * @param files - 文件列表
   */
  setFiles: (files: FileItem[]) => void;

  /**
   * 设置面包屑导航
   * @param breadcrumbs - 面包屑列表
   */
  setBreadcrumbs: (breadcrumbs: Breadcrumb[]) => void;

  /**
   * 选中文件
   * @param id - 文件 ID
   * @param isMultiSelect - 是否多选模式
   */
  selectFile: (id: string, isMultiSelect?: boolean) => void;

  /**
   * 取消选中文件
   * @param id - 文件 ID
   */
  deselectFile: (id: string) => void;

  /**
   * 全选/取消全选
   */
  toggleSelectAll: () => void;

  /**
   * 清除所有选中
   */
  clearSelection: () => void;

  /**
   * 设置视图模式
   * @param mode - 视图模式
   */
  setViewMode: (mode: ViewMode) => void;

  /**
   * 设置排序选项
   * @param option - 排序选项
   */
  setSortOption: (option: SortOption) => void;

  /**
   * 设置搜索关键词
   * @param query - 搜索关键词
   */
  setSearchQuery: (query: string) => void;

  /**
   * 设置加载状态
   * @param isLoading - 是否正在加载
   */
  setLoading: (isLoading: boolean) => void;

  /**
   * 复制文件到剪贴板
   * @param items - 要复制的文件
   */
  copyToClipboard: (items: FileItem[]) => void;

  /**
   * 剪切文件到剪贴板
   * @param items - 要剪切的文件
   */
  cutToClipboard: (items: FileItem[]) => void;

  /**
   * 清空剪贴板
   */
  clearClipboard: () => void;

  /**
   * 打开文件预览
   * @param file - 要预览的文件
   */
  openPreview: (file: FileItem) => void;

  /**
   * 关闭文件预览
   */
  closePreview: () => void;

  /**
   * 添加文件到列表
   * @param file - 新文件
   */
  addFile: (file: FileItem) => void;

  /**
   * 更新文件
   * @param id - 文件 ID
   * @param updates - 更新内容
   */
  updateFile: (id: string, updates: Partial<FileItem>) => void;

  /**
   * 删除文件
   * @param id - 文件 ID
   */
  removeFile: (id: string) => void;

  /**
   * 批量删除文件
   * @param ids - 文件 ID 列表
   */
  removeFiles: (ids: string[]) => void;

  /**
   * 获取选中的文件
   */
  getSelectedFiles: () => FileItem[];

  /**
   * 重置状态
   */
  reset: () => void;
}

/**
 * 文件 Store 类型
 */
type FileStore = FileState & FileActions;

/**
 * 初始状态
 */
const initialState: FileState = {
  currentFolderId: null,
  files: [],
  breadcrumbs: [],
  selectedIds: new Set(),
  viewMode: "list",
  sortOption: { field: "name", order: "asc" },
  searchQuery: "",
  isLoading: false,
  clipboard: { items: [], operation: null },
  previewFile: null,
  isPreviewOpen: false,
};

/**
 * 文件状态 Store
 */
export const useFileStore = create<FileStore>()((set, get) => ({
  ...initialState,

  setCurrentFolder: (folderId) => {
    set({
      currentFolderId: folderId,
      selectedIds: new Set(),
      searchQuery: "",
    });
  },

  setFiles: (files) => {
    set({ files });
  },

  setBreadcrumbs: (breadcrumbs) => {
    set({ breadcrumbs });
  },

  selectFile: (id, isMultiSelect = false) => {
    const { selectedIds } = get();
    const newSelectedIds = new Set(selectedIds);

    if (isMultiSelect) {
      // 多选模式：切换选中状态
      if (newSelectedIds.has(id)) {
        newSelectedIds.delete(id);
      } else {
        newSelectedIds.add(id);
      }
    } else {
      // 单选模式：清除其他选中，只选中当前
      newSelectedIds.clear();
      newSelectedIds.add(id);
    }

    set({ selectedIds: newSelectedIds });
  },

  deselectFile: (id) => {
    const { selectedIds } = get();
    const newSelectedIds = new Set(selectedIds);
    newSelectedIds.delete(id);
    set({ selectedIds: newSelectedIds });
  },

  toggleSelectAll: () => {
    const { files, selectedIds } = get();
    if (selectedIds.size === files.length) {
      // 如果全部选中，则取消全选
      set({ selectedIds: new Set() });
    } else {
      // 否则全选
      set({ selectedIds: new Set(files.map((f) => f.id)) });
    }
  },

  clearSelection: () => {
    set({ selectedIds: new Set() });
  },

  setViewMode: (viewMode) => {
    set({ viewMode });
    // 持久化视图模式偏好
    if (typeof window !== "undefined") {
      localStorage.setItem("nexus-view-mode", viewMode);
    }
  },

  setSortOption: (sortOption) => {
    set({ sortOption });
  },

  setSearchQuery: (searchQuery) => {
    set({ searchQuery });
  },

  setLoading: (isLoading) => {
    set({ isLoading });
  },

  copyToClipboard: (items) => {
    set({
      clipboard: { items, operation: "copy" },
    });
  },

  cutToClipboard: (items) => {
    set({
      clipboard: { items, operation: "cut" },
    });
  },

  clearClipboard: () => {
    set({
      clipboard: { items: [], operation: null },
    });
  },

  openPreview: (file) => {
    set({
      previewFile: file,
      isPreviewOpen: true,
    });
  },

  closePreview: () => {
    set({
      previewFile: null,
      isPreviewOpen: false,
    });
  },

  addFile: (file) => {
    const { files } = get();
    set({ files: [...files, file] });
  },

  updateFile: (id, updates) => {
    const { files } = get();
    set({
      files: files.map((f) => (f.id === id ? { ...f, ...updates } : f)),
    });
  },

  removeFile: (id) => {
    const { files, selectedIds } = get();
    const newSelectedIds = new Set(selectedIds);
    newSelectedIds.delete(id);
    set({
      files: files.filter((f) => f.id !== id),
      selectedIds: newSelectedIds,
    });
  },

  removeFiles: (ids) => {
    const { files, selectedIds } = get();
    const idsSet = new Set(ids);
    const newSelectedIds = new Set(selectedIds);
    ids.forEach((id) => newSelectedIds.delete(id));
    set({
      files: files.filter((f) => !idsSet.has(f.id)),
      selectedIds: newSelectedIds,
    });
  },

  getSelectedFiles: () => {
    const { files, selectedIds } = get();
    return files.filter((f) => selectedIds.has(f.id));
  },

  reset: () => {
    set(initialState);
  },
}));

/**
 * 选择器：获取当前文件夹 ID
 */
export const selectCurrentFolderId = (state: FileStore) => state.currentFolderId;

/**
 * 选择器：获取文件列表
 */
export const selectFiles = (state: FileStore) => state.files;

/**
 * 选择器：获取选中的文件数量
 */
export const selectSelectedCount = (state: FileStore) => state.selectedIds.size;

/**
 * 选择器：检查文件是否被选中
 */
export const selectIsFileSelected = (state: FileStore, id: string) =>
  state.selectedIds.has(id);

/**
 * 选择器：获取剪贴板状态
 */
export const selectClipboard = (state: FileStore) => state.clipboard;

/**
 * 选择器：检查是否有剪贴板内容
 */
export const selectHasClipboard = (state: FileStore) =>
  state.clipboard.items.length > 0;
