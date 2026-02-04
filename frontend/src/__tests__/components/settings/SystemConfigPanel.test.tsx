/**
 * SystemConfigPanel 组件单元测试
 * 
 * 测试系统配置面板组件的渲染和验证行为
 * 
 * @see 需求 9.1 - 显示系统名称配置
 * @see 需求 9.3 - 验证默认存储配额输入
 * @see 需求 9.4 - 验证最大文件大小输入
 */

import React from 'react';
import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { SystemConfigPanel } from '@/components/settings/SystemConfigPanel';

// Mock hooks
const mockMutateAsync = jest.fn();
jest.mock('@/hooks/useSettings', () => ({
  useSystemSettings: jest.fn(() => ({
    data: {
      site: {
        name: 'Nexus NAS',
        description: '个人云存储系统',
      },
      registration: {
        allowRegistration: true,
      },
      storage: {
        defaultQuota: 100 * 1024 * 1024 * 1024, // 100 GB in bytes
        maxFileSize: 10 * 1024 * 1024 * 1024, // 10 GB in bytes
      },
      maintenance: {
        isEnabled: false,
        message: '',
      },
    },
    isLoading: false,
    error: null,
  })),
  useUpdateSystemSettings: jest.fn(() => ({
    mutateAsync: mockMutateAsync,
    isPending: false,
  })),
  formatFileSize: jest.fn((bytes: number) => {
    if (bytes === 0) return '0 B';
    const k = 1024;
    const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
    const i = Math.floor(Math.log(bytes) / Math.log(k));
    return parseFloat((bytes / Math.pow(k, i)).toFixed(2)) + ' ' + sizes[i];
  }),
}));

// Mock sonner toast
jest.mock('sonner', () => ({
  toast: {
    success: jest.fn(),
    error: jest.fn(),
  },
}));

// 创建测试用 QueryClient
const createTestQueryClient = () =>
  new QueryClient({
    defaultOptions: {
      queries: { retry: false },
      mutations: { retry: false },
    },
  });

// 测试包装器
const TestWrapper: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const queryClient = createTestQueryClient();
  return (
    <QueryClientProvider client={queryClient}>
      {children}
    </QueryClientProvider>
  );
};

describe('SystemConfigPanel 组件', () => {
  beforeEach(() => {
    jest.clearAllMocks();
  });

  describe('渲染测试', () => {
    it('应该正确渲染站点名称输入框', () => {
      render(
        <TestWrapper>
          <SystemConfigPanel />
        </TestWrapper>
      );
      
      // 使用实际的标签文本（包含必填标记）
      expect(screen.getByRole('textbox', { name: /站点名称/ })).toBeInTheDocument();
      expect(screen.getByDisplayValue('Nexus NAS')).toBeInTheDocument();
    });

    it('应该正确渲染存储配额输入框', () => {
      render(
        <TestWrapper>
          <SystemConfigPanel />
        </TestWrapper>
      );
      
      // 使用 spinbutton role（number input）
      expect(screen.getByRole('spinbutton', { name: /默认存储配额/ })).toBeInTheDocument();
      expect(screen.getByDisplayValue('100')).toBeInTheDocument();
    });

    it('应该正确渲染最大文件大小输入框', () => {
      render(
        <TestWrapper>
          <SystemConfigPanel />
        </TestWrapper>
      );
      
      expect(screen.getByRole('spinbutton', { name: /最大文件大小/ })).toBeInTheDocument();
      expect(screen.getByDisplayValue('10')).toBeInTheDocument();
    });

    it('应该显示保存按钮', () => {
      render(
        <TestWrapper>
          <SystemConfigPanel />
        </TestWrapper>
      );
      
      // 组件有多个保存按钮，检查存储设置的保存按钮
      expect(screen.getByRole('button', { name: '保存存储设置' })).toBeInTheDocument();
    });

    it('应该显示站点设置卡片', () => {
      render(
        <TestWrapper>
          <SystemConfigPanel />
        </TestWrapper>
      );
      
      expect(screen.getByText('站点设置')).toBeInTheDocument();
    });

    it('应该显示存储设置卡片', () => {
      render(
        <TestWrapper>
          <SystemConfigPanel />
        </TestWrapper>
      );
      
      expect(screen.getByText('存储设置')).toBeInTheDocument();
    });
  });

  describe('验证测试', () => {
    it('输入无效存储配额时应该显示错误', async () => {
      render(
        <TestWrapper>
          <SystemConfigPanel />
        </TestWrapper>
      );
      
      const quotaInput = screen.getByRole('spinbutton', { name: /默认存储配额/ });
      fireEvent.change(quotaInput, { target: { value: '0' } });
      
      await waitFor(() => {
        expect(screen.getByText(/请输入有效的/)).toBeInTheDocument();
      });
    });

    it('输入无效文件大小时应该显示错误', async () => {
      render(
        <TestWrapper>
          <SystemConfigPanel />
        </TestWrapper>
      );
      
      const sizeInput = screen.getByRole('spinbutton', { name: /最大文件大小/ });
      fireEvent.change(sizeInput, { target: { value: '-5' } });
      
      await waitFor(() => {
        expect(screen.getByText(/请输入有效的/)).toBeInTheDocument();
      });
    });

    it('输入有效值时不应该显示错误', async () => {
      render(
        <TestWrapper>
          <SystemConfigPanel />
        </TestWrapper>
      );
      
      const quotaInput = screen.getByRole('spinbutton', { name: /默认存储配额/ });
      fireEvent.change(quotaInput, { target: { value: '200' } });
      
      await waitFor(() => {
        expect(screen.queryByText(/请输入有效的/)).not.toBeInTheDocument();
      });
    });
  });

  describe('表单提交测试', () => {
    it('点击保存存储设置按钮应该调用更新函数', async () => {
      mockMutateAsync.mockResolvedValueOnce({});
      
      render(
        <TestWrapper>
          <SystemConfigPanel />
        </TestWrapper>
      );
      
      const saveButton = screen.getByRole('button', { name: '保存存储设置' });
      fireEvent.click(saveButton);
      
      await waitFor(() => {
        expect(mockMutateAsync).toHaveBeenCalled();
      });
    });
  });
});
