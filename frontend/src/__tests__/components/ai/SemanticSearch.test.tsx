/**
 * SemanticSearch 组件单元测试
 * 
 * 测试语义搜索组件的渲染和交互行为
 * 
 * @see 需求 2.1 - 用户输入搜索词时返回语义相关的照片列表
 * @see 需求 2.3 - 搜索过程中显示加载状态
 * @see 需求 2.5 - 用户点击搜索历史项时自动执行该搜索
 */

import React from 'react';
import { render, screen, fireEvent, waitFor, act } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { SemanticSearch } from '@/components/ai/SemanticSearch';
import type { SemanticSearchResult } from '@/types/ai';

// Mock 工具函数
jest.mock('@/lib/ai-utils', () => ({
  sortByScore: jest.fn((results) => [...results].sort((a, b) => b.score - a.score)),
  addToSearchHistory: jest.fn((history, query) => {
    const trimmed = query.trim();
    if (!trimmed) return history;
    const filtered = history.filter((item: string) => item !== trimmed);
    return [trimmed, ...filtered].slice(0, 10);
  }),
  formatScoreAsPercentage: jest.fn((score) => `${Math.round(score * 100)}%`),
  isValidSearchQuery: jest.fn((query) => query.trim().length > 0),
  getAuthenticatedThumbnailUrl: jest.fn((url) => url),
}));

// 测试数据
const mockSearchResults: SemanticSearchResult[] = [
  {
    id: '1',
    name: 'sunset.jpg',
    thumbnailUrl: '/thumb/1',
    score: 0.95,
    takenAt: '2024-01-01',
  },
  {
    id: '2',
    name: 'beach.jpg',
    thumbnailUrl: '/thumb/2',
    score: 0.85,
    takenAt: '2024-01-02',
  },
  {
    id: '3',
    name: 'ocean.jpg',
    thumbnailUrl: '/thumb/3',
    score: 0.75,
    takenAt: '2024-01-03',
  },
];

describe('SemanticSearch 组件', () => {
  const mockOnSearch = jest.fn();
  const mockOnResultClick = jest.fn();

  beforeEach(() => {
    jest.clearAllMocks();
    mockOnSearch.mockResolvedValue(mockSearchResults);
  });

  describe('渲染测试', () => {
    it('应该渲染搜索输入框', () => {
      render(
        <SemanticSearch
          onSearch={mockOnSearch}
          onResultClick={mockOnResultClick}
        />
      );

      expect(screen.getByPlaceholderText(/用自然语言描述/)).toBeInTheDocument();
    });

    it('应该显示初始提示信息', () => {
      render(
        <SemanticSearch
          onSearch={mockOnSearch}
          onResultClick={mockOnResultClick}
        />
      );

      expect(screen.getByText('AI 语义搜索')).toBeInTheDocument();
    });

    it('搜索按钮初始应该禁用', () => {
      render(
        <SemanticSearch
          onSearch={mockOnSearch}
          onResultClick={mockOnResultClick}
        />
      );

      // 使用 document.querySelector 来精确定位搜索按钮
      const searchButton = document.querySelector('button[type="submit"]');
      expect(searchButton).toBeDisabled();
    });
  });

  describe('搜索功能测试', () => {
    it('输入搜索词后应该启用搜索按钮', async () => {
      const user = userEvent.setup();
      
      render(
        <SemanticSearch
          onSearch={mockOnSearch}
          onResultClick={mockOnResultClick}
        />
      );

      const input = screen.getByPlaceholderText(/用自然语言描述/);
      await user.type(input, '海边日落');

      // 使用表单提交按钮
      const submitButton = document.querySelector('button[type="submit"]');
      expect(submitButton).not.toBeDisabled();
    });

    it('提交搜索应该调用 onSearch', async () => {
      const user = userEvent.setup();
      
      render(
        <SemanticSearch
          onSearch={mockOnSearch}
          onResultClick={mockOnResultClick}
        />
      );

      const input = screen.getByPlaceholderText(/用自然语言描述/);
      await user.type(input, '海边日落');

      // 提交表单
      const form = document.querySelector('form');
      await act(async () => {
        fireEvent.submit(form!);
      });

      expect(mockOnSearch).toHaveBeenCalledWith('海边日落');
    });

    it('搜索完成后应该显示结果', async () => {
      const user = userEvent.setup();
      
      render(
        <SemanticSearch
          onSearch={mockOnSearch}
          onResultClick={mockOnResultClick}
        />
      );

      const input = screen.getByPlaceholderText(/用自然语言描述/);
      await user.type(input, '海边日落');

      // 提交表单
      const form = document.querySelector('form');
      await act(async () => {
        fireEvent.submit(form!);
      });

      await waitFor(() => {
        // 使用更灵活的文本匹配 - 检查包含结果数量的文本
        expect(screen.getByText(/找到 3 张/)).toBeInTheDocument();
      });
    });

    it('搜索无结果时应该显示提示', async () => {
      const user = userEvent.setup();
      mockOnSearch.mockResolvedValue([]);
      
      render(
        <SemanticSearch
          onSearch={mockOnSearch}
          onResultClick={mockOnResultClick}
        />
      );

      const input = screen.getByPlaceholderText(/用自然语言描述/);
      await user.type(input, '不存在的内容');

      // 提交表单
      const form = document.querySelector('form');
      await act(async () => {
        fireEvent.submit(form!);
      });

      await waitFor(() => {
        // 使用 getAllByText 因为有多个匹配元素
        const elements = screen.getAllByText('未找到相关照片');
        expect(elements.length).toBeGreaterThan(0);
      });
    });
  });

  describe('加载状态测试', () => {
    it('搜索过程中应该显示加载状态', async () => {
      const user = userEvent.setup();
      
      // 延迟返回结果以测试加载状态
      mockOnSearch.mockImplementation(() => 
        new Promise(resolve => setTimeout(() => resolve(mockSearchResults), 100))
      );
      
      render(
        <SemanticSearch
          onSearch={mockOnSearch}
          onResultClick={mockOnResultClick}
        />
      );

      const input = screen.getByPlaceholderText(/用自然语言描述/);
      await user.type(input, '海边日落');

      // 提交表单
      const form = document.querySelector('form');
      await act(async () => {
        fireEvent.submit(form!);
      });

      // 验证加载状态
      expect(screen.getByText('正在搜索...')).toBeInTheDocument();
    });
  });

  describe('错误处理测试', () => {
    it('搜索失败时应该显示错误信息', async () => {
      const user = userEvent.setup();
      mockOnSearch.mockRejectedValue(new Error('网络错误'));
      
      render(
        <SemanticSearch
          onSearch={mockOnSearch}
          onResultClick={mockOnResultClick}
        />
      );

      const input = screen.getByPlaceholderText(/用自然语言描述/);
      await user.type(input, '海边日落');

      // 提交表单
      const form = document.querySelector('form');
      await act(async () => {
        fireEvent.submit(form!);
      });

      await waitFor(() => {
        expect(screen.getByText('网络错误')).toBeInTheDocument();
      });
    });

    it('应该显示重试按钮', async () => {
      const user = userEvent.setup();
      mockOnSearch.mockRejectedValue(new Error('网络错误'));
      
      render(
        <SemanticSearch
          onSearch={mockOnSearch}
          onResultClick={mockOnResultClick}
        />
      );

      const input = screen.getByPlaceholderText(/用自然语言描述/);
      await user.type(input, '海边日落');

      // 提交表单
      const form = document.querySelector('form');
      await act(async () => {
        fireEvent.submit(form!);
      });

      await waitFor(() => {
        expect(screen.getByText('重试')).toBeInTheDocument();
      });
    });
  });

  describe('结果点击测试', () => {
    it('点击搜索结果应该触发 onResultClick', async () => {
      const user = userEvent.setup();
      
      render(
        <SemanticSearch
          onSearch={mockOnSearch}
          onResultClick={mockOnResultClick}
        />
      );

      const input = screen.getByPlaceholderText(/用自然语言描述/);
      await user.type(input, '海边日落');

      // 提交表单
      const form = document.querySelector('form');
      await act(async () => {
        fireEvent.submit(form!);
      });

      await waitFor(() => {
        // 检查结果数量
        expect(screen.getByText(/找到 3 张/)).toBeInTheDocument();
      });

      // 点击第一个结果
      const resultItems = screen.getAllByRole('button', { name: /查看照片/ });
      if (resultItems.length > 0) {
        await user.click(resultItems[0]);
        expect(mockOnResultClick).toHaveBeenCalled();
      }
    });
  });

  describe('可访问性测试', () => {
    it('搜索输入框应该有正确的 aria-label', () => {
      render(
        <SemanticSearch
          onSearch={mockOnSearch}
          onResultClick={mockOnResultClick}
        />
      );

      expect(screen.getByLabelText('搜索照片')).toBeInTheDocument();
    });

    it('应该支持键盘提交', async () => {
      const user = userEvent.setup();
      
      render(
        <SemanticSearch
          onSearch={mockOnSearch}
          onResultClick={mockOnResultClick}
        />
      );

      const input = screen.getByPlaceholderText(/用自然语言描述/);
      await user.type(input, '海边日落{enter}');

      expect(mockOnSearch).toHaveBeenCalledWith('海边日落');
    });
  });
});
