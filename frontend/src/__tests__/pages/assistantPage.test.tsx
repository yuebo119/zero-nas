/**
 * AI 助手页面测试
 *
 * 锁定核心用户路径：状态徽标展示、流式问答（SSE sources/delta/done）渲染引用来源、
 * 多轮追问携带历史消息、管理员可展开模型设置面板（仅显示密钥掩码）。
 */
import React from 'react';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { get } from '@/lib/api';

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

// jsdom 环境缺少流式响应相关全局对象，用 Node 原生实现补齐
import { TextEncoder as NodeTextEncoder, TextDecoder as NodeTextDecoder } from 'node:util';
import { ReadableStream as NodeReadableStream } from 'node:stream/web';

const testGlobals = globalThis as unknown as Record<string, unknown>;
if (!testGlobals.TextEncoder) testGlobals.TextEncoder = NodeTextEncoder;
if (!testGlobals.TextDecoder) testGlobals.TextDecoder = NodeTextDecoder;
if (!testGlobals.ReadableStream) testGlobals.ReadableStream = NodeReadableStream;

import AssistantPage from '@/app/[locale]/(dashboard)/assistant/page';

const mockedGet = get as jest.Mock;

function createSseResponse(events: Array<{ event: string; data: unknown }>): Response {
  const payload = events
    .map((e) => `event: ${e.event}\ndata: ${JSON.stringify(e.data)}\n\n`)
    .join('');
  const encoder = new TextEncoder();
  const body = new ReadableStream<Uint8Array>({
    start(controller) {
      controller.enqueue(encoder.encode(payload));
      controller.close();
    },
  });
  return { ok: true, status: 200, body } as unknown as Response;
}

const streamEvents = [
  {
    event: 'sources',
    data: {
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
    },
  },
  { event: 'delta', data: { content: '总预算' } },
  { event: 'delta', data: { content: '十万元 [1]' } },
  { event: 'done', data: { usedLlm: true, model: 'qwen2.5:7b' } },
];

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
  let fetchMock: jest.Mock;

  beforeEach(() => {
    jest.clearAllMocks();
    fetchMock = jest.fn().mockResolvedValue(createSseResponse(streamEvents));
    global.fetch = fetchMock as unknown as typeof fetch;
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
  });

  it('渲染标题、就绪状态与文档索引数', async () => {
    renderPage();

    expect(await screen.findByText('AI 助手')).toBeInTheDocument();
    expect(await screen.findByText('已就绪')).toBeInTheDocument();
    expect(screen.getByText('模型：qwen2.5:7b')).toBeInTheDocument();
    expect(screen.getByText('已索引 7 个文档')).toBeInTheDocument();
  });

  it('点击示例问题发起流式问答并拼接增量回答、展示引用来源', async () => {
    const user = userEvent.setup();
    renderPage();

    const example = await screen.findByText('我的年度预算报告里总预算多少？');
    await user.click(example);

    await waitFor(() => {
      expect(fetchMock).toHaveBeenCalledTimes(1);
    });
    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toContain('/ai/assistant/ask/stream');
    const body = JSON.parse(init.body as string);
    expect(body.question).toBe('我的年度预算报告里总预算多少？');
    expect(body.history).toEqual([]);

    expect(await screen.findByText('总预算十万元 [1]')).toBeInTheDocument();
    expect(await screen.findByText('引用来源')).toBeInTheDocument();
    expect(await screen.findByText('年度预算报告.txt')).toBeInTheDocument();
    expect(screen.getByText(/年度预算报告正文/)).toBeInTheDocument();
  });

  it('多轮追问会把上一轮问答作为 history 发给后端', async () => {
    const user = userEvent.setup();
    renderPage();

    await user.click(await screen.findByText('我的年度预算报告里总预算多少？'));
    expect(await screen.findByText('总预算十万元 [1]')).toBeInTheDocument();

    const input = screen.getByLabelText('输入问题，Enter 发送，Shift+Enter 换行...');
    await user.type(input, '那第二项呢？');
    await user.click(screen.getByRole('button', { name: '发送' }));

    await waitFor(() => {
      expect(fetchMock).toHaveBeenCalledTimes(2);
    });
    const secondBody = JSON.parse(fetchMock.mock.calls[1][1].body as string);
    expect(secondBody.question).toBe('那第二项呢？');
    expect(secondBody.history).toEqual([
      { role: 'user', content: '我的年度预算报告里总预算多少？' },
      { role: 'assistant', content: '总预算十万元 [1]' },
    ]);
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
