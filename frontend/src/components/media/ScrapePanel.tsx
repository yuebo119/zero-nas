'use client';

import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslations } from 'next-intl';
import { api } from '@/lib/api';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Card, CardContent } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Clapperboard, Search, Loader2, CheckCircle2, AlertCircle, Star } from 'lucide-react';

/** TMDB 搜索结果（对应后端 TmdbSearchResult） */
interface TmdbSearchResult {
  tmdbId: number;
  title: string;
  releaseDate: string | null;
  posterPath: string | null;
  voteAverage: number;
  mediaKind: string;
}

interface ScrapeSearchResponse {
  parsedTitle: string;
  parsedYear: number | null;
  candidates: TmdbSearchResult[];
}

const TMDB_IMAGE_BASE = 'https://image.tmdb.org/t/p/w200';

/** 刮削配置状态 */
function useScrapeStatus() {
  return useQuery({
    queryKey: ['media', 'scrape', 'status'] as const,
    queryFn: async () => {
      const response = await api.get<{ data: { configured: boolean } }>('/media/scrape/status');
      return response.data.data;
    },
  });
}

/** 按文件名搜索匹配影片 */
function useScrapeSearch() {
  return useMutation({
    mutationFn: async (fileName: string): Promise<ScrapeSearchResponse> => {
      const response = await api.post<{ data: ScrapeSearchResponse }>('/media/scrape/search', { fileName });
      return response.data.data;
    },
  });
}

/** 应用刮削结果 */
function useApplyScrape() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (request: { fileId: string; tmdbId: number; mediaKind: string }) => {
      await api.post('/media/scrape/apply', request);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['media'] });
    },
  });
}

/** 保存 TMDB API Key（管理员） */
function useSaveScrapeKey() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (apiKey: string) => {
      await api.put('/media/scrape/settings', { apiKey });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['media', 'scrape', 'status'] });
    },
  });
}

/** 批量补刮缺失元数据的视频 */
function useBatchScrape() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (): Promise<{ scraped: number }> => {
      const response = await api.post<{ data: { scraped: number } }>('/media/scrape/batch?limit=50');
      return response.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['media'] });
    },
  });
}

interface ScrapePanelProps {
  /** 当前选中的视频（文件名与 fileId 用于搜索/应用） */
  target: { fileId: string; fileName: string } | null;
}

/**
 * 影视刮削面板
 * 从一个视频文件名出发：解析标题 → TMDB 搜索 → 选择候选 → 写入元数据
 */
export function ScrapePanel({ target }: ScrapePanelProps) {
  const t = useTranslations('media.scrape');
  const { data: status } = useScrapeStatus();
  const search = useScrapeSearch();
  const apply = useApplyScrape();
  const batch = useBatchScrape();
  const saveKey = useSaveScrapeKey();

  const [manualQuery, setManualQuery] = useState('');
  const [applied, setApplied] = useState<number | null>(null);
  const [apiKey, setApiKey] = useState('');

  const runSearch = (query: string) => {
    setApplied(null);
    search.mutate(query);
  };

  const handleApply = async (candidate: TmdbSearchResult) => {
    if (!target) return;
    await apply.mutateAsync({
      fileId: target.fileId,
      tmdbId: candidate.tmdbId,
      mediaKind: candidate.mediaKind,
    });
    setApplied(candidate.tmdbId);
  };

  if (status && !status.configured) {
    return (
      <div className="space-y-3">
        <div className="flex items-start gap-2 rounded-md border border-amber-500/40 bg-amber-500/10 p-3 text-sm text-amber-700 dark:text-amber-400">
          <AlertCircle className="h-4 w-4 mt-0.5 shrink-0" />
          <span>{t('notConfigured')}</span>
        </div>
        <div className="flex gap-2">
          <Input
            type="password"
            value={apiKey}
            onChange={(e) => setApiKey(e.target.value)}
            placeholder={t('apiKeyPlaceholder')}
            autoComplete="new-password"
            data-1p-ignore
          />
          <Button onClick={() => saveKey.mutate(apiKey.trim())} disabled={!apiKey.trim() || saveKey.isPending}>
            {saveKey.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : t('saveKey')}
          </Button>
        </div>
        <p className="text-xs text-muted-foreground">{t('apiKeyHint')}</p>
      </div>
    );
  }

  return (
    <div className="space-y-4">
      <div className="flex items-center justify-between">
        <div>
          <p className="text-sm text-muted-foreground">{t('description')}</p>
          {target && (
            <p className="text-xs text-muted-foreground mt-1">
              {t('target', { name: target.fileName })}
            </p>
          )}
        </div>
        <Button
          size="sm"
          variant="outline"
          onClick={() => batch.mutate()}
          disabled={batch.isPending}
        >
          {batch.isPending ? (
            <Loader2 className="h-4 w-4 mr-1 animate-spin" />
          ) : (
            <Clapperboard className="h-4 w-4 mr-1" />
          )}
          {t('batch')}
        </Button>
      </div>

      {batch.isSuccess && (
        <p className="text-sm text-green-600">
          {t('batchDone', { count: batch.data?.scraped ?? 0 })}
        </p>
      )}

      {/* 搜索区：默认用文件名解析结果，也可手输 */}
      <div className="flex gap-2">
        <Input
          value={manualQuery}
          onChange={(e) => setManualQuery(e.target.value)}
          placeholder={target ? target.fileName : t('searchPlaceholder')}
          onKeyDown={(e) => {
            if (e.key === 'Enter') runSearch(manualQuery || target?.fileName || '');
          }}
        />
        <Button
          onClick={() => runSearch(manualQuery || target?.fileName || '')}
          disabled={search.isPending || (!manualQuery && !target)}
        >
          {search.isPending ? (
            <Loader2 className="h-4 w-4 animate-spin" />
          ) : (
            <Search className="h-4 w-4" />
          )}
        </Button>
      </div>

      {search.isError && (
        <p className="text-sm text-destructive">
          {search.error instanceof Error ? search.error.message : t('searchFailed')}
        </p>
      )}

      {search.isSuccess && (
        <div className="space-y-3">
          <p className="text-sm text-muted-foreground">
            {t('parsed', {
              title: search.data.parsedTitle,
              year: search.data.parsedYear ?? '—',
            })}
          </p>

          {search.data.candidates.length === 0 ? (
            <p className="text-sm text-muted-foreground">{t('noResults')}</p>
          ) : (
            <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
              {search.data.candidates.map((candidate) => (
                <Card key={`${candidate.mediaKind}-${candidate.tmdbId}`}>
                  <CardContent className="p-3 flex gap-3">
                    {candidate.posterPath ? (
                      // eslint-disable-next-line @next/next/no-img-element
                      <img
                        src={`${TMDB_IMAGE_BASE}${candidate.posterPath}`}
                        alt={candidate.title}
                        className="w-16 h-24 object-cover rounded"
                      />
                    ) : (
                      <div className="w-16 h-24 bg-muted rounded flex items-center justify-center">
                        <Clapperboard className="h-6 w-6 text-muted-foreground/50" />
                      </div>
                    )}
                    <div className="flex-1 min-w-0">
                      <p className="text-sm font-medium truncate">{candidate.title}</p>
                      <div className="flex items-center gap-2 mt-1">
                        <Badge variant="outline" className="text-xs">
                          {candidate.mediaKind === 'movie' ? t('movie') : t('tv')}
                        </Badge>
                        <span className="text-xs text-muted-foreground">
                          {candidate.releaseDate ?? '—'}
                        </span>
                      </div>
                      <p className="text-xs text-muted-foreground mt-1 flex items-center gap-1">
                        <Star className="h-3 w-3" />
                        {candidate.voteAverage.toFixed(1)}
                      </p>
                      <div className="mt-2">
                        {applied === candidate.tmdbId ? (
                          <span className="text-xs text-green-600 flex items-center gap-1">
                            <CheckCircle2 className="h-3.5 w-3.5" />
                            {t('applied')}
                          </span>
                        ) : (
                          <Button
                            size="sm"
                            variant="outline"
                            className="h-7 text-xs"
                            onClick={() => handleApply(candidate)}
                            disabled={!target || apply.isPending}
                            title={!target ? t('selectVideoFirst') : undefined}
                          >
                            {t('apply')}
                          </Button>
                        )}
                      </div>
                    </div>
                  </CardContent>
                </Card>
              ))}
            </div>
          )}
        </div>
      )}
    </div>
  );
}

/**
 * 刮削入口对话框（媒体页按钮触发）
 */
export function ScrapeDialog({
  open,
  onOpenChange,
  target,
}: {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  target: { fileId: string; fileName: string } | null;
}) {
  const t = useTranslations('media.scrape');
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-2xl max-h-[80vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <Clapperboard className="h-5 w-5" />
            {t('title')}
          </DialogTitle>
          <DialogDescription>{t('dialogDescription')}</DialogDescription>
        </DialogHeader>
        <ScrapePanel target={target} />
        <DialogFooter>
          <Button variant="outline" onClick={() => onOpenChange(false)}>
            {t('close')}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
