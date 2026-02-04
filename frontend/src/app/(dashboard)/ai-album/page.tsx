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
import { toast } from 'sonner';
import { 
  getAuthenticatedThumbnailUrl, 
  sortByScore,
  isValidSearchQuery,
} from '@/lib/ai-utils';
import { validateMergeRequest } from '@/lib/settings-validation';
import { useMediaDirectories } from '@/hooks/useMedia';
import { useIsMobile } from '@/hooks/useMediaQuery';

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
 * 获取视图副标题
 */
function getViewSubtitle(viewMode: ViewMode, personName?: string | null): string {
  switch (viewMode) {
    case 'persons':
      return '自动识别照片中的人物';
    case 'person-detail':
      return personName ? `${personName} 的照片` : '未命名人物的照片';
    case 'search':
      return '使用自然语言搜索照片';
    case 'tags':
      return '按标签浏览照片';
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
  
  // ============================================================================
  // 状态管理
  // ============================================================================
  
  // 视图状态
  const [viewMode, setViewMode] = useState<ViewMode>('persons');
  const [selectedPersonId, setSelectedPersonId] = useState<string | null>(null);
  const [page, setPage] = useState(1);
  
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
    1,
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
    return getViewSubtitle(viewMode, personPhotosData?.person?.name);
  }, [viewMode, personPhotosData?.person?.name]);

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
    setError(null);
  }, []);

  const handleNameChange = useCallback(async (id: string, name: string) => {
    try {
      setError(null);
      await namePerson.mutateAsync({ id, name });
      toast.success('人物命名成功');
    } catch (err) {
      const errorMessage = err instanceof Error ? err.message : '命名失败';
      setError(errorMessage);
      toast.error('命名失败');
    }
  }, [namePerson]);

  const handleMerge = useCallback(async (personIds: string[], name?: string) => {
    try {
      setError(null);
      const validation = validateMergeRequest({ personIds, name });
      if (!validation.valid) {
        setError(validation.error || '合并请求无效');
        toast.error(validation.error || '合并请求无效');
        return;
      }
      await mergePersons.mutateAsync({ personIds, name });
      toast.success('人物合并成功');
    } catch (err) {
      const errorMessage = err instanceof Error ? err.message : '合并失败';
      setError(errorMessage);
      toast.error('合并失败');
    }
  }, [mergePersons]);

  const handleSemanticSearch = useCallback(async (query: string) => {
    try {
      setError(null);
      if (!isValidSearchQuery(query)) {
        toast.error('请输入有效的搜索词');
        return [];
      }
      const results = await semanticSearch.mutateAsync({ query, limit: 50 });
      return sortByScore(results);
    } catch (err) {
      const errorMessage = err instanceof Error ? err.message : '搜索失败';
      setError(errorMessage);
      toast.error('搜索失败，请稍后重试');
      return [];
    }
  }, [semanticSearch]);

  const handleProcessBatch = useCallback(async () => {
    try {
      setError(null);
      await processBatch.mutateAsync(20);
      toast.success('批量处理已启动');
    } catch (err) {
      const errorMessage = err instanceof Error ? err.message : '处理失败';
      setError(errorMessage);
      toast.error('处理失败');
    }
  }, [processBatch]);

  const handleRecluster = useCallback(async () => {
    try {
      setError(null);
      await reclusterFaces.mutateAsync();
      toast.success('人脸重新聚类完成');
    } catch (err) {
      const errorMessage = err instanceof Error ? err.message : '聚类失败';
      setError(errorMessage);
      toast.error('聚类失败');
    }
  }, [reclusterFaces]);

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
        <p className="text-muted-foreground">加载中...</p>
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
            <h2 className="text-xl font-semibold mb-2">配置媒体目录</h2>
            <p className="text-muted-foreground max-w-md">
              在开始使用 AI 智能相册之前，请先配置媒体文件存储目录。
            </p>
          </div>
        </div>
        <Button onClick={() => { setIsWizardMode(true); setSetupDialogOpen(true); }}>
          <FolderOpen className="mr-2 h-4 w-4" />
          配置媒体目录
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
          AI 功能
        </h3>
        <div className="space-y-2">
          <button
            className={`w-full text-left px-3 py-2 rounded-lg transition-colors text-sm flex items-center gap-2 ${
              viewMode === 'search' ? 'bg-primary/10 text-primary' : 'hover:bg-muted'
            }`}
            onClick={() => handleViewModeChange('search')}
          >
            <Search className="w-4 h-4" />
            语义搜索照片
          </button>
          <button
            className={`w-full text-left px-3 py-2 rounded-lg transition-colors text-sm flex items-center gap-2 ${
              viewMode === 'persons' || viewMode === 'person-detail' ? 'bg-primary/10 text-primary' : 'hover:bg-muted'
            }`}
            onClick={() => handleViewModeChange('persons')}
          >
            <Users className="w-4 h-4" />
            人物分类
          </button>
          <button
            className={`w-full text-left px-3 py-2 rounded-lg transition-colors text-sm flex items-center gap-2 ${
              viewMode === 'tags' ? 'bg-primary/10 text-primary' : 'hover:bg-muted'
            }`}
            onClick={() => handleViewModeChange('tags')}
          >
            <Tag className="w-4 h-4" />
            标签分类
          </button>
        </div>
      </div>

      {/* 连接状态指示器 */}
      <div className="rounded-xl border bg-card p-4">
        <div className="flex items-center justify-between text-sm">
          <span className="text-muted-foreground">实时连接</span>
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
            {connectionState === 'connected' ? '已连接' : 
             connectionState === 'connecting' ? '连接中' : 
             connectionState === 'reconnecting' ? '重连中' : '未连接'}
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
            {!isMobile && <span className="ml-2">语义搜索</span>}
          </Button>
          <Button
            variant="outline"
            size={isMobile ? 'icon' : 'default'}
            onClick={handleRecluster}
            disabled={reclusterFaces.isPending}
          >
            <RefreshCw className={`w-4 h-4 ${reclusterFaces.isPending ? 'animate-spin' : ''}`} />
            {!isMobile && <span className="ml-2">重新聚类</span>}
          </Button>
          <Button
            size={isMobile ? 'icon' : 'default'}
            onClick={handleProcessBatch}
            disabled={processBatch.isPending || isAIProcessing}
          >
            <Brain className={`w-4 h-4 ${processBatch.isPending || isAIProcessing ? 'animate-pulse' : ''}`} />
            {!isMobile && <span className="ml-2">处理照片</span>}
          </Button>
          <Button 
            variant="outline" 
            size="icon" 
            onClick={() => setScanDialogOpen(true)} 
            title="扫描媒体文件"
          >
            <RefreshCw className="h-4 w-4" />
          </Button>
          <Button 
            variant="outline" 
            size="icon" 
            onClick={handleOpenSettings} 
            title="目录设置"
          >
            <Settings className="h-4 w-4" />
          </Button>
        </>
      )}
      {(viewMode === 'search' || viewMode === 'tags') && (
        <Button variant="outline" onClick={() => handleViewModeChange('persons')}>
          <Users className="w-4 h-4 mr-2" />
          人物列表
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
              {error || (personsError instanceof Error ? personsError.message : '加载数据失败')}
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
                  label: '处理照片',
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
              <PhotoGrid
                photos={personDetailPhotos}
                onPhotoClick={(photo) => {
                  if (personPhotosData?.photos) {
                    handlePhotoClick(photo.id, personPhotosData.photos);
                  }
                }}
              />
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
                  label: '下载模型',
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
          <div className="flex justify-center gap-2 mt-6">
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
        title="AI 智能相册"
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
