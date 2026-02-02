'use client';

import { useState } from 'react';
import {
  Brain,
  Users,
  Search,
  RefreshCw,
  ChevronLeft,
  Image as ImageIcon,
  Tag,
  Sparkles,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { PersonGrid, AIStatusCard, SemanticSearch, TagsView } from '@/components/ai';
import {
  usePersons,
  usePersonPhotos,
  useAIStatus,
  useModelStatus,
  useNamePerson,
  useMergePersons,
  useSemanticSearch,
  useProcessBatch,
  useReclusterFaces,
} from '@/hooks/useAI';
import { PhotoGrid, PhotoViewer } from '@/components/media';
import { toast } from 'sonner';
import { getAccessToken } from '@/lib/api';
import { API_BASE_URL } from '@/lib/constants';

type ViewMode = 'persons' | 'person-detail' | 'search' | 'tags';

// 生成带认证 token 的缩略图 URL
function getAuthenticatedThumbnailUrl(thumbnailUrl: string): string {
  const token = getAccessToken();
  if (!token) return thumbnailUrl;
  
  // 如果是相对路径，添加 API 基础 URL
  const fullUrl = thumbnailUrl.startsWith('/') 
    ? `${API_BASE_URL}${thumbnailUrl.replace('/api/v1', '')}` 
    : thumbnailUrl;
  
  // 添加 token 参数
  const separator = fullUrl.includes('?') ? '&' : '?';
  return `${fullUrl}${separator}token=${encodeURIComponent(token)}`;
}

/**
 * AI 智能相册页面
 * 提供人脸识别、语义搜索、自动标签等 AI 功能
 * Requirements: 9.3, 9.4, 9.5, 9.6
 */
export default function AIAlbumPage() {
  const [viewMode, setViewMode] = useState<ViewMode>('persons');
  const [selectedPersonId, setSelectedPersonId] = useState<string | null>(null);
  const [page, setPage] = useState(1);
  
  // 照片查看器状态
  const [viewerOpen, setViewerOpen] = useState(false);
  const [viewerIndex, setViewerIndex] = useState(0);
  const [viewerPhotos, setViewerPhotos] = useState<{ id: string; name: string; thumbnailUrl: string; fullUrl: string; width: number; height: number; takenAt?: string; tags: string[] }[]>([]);

  // 数据查询
  const { data: personsData, isLoading: isLoadingPersons } = usePersons(page);
  const { data: aiStatus } = useAIStatus();
  const { data: modelStatus } = useModelStatus();
  const { data: personPhotosData, isLoading: isLoadingPhotos } = usePersonPhotos(
    selectedPersonId || '',
    1,
    50
  );

  // 操作
  const namePerson = useNamePerson();
  const mergePersons = useMergePersons();
  const semanticSearch = useSemanticSearch();
  const processBatch = useProcessBatch();
  const reclusterFaces = useReclusterFaces();

  // 处理人物点击
  const handlePersonClick = (id: string) => {
    setSelectedPersonId(id);
    setViewMode('person-detail');
  };

  // 处理人物命名
  const handleNameChange = async (id: string, name: string) => {
    try {
      await namePerson.mutateAsync({ id, name });
      toast.success('人物命名成功');
    } catch {
      toast.error('命名失败');
    }
  };

  // 处理人物合并
  const handleMerge = async (personIds: string[], name?: string) => {
    try {
      await mergePersons.mutateAsync({ personIds, name });
      toast.success('人物合并成功');
    } catch {
      toast.error('合并失败');
    }
  };

  // 处理语义搜索
  const handleSemanticSearch = async (query: string) => {
    return await semanticSearch.mutateAsync({ query, limit: 50 });
  };

  // 处理批量处理
  const handleProcessBatch = async () => {
    try {
      await processBatch.mutateAsync(20);
      toast.success('批量处理已启动');
    } catch {
      toast.error('处理失败');
    }
  };

  // 处理重新聚类
  const handleRecluster = async () => {
    try {
      await reclusterFaces.mutateAsync();
      toast.success('人脸重新聚类完成');
    } catch {
      toast.error('聚类失败');
    }
  };

  // 返回人物列表
  const handleBack = () => {
    setSelectedPersonId(null);
    setViewMode('persons');
  };

  // 打开照片查看器
  const handlePhotoClick = (photoId: string, photos: { id: string; name: string; thumbnailUrl: string; width?: number | null; height?: number | null; takenAt?: string | null }[]) => {
    const index = photos.findIndex(p => p.id === photoId);
    if (index !== -1) {
      const formattedPhotos = photos.map(p => ({
        id: p.id,
        name: p.name,
        thumbnailUrl: getAuthenticatedThumbnailUrl(p.thumbnailUrl),
        fullUrl: getAuthenticatedThumbnailUrl(p.thumbnailUrl.replace('/thumbnail', '/download')),
        width: p.width || 800,
        height: p.height || 600,
        takenAt: p.takenAt || undefined,
        tags: [] as string[],
      }));
      setViewerPhotos(formattedPhotos);
      setViewerIndex(index);
      setViewerOpen(true);
    }
  };

  // 获取视图标题
  const getViewTitle = () => {
    switch (viewMode) {
      case 'persons':
        return '自动识别照片中的人物';
      case 'person-detail':
        return personPhotosData?.person?.name 
          ? `${personPhotosData.person.name} 的照片`
          : '未命名人物的照片';
      case 'search':
        return '使用自然语言搜索照片';
      case 'tags':
        return '按标签浏览照片';
      default:
        return '';
    }
  };

  return (
    <div className="flex flex-col gap-6">
      {/* 页面标题 */}
      <div className="flex items-center justify-between">
        <div className="flex items-center gap-4">
          {viewMode !== 'persons' && (
            <Button variant="ghost" size="icon" onClick={handleBack}>
              <ChevronLeft className="w-5 h-5" />
            </Button>
          )}
          <div>
            <h1 className="text-2xl font-bold flex items-center gap-2">
              <Brain className="w-7 h-7 text-primary" />
              AI 智能相册
            </h1>
            <p className="text-muted-foreground text-sm">
              {getViewTitle()}
            </p>
          </div>
        </div>

        <div className="flex items-center gap-2">
          {viewMode === 'persons' && (
            <>
              <Button
                variant="outline"
                onClick={() => setViewMode('search')}
              >
                <Sparkles className="w-4 h-4 mr-2" />
                语义搜索
              </Button>
              <Button
                variant="outline"
                onClick={handleRecluster}
                disabled={reclusterFaces.isPending}
              >
                <RefreshCw
                  className={`w-4 h-4 mr-2 ${
                    reclusterFaces.isPending ? 'animate-spin' : ''
                  }`}
                />
                重新聚类
              </Button>
              <Button
                onClick={handleProcessBatch}
                disabled={processBatch.isPending}
              >
                <Brain
                  className={`w-4 h-4 mr-2 ${
                    processBatch.isPending ? 'animate-pulse' : ''
                  }`}
                />
                处理照片
              </Button>
            </>
          )}
          {(viewMode === 'search' || viewMode === 'tags') && (
            <>
              <Button variant="outline" onClick={() => setViewMode('persons')}>
                <Users className="w-4 h-4 mr-2" />
                人物列表
              </Button>
              {viewMode === 'search' && (
                <Button variant="outline" onClick={() => setViewMode('tags')}>
                  <Tag className="w-4 h-4 mr-2" />
                  标签分类
                </Button>
              )}
              {viewMode === 'tags' && (
                <Button variant="outline" onClick={() => setViewMode('search')}>
                  <Sparkles className="w-4 h-4 mr-2" />
                  语义搜索
                </Button>
              )}
            </>
          )}
        </div>
      </div>

      {/* 主内容区域 */}
      <div className="grid grid-cols-1 lg:grid-cols-4 gap-6">
        {/* 左侧内容 */}
        <div className="lg:col-span-3">
          {viewMode === 'persons' && (
            <PersonGrid
              persons={personsData?.items || []}
              onPersonClick={handlePersonClick}
              onNameChange={handleNameChange}
              onMerge={handleMerge}
              isLoading={isLoadingPersons}
            />
          )}

          {viewMode === 'person-detail' && (
            <div>
              {isLoadingPhotos ? (
                <div className="grid grid-cols-2 sm:grid-cols-3 md:grid-cols-4 gap-4">
                  {Array.from({ length: 12 }).map((_, i) => (
                    <div
                      key={i}
                      className="aspect-square rounded-lg bg-muted animate-pulse"
                    />
                  ))}
                </div>
              ) : personPhotosData?.photos && personPhotosData.photos.length > 0 ? (
                <PhotoGrid
                  photos={personPhotosData.photos.map((p) => ({
                    id: p.id,
                    name: p.name,
                    thumbnailUrl: getAuthenticatedThumbnailUrl(p.thumbnailUrl),
                    fullUrl: getAuthenticatedThumbnailUrl(p.thumbnailUrl.replace('/thumbnail', '/download')),
                    width: p.width || 800,
                    height: p.height || 600,
                    takenAt: p.takenAt || undefined,
                    tags: [],
                  }))}
                  onPhotoClick={(photo) => {
                    handlePhotoClick(photo.id, personPhotosData.photos);
                  }}
                />
              ) : (
                <div className="text-center py-16">
                  <ImageIcon className="w-16 h-16 text-muted-foreground mx-auto mb-4" />
                  <p className="text-muted-foreground">暂无照片</p>
                </div>
              )}
            </div>
          )}

          {viewMode === 'search' && (
            <SemanticSearch
              onSearch={handleSemanticSearch}
              onResultClick={(id: string) => {
                // 打开照片查看器
                const results = semanticSearch.data || [];
                const photos = results.map(r => ({
                  id: r.id,
                  name: r.name,
                  thumbnailUrl: getAuthenticatedThumbnailUrl(r.thumbnailUrl),
                  width: 800,
                  height: 600,
                  takenAt: r.takenAt,
                }));
                handlePhotoClick(id, photos);
              }}
            />
          )}

          {viewMode === 'tags' && (
            <TagsView
              onTagClick={handleSemanticSearch}
              onResultClick={(id: string) => {
                // 打开照片查看器
                const results = semanticSearch.data || [];
                const photos = results.map(r => ({
                  id: r.id,
                  name: r.name,
                  thumbnailUrl: getAuthenticatedThumbnailUrl(r.thumbnailUrl),
                  width: 800,
                  height: 600,
                  takenAt: r.takenAt,
                }));
                handlePhotoClick(id, photos);
              }}
            />
          )}
        </div>

        {/* 右侧状态卡片 */}
        <div className="lg:col-span-1 space-y-4">
          {aiStatus && (
            <AIStatusCard status={aiStatus} modelStatus={modelStatus} />
          )}
          
          {/* 快捷功能卡片 */}
          <div className="rounded-xl border bg-card p-4">
            <h3 className="font-semibold mb-3 flex items-center gap-2">
              <Sparkles className="w-4 h-4 text-primary" />
              AI 功能
            </h3>
            <div className="space-y-2">
              <button
                className={`w-full text-left px-3 py-2 rounded-lg transition-colors text-sm flex items-center gap-2 ${
                  viewMode === 'search' ? 'bg-primary/10 text-primary' : 'hover:bg-muted'
                }`}
                onClick={() => setViewMode('search')}
              >
                <Search className="w-4 h-4" />
                语义搜索照片
              </button>
              <button
                className={`w-full text-left px-3 py-2 rounded-lg transition-colors text-sm flex items-center gap-2 ${
                  viewMode === 'persons' || viewMode === 'person-detail' ? 'bg-primary/10 text-primary' : 'hover:bg-muted'
                }`}
                onClick={() => setViewMode('persons')}
              >
                <Users className="w-4 h-4" />
                人物分类
              </button>
              <button
                className={`w-full text-left px-3 py-2 rounded-lg transition-colors text-sm flex items-center gap-2 ${
                  viewMode === 'tags' ? 'bg-primary/10 text-primary' : 'hover:bg-muted'
                }`}
                onClick={() => setViewMode('tags')}
              >
                <Tag className="w-4 h-4" />
                标签分类
              </button>
            </div>
          </div>

          {/* 搜索建议 */}
          {viewMode === 'search' && (
            <div className="rounded-xl border bg-card p-4">
              <h3 className="font-semibold mb-3 flex items-center gap-2">
                <Tag className="w-4 h-4 text-primary" />
                搜索建议
              </h3>
              <div className="flex flex-wrap gap-2">
                {['海边日落', '生日蛋糕', '家庭聚会', '宠物', '城市夜景', '自然风光', '美食', '旅行'].map(
                  (suggestion) => (
                    <button
                      key={suggestion}
                      className="px-2 py-1 rounded-full bg-muted text-xs hover:bg-primary/10 hover:text-primary transition-colors"
                      onClick={() => {
                        handleSemanticSearch(suggestion);
                      }}
                    >
                      {suggestion}
                    </button>
                  )
                )}
              </div>
            </div>
          )}
        </div>
      </div>

      {/* 分页 */}
      {viewMode === 'persons' && personsData && personsData.pagination.totalPages > 1 && (
        <div className="flex justify-center gap-2">
          <Button
            variant="outline"
            disabled={page === 1}
            onClick={() => setPage((p) => p - 1)}
          >
            上一页
          </Button>
          <span className="flex items-center px-4 text-sm text-muted-foreground">
            {page} / {personsData.pagination.totalPages}
          </span>
          <Button
            variant="outline"
            disabled={page === personsData.pagination.totalPages}
            onClick={() => setPage((p) => p + 1)}
          >
            下一页
          </Button>
        </div>
      )}

      {/* 照片查看器 */}
      <PhotoViewer
        photos={viewerPhotos}
        initialIndex={viewerIndex}
        isOpen={viewerOpen}
        onClose={() => setViewerOpen(false)}
      />
    </div>
  );
}
