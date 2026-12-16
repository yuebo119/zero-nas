/**
 * AI 助手页面测试
 *
 * 锁定核心用户路径：状态徽标展示、点击示例问题触发知识库问答并渲染引用来源、
 * 管理员可展开模型设置面板（并回显已保存密钥掩码，不含明文）。
 */
import React from 'react';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { get, post } from '@/lib/api';

jest.mock('@/lib/api', () => ({
  get: jest.fn(),
  post: jest.fn(),
  put: jest.fn(),
}));

jest.mock('@/stores/authStore', () => ({
  useAuthStore: () => ({ user: { id: 'admin-1', role: 'admin' } }),
}));

jest.mock('sonner', () => ({
  toast: { success: jest.fn(), error: jest.fn() },
}));

import AssistantPage from '@/app/[locale]/(dashboard)/assistant/page';

const mockedGet = get as jest.Mock;
const mockedPost = post as jest.Mock;

function renderPage() {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  return render(
    <QueryClientProvider client={queryClient}>
      <AssistantPage />
    </QueryClientProvider>
  );
}

describe('AssistantPage', () => {
  beforeEach(() => {
    jest.clearAllMocks();
    mockedGet.mockImplementation((url: string) => {
      if (url === '/ai/assistant/status') {
        return Promise.resolve({
          configured: true,
          enabled: true,
          model: 'qwen2.5:7b',
          indexedDocuments: 7,
        });
      }
      if (url === '/ai/assistant/config') {
        return Promise.resolve({
          enabled: true,
          baseUrl: 'http://localhost:11434/v1',
          model: 'qwen2.5:7b',
          apiKeyConfigured: true,
          apiKeyMasked: '••••5678',
        });
      }
      return Promise.resolve({});
    });
    mockedPost.mockImplementation((url: string) => {
      if (url === '/ai/assistant/ask') {
        return Promise.resolve({
          answer: '总预算十万元 [1]',
          sources: [
            {
              fileId: 'file-1',
              fileName: '年度预算报告.txt',
              snippet: '年度预算报告正文：总预算十万元',
              score: 2.5,
            },
          ],
          usedLlm: true,
          model: 'qwen2.5:7b',
        });
      }
      return Promise.resolve({ success: true, message: 'OK' });
    });
  });

  it('渲染标题、就绪状态与文档索引数', async () => {
    renderPage();

    expect(await screen.findByText('AI 助手')).toBeInTheDocument();
    expect(await screen.findByText('已就绪')).toBeInTheDocument();
    expect(screen.getByText('模型：qwen2.5:7b')).toBeInTheDocument();
    expect(screen.getByText('已索引 7 个文档')).toBeInTheDocument();
  });

  it('点击示例问题发起问答并展示回答与引用来源', async () => {
    const user = userEvent.setup();
    renderPage();

    const example = await screen.findByText('我的年度预算报告里总预算多少？');
    await user.click(example);

    await waitFor(() => {
      expect(mockedPost).toHaveBeenCalledWith('/ai/assistant/ask', {
        question: '我的年度预算报告里总预算多少？',
      });
    });
    expect(await screen.findByText('总预算十万元 [1]')).toBeInTheDocument();
    expect(await screen.findByText('引用来源')).toBeInTheDocument();
    expect(await screen.findByText('年度预算报告.txt')).toBeInTheDocument();
    expect(screen.getByText(/年度预算报告正文/)).toBeInTheDocument();
  });

  it('管理员可展开模型设置面板并显示密钥掩码而非明文', async () => {
    const user = userEvent.setup();
    renderPage();

    await user.click(await screen.findByRole('button', { name: /模型设置/ }));

    expect(await screen.findByText('模型设置（OpenAI 兼容端点）')).toBeInTheDocument();
    const keyInput = await screen.findByLabelText('API Key（可选）');
    expect(keyInput).toHaveAttribute('placeholder', '已保存：••••5678');
    expect((keyInput as HTMLInputElement).value).toBe('');
  });
});
