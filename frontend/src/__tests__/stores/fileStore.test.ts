/**
 * fileStore 单元测试
 * 测试文件管理状态的核心逻辑
 * 
 * **Validates: Requirements 2.1, 2.9**
 */
import { act } from '@testing-library/react';
import { useFileStore } from '@/stores/fileStore';
import type { FileItem } from '@/types/file';

describe('fileStore', () => {
  // 测试文件数据
  const mockFiles: FileItem[] = [
    {
      id: 'file-1',
      name: 'document.pdf',
      type: 'file',
      size: 1024 * 1024,
      mimeType: 'application/pdf',
      path: '/document.pdf',
      parentId: undefined,
      isShared: false,
      createdAt: '2024-01-01T00:00:00Z',
      updatedAt: '2024-01-01T00:00:00Z',
    },
    {
      id: 'file-2',
      name: 'image.jpg',
      type: 'file',
      size: 2048 * 1024,
      mimeType: 'image/jpeg',
      path: '/image.jpg',
      parentId: undefined,
      isShared: false,
      createdAt: '2024-01-02T00:00:00Z',
      updatedAt: '2024-01-02T00:00:00Z',
    },
    {
      id: 'folder-1',
      name: 'Documents',
      type: 'folder',
      size: 0,
      mimeType: undefined,
      path: '/Documents',
      parentId: undefined,
      isShared: false,
      createdAt: '2024-01-03T00:00:00Z',
      updatedAt: '2024-01-03T00:00:00Z',
    },
  ];

  // 每个测试前重置 store
  beforeEach(() => {
    act(() => {
      useFileStore.getState().reset();
    });
  });

  describe('初始状态', () => {
    /**
     * 测试：初始状态应为默认值
     */
    it('初始状态应为默认值', () => {
      const state = useFileStore.getState();
      
      expect(state.viewMode).toBe('list');
      expect(state.sortOption.field).toBe('name');
      expect(state.sortOption.order).toBe('asc');
      expect(state.searchQuery).toBe('');
      expect(state.selectedIds.size).toBe(0);
      expect(state.clipboard.items).toHaveLength(0);
      expect(state.clipboard.operation).toBeNull();
    });
  });

  describe('视图模式切换', () => {
    /**
     * 测试：切换到网格视图
     * Validates: Requirements 2.9
     */
    it('应能切换到网格视图', () => {
      act(() => {
        useFileStore.getState().setViewMode('grid');
      });

      expect(useFileStore.getState().viewMode).toBe('grid');
    });

    /**
     * 测试：切换到列表视图
     * Validates: Requirements 2.9
     */
    it('应能切换到列表视图', () => {
      act(() => {
        useFileStore.getState().setViewMode('grid');
      });

      act(() => {
        useFileStore.getState().setViewMode('list');
      });

      expect(useFileStore.getState().viewMode).toBe('list');
    });
  });

  describe('排序选项', () => {
    /**
     * 测试：设置排序字段
     */
    it('应能设置排序字段', () => {
      act(() => {
        useFileStore.getState().setSortOption({ field: 'size', order: 'desc' });
      });

      const state = useFileStore.getState();
      expect(state.sortOption.field).toBe('size');
      expect(state.sortOption.order).toBe('desc');
    });

    /**
     * 测试：按日期排序
     */
    it('应能按日期排序', () => {
      act(() => {
        useFileStore.getState().setSortOption({ field: 'updatedAt', order: 'desc' });
      });

      const state = useFileStore.getState();
      expect(state.sortOption.field).toBe('updatedAt');
    });
  });

  describe('搜索功能', () => {
    /**
     * 测试：设置搜索关键词
     */
    it('应能设置搜索关键词', () => {
      act(() => {
        useFileStore.getState().setSearchQuery('document');
      });

      expect(useFileStore.getState().searchQuery).toBe('document');
    });

    /**
     * 测试：清空搜索关键词
     */
    it('应能清空搜索关键词', () => {
      act(() => {
        useFileStore.getState().setSearchQuery('document');
      });

      act(() => {
        useFileStore.getState().setSearchQuery('');
      });

      expect(useFileStore.getState().searchQuery).toBe('');
    });
  });

  describe('文件选择', () => {
    /**
     * 测试：选择单个文件
     * Validates: Requirements 2.1
     */
    it('应能选择单个文件', () => {
      act(() => {
        useFileStore.getState().setFiles(mockFiles);
      });

      act(() => {
        useFileStore.getState().selectFile('file-1', false);
      });

      const state = useFileStore.getState();
      expect(state.selectedIds.has('file-1')).toBe(true);
      expect(state.selectedIds.size).toBe(1);
    });

    /**
     * 测试：多选文件
     * Validates: Requirements 2.1
     */
    it('应能多选文件', () => {
      act(() => {
        useFileStore.getState().setFiles(mockFiles);
      });

      act(() => {
        useFileStore.getState().selectFile('file-1', false);
      });

      act(() => {
        useFileStore.getState().selectFile('file-2', true);
      });

      const state = useFileStore.getState();
      expect(state.selectedIds.has('file-1')).toBe(true);
      expect(state.selectedIds.has('file-2')).toBe(true);
      expect(state.selectedIds.size).toBe(2);
    });

    /**
     * 测试：取消选择
     */
    it('应能取消选择', () => {
      act(() => {
        useFileStore.getState().setFiles(mockFiles);
      });

      act(() => {
        useFileStore.getState().selectFile('file-1', false);
      });

      // 使用 deselectFile 取消选择
      act(() => {
        useFileStore.getState().deselectFile('file-1');
      });

      const state = useFileStore.getState();
      expect(state.selectedIds.has('file-1')).toBe(false);
    });

    /**
     * 测试：清除所有选择
     */
    it('应能清除所有选择', () => {
      act(() => {
        useFileStore.getState().setFiles(mockFiles);
      });

      act(() => {
        useFileStore.getState().selectFile('file-1', false);
        useFileStore.getState().selectFile('file-2', true);
      });

      act(() => {
        useFileStore.getState().clearSelection();
      });

      expect(useFileStore.getState().selectedIds.size).toBe(0);
    });

    /**
     * 测试：全选
     */
    it('应能全选所有文件', () => {
      act(() => {
        useFileStore.getState().setFiles(mockFiles);
      });

      act(() => {
        useFileStore.getState().toggleSelectAll();
      });

      const state = useFileStore.getState();
      expect(state.selectedIds.size).toBe(mockFiles.length);
    });
  });

  describe('剪贴板操作', () => {
    /**
     * 测试：复制到剪贴板
     */
    it('应能复制文件到剪贴板', () => {
      act(() => {
        useFileStore.getState().setFiles(mockFiles);
      });

      act(() => {
        useFileStore.getState().copyToClipboard([mockFiles[0], mockFiles[1]]);
      });

      const state = useFileStore.getState();
      expect(state.clipboard.items).toHaveLength(2);
      expect(state.clipboard.operation).toBe('copy');
    });

    /**
     * 测试：剪切到剪贴板
     */
    it('应能剪切文件到剪贴板', () => {
      act(() => {
        useFileStore.getState().setFiles(mockFiles);
      });

      act(() => {
        useFileStore.getState().cutToClipboard([mockFiles[0]]);
      });

      const state = useFileStore.getState();
      expect(state.clipboard.items).toHaveLength(1);
      expect(state.clipboard.operation).toBe('cut');
    });

    /**
     * 测试：清空剪贴板
     */
    it('应能清空剪贴板', () => {
      act(() => {
        useFileStore.getState().setFiles(mockFiles);
      });

      act(() => {
        useFileStore.getState().copyToClipboard([mockFiles[0]]);
      });

      act(() => {
        useFileStore.getState().clearClipboard();
      });

      const state = useFileStore.getState();
      expect(state.clipboard.items).toHaveLength(0);
      expect(state.clipboard.operation).toBeNull();
    });
  });

  describe('获取选中文件', () => {
    /**
     * 测试：获取选中的文件列表
     */
    it('应能获取选中的文件列表', () => {
      act(() => {
        useFileStore.getState().setFiles(mockFiles);
      });

      act(() => {
        useFileStore.getState().selectFile('file-1', false);
        useFileStore.getState().selectFile('folder-1', true);
      });

      const selectedFiles = useFileStore.getState().getSelectedFiles();
      
      expect(selectedFiles).toHaveLength(2);
      expect(selectedFiles.map(f => f.id)).toContain('file-1');
      expect(selectedFiles.map(f => f.id)).toContain('folder-1');
    });
  });

  describe('重置状态', () => {
    /**
     * 测试：重置应恢复初始状态
     */
    it('重置应恢复初始状态', () => {
      act(() => {
        useFileStore.getState().setFiles(mockFiles);
        useFileStore.getState().setViewMode('grid');
        useFileStore.getState().setSearchQuery('test');
        useFileStore.getState().selectFile('file-1', false);
        useFileStore.getState().copyToClipboard([mockFiles[0]]);
      });

      act(() => {
        useFileStore.getState().reset();
      });

      const state = useFileStore.getState();
      
      expect(state.viewMode).toBe('list');
      expect(state.searchQuery).toBe('');
      expect(state.selectedIds.size).toBe(0);
      expect(state.clipboard.items).toHaveLength(0);
    });
  });
});
