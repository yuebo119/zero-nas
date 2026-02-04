/**
 * FileTreePreview 组件单元测试
 * 
 * 测试文件树预览组件的核心功能：
 * - 文件树结构渲染
 * - 文件/文件夹选择
 * - 展开/折叠功能
 * - 全选/取消全选
 * - 选中文件大小计算
 * 
 * Feature: backup-restore-enhancement
 * 需求: 6.1, 6.2, 6.3
 * **Validates: Requirements 6.1, 6.2, 6.3**
 */

import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import '@testing-library/jest-dom';
import { FileTreePreview } from '@/components/backup/FileTreePreview';
import type { BackupFileTree } from '@/types/backup';

// ============================================================================
// Mock 配置
// ============================================================================

// Mock framer-motion 以避免动画相关问题
jest.mock('framer-motion', () => ({
  motion: {
    div: ({ children, ...props }: React.PropsWithChildren<Record<string, unknown>>) => (
      <div {...props}>{children}</div>
    ),
  },
  AnimatePresence: ({ children }: React.PropsWithChildren) => <>{children}</>,
}));

// Mock ResizeObserver
global.ResizeObserver = class ResizeObserver {
  observe() {}
  unobserve() {}
  disconnect() {}
};

// ============================================================================
// 测试数据
// ============================================================================

// 测试数据：简单文件树
const simpleFileTree: BackupFileTree = {
  name: 'backup-root',
  path: '/backup',
  type: 'directory',
  size: 2048,
  children: [
    {
      name: 'file1.txt',
      path: '/backup/file1.txt',
      type: 'file',
      size: 1024,
    },
    {
      name: 'file2.txt',
      path: '/backup/file2.txt',
      type: 'file',
      size: 1024,
    },
  ],
};

// 测试数据：嵌套文件树
const nestedFileTree: BackupFileTree = {
  name: 'root',
  path: '/root',
  type: 'directory',
  size: 5120,
  children: [
    {
      name: 'documents',
      path: '/root/documents',
      type: 'directory',
      size: 3072,
      children: [
        {
          name: 'report.pdf',
          path: '/root/documents/report.pdf',
          type: 'file',
          size: 2048,
        },
        {
          name: 'notes.txt',
          path: '/root/documents/notes.txt',
          type: 'file',
          size: 1024,
        },
      ],
    },
    {
      name: 'images',
      path: '/root/images',
      type: 'directory',
      size: 2048,
      children: [
        {
          name: 'photo.jpg',
          path: '/root/images/photo.jpg',
          type: 'file',
          size: 2048,
        },
      ],
    },
  ],
};

// 测试数据：空目录
const emptyFileTree: BackupFileTree = {
  name: 'empty',
  path: '/empty',
  type: 'directory',
  size: 0,
  children: [],
};

// ============================================================================
// 基本渲染测试
// ============================================================================

describe('FileTreePreview 基本渲染', () => {
  test('应正确渲染文件树结构', () => {
    render(
      <FileTreePreview
        fileTree={simpleFileTree}
        selectedPaths={[]}
        onSelectionChange={jest.fn()}
      />
    );

    // 验证根目录名称
    expect(screen.getByText('backup-root')).toBeInTheDocument();
    // 验证文件名称
    expect(screen.getByText('file1.txt')).toBeInTheDocument();
    expect(screen.getByText('file2.txt')).toBeInTheDocument();
  });

  test('应显示文件大小', () => {
    render(
      <FileTreePreview
        fileTree={simpleFileTree}
        selectedPaths={[]}
        onSelectionChange={jest.fn()}
      />
    );

    // 验证大小显示（1 KB）
    const sizeElements = screen.getAllByText('1 KB');
    expect(sizeElements.length).toBeGreaterThan(0);
  });

  test('应显示加载状态', () => {
    render(
      <FileTreePreview
        fileTree={simpleFileTree}
        selectedPaths={[]}
        onSelectionChange={jest.fn()}
        isLoading={true}
      />
    );

    expect(screen.getByText('加载文件树...')).toBeInTheDocument();
  });

  test('应显示空状态', () => {
    render(
      <FileTreePreview
        fileTree={emptyFileTree}
        selectedPaths={[]}
        onSelectionChange={jest.fn()}
      />
    );

    expect(screen.getByText('暂无文件')).toBeInTheDocument();
  });

  test('应显示工具栏按钮', () => {
    render(
      <FileTreePreview
        fileTree={simpleFileTree}
        selectedPaths={[]}
        onSelectionChange={jest.fn()}
      />
    );

    expect(screen.getByText('全选')).toBeInTheDocument();
    expect(screen.getByText('展开全部')).toBeInTheDocument();
    expect(screen.getByText('折叠全部')).toBeInTheDocument();
  });
});

// ============================================================================
// 选择功能测试
// ============================================================================

describe('FileTreePreview 选择功能', () => {
  test('应在点击文件时触发选择回调', async () => {
    const user = userEvent.setup();
    const mockOnSelectionChange = jest.fn();
    
    render(
      <FileTreePreview
        fileTree={simpleFileTree}
        selectedPaths={[]}
        onSelectionChange={mockOnSelectionChange}
      />
    );

    // 点击文件名
    await user.click(screen.getByText('file1.txt'));

    expect(mockOnSelectionChange).toHaveBeenCalledWith(['/backup/file1.txt']);
  });

  test('应在点击已选中文件时取消选择', async () => {
    const user = userEvent.setup();
    const mockOnSelectionChange = jest.fn();
    
    render(
      <FileTreePreview
        fileTree={simpleFileTree}
        selectedPaths={['/backup/file1.txt']}
        onSelectionChange={mockOnSelectionChange}
      />
    );

    // 点击已选中的文件
    await user.click(screen.getByText('file1.txt'));

    expect(mockOnSelectionChange).toHaveBeenCalledWith([]);
  });

  test('应在点击目录时选择所有子文件', async () => {
    const user = userEvent.setup();
    const mockOnSelectionChange = jest.fn();
    
    render(
      <FileTreePreview
        fileTree={nestedFileTree}
        selectedPaths={[]}
        onSelectionChange={mockOnSelectionChange}
      />
    );

    // 点击 documents 目录
    await user.click(screen.getByText('documents'));

    expect(mockOnSelectionChange).toHaveBeenCalledWith(
      expect.arrayContaining([
        '/root/documents/report.pdf',
        '/root/documents/notes.txt',
      ])
    );
  });

  test('应在全选按钮点击时选择所有文件', async () => {
    const user = userEvent.setup();
    const mockOnSelectionChange = jest.fn();
    
    render(
      <FileTreePreview
        fileTree={simpleFileTree}
        selectedPaths={[]}
        onSelectionChange={mockOnSelectionChange}
      />
    );

    await user.click(screen.getByText('全选'));

    expect(mockOnSelectionChange).toHaveBeenCalledWith([
      '/backup/file1.txt',
      '/backup/file2.txt',
    ]);
  });

  test('应在取消全选按钮点击时清空选择', async () => {
    const user = userEvent.setup();
    const mockOnSelectionChange = jest.fn();
    
    render(
      <FileTreePreview
        fileTree={simpleFileTree}
        selectedPaths={['/backup/file1.txt', '/backup/file2.txt']}
        onSelectionChange={mockOnSelectionChange}
      />
    );

    await user.click(screen.getByText('取消全选'));

    expect(mockOnSelectionChange).toHaveBeenCalledWith([]);
  });
});

// ============================================================================
// 展开/折叠功能测试
// ============================================================================

describe('FileTreePreview 展开/折叠功能', () => {
  test('应默认展开根目录', () => {
    render(
      <FileTreePreview
        fileTree={simpleFileTree}
        selectedPaths={[]}
        onSelectionChange={jest.fn()}
      />
    );

    // 子文件应该可见
    expect(screen.getByText('file1.txt')).toBeInTheDocument();
    expect(screen.getByText('file2.txt')).toBeInTheDocument();
  });

  test('应在点击展开全部时展开所有目录', async () => {
    const user = userEvent.setup();
    
    render(
      <FileTreePreview
        fileTree={nestedFileTree}
        selectedPaths={[]}
        onSelectionChange={jest.fn()}
      />
    );

    await user.click(screen.getByText('展开全部'));

    // 所有嵌套文件应该可见
    expect(screen.getByText('report.pdf')).toBeInTheDocument();
    expect(screen.getByText('notes.txt')).toBeInTheDocument();
    expect(screen.getByText('photo.jpg')).toBeInTheDocument();
  });
});

// ============================================================================
// 统计显示测试
// ============================================================================

describe('FileTreePreview 统计显示', () => {
  test('应显示选中文件数量', () => {
    render(
      <FileTreePreview
        fileTree={simpleFileTree}
        selectedPaths={['/backup/file1.txt']}
        onSelectionChange={jest.fn()}
      />
    );

    expect(screen.getByText(/已选择：1 \/ 2 个文件/)).toBeInTheDocument();
  });

  test('应显示选中文件总大小', () => {
    render(
      <FileTreePreview
        fileTree={simpleFileTree}
        selectedPaths={['/backup/file1.txt', '/backup/file2.txt']}
        onSelectionChange={jest.fn()}
      />
    );

    // 两个文件各 1024 字节 = 2 KB
    expect(screen.getByText(/总大小：2 KB/)).toBeInTheDocument();
  });

  test('应在没有选中文件时显示 0 B', () => {
    render(
      <FileTreePreview
        fileTree={simpleFileTree}
        selectedPaths={[]}
        onSelectionChange={jest.fn()}
      />
    );

    expect(screen.getByText(/总大小：0 B/)).toBeInTheDocument();
  });
});

// ============================================================================
// 嵌套文件树测试
// ============================================================================

describe('FileTreePreview 嵌套文件树', () => {
  test('应正确处理多层嵌套结构', async () => {
    const user = userEvent.setup();
    
    render(
      <FileTreePreview
        fileTree={nestedFileTree}
        selectedPaths={[]}
        onSelectionChange={jest.fn()}
      />
    );

    // 展开全部
    await user.click(screen.getByText('展开全部'));

    // 验证所有层级都显示
    expect(screen.getByText('root')).toBeInTheDocument();
    expect(screen.getByText('documents')).toBeInTheDocument();
    expect(screen.getByText('images')).toBeInTheDocument();
    expect(screen.getByText('report.pdf')).toBeInTheDocument();
    expect(screen.getByText('notes.txt')).toBeInTheDocument();
    expect(screen.getByText('photo.jpg')).toBeInTheDocument();
  });

  test('应在选择父目录时选择所有嵌套子文件', async () => {
    const user = userEvent.setup();
    const mockOnSelectionChange = jest.fn();
    
    render(
      <FileTreePreview
        fileTree={nestedFileTree}
        selectedPaths={[]}
        onSelectionChange={mockOnSelectionChange}
      />
    );

    // 点击根目录
    await user.click(screen.getByText('root'));

    // 应该选择所有文件
    expect(mockOnSelectionChange).toHaveBeenCalledWith(
      expect.arrayContaining([
        '/root/documents/report.pdf',
        '/root/documents/notes.txt',
        '/root/images/photo.jpg',
      ])
    );
  });
});

// ============================================================================
// 自定义类名测试
// ============================================================================

describe('FileTreePreview 自定义类名', () => {
  test('应应用自定义类名', () => {
    const { container } = render(
      <FileTreePreview
        fileTree={simpleFileTree}
        selectedPaths={[]}
        onSelectionChange={jest.fn()}
        className="custom-class"
      />
    );

    expect(container.firstChild).toHaveClass('custom-class');
  });
});
