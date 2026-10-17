/**
 * EnhancedRestoreDialog 组件单元测试
 * 
 * 测试增强版恢复对话框组件的核心功能：
 * - 步骤导航
 * - 文件选择
 * - 冲突解决选项
 * - 恢复进度显示
 * 
 * Feature: backup-restore-enhancement
 * 需求: 6.4, 6.5, 6.6
 * **Validates: Requirements 6.4, 6.5, 6.6**
 */

import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import '@testing-library/jest-dom';
import { EnhancedRestoreDialog } from '@/components/backup/EnhancedRestoreDialog';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { TooltipProvider } from '@/components/ui/tooltip';
import type { BackupFileTree } from '@/types/backup';

// ============================================================================
// Mock 配置
// ============================================================================

// Mock framer-motion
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

// Mock 文件树数据
const mockFileTree: BackupFileTree = {
  name: 'backup-root',
  path: '/backup',
  type: 'directory',
  size: 3072,
  children: [
    {
      name: 'documents',
      path: '/backup/documents',
      type: 'directory',
      size: 2048,
      children: [
        {
          name: 'report.pdf',
          path: '/backup/documents/report.pdf',
          type: 'file',
          size: 1024,
        },
        {
          name: 'notes.txt',
          path: '/backup/documents/notes.txt',
          type: 'file',
          size: 1024,
        },
      ],
    },
    {
      name: 'image.jpg',
      path: '/backup/image.jpg',
      type: 'file',
      size: 1024,
    },
  ],
};

// Mock useVersionFiles hook
const mockUseVersionFiles = jest.fn();
jest.mock('@/hooks/useBackup', () => ({
  useVersionFiles: () => mockUseVersionFiles(),
  useRestoreBackup: () => ({
    mutateAsync: jest.fn().mockResolvedValue({ taskId: 'task-123' }),
    isPending: false,
  }),
  useRestoreProgress: (taskId: string, enabled: boolean) => ({
    data: enabled ? {
      status: 'Running',
      totalFiles: 3,
      processedFiles: 1,
      totalSize: 3072,
      processedSize: 1024,
      progress: 33.3,
      currentFile: '/backup/documents/report.pdf',
      errorMessage: null,
    } : null,
  }),
  useCancelRestore: () => ({
    mutate: jest.fn(),
  }),
}));

// ============================================================================
// 测试辅助函数
// ============================================================================

function createQueryClient() {
  return new QueryClient({
    defaultOptions: {
      queries: {
        retry: false,
      },
    },
  });
}

function renderWithProviders(ui: React.ReactElement) {
  const queryClient = createQueryClient();
  return render(
    <QueryClientProvider client={queryClient}>
      <TooltipProvider>
        {ui}
      </TooltipProvider>
    </QueryClientProvider>
  );
}

// ============================================================================
// 基本渲染测试
// ============================================================================

describe('EnhancedRestoreDialog 基本渲染', () => {
  beforeEach(() => {
    mockUseVersionFiles.mockReturnValue({
      data: mockFileTree,
      isLoading: false,
    });
  });

  test('应正确渲染对话框标题', () => {
    renderWithProviders(
      <EnhancedRestoreDialog
        open={true}
        onOpenChange={jest.fn()}
        backupId="backup-1"
      />
    );

    expect(screen.getByText('恢复备份')).toBeInTheDocument();
    expect(screen.getByText('选择要恢复的文件并配置恢复选项')).toBeInTheDocument();
  });

  test('应显示步骤指示器', () => {
    renderWithProviders(
      <EnhancedRestoreDialog
        open={true}
        onOpenChange={jest.fn()}
        backupId="backup-1"
      />
    );

    expect(screen.getByText('选择文件')).toBeInTheDocument();
    expect(screen.getByText('配置选项')).toBeInTheDocument();
    expect(screen.getByText('恢复进度')).toBeInTheDocument();
  });

  test('应显示加载状态', () => {
    mockUseVersionFiles.mockReturnValue({
      data: null,
      isLoading: true,
    });

    renderWithProviders(
      <EnhancedRestoreDialog
        open={true}
        onOpenChange={jest.fn()}
        backupId="backup-1"
      />
    );

    expect(screen.getByText('加载文件列表...')).toBeInTheDocument();
  });

  test('关闭时不应渲染内容', () => {
    renderWithProviders(
      <EnhancedRestoreDialog
        open={false}
        onOpenChange={jest.fn()}
        backupId="backup-1"
      />
    );

    expect(screen.queryByText('恢复备份')).not.toBeInTheDocument();
  });
});

// ============================================================================
// 步骤导航测试
// ============================================================================

describe('EnhancedRestoreDialog 步骤导航', () => {
  beforeEach(() => {
    mockUseVersionFiles.mockReturnValue({
      data: mockFileTree,
      isLoading: false,
    });
  });

  test('应从第一步开始', () => {
    renderWithProviders(
      <EnhancedRestoreDialog
        open={true}
        onOpenChange={jest.fn()}
        backupId="backup-1"
      />
    );

    // 第一步应该显示文件树
    expect(screen.getByText('backup-root')).toBeInTheDocument();
    // 应该有下一步按钮
    expect(screen.getByText('下一步')).toBeInTheDocument();
  });

  test('点击下一步应进入配置选项步骤', async () => {
    const user = userEvent.setup();

    renderWithProviders(
      <EnhancedRestoreDialog
        open={true}
        onOpenChange={jest.fn()}
        backupId="backup-1"
      />
    );

    // 点击下一步
    await user.click(screen.getByText('下一步'));

    // 应该显示配置选项
    expect(screen.getByText('恢复摘要')).toBeInTheDocument();
    expect(screen.getByText('目标路径（可选）')).toBeInTheDocument();
    expect(screen.getByText('文件冲突处理')).toBeInTheDocument();
  });

  test('点击上一步应返回文件选择步骤', async () => {
    const user = userEvent.setup();

    renderWithProviders(
      <EnhancedRestoreDialog
        open={true}
        onOpenChange={jest.fn()}
        backupId="backup-1"
      />
    );

    // 进入第二步
    await user.click(screen.getByText('下一步'));
    
    // 点击上一步
    await user.click(screen.getByText('上一步'));

    // 应该返回文件选择
    expect(screen.getByText('backup-root')).toBeInTheDocument();
  });
});

// ============================================================================
// 冲突解决选项测试
// ============================================================================

describe('EnhancedRestoreDialog 冲突解决选项', () => {
  beforeEach(() => {
    mockUseVersionFiles.mockReturnValue({
      data: mockFileTree,
      isLoading: false,
    });
  });

  test('应显示三种冲突解决选项', async () => {
    const user = userEvent.setup();

    renderWithProviders(
      <EnhancedRestoreDialog
        open={true}
        onOpenChange={jest.fn()}
        backupId="backup-1"
      />
    );

    // 进入配置选项步骤
    await user.click(screen.getByText('下一步'));

    // 验证三种选项
    expect(screen.getByText('覆盖')).toBeInTheDocument();
    expect(screen.getByText('跳过')).toBeInTheDocument();
    expect(screen.getByText('重命名')).toBeInTheDocument();
  });

  test('应显示选项描述', async () => {
    const user = userEvent.setup();

    renderWithProviders(
      <EnhancedRestoreDialog
        open={true}
        onOpenChange={jest.fn()}
        backupId="backup-1"
      />
    );

    await user.click(screen.getByText('下一步'));

    expect(screen.getByText('用备份文件覆盖已存在的文件')).toBeInTheDocument();
    expect(screen.getByText('保留已存在的文件，跳过恢复')).toBeInTheDocument();
    expect(screen.getByText('为恢复的文件添加后缀以避免冲突')).toBeInTheDocument();
  });

  test('选择覆盖选项时应显示警告', async () => {
    const user = userEvent.setup();

    renderWithProviders(
      <EnhancedRestoreDialog
        open={true}
        onOpenChange={jest.fn()}
        backupId="backup-1"
      />
    );

    await user.click(screen.getByText('下一步'));

    // 默认选择覆盖，应该显示警告
    expect(screen.getByText(/此操作不可撤销/)).toBeInTheDocument();
  });

  test('点击选项应切换选择', async () => {
    const user = userEvent.setup();

    renderWithProviders(
      <EnhancedRestoreDialog
        open={true}
        onOpenChange={jest.fn()}
        backupId="backup-1"
      />
    );

    await user.click(screen.getByText('下一步'));

    // 点击跳过选项
    await user.click(screen.getByText('跳过'));

    // 警告应该消失（因为不是覆盖选项）
    expect(screen.queryByText(/此操作不可撤销/)).not.toBeInTheDocument();
  });
});

// ============================================================================
// 恢复摘要测试
// ============================================================================

describe('EnhancedRestoreDialog 恢复摘要', () => {
  beforeEach(() => {
    mockUseVersionFiles.mockReturnValue({
      data: mockFileTree,
      isLoading: false,
    });
  });

  test('应显示选中文件数量', async () => {
    const user = userEvent.setup();

    renderWithProviders(
      <EnhancedRestoreDialog
        open={true}
        onOpenChange={jest.fn()}
        backupId="backup-1"
      />
    );

    await user.click(screen.getByText('下一步'));

    // 默认全选，应该显示 3 个文件
    expect(screen.getByText(/选中文件：3 个/)).toBeInTheDocument();
  });

  test('应显示选中文件总大小', async () => {
    const user = userEvent.setup();

    renderWithProviders(
      <EnhancedRestoreDialog
        open={true}
        onOpenChange={jest.fn()}
        backupId="backup-1"
      />
    );

    await user.click(screen.getByText('下一步'));

    // 总大小应该是 3 KB
    expect(screen.getByText(/总大小：3 KB/)).toBeInTheDocument();
  });
});

// ============================================================================
// 目标路径测试
// ============================================================================

describe('EnhancedRestoreDialog 目标路径', () => {
  beforeEach(() => {
    mockUseVersionFiles.mockReturnValue({
      data: mockFileTree,
      isLoading: false,
    });
  });

  test('应显示目标路径输入框', async () => {
    const user = userEvent.setup();

    renderWithProviders(
      <EnhancedRestoreDialog
        open={true}
        onOpenChange={jest.fn()}
        backupId="backup-1"
      />
    );

    await user.click(screen.getByText('下一步'));

    const input = screen.getByPlaceholderText('留空则恢复到原位置');
    expect(input).toBeInTheDocument();
  });

  test('应能输入目标路径', async () => {
    const user = userEvent.setup();

    renderWithProviders(
      <EnhancedRestoreDialog
        open={true}
        onOpenChange={jest.fn()}
        backupId="backup-1"
      />
    );

    await user.click(screen.getByText('下一步'));

    const input = screen.getByPlaceholderText('留空则恢复到原位置');
    await user.type(input, '/home/user/restore');

    expect(input).toHaveValue('/home/user/restore');
  });
});

// ============================================================================
// 按钮状态测试
// ============================================================================

describe('EnhancedRestoreDialog 按钮状态', () => {
  beforeEach(() => {
    mockUseVersionFiles.mockReturnValue({
      data: mockFileTree,
      isLoading: false,
    });
  });

  test('第一步应显示取消和下一步按钮', () => {
    renderWithProviders(
      <EnhancedRestoreDialog
        open={true}
        onOpenChange={jest.fn()}
        backupId="backup-1"
      />
    );

    expect(screen.getByText('取消')).toBeInTheDocument();
    expect(screen.getByText('下一步')).toBeInTheDocument();
  });

  test('第二步应显示上一步和开始恢复按钮', async () => {
    const user = userEvent.setup();

    renderWithProviders(
      <EnhancedRestoreDialog
        open={true}
        onOpenChange={jest.fn()}
        backupId="backup-1"
      />
    );

    await user.click(screen.getByText('下一步'));

    expect(screen.getByText('上一步')).toBeInTheDocument();
    expect(screen.getByText('开始恢复')).toBeInTheDocument();
  });

  test('取消按钮应关闭对话框', async () => {
    const user = userEvent.setup();
    const mockOnOpenChange = jest.fn();

    renderWithProviders(
      <EnhancedRestoreDialog
        open={true}
        onOpenChange={mockOnOpenChange}
        backupId="backup-1"
      />
    );

    await user.click(screen.getByText('取消'));

    expect(mockOnOpenChange).toHaveBeenCalledWith(false);
  });
});

// ============================================================================
// 文件选择验证测试
// ============================================================================

describe('EnhancedRestoreDialog 文件选择验证', () => {
  test('没有选中文件时下一步按钮应禁用', async () => {
    const _user = userEvent.setup();
    
    mockUseVersionFiles.mockReturnValue({
      data: {
        name: 'empty',
        path: '/empty',
        type: 'directory',
        size: 0,
        children: [],
      },
      isLoading: false,
    });

    renderWithProviders(
      <EnhancedRestoreDialog
        open={true}
        onOpenChange={jest.fn()}
        backupId="backup-1"
      />
    );

    // 空目录，没有文件可选，下一步应该禁用
    const nextButton = screen.getByText('下一步');
    expect(nextButton).toBeDisabled();
  });
});
