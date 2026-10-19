'use client';

import { useState, useCallback, useMemo } from 'react';
import {
  Brain,
  Users,
  RefreshCw,
  Image as ImageIcon,
  Tag,
  Sparkles,
  AlertCircle,
  Settings,
  FolderOpen,
  Search,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { 
  PersonGrid, 
  AIStatusCard, 
  SemanticSearch, 
  TagsView, 
  ModelDownloadDialog,
  WelcomeGuide,
  EmptyState,
  AIAlbumLayout,
  type ViewMode,
} from '@/components/ai';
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
import { useAIProcessingSignalR } from '@/hooks/useAIProcessingSignalR';
import { PhotoGrid, PhotoViewer, MediaDirectorySetup, MediaScanDialog } from '@/components/media';
import { Pagination } from '@/components/common';
import { toast } from 'sonner';
import { 
  getAuthenticatedThumbnailUrl, 
  sortByScore,
  isValidSearchQuery,
} from '@/lib/ai-utils';
import { validateMergeRequest } from '@/lib/settings-validation';
import { useMediaDirectories } from '@/hooks/useMedia';
import { useIsMobile } from '@/hooks/useMediaQuery';
import { useTranslations } from 'next-intl';

// ============================================================================
// 类型定义
// ============================================================================

/**
 * 照片查看器项目类型
 */
interface PhotoViewerItem {
  id: string;
  name: string;
  thumbnailUrl: string;
  fullUrl: string;
  width: number;
  height: number;
  takenAt?: string;
  tags: string[];
}

// ============================================================================
// 辅助函数
// ============================================================================

/**
 * 将照片数据转换为查看器格式
 */
function convertToViewerPhotos(
  photos: { 
    id: string; 
    name: string; 
    thumbnailUrl: string; 
    width?: number | null; 
    height?: number | null; 
    takenAt?: string | null;
  }[]
): PhotoViewerItem[] {
  return photos.map(p => ({
    id: p.id,
    name: p.name,
    thumbnailUrl: getAuthenticatedThumbnailUrl(p.thumbnailUrl),
    fullUrl: getAuthenticatedThumbnailUrl(p.thumbnailUrl.replace('/thumbnail', '/download')),
    width: p.width || 800,
    height: p.height || 600,
    takenAt: p.takenAt || undefined,
    tags: [] as string[],
  }));
}

/**
 * 获取视图副标题（使用翻译键）
 */
function getViewSubtitle(viewMode: ViewMode, personName: string | null | undefined, t: ReturnType<typeof useTranslations>): string {
  switch (viewMode) {
    case 'persons':
      return t('subtitle.persons');
    case 'person-detail':
      return personName ? t('subtitle.personDetail', { name: personName }) : t('subtitle.personDetailUnnamed');
    case 'search':
      return t('subtitle.search');
    case 'tags':
      return t('subtitle.tags');
    default:
      return '';
  }
}

// ============================================================================
// 主组件
// ============================================================================

/**
 * AI 智能相册页面
 * 
 * 提供人脸识别、语义搜索、自动标签等 AI 功能
 * 集成 SignalR 实时更新、新布局组件和性能优化
 */
export default function AIAlbumPage() {
  const isMobile = useIsMobile();
  const t = useTranslations('ai');
  
  // ============================================================================
  // 状态管理
  // ============================================================================
  
  // 视图状态
  const [viewMode, setViewMode] = useState<ViewMode>('persons');
  const [selectedPersonId, setSelectedPersonId] = useState<string | null>(null);
  const [page, setPage] = useState(1);
  // 人物照片分页（后端支持，之前固定第一页 50 条，超出部分不可达）
  const [personPhotosPage, setPersonPhotosPage] = useState(1);
  
  // 照片查看器状态
  const [viewerOpen, setViewerOpen] = useState(false);
  const [viewerIndex, setViewerIndex] = useState(0);
  const [viewerPhotos, setViewerPhotos] = useState<PhotoViewerItem[]>([]);
  
  // 错误状态
  const [error, setError] = useState<string | null>(null);
  
  // 对话框状态
  const [setupDialogOpen, setSetupDialogOpen] = useState(false);
  const [isWizardMode, setIsWizardMode] = useState(false);
  const [scanDialogOpen, setScanDialogOpen] = useState(false);
  const [modelDialogOpen, setModelDialogOpen] = useState(false);
  
  // 欢迎引导状态（当前未使用，保留以便将来扩展）
  const [showWelcomeGuide] = useState(false);

  // ============================================================================
  // 数据查询 Hooks
  // ============================================================================
  
  const { data: personsData, isLoading: isLoadingPersons, error: personsError } = usePersons(page);
  const { data: aiStatus } = useAIStatus();
  const { data: modelStatus } = useModelStatus();
  const { data: personPhotosData, isLoading: isLoadingPhotos } = usePersonPhotos(
    selectedPersonId || '',
    personPhotosPage,
    50
  );
  const { data: directoriesData, isLoading: isLoadingDirectories } = useMediaDirectories();
  
  const isConfigured = directoriesData?.isConfigured || false;

  // ============================================================================
  // SignalR 实时通知
  // ============================================================================
  
  const {
    connectionState,
    isProcessing: isAIProcessing,
    currentProgress,
  } = useAIProcessingSignalR({
    autoConnect: true,
    onProcessingCompleted: () => {
      // 处理完成后的额外操作
    },
    onNewPersonDetected: () => {
      // 新人物检测后的额外操作
    },
  });

  // ============================================================================
  // 操作 Mutations
  // ============================================================================
  
  const namePerson = useNamePerson();
  const mergePersons = useMergePersons();
  const semanticSearch = useSemanticSearch();
  const processBatch = useProcessBatch();
  const reclusterFaces = useReclusterFaces();

  // ============================================================================
  // 计算属性
  // ============================================================================

  // 检查是否有照片
  const hasPhotos = useMemo(() => {
    return (aiStatus?.totalPhotos ?? 0) > 0;
  }, [aiStatus?.totalPhotos]);

  // 检查是否有模型
  // 注意：后端返回的 Dictionary 键名是 PascalCase（FaceDetection），不是 camelCase
  const hasModels = useMemo(() => {
    if (!modelStatus?.models) return false;
    const models = modelStatus.models as Record<string, boolean>;
    // 同时检查 PascalCase 和 camelCase 键名，以兼容不同的序列化配置
    return models.FaceDetection || models.faceDetection ||
           models.FaceRecognition || models.faceRecognition ||
           models.ClipImage || models.clipImage ||
           models.SemanticSearch || models.semanticSearch;
  }, [modelStatus]);

  // 检查是否有人物
  const hasPersons = useMemo(() => {
    return (personsData?.items?.length ?? 0) > 0;
  }, [personsData?.items?.length]);

  // 是否显示欢迎引导
  const shouldShowWelcomeGuide = useMemo(() => {
    return showWelcomeGuide || (!hasPhotos && !hasPersons && isConfigured);
  }, [showWelcomeGuide, hasPhotos, hasPersons, isConfigured]);

  // 视图副标题
  const viewSubtitle = useMemo(() => {
    return getViewSubtitle(viewMode, personPhotosData?.person?.name, t);
  }, [viewMode, personPhotosData?.person?.name, t]);

  // 人物详情照片列表
  const personDetailPhotos = useMemo(() => {
    if (!personPhotosData?.photos) return [];
    return personPhotosData.photos.map((p) => ({
      id: p.id,
      name: p.name,
      thumbnailUrl: getAuthenticatedThumbnailUrl(p.thumbnailUrl),
      fullUrl: getAuthenticatedThumbnailUrl(p.thumbnailUrl.replace('/thumbnail', '/download')),
      width: p.width || 800,
      height: p.height || 600,
      takenAt: p.takenAt || undefined,
      tags: [],
    }));
  }, [personPhotosData?.photos]);

  // 是否显示分页
  const showPagination = useMemo(() => {
    return viewMode === 'persons' && personsData && personsData.pagination.totalPages > 1;
  }, [viewMode, personsData]);

  // ============================================================================
  // 事件处理函数
  // ============================================================================

  const handlePersonClick = useCallback((id: string) => {
    setSelectedPersonId(id);
    setViewMode('person-detail');
    setPersonPhotosPage(1);
    setError(null);
  }, []);

  const handleNameChange = useCallback(async (id: string, name: string) => {
    try {
      setError(null);
      await namePerson.mutateAsync({ id, name });
      toast.success(t('messages.nameSuccess'));
    } catch (err) {
      const errorMessage = err instanceof Error ? err.message : t('messages.nameFailed');
      setError(errorMessage);
      toast.error(t('messages.nameFailed'));
    }
  }, [namePerson, t]);

  const handleMerge = useCallback(async (personIds: string[], name?: string) => {
    try {
      setError(null);
      const validation = validateMergeRequest({ personIds, name });
      if (!validation.valid) {
        setError(validation.error || t('messages.mergeInvalid'));
        toast.error(validation.error || t('messages.mergeInvalid'));
        return;
      }
      await mergePersons.mutateAsync({ personIds, name });
      toast.success(t('messages.mergeSuccess'));
    } catch (err) {
      const errorMessage = err instanceof Error ? err.message : t('messages.mergeFailed');
      setError(errorMessage);
      toast.error(t('messages.mergeFailed'));
    }
  }, [mergePersons, t]);

  const handleSemanticSearch = useCallback(async (query: string) => {
    try {
      setError(null);
      if (!isValidSearchQuery(query)) {
        toast.error(t('messages.searchInvalid'));
        return [];
      }
      const results = await semanticSearch.mutateAsync({ query, limit: 50 });
      return sortByScore(results);
    } catch (err) {
      const errorMessage = err instanceof Error ? err.message : t('messages.searchFailed');
      setError(errorMessage);
      toast.error(t('messages.searchFailed'));
      return [];
    }
  }, [semanticSearch, t]);

  const handleProcessBatch = useCallback(async () => {
    try {
      setError(null);
      await processBatch.mutateAsync(20);
      toast.success(t('messages.batchStarted'));
    } catch (err) {
      const errorMessage = err instanceof Error ? err.message : t('messages.processFailed');
      setError(errorMessage);
      toast.error(t('messages.processFailed'));
    }
  }, [processBatch, t]);

  const handleRecluster = useCallback(async () => {
    try {
      setError(null);
      await reclusterFaces.mutateAsync();
      toast.success(t('messages.reclusterSuccess'));
    } catch (err) {
      const errorMessage = err instanceof Error ? err.message : t('messages.reclusterFailed');
      setError(errorMessage);
      toast.error(t('messages.reclusterFailed'));
    }
  }, [reclusterFaces, t]);

  const handleBack = useCallback(() => {
    setSelectedPersonId(null);
    setViewMode('persons');
    setError(null);
  }, []);

  const handlePhotoClick = useCallback((
    photoId: string, 
    photos: { 
      id: string; 
      name: string; 
      thumbnailUrl: string; 
      width?: number | null; 
      height?: number | null; 
      takenAt?: string | null;
    }[]
  ) => {
    const index = photos.findIndex(p => p.id === photoId);
    if (index !== -1) {
      const formattedPhotos = convertToViewerPhotos(photos);
      setViewerPhotos(formattedPhotos);
      setViewerIndex(index);
      setViewerOpen(true);
    }
  }, []);

  const handleCloseViewer = useCallback(() => {
    setViewerOpen(false);
  }, []);

  const handleViewModeChange = useCallback((mode: ViewMode) => {
    setViewMode(mode);
    setSelectedPersonId(null);
    setError(null);
  }, []);

  const handleOpenSettings = useCallback(() => {
    setIsWizardMode(false);
    setSetupDialogOpen(true);
  }, []);

  const handleSetupComplete = useCallback(() => {
    setSetupDialogOpen(false);
    setIsWizardMode(false);
    setScanDialogOpen(true);
  }, []);

  // ============================================================================
  // 渲染
  // ============================================================================

  // 加载中
  if (isLoadingDirectories) {
    return (
      <div className="flex flex-col items-center justify-center h-full gap-4">
        <div className="animate-spin h-8 w-8 border-2 border-primary border-t-transparent rounded-full" />
        <p className="text-muted-foreground">{t('page.loading')}</p>
      </div>
    );
  }

  // 未配置目录
  if (!isConfigured && !setupDialogOpen) {
    return (
      <div className="flex flex-col items-center justify-center h-full gap-6">
        <div className="flex flex-col items-center gap-4 text-center">
          <div className="p-4 rounded-full bg-muted">
            <FolderOpen className="h-12 w-12 text-muted-foreground" />
          </div>
          <div>
            <h2 className="text-xl font-semibold mb-2">{t('setup.title')}</h2>
            <p className="text-muted-foreground max-w-md">
              {t('setup.description')}
            </p>
          </div>
        </div>
        <Button onClick={() => { setIsWizardMode(true); setSetupDialogOpen(true); }}>
          <FolderOpen className="mr-2 h-4 w-4" />
          {t('setup.configureButton')}
        </Button>
        <MediaDirectorySetup
          isOpen={setupDialogOpen}
          isWizard={isWizardMode}
          onSave={handleSetupComplete}
          onClose={() => setSetupDialogOpen(false)}
        />
      </div>
    );
  }

  // 渲染侧边栏内容
  const renderSidebar = () => (
    <div className="space-y-4">
      {/* AI 状态卡片 - 集成实时进度 */}
      {aiStatus && (
        <AIStatusCard 
          status={aiStatus} 
          modelStatus={modelStatus}
          realtimeProgress={currentProgress || undefined}
          onDownloadModels={() => setModelDialogOpen(true)}
          onStartProcessing={handleProcessBatch}
        />
      )}
      
      {/* 快捷功能卡片 */}
      <div className="rounded-xl border bg-card p-4">
        <h3 className="font-semibold mb-3 flex items-center gap-2">
          <Sparkles className="w-4 h-4 text-primary" />
          {t('sidebar.aiFeatures')}
        </h3>
        <div className="space-y-2">
          <button
            className={`w-full text-left px-3 py-2 rounded-lg transition-colors text-sm flex items-center gap-2 ${
              viewMode === 'search' ? 'bg-primary/10 text-primary' : 'hover:bg-muted'
            }`}
            onClick={() => handleViewModeChange('search')}
          >
            <Search className="w-4 h-4" />
            {t('sidebar.semanticSearch')}
          </button>
          <button
            className={`w-full text-left px-3 py-2 rounded-lg transition-colors text-sm flex items-center gap-2 ${
              viewMode === 'persons' || viewMode === 'person-detail' ? 'bg-primary/10 text-primary' : 'hover:bg-muted'
            }`}
            onClick={() => handleViewModeChange('persons')}
          >
            <Users className="w-4 h-4" />
            {t('sidebar.personClassification')}
          </button>
          <button
            className={`w-full text-left px-3 py-2 rounded-lg transition-colors text-sm flex items-center gap-2 ${
              viewMode === 'tags' ? 'bg-primary/10 text-primary' : 'hover:bg-muted'
            }`}
            onClick={() => handleViewModeChange('tags')}
          >
            <Tag className="w-4 h-4" />
            {t('sidebar.tagClassification')}
          </button>
        </div>
      </div>

      {/* 连接状态指示器 */}
      <div className="rounded-xl border bg-card p-4">
        <div className="flex items-center justify-between text-sm">
          <span className="text-muted-foreground">{t('sidebar.realtimeConnection')}</span>
          <span className={`flex items-center gap-1 ${
            connectionState === 'connected' ? 'text-green-500' : 
            connectionState === 'connecting' || connectionState === 'reconnecting' ? 'text-yellow-500' : 
            'text-red-500'
          }`}>
            <span className={`w-2 h-2 rounded-full ${
              connectionState === 'connected' ? 'bg-green-500' : 
              connectionState === 'connecting' || connectionState === 'reconnecting' ? 'bg-yellow-500 animate-pulse' : 
              'bg-red-500'
            }`} />
            {connectionState === 'connected' ? t('status.connected') : 
             connectionState === 'connecting' ? t('status.connecting') : 
             connectionState === 'reconnecting' ? t('status.reconnecting') : t('status.disconnected')}
          </span>
        </div>
      </div>
    </div>
  );

  // 渲染头部操作按钮
  const renderHeaderActions = () => (
    <div className="flex items-center gap-2">
      {viewMode === 'persons' && (
        <>
          <Button
            variant="outline"
            size={isMobile ? 'icon' : 'default'}
            onClick={() => handleViewModeChange('search')}
          >
            <Sparkles className="w-4 h-4" />
            {!isMobile && <span className="ml-2">{t('actions.semanticSearch')}</span>}
          </Button>
          <Button
            variant="outline"
            size={isMobile ? 'icon' : 'default'}
            onClick={handleRecluster}
            disabled={reclusterFaces.isPending}
          >
            <RefreshCw className={`w-4 h-4 ${reclusterFaces.isPending ? 'animate-spin' : ''}`} />
            {!isMobile && <span className="ml-2">{t('actions.recluster')}</span>}
          </Button>
          <Button
            size={isMobile ? 'icon' : 'default'}
            onClick={handleProcessBatch}
            disabled={processBatch.isPending || isAIProcessing}
          >
            <Brain className={`w-4 h-4 ${processBatch.isPending || isAIProcessing ? 'animate-pulse' : ''}`} />
            {!isMobile && <span className="ml-2">{t('actions.processPhotos')}</span>}
          </Button>
          <Button 
            variant="outline" 
            size="icon" 
            onClick={() => setScanDialogOpen(true)} 
            title={t('actions.scanMedia')}
          >
            <RefreshCw className="h-4 w-4" />
          </Button>
          <Button 
            variant="outline" 
            size="icon" 
            onClick={handleOpenSettings} 
            title={t('actions.directorySettings')}
          >
            <Settings className="h-4 w-4" />
          </Button>
        </>
      )}
      {(viewMode === 'search' || viewMode === 'tags') && (
        <Button variant="outline" onClick={() => handleViewModeChange('persons')}>
          <Users className="w-4 h-4 mr-2" />
          {t('actions.personList')}
        </Button>
      )}
    </div>
  );

  // 渲染主内容
  const renderMainContent = () => {
    // 显示欢迎引导
    if (shouldShowWelcomeGuide && viewMode === 'persons') {
      return (
        <div className="p-6">
          <WelcomeGuide
            hasPhotos={hasPhotos}
            hasModels={hasModels}
            hasPersons={hasPersons}
            onUploadPhotos={() => {/* 导航到文件管理 */}}
            onDownloadModels={() => setModelDialogOpen(true)}
            onStartProcessing={handleProcessBatch}
          />
        </div>
      );
    }

    return (
      <div className="p-6">
        {/* 错误提示 */}
        {(error || personsError) && (
          <Alert variant="destructive" className="mb-4">
            <AlertCircle className="h-4 w-4" />
            <AlertDescription>
              {error || (personsError instanceof Error ? personsError.message : t('page.loadDataFailed'))}
            </AlertDescription>
          </Alert>
        )}

        {/* 人物列表视图 */}
        {viewMode === 'persons' && (
          <>
            {!hasPersons && !isLoadingPersons ? (
              <EmptyState
                type="no-persons"
                action={{
                  label: t('empty.processPhotos'),
                  onClick: handleProcessBatch,
                }}
              />
            ) : (
              <PersonGrid
                persons={personsData?.items || []}
                onPersonClick={handlePersonClick}
                onNameChange={handleNameChange}
                onMerge={handleMerge}
                isLoading={isLoadingPersons}
                enableVirtualization={(personsData?.items?.length ?? 0) > 50}
              />
            )}
          </>
        )}

        {/* 人物详情视图 */}
        {viewMode === 'person-detail' && (
          <div>
            {isLoadingPhotos ? (
              <div className="grid grid-cols-2 sm:grid-cols-3 md:grid-cols-4 gap-4">
                {Array.from({ length: 12 }).map((_, i) => (
                  <div key={i} className="aspect-square rounded-lg bg-muted animate-pulse" />
                ))}
              </div>
            ) : personDetailPhotos.length > 0 ? (
              <>
                <PhotoGrid
                  photos={personDetailPhotos}
                  onPhotoClick={(photo) => {
                    if (personPhotosData?.photos) {
                      handlePhotoClick(photo.id, personPhotosData.photos);
                    }
                  }}
                />
                {personPhotosData && personPhotosData.pagination.totalPages > 1 && (
                  <Pagination
                    page={personPhotosData.pagination.page}
                    totalPages={personPhotosData.pagination.totalPages}
                    total={personPhotosData.pagination.total}
                    isFetching={isLoadingPhotos}
                    onPageChange={setPersonPhotosPage}
                  />
                )}
              </>
            ) : (
              <EmptyState type="no-photos" />
            )}
          </div>
        )}

        {/* 语义搜索视图 */}
        {viewMode === 'search' && (
          <>
            {!hasModels ? (
              <EmptyState
                type="no-models"
                action={{
                  label: t('actions.downloadModels'),
                  onClick: () => setModelDialogOpen(true),
                }}
              />
            ) : (
              <SemanticSearch
                onSearch={handleSemanticSearch}
                onResultClick={(id: string) => {
                  const results = semanticSearch.data || [];
                  const photos = results.map(r => ({
                    id: r.id,
                    name: r.name,
                    thumbnailUrl: r.thumbnailUrl,
                    width: 800,
                    height: 600,
                    takenAt: r.takenAt,
                  }));
                  handlePhotoClick(id, photos);
                }}
              />
            )}
          </>
        )}

        {/* 标签分类视图 */}
        {viewMode === 'tags' && (
          <TagsView
            onTagClick={handleSemanticSearch}
            onResultClick={(id: string) => {
              const results = semanticSearch.data || [];
              const photos = results.map(r => ({
                id: r.id,
                name: r.name,
                thumbnailUrl: r.thumbnailUrl,
                width: 800,
                height: 600,
                takenAt: r.takenAt,
              }));
              handlePhotoClick(id, photos);
            }}
          />
        )}

        {/* 分页 */}
        {showPagination && personsData && (
          <Pagination
            page={page}
            totalPages={personsData.pagination.totalPages}
            total={personsData.pagination.total}
            onPageChange={setPage}
          />
        )}
      </div>
    );
  };

  return (
    <>
      <AIAlbumLayout
        viewMode={viewMode}
        onViewModeChange={handleViewModeChange}
        showBackButton={viewMode === 'person-detail'}
        onBack={handleBack}
        title={t('title')}
        subtitle={viewSubtitle}
        sidebar={renderSidebar()}
        header={renderHeaderActions()}
      >
        {renderMainContent()}
      </AIAlbumLayout>

      {/* 照片查看器 */}
      <PhotoViewer
        photos={viewerPhotos}
        initialIndex={viewerIndex}
        isOpen={viewerOpen}
        onClose={handleCloseViewer}
      />

      {/* 目录配置对话框 */}
      <MediaDirectorySetup
        isOpen={setupDialogOpen}
        isWizard={isWizardMode}
        onSave={handleSetupComplete}
        onClose={() => setSetupDialogOpen(false)}
      />

      {/* 扫描对话框 */}
      <MediaScanDialog
        isOpen={scanDialogOpen}
        onClose={() => setScanDialogOpen(false)}
        onComplete={() => {}}
      />

      {/* 模型下载对话框 */}
      <ModelDownloadDialog
        open={modelDialogOpen}
        onOpenChange={setModelDialogOpen}
      />
    </>
  );
}
