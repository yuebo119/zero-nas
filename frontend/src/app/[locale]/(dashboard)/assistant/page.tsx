'use client';

/**
 * AI 助手页面
 *
 * 基于当前用户自己的文件（文件名、文本内容、图片 OCR 文字）做检索增强问答：
 * 后端先用 Lucene 召回资料，再交给 OpenAI 兼容模型生成带 [n] 引用的回答。
 * 管理员可以在此页面直接配置模型端点（BYOM：Ollama / llama.cpp / vLLM / 云端兼容服务）。
 */

import { useCallback, useEffect, useRef, useState } from 'react';
import { useTranslations } from 'next-intl';
import { toast } from 'sonner';
import {
  AlertCircle,
  Bot,
  BookOpen,
  Download,
  KeyRound,
  Loader2,
  PlugZap,
  Send,
  Server,
  Settings2,
  Sparkles,
  Square,
  Trash2,
  User as UserIcon,
} from 'lucide-react';
import { useAuthStore } from '@/stores/authStore';
import {
  useAiAssistantConfig,
  useAiAssistantStatus,
  useTestAiAssistant,
  useUpdateAiAssistantConfig,
  streamAiAnswer,
} from '@/hooks/useAssistant';
import { getErrorMessage } from '@/lib/errorHandler';
import type { AskAiMessage, AskAiSource } from '@/types/assistant';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Switch } from '@/components/ui/switch';
import { Badge } from '@/components/ui/badge';

interface ChatMessage {
  id: string;
  role: 'user' | 'assistant';
  content: string;
  sources?: AskAiSource[];
  usedLlm?: boolean;
  isError?: boolean;
  streaming?: boolean;
}

function createId(): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID();
  }
  return `${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;
}

export default function AssistantPage() {
  const t = useTranslations('assistant');
  const { user } = useAuthStore();
  const isAdmin = user?.role === 'admin';

  const { data: status, isLoading: statusLoading } = useAiAssistantStatus();

  const [messages, setMessages] = useState<ChatMessage[]>([]);
  const [input, setInput] = useState('');
  const [showSettings, setShowSettings] = useState(false);
  const [isStreaming, setIsStreaming] = useState(false);
  const abortRef = useRef<AbortController | null>(null);
  const bottomRef = useRef<HTMLDivElement>(null);

  const examples = t.raw('chat.examples') as string[];
  const ready = Boolean(status?.configured && status?.enabled);

  useEffect(() => {
    bottomRef.current?.scrollIntoView?.({ behavior: 'smooth' });
  }, [messages, isStreaming]);

  const submitQuestion = useCallback(
    async (raw?: string) => {
      const question = (raw ?? input).trim();
      if (!question || isStreaming) return;

      // 多轮上下文：只带最近 8 条有效消息（不含错误提示），与服务端截断规则一致
      const history: AskAiMessage[] = messages
        .filter((m) => !m.isError && m.content.trim().length > 0)
        .slice(-8)
        .map((m) => ({ role: m.role, content: m.content.slice(0, 2000) }));

      setInput('');
      const assistantId = createId();
      setMessages((prev) => [
        ...prev,
        { id: createId(), role: 'user', content: question },
        { id: assistantId, role: 'assistant', content: '', streaming: true },
      ]);

      setIsStreaming(true);
      const controller = new AbortController();
      abortRef.current = controller;

      try {
        await streamAiAnswer(
          { question, history },
          {
            onSources: (sources, usedLlm) => {
              setMessages((prev) =>
                prev.map((m) => (m.id === assistantId ? { ...m, sources, usedLlm } : m))
              );
            },
            onDelta: (content) => {
              setMessages((prev) =>
                prev.map((m) => (m.id === assistantId ? { ...m, content: m.content + content } : m))
              );
            },
            onDone: (usedLlm) => {
              setMessages((prev) =>
                prev.map((m) => (m.id === assistantId ? { ...m, streaming: false, usedLlm } : m))
              );
            },
          },
          controller.signal
        );
      } catch (err) {
        if (controller.signal.aborted) {
          setMessages((prev) =>
            prev.map((m) =>
              m.id === assistantId
                ? { ...m, streaming: false, content: m.content || t('chat.stopped') }
                : m
            )
          );
          return;
        }
        const message = getErrorMessage(err);
        toast.error(message);
        setMessages((prev) =>
          prev.map((m) =>
            m.id === assistantId
              ? {
                  ...m,
                  streaming: false,
                  isError: true,
                  content: m.content
                    ? `${m.content}\n\n${t('chat.askFailed', { message })}`
                    : t('chat.askFailed', { message }),
                }
              : m
          )
        );
      } finally {
        setMessages((prev) =>
          prev.map((m) => (m.id === assistantId && m.streaming ? { ...m, streaming: false } : m))
        );
        setIsStreaming(false);
        abortRef.current = null;
      }
    },
    [input, isStreaming, messages, t]
  );

  const stopStreaming = useCallback(() => {
    abortRef.current?.abort();
  }, []);

  const handleKeyDown = (e: React.KeyboardEvent<HTMLTextAreaElement>) => {
    if (e.key === 'Enter' && !e.shiftKey && !e.nativeEvent.isComposing) {
      e.preventDefault();
      void submitQuestion();
    }
  };

  const openSettings = () => {
    if (!isAdmin) {
      toast.error(t('chat.adminOnlySettings'));
      return;
    }
    setShowSettings((v) => !v);
  };

  return (
    <div className="mx-auto max-w-4xl space-y-6">
      {/* 页头 */}
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div className="flex items-center gap-3">
          <div className="flex h-11 w-11 items-center justify-center rounded-xl bg-primary/10 text-primary">
            <Sparkles className="h-6 w-6" />
          </div>
          <div>
            <h1 className="text-2xl font-bold">{t('title')}</h1>
            <p className="text-sm text-muted-foreground">{t('subtitle')}</p>
          </div>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          {!statusLoading && status && (
            <>
              {ready ? (
                <Badge variant="secondary" className="gap-1">
                  {t('status.configured')}
                </Badge>
              ) : (
                <Badge variant="outline" className="gap-1 text-muted-foreground">
                  {t('status.notConfigured')}
                </Badge>
              )}
              {status.model && <Badge variant="outline">{t('status.model', { model: status.model })}</Badge>}
              <Badge variant="outline">{t('status.indexed', { count: status.indexedDocuments })}</Badge>
            </>
          )}
          {isAdmin && (
            <Button variant="outline" size="sm" onClick={openSettings}>
              <Settings2 className="mr-1 h-4 w-4" />
              {showSettings ? t('settings.close') : t('settings.open')}
            </Button>
          )}
        </div>
      </div>

      {/* 配置面板（仅管理员） */}
      {showSettings && isAdmin && <AssistantSettingsPanel onClose={() => setShowSettings(false)} />}

      {/* 未配置提示 */}
      {!statusLoading && status && !ready && (
        <Card className="border-dashed">
          <CardContent className="flex flex-wrap items-center justify-between gap-3 py-4">
            <div className="flex items-start gap-3">
              <AlertCircle className="mt-0.5 h-5 w-5 text-amber-500" />
              <div>
                <p className="font-medium">{t('chat.notConfiguredTitle')}</p>
                <p className="text-sm text-muted-foreground">{t('chat.notConfiguredDescription')}</p>
              </div>
            </div>
            <Button size="sm" variant="outline" onClick={openSettings}>
              {t('chat.openSettings')}
            </Button>
          </CardContent>
        </Card>
      )}

      {/* 对话区 */}
      <Card className="flex flex-col">
        <CardHeader className="flex flex-row items-center justify-between space-y-0 border-b">
          <div className="flex items-center gap-2">
            <BookOpen className="h-4 w-4 text-muted-foreground" />
            <CardTitle className="text-base">{t('chat.title')}</CardTitle>
          </div>
          <Button
            variant="ghost"
            size="sm"
            onClick={() => setMessages([])}
            disabled={messages.length === 0 || isStreaming}
            aria-label={t('chat.clear')}
          >
            <Trash2 className="mr-1 h-4 w-4" />
            {t('chat.clear')}
          </Button>
        </CardHeader>

        <CardContent className="flex-1 space-y-4 p-4">
          {messages.length === 0 ? (
            <div className="flex flex-col items-center justify-center py-10 text-center">
              <div className="mb-4 flex h-14 w-14 items-center justify-center rounded-full bg-primary/10 text-primary">
                <Bot className="h-7 w-7" />
              </div>
              <h2 className="text-lg font-semibold">{t('chat.welcomeTitle')}</h2>
              <p className="mt-1 max-w-lg text-sm text-muted-foreground">{t('chat.welcomeDescription')}</p>
              <div className="mt-6 flex w-full max-w-xl flex-col gap-2">
                {examples.map((example) => (
                  <button
                    key={example}
                    type="button"
                    onClick={() => { void submitQuestion(example); }}
                    disabled={isStreaming}
                    className="rounded-lg border bg-muted/40 px-3 py-2 text-left text-sm transition-colors hover:bg-accent disabled:opacity-50"
                  >
                    {example}
                  </button>
                ))}
              </div>
            </div>
          ) : (
            <div className="space-y-4">
              {messages.map((message) => (
                <div
                  key={message.id}
                  className={`flex gap-3 ${message.role === 'user' ? 'justify-end' : 'justify-start'}`}
                >
                  {message.role === 'assistant' && (
                    <div
                      className={`mt-0.5 flex h-8 w-8 shrink-0 items-center justify-center rounded-full ${
                        message.isError ? 'bg-destructive/10 text-destructive' : 'bg-primary/10 text-primary'
                      }`}
                    >
                      {message.isError ? <AlertCircle className="h-4 w-4" /> : <Bot className="h-4 w-4" />}
                    </div>
                  )}
                  <div
                    className={`max-w-[85%] rounded-lg px-3 py-2 text-sm ${
                      message.role === 'user'
                        ? 'bg-primary text-primary-foreground'
                        : message.isError
                          ? 'border border-destructive/40 bg-destructive/5 text-destructive'
                          : 'border bg-muted/40'
                    }`}
                  >
                    <div className="whitespace-pre-wrap break-words">
                      {message.content}
                      {message.streaming && (
                        <span className="ml-0.5 inline-flex items-center gap-1 align-middle">
                          {message.content ? (
                            <span className="inline-block h-4 w-1.5 animate-pulse bg-current opacity-70" aria-hidden />
                          ) : (
                            <>
                              <Loader2 className="h-3.5 w-3.5 animate-spin" />
                              <span className="text-xs text-muted-foreground">{t('chat.sending')}</span>
                            </>
                          )}
                        </span>
                      )}
                    </div>

                    {message.role === 'assistant' && message.sources && message.sources.length > 0 && (
                      <div className="mt-3 space-y-1.5 border-t pt-2">
                        <p className="text-xs font-medium text-muted-foreground">{t('chat.sources')}</p>
                        {message.sources.map((source, index) => (
                          <a
                            key={source.fileId}
                            href={`/api/v1/files/${source.fileId}/download`}
                            target="_blank"
                            rel="noreferrer"
                            className="flex items-start gap-2 rounded-md border bg-background/80 p-2 text-left transition-colors hover:bg-accent"
                          >
                            <span className="mt-0.5 shrink-0 text-xs font-semibold text-primary">[{index + 1}]</span>
                            <span className="min-w-0 flex-1">
                              <span className="flex items-center gap-1 text-xs font-medium">
                                <span className="truncate">{source.fileName}</span>
                                <Download className="h-3 w-3 shrink-0 text-muted-foreground" />
                              </span>
                              <span className="mt-0.5 line-clamp-2 block text-xs text-muted-foreground">
                                {source.snippet}
                              </span>
                            </span>
                          </a>
                        ))}
                      </div>
                    )}

                    {message.role === 'assistant' && message.usedLlm === false && (
                      <p className="mt-2 text-xs text-muted-foreground">{t('chat.noSources')}</p>
                    )}
                  </div>
                  {message.role === 'user' && (
                    <div className="mt-0.5 flex h-8 w-8 shrink-0 items-center justify-center rounded-full bg-muted text-muted-foreground">
                      <UserIcon className="h-4 w-4" />
                    </div>
                  )}
                </div>
              ))}
              <div ref={bottomRef} />
            </div>
          )}
        </CardContent>

        {/* 输入区 */}
        <div className="border-t p-3">
          <div className="flex items-end gap-2">
            <textarea
              value={input}
              onChange={(e) => setInput(e.target.value)}
              onKeyDown={handleKeyDown}
              rows={2}
              maxLength={2000}
              placeholder={t('chat.inputPlaceholder')}
              className="min-h-[56px] flex-1 resize-none rounded-md border bg-background px-3 py-2 text-sm ring-offset-background placeholder:text-muted-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-offset-2"
              aria-label={t('chat.inputPlaceholder')}
            />
            {isStreaming ? (
              <Button
                variant="outline"
                onClick={stopStreaming}
                aria-label={t('chat.stop')}
              >
                <Square className="h-4 w-4" fill="currentColor" />
                <span className="ml-1 hidden sm:inline">{t('chat.stop')}</span>
              </Button>
            ) : (
              <Button
                onClick={() => { void submitQuestion(); }}
                disabled={input.trim().length === 0}
                aria-label={t('chat.send')}
              >
                <Send className="h-4 w-4" />
                <span className="ml-1 hidden sm:inline">{t('chat.send')}</span>
              </Button>
            )}
          </div>
        </div>
      </Card>
    </div>
  );
}

/**
 * 模型设置面板（管理员）
 */
function AssistantSettingsPanel({ onClose }: { onClose: () => void }) {
  const t = useTranslations('assistant');
  const { data: config, isLoading } = useAiAssistantConfig(true);
  const updateMutation = useUpdateAiAssistantConfig();
  const testMutation = useTestAiAssistant();

  const [enabled, setEnabled] = useState(false);
  const [baseUrl, setBaseUrl] = useState('');
  const [model, setModel] = useState('');
  const [apiKey, setApiKey] = useState('');
  const [testResult, setTestResult] = useState<{ success: boolean; message: string } | null>(null);

  useEffect(() => {
    if (!config) return;
    setEnabled(config.enabled);
    setBaseUrl(config.baseUrl);
    setModel(config.model);
    setApiKey('');
  }, [config]);

  const handleSave = () => {
    updateMutation.mutate(
      {
        enabled,
        baseUrl: baseUrl.trim(),
        model: model.trim(),
        ...(apiKey.trim() ? { apiKey: apiKey.trim() } : {}),
      },
      {
        onSuccess: () => {
          toast.success(t('settings.saved'));
          setApiKey('');
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      }
    );
  };

  const handleClearKey = () => {
    updateMutation.mutate(
      { apiKey: '' },
      {
        onSuccess: () => {
          toast.success(t('settings.keyCleared'));
          setApiKey('');
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      }
    );
  };

  const handleTest = () => {
    setTestResult(null);
    testMutation.mutate(undefined, {
      onSuccess: (result) => setTestResult(result),
      onError: (err) => setTestResult({ success: false, message: getErrorMessage(err) }),
    });
  };

  return (
    <Card>
      <CardHeader className="flex flex-row items-start justify-between space-y-0">
        <div>
          <CardTitle className="text-base">{t('settings.title')}</CardTitle>
          <CardDescription className="mt-1">{t('settings.description')}</CardDescription>
        </div>
        <Button variant="ghost" size="sm" onClick={onClose}>
          {t('settings.close')}
        </Button>
      </CardHeader>
      <CardContent className="space-y-4">
        {isLoading ? (
          <div className="flex items-center gap-2 text-sm text-muted-foreground">
            <Loader2 className="h-4 w-4 animate-spin" />
            {t('settings.loading')}
          </div>
        ) : (
          <>
            <div className="flex items-center justify-between rounded-md border p-3">
              <div>
                <Label htmlFor="assistant-enabled" className="text-sm font-medium">
                  {t('settings.enabled')}
                </Label>
              </div>
              <Switch id="assistant-enabled" checked={enabled} onCheckedChange={setEnabled} />
            </div>

            <div className="grid gap-2">
              <Label htmlFor="assistant-base-url">{t('settings.baseUrl')}</Label>
              <div className="flex items-center gap-2">
                <Server className="h-4 w-4 shrink-0 text-muted-foreground" />
                <Input
                  id="assistant-base-url"
                  value={baseUrl}
                  onChange={(e) => setBaseUrl(e.target.value)}
                  placeholder={t('settings.baseUrlPlaceholder')}
                  autoComplete="off"
                  spellCheck={false}
                />
              </div>
              <p className="text-xs text-muted-foreground">{t('settings.baseUrlHint')}</p>
            </div>

            <div className="grid gap-2">
              <Label htmlFor="assistant-model">{t('settings.model')}</Label>
              <Input
                id="assistant-model"
                value={model}
                onChange={(e) => setModel(e.target.value)}
                placeholder={t('settings.modelPlaceholder')}
                autoComplete="off"
                spellCheck={false}
              />
            </div>

            <div className="grid gap-2">
              <Label htmlFor="assistant-api-key">{t('settings.apiKey')}</Label>
              <div className="flex items-center gap-2">
                <KeyRound className="h-4 w-4 shrink-0 text-muted-foreground" />
                <Input
                  id="assistant-api-key"
                  type="password"
                  value={apiKey}
                  onChange={(e) => setApiKey(e.target.value)}
                  placeholder={
                    config?.apiKeyConfigured
                      ? t('settings.apiKeyConfigured', { masked: config.apiKeyMasked ?? '••••' })
                      : t('settings.apiKeyPlaceholder')
                  }
                  autoComplete="new-password"
                  data-1p-ignore
                />
                {config?.apiKeyConfigured && (
                  <Button variant="outline" size="sm" onClick={handleClearKey} disabled={updateMutation.isPending}>
                    {t('settings.clearKey')}
                  </Button>
                )}
              </div>
              <p className="text-xs text-muted-foreground">{t('settings.apiKeyKeepHint')}</p>
            </div>

            <div className="flex flex-wrap items-center gap-2">
              <Button onClick={handleSave} disabled={updateMutation.isPending}>
                {updateMutation.isPending && <Loader2 className="mr-1 h-4 w-4 animate-spin" />}
                {t('settings.save')}
              </Button>
              <Button variant="outline" onClick={handleTest} disabled={testMutation.isPending}>
                {testMutation.isPending ? (
                  <Loader2 className="mr-1 h-4 w-4 animate-spin" />
                ) : (
                  <PlugZap className="mr-1 h-4 w-4" />
                )}
                {testMutation.isPending ? t('settings.testing') : t('settings.test')}
              </Button>
              {testResult && (
                <span className={`text-sm ${testResult.success ? 'text-green-600' : 'text-destructive'}`}>
                  {testResult.message}
                </span>
              )}
            </div>
          </>
        )}
      </CardContent>
    </Card>
  );
}
