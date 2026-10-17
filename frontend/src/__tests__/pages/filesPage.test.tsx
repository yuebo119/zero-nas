/**
 * 文件管理页面分页测试
 *
 * 锁定 2026-10-17 修复：/files 页面必须向后端传 page/pageSize 并渲染分页控件。
 * 修复前 queryParams 只含 folderId/search/sortBy/sortOrder，文件夹超过 20 个条目时
 * 只能看到第一页且无法翻页（后端默认 pageSize=20）。
 */
import React from 'react';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';

// 对话框与上传面板经 next/dynamic 懒加载，本测试不关心其渲染，屏蔽以避免无关依赖
jest.mock('next/dynamic', () => ({
  __esModule: true,
  default: () => () => null,
}));

// 页面从 @/i18n/navigation 取 useRouter，需单独 mock（全局 setup 只 mock 了 next/navigation）
jest.mock('@/i18n/navigation', () => ({
  useRouter: () => ({
    push: jest.fn(),
    replace: jest.fn(),
    back: jest.fn(),
    forward: jest.fn(),
    refresh: jest.fn(),
    prefetch: jest.fn(),
  }),
  usePathname: () => '/files',
  Link: ({ children }: { children: React.ReactNode }) => children,
  getPathname: () => '/files',
}));

jest.mock('@/lib/api', () => {
  const mockGet = jest.fn();
  return {
    api: { get: mockGet, post: jest.fn(), put: jest.fn(), delete: jest.fn() },
    get: mockGet,
    post: jest.fn(),
    put: jest.fn(),
    delete: jest.fn(),
  };
});

import FilesPage from '@/app/[locale]/(dashboard)/files/page';
import { useFileStore } from '@/stores/fileStore';
import { getPageItems } from '@/components/files/FilePagination';
import type { FileItem, FileListResponse } from '@/types/file';

function getMockApi() {
  // 经 require 取 jest.mock 的 mock 实例（any 类型，测试需要 mockImplementation）；
  // 顶层 import 会带入真实 axios 方法类型导致 TS2339
  // eslint-disable-next-line @typescript-eslint/no-require-imports
  const { api } = require('@/lib/api');
  return api;
}

function makeFile(index: number): FileItem {
  return {
    id: `file-${index}`,
    name: `文件${index}.txt`,
    type: 'file',
    size: 1024,
    createdAt: '2026-10-01T00:00:00Z',
    updatedAt: '2026-10-01T00:00:00Z',
    path: `/data/files/文件${index}.txt`,
    isShared: false,
    isDeleted: false,
    mimeType: 'text/plain',
  };
}

/** 按请求的 page/pageSize 生成列表响应，模拟后端不钳位越界页码的行为 */
function makeFilesResponse(page: number, pageSize: number, total: number): FileListResponse {
  const remaining = Math.max(total - (page - 1) * pageSize, 0);
  const items = Array.from({ length: Math.min(pageSize, remaining) }, (_, i) =>
    makeFile((page - 1) * pageSize + i + 1)
  );
  return {
    items,
    breadcrumbs: [],
    pagination: { page, pageSize, total, totalPages: Math.ceil(total / pageSize) },
  };
}

function setupApiMock(total: number) {
  const api = getMockApi();
  api.get.mockImplementation(
    (url: string, config?: { params?: Record<string, unknown> }) => {
      if (url === '/settings/root-directory') {
        return Promise.resolve({
          success: true,
          data: { isConfigured: true, path: '/data/files' },
        });
      }
      if (url === '/files') {
        const page = Number(config?.params?.page ?? 1);
        const pageSize = Number(config?.params?.pageSize ?? 20);
        return Promise.resolve({ data: { data: makeFilesResponse(page, pageSize, total) } });
      }
      return Promise.resolve({ data: { data: {} } });
    }
  );
}

function renderPage() {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false, gcTime: 0 } },
  });
  const Wrapper = ({ children }: { children: React.ReactNode }) => (
    <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
  );
  return render(
    <Wrapper>
      <FilesPage />
    </Wrapper>
  );
}

/** 取最近一次 /files 请求携带的查询参数 */
function lastFilesParams() {
  const api = getMockApi();
  const calls = api.get.mock.calls.filter(
    (call: [string, ...unknown[]]) => call[0] === '/files'
  );
  return calls[calls.length - 1]?.[1]?.params as Record<string, unknown> | undefined;
}

describe('FilesPage 文件管理页面分页', () => {
  beforeEach(() => {
    jest.clearAllMocks();
    useFileStore.setState({
      searchQuery: '',
      selectedIds: new Set(),
      viewMode: 'list',
      sortOption: { field: 'name', order: 'asc' },
    });
  });

  it('首次加载应请求第一页并渲染分页控件', async () => {
    setupApiMock(45);
    renderPage();

    await waitFor(() => {
      expect(screen.getByRole('button', { name: '第 1 页' })).toHaveAttribute(
        'aria-current',
        'page'
      );
    });

    expect(lastFilesParams()).toMatchObject({ page: 1, pageSize: 20 });
    expect(screen.getByText('共 45 项')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: '上一页' })).toBeDisabled();
    expect(screen.getByRole('button', { name: '下一页' })).toBeEnabled();
  });

  it('点击下一页应请求第二页并高亮当前页', async () => {
    setupApiMock(45);
    renderPage();

    await waitFor(() => {
      expect(screen.getByRole('button', { name: '第 1 页' })).toBeInTheDocument();
    });

    await userEvent.click(screen.getByRole('button', { name: '下一页' }));

    await waitFor(() => {
      expect(screen.getByRole('button', { name: '第 2 页' })).toHaveAttribute(
        'aria-current',
        'page'
      );
    });
    expect(lastFilesParams()).toMatchObject({ page: 2, pageSize: 20 });
    expect(screen.getByRole('button', { name: '上一页' })).toBeEnabled();
  });

  it('点击指定页码应直接请求对应页', async () => {
    setupApiMock(45);
    renderPage();

    await waitFor(() => {
      expect(screen.getByRole('button', { name: '第 1 页' })).toBeInTheDocument();
    });

    await userEvent.click(screen.getByRole('button', { name: '第 3 页' }));

    await waitFor(() => {
      expect(lastFilesParams()).toMatchObject({ page: 3 });
    });
    expect(screen.getByRole('button', { name: '第 3 页' })).toHaveAttribute(
      'aria-current',
      'page'
    );
  });

  it('位于最后一页时下一页按钮应禁用', async () => {
    setupApiMock(45);
    renderPage();

    await waitFor(() => {
      expect(screen.getByRole('button', { name: '第 1 页' })).toBeInTheDocument();
    });

    await userEvent.click(screen.getByRole('button', { name: '下一页' }));
    await waitFor(() => {
      expect(screen.getByRole('button', { name: '第 2 页' })).toBeInTheDocument();
    });
    await userEvent.click(screen.getByRole('button', { name: '下一页' }));

    await waitFor(() => {
      expect(screen.getByRole('button', { name: '第 3 页' })).toHaveAttribute(
        'aria-current',
        'page'
      );
    });
    expect(screen.getByRole('button', { name: '下一页' })).toBeDisabled();
  });

  it('总条数不足一页时不显示分页控件', async () => {
    setupApiMock(5);
    renderPage();

    await waitFor(() => {
      expect(screen.getByText('文件1.txt')).toBeInTheDocument();
    });

    expect(screen.queryByText('共 5 项')).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: '下一页' })).not.toBeInTheDocument();
  });

  it('切换搜索词后应重置回第一页，避免停留在越界空页', async () => {
    setupApiMock(45);
    renderPage();

    await waitFor(() => {
      expect(screen.getByRole('button', { name: '第 1 页' })).toBeInTheDocument();
    });
    await userEvent.click(screen.getByRole('button', { name: '下一页' }));
    await waitFor(() => {
      expect(screen.getByRole('button', { name: '第 2 页' })).toBeInTheDocument();
    });

    // 模拟用户在工具栏输入搜索词
    useFileStore.getState().setSearchQuery('报表');

    await waitFor(() => {
      expect(lastFilesParams()).toMatchObject({ page: 1, search: '报表' });
      expect(screen.getByRole('button', { name: '第 1 页' })).toHaveAttribute(
        'aria-current',
        'page'
      );
    });
  });

  it('页数超过 7 页时应折叠省略号且末页可直接跳转', async () => {
    setupApiMock(200); // 10 页
    renderPage();

    await waitFor(() => {
      expect(screen.getByRole('button', { name: '第 1 页' })).toBeInTheDocument();
    });

    // 第一页时展示 1-5 与末页，中间以省略号折叠
    expect(screen.getByRole('button', { name: '第 5 页' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: '第 6 页' })).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: '第 10 页' })).toBeInTheDocument();

    await userEvent.click(screen.getByRole('button', { name: '第 10 页' }));

    await waitFor(() => {
      expect(lastFilesParams()).toMatchObject({ page: 10 });
    });
    expect(screen.getByRole('button', { name: '第 10 页' })).toHaveAttribute(
      'aria-current',
      'page'
    );
    expect(screen.getByRole('button', { name: '下一页' })).toBeDisabled();
  });
});

describe('getPageItems 页码序列计算', () => {
  it('总页数不超过 7 时应全部展示', () => {
    expect(getPageItems(1, 7)).toEqual([1, 2, 3, 4, 5, 6, 7]);
    expect(getPageItems(3, 3)).toEqual([1, 2, 3]);
  });

  it('当前页靠前时应展示前 5 页与末页', () => {
    expect(getPageItems(2, 10)).toEqual([1, 2, 3, 4, 5, 'ellipsis', 10]);
    expect(getPageItems(4, 10)).toEqual([1, 2, 3, 4, 5, 'ellipsis', 10]);
  });

  it('当前页靠后时应展示首页与后 5 页', () => {
    expect(getPageItems(8, 10)).toEqual([1, 'ellipsis', 6, 7, 8, 9, 10]);
    expect(getPageItems(10, 10)).toEqual([1, 'ellipsis', 6, 7, 8, 9, 10]);
  });

  it('当前页居中时应保留当前页邻域', () => {
    expect(getPageItems(5, 10)).toEqual([1, 'ellipsis', 4, 5, 6, 'ellipsis', 10]);
    expect(getPageItems(6, 12)).toEqual([1, 'ellipsis', 5, 6, 7, 'ellipsis', 12]);
  });
});
