'use client';

import { useState, useEffect } from 'react';
import { useTranslations } from 'next-intl';
import { Image, Film, FolderHeart, Search, SlidersHorizontal, Settings, FolderOpen, RefreshCw, Calendar, Folder, Clapperboard } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu';
import { 
  PhotoGrid, 
  VideoGrid, 
  PhotoViewer, 
  VideoPlayer, 
  MediaDirectorySetup,
  MediaScanDialog,
} from '@/components/media';
import { Pagination } from '@/components/common';
import { AlbumManager } from '@/components/media/AlbumManager';
import { ScrapeDialog } from '@/components/media/ScrapePanel';
import { FfmpegSetupPrompt } from '@/components/media/FfmpegSetupPrompt';
import { useFfmpegStatus } from '@/hooks/useFfmpeg';
import type { Photo } from '@/components/media/PhotoGrid';
import { 
  usePhotos, 
  useVideos, 
  useAlbums,
  useSemanticSearch, 
  useMediaDirectories,
  useGroupedMedia,
  useInvalidateGroupedMedia,
  type MediaGroupItem,
} from '@/hooks/useMedia';
import { cn } from '@/lib/utils';
import { getAuthenticatedThumbnailUrl } from '@/lib/ai-utils';

type MediaTab = 'photos' | 'videos' | 'albums';
type GroupByMode = 'none' | 'date' | 'folder';

interface Video {
  id: string;
  name: string;
  thumbnailUrl: string;
  streamUrl: string;
  width: number;
  height: number;
  duration: number;
  createdAt: string;
}

export default function MediaPage() {
  const t = useTranslations('media');
  const _tc = useTranslations('common');

  const [activeTab, setActiveTab] = useState<MediaTab>('photos');
  const [searchQuery, setSearchQuery] = useState('');
  const [photoPage, setPhotoPage] = useState(1);
  const [videoPage, setVideoPage] = useState(1);
  const [viewerOpen, setViewerOpen] = useState(false);
  const [viewerIndex, setViewerIndex] = useState(0);
  const [playerOpen, setPlayerOpen] = useState(false);
  const [selectedVideo, setSelectedVideo] = useState<Video | null>(null);
  const [scrapeOpen, setScrapeOpen] = useState(false);
  const [scrapeTarget, setScrapeTarget] = useState<{ fileId: string; fileName: string } | null>(null);
  // 目录配置对话框状态
  const [setupDialogOpen, setSetupDialogOpen] = useState(false);
  const [isWizardMode, setIsWizardMode] = useState(false);
  // 扫描对话框状态
  const [scanDialogOpen, setScanDialogOpen] = useState(false);
  // 分组模式
  const [groupByMode, setGroupByMode] = useState<GroupByMode>('none');

  // 获取媒体目录配置
  const { data: directoriesData, isLoading: isLoadingDirectories } = useMediaDirectories();
  const isConfigured = directoriesData?.isConfigured || false;

  const { data: photosData, isLoading: photosLoading } = usePhotos({ page: photoPage, pageSize: 50 });
  const { data: videosData, isLoading: videosLoading } = useVideos({ page: videoPage, pageSize: 20 });
  const { data: ffmpegStatus } = useFfmpegStatus();
  // 安装/更新 ffmpeg 后版本变化，给视频缩略图 URL 加 v 参数强制重新拉取真实首帧
  const ffmpegVersion = ffmpegStatus?.available ? ffmpegStatus.version : null;
  const { data: albums } = useAlbums();
  const albumsCount = albums?.length ?? 0;
  const semanticSearch = useSemanticSearch();
  
  // 分组媒体查询
  const { data: groupedData, isLoading: groupedLoading } = useGroupedMedia({
    groupBy: groupByMode === 'none' ? 'date' : groupByMode,
    page: 1,
    pageSize: 100,
  });
  
  // 使缓存失效的函数
  const invalidateMedia = useInvalidateGroupedMedia();

  // 首次访问检测：未配置时自动显示向导
  useEffect(() => {
    if (!isLoadingDirectories && !isConfigured) {
      setIsWizardMode(true);
      setSetupDialogOpen(true);
    }
  }, [isLoadingDirectories, isConfigured]);

  const photos: Photo[] = (photosData?.items || []).map((item) => ({
    id: item.id,
    name: item.name,
    thumbnailUrl: getAuthenticatedThumbnailUrl(item.thumbnailUrl),
    fullUrl: getAuthenticatedThumbnailUrl(item.fullUrl || item.thumbnailUrl.replace('/thumbnail', '/download')),
    width: item.width,
    height: item.height,
    takenAt: item.takenAt,
    location: item.location?.name,
    tags: item.tags || [],
  }));

  const videos: Video[] = (videosData?.items || []).map((item) => {
    const posterUrl = ffmpegVersion
      ? `${item.thumbnailUrl}${item.thumbnailUrl.includes('?') ? '&' : '?'}v=${encodeURIComponent(ffmpegVersion)}`
      : item.thumbnailUrl;
    return {
      id: item.id,
      name: item.name,
      thumbnailUrl: getAuthenticatedThumbnailUrl(posterUrl),
      streamUrl: getAuthenticatedThumbnailUrl(item.streamUrl),
      width: item.width,
      height: item.height,
      duration: item.duration,
      createdAt: item.createdAt,
    };
  });

  const handlePhotoClick = (_photo: Photo, index: number) => {
    setViewerIndex(index);
    setViewerOpen(true);
  };

  const handleVideoClick = (video: Video) => {
    setSelectedVideo(video);
    setPlayerOpen(true);
  };

  const handleSearch = () => {
    if (searchQuery.trim()) {
      semanticSearch.mutate(searchQuery);
    }
  };

  // 打开目录管理对话框
  const handleOpenSettings = () => {
    setIsWizardMode(false);
    setSetupDialogOpen(true);
  };

  // 目录配置完成回调
  const handleSetupComplete = () => {
    setSetupDialogOpen(false);
    setIsWizardMode(false);
    // 配置完成后自动开始扫描
    setScanDialogOpen(true);
  };

  // 扫描完成回调
  const handleScanComplete = () => {
    // 刷新媒体列表
    invalidateMedia();
  };

  // 切换分组模式
  const handleGroupByChange = (mode: GroupByMode) => {
    setGroupByMode(mode);
  };

  const tabs = [
    { id: 'photos' as const, label: t('tabs.photos'), icon: Image, count: photosData?.pagination?.total },
    { id: 'videos' as const, label: t('tabs.videos'), icon: Film, count: videosData?.pagination?.total },
    { id: 'albums' as const, label: t('tabs.albums'), icon: FolderHeart, count: albumsCount },
  ];

  // 如果正在加载目录配置，显示加载状态
  if (isLoadingDirectories) {
    return (
      <div className="flex flex-col items-center justify-center h-full gap-4">
        <div className="animate-spin h-8 w-8 border-2 border-primary border-t-transparent rounded-full" />
        <p className="text-muted-foreground">{t('loading')}</p>
      </div>
    );
  }

  // 如果未配置目录，显示配置提示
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

        {/* 目录配置对话框 */}
        <MediaDirectorySetup
          isOpen={setupDialogOpen}
          isWizard={isWizardMode}
          onSave={handleSetupComplete}
          onClose={() => setSetupDialogOpen(false)}
        />
      </div>
    );
  }

  return (
    <div className="flex flex-col gap-6 h-full">
      <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <h1 className="text-2xl font-bold">{t('title')}</h1>
        <div className="flex items-center gap-2">
          <div className="relative flex-1 sm:w-80">
            <Search className="absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
            <Input
              placeholder={t('searchPlaceholder')}
              value={searchQuery}
              onChange={(e) => setSearchQuery(e.target.value)}
              onKeyDown={(e) => e.key === 'Enter' && handleSearch()}
              className="pl-9"
            />
          </div>
          
          {/* 分组方式切换器 */}
          <DropdownMenu>
            <DropdownMenuTrigger asChild>
              <Button variant="outline" size="icon" title={t('groupBy.title')}>
                {groupByMode === 'date' ? (
                  <Calendar className="h-4 w-4" />
                ) : groupByMode === 'folder' ? (
                  <Folder className="h-4 w-4" />
                ) : (
                  <SlidersHorizontal className="h-4 w-4" />
                )}
              </Button>
            </DropdownMenuTrigger>
            <DropdownMenuContent align="end">
              <DropdownMenuItem onClick={() => handleGroupByChange('none')}>
                <SlidersHorizontal className="mr-2 h-4 w-4" />
                {t('groupBy.none')}
              </DropdownMenuItem>
              <DropdownMenuItem onClick={() => handleGroupByChange('date')}>
                <Calendar className="mr-2 h-4 w-4" />
                {t('groupBy.date')}
              </DropdownMenuItem>
              <DropdownMenuItem onClick={() => handleGroupByChange('folder')}>
                <Folder className="mr-2 h-4 w-4" />
                {t('groupBy.folder')}
              </DropdownMenuItem>
            </DropdownMenuContent>
          </DropdownMenu>
          
          {/* 扫描按钮 */}
          <Button 
            variant="outline" 
            size="icon" 
            onClick={() => setScanDialogOpen(true)} 
            title={t('scan.title')}
          >
            <RefreshCw className="h-4 w-4" />
          </Button>
          
          {/* 设置按钮 */}
          <Button variant="outline" size="icon" onClick={handleOpenSettings} title={t('directorySettings')}>
            <Settings className="h-4 w-4" />
          </Button>
        </div>
      </div>

      <div className="flex gap-1 border-b">
        {tabs.map((tab) => (
          <button
            key={tab.id}
            onClick={() => setActiveTab(tab.id)}
            className={cn(
              'flex items-center gap-2 px-4 py-2 text-sm font-medium transition-colors',
              'border-b-2 -mb-px',
              activeTab === tab.id
                ? 'border-primary text-primary'
                : 'border-transparent text-muted-foreground hover:text-foreground'
            )}
          >
            <tab.icon className="h-4 w-4" />
            {tab.label}
            {tab.count !== undefined && tab.count > 0 && (
              <span className="ml-1 text-xs bg-muted px-1.5 py-0.5 rounded-full">
                {tab.count}
              </span>
            )}
          </button>
        ))}
      </div>

      <div className="flex-1 overflow-auto">
        {activeTab === 'photos' && (
          groupByMode !== 'none' ? (
            // 分组显示
            groupedLoading ? (
              <div className="flex items-center justify-center py-16">
                <div className="animate-spin h-8 w-8 border-2 border-primary border-t-transparent rounded-full" />
              </div>
            ) : groupedData?.groups && groupedData.groups.length > 0 ? (
              <GroupedMediaView 
                groups={groupedData.groups} 
                onPhotoClick={handlePhotoClick}
                onVideoClick={handleVideoClick}
                ffmpegVersion={ffmpegVersion}
              />
            ) : (
              <EmptyMediaState type="photos" onOpenSettings={handleOpenSettings} />
            )
          ) : (
            // 普通显示
            photosLoading ? (
              <div className="flex items-center justify-center py-16">
                <div className="animate-spin h-8 w-8 border-2 border-primary border-t-transparent rounded-full" />
              </div>
            ) : photos.length === 0 ? (
              <EmptyMediaState type="photos" onOpenSettings={handleOpenSettings} />
            ) : (
              <>
                <PhotoGrid photos={photos} onPhotoClick={handlePhotoClick} />
                {photosData && photosData.pagination.totalPages > 1 && (
                  <Pagination
                    page={photosData.pagination.page}
                    totalPages={photosData.pagination.totalPages}
                    total={photosData.pagination.total}
                    onPageChange={setPhotoPage}
                  />
                )}
              </>
            )
          )
        )}

        {activeTab === 'videos' && (
          <>
            {/* ffmpeg 缺失提示与一键安装；已安装时仅显示就绪信息 */}
            <FfmpegSetupPrompt className="mx-4 mb-3" />
            {/* 刮削入口始终可见：无视频时也能手动搜索或批量补刮 */}
            <div className="flex justify-end px-4 pb-2">
              <Button
                variant="outline"
                size="sm"
                onClick={() => {
                  // 默认取第一个视频作为刮削目标；可在对话框内改搜索词
                  const first = videos[0];
                  setScrapeTarget(first ? { fileId: first.id, fileName: first.name } : null);
                  setScrapeOpen(true);
                }}
              >
                <Clapperboard className="h-4 w-4 mr-1" />
                {t('scrape.entry')}
              </Button>
            </div>
            {videosLoading ? (
            <div className="flex items-center justify-center py-16">
              <div className="animate-spin h-8 w-8 border-2 border-primary border-t-transparent rounded-full" />
            </div>
          ) : videos.length === 0 ? (
            <EmptyMediaState type="videos" onOpenSettings={handleOpenSettings} />
          ) : (
            <>
              <VideoGrid videos={videos} onVideoClick={handleVideoClick} />
              {videosData && videosData.pagination.totalPages > 1 && (
                <Pagination
                  page={videosData.pagination.page}
                  totalPages={videosData.pagination.totalPages}
                  total={videosData.pagination.total}
                  onPageChange={setVideoPage}
                />
              )}
            </>
          )}
          </>
        )}

        {activeTab === 'albums' && <AlbumManager />}
      </div>

      <ScrapeDialog open={scrapeOpen} onOpenChange={setScrapeOpen} target={scrapeTarget} />

      <PhotoViewer
        photos={photos}
        initialIndex={viewerIndex}
        isOpen={viewerOpen}
        onClose={() => setViewerOpen(false)}
      />

      <VideoPlayer
        video={selectedVideo}
        isOpen={playerOpen}
        onClose={() => setPlayerOpen(false)}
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
        onComplete={handleScanComplete}
      />
    </div>
  );
}

/**
 * 空媒体状态组件
 */
interface EmptyMediaStateProps {
  type: 'photos' | 'videos';
  onOpenSettings: () => void;
}

function EmptyMediaState({ type, onOpenSettings }: EmptyMediaStateProps) {
  const t = useTranslations('media');
  const isPhotos = type === 'photos';
  const Icon = isPhotos ? Image : Film;

  return (
    <div className="flex flex-col items-center justify-center py-16 text-muted-foreground">
      <Icon className="h-16 w-16 mb-4 opacity-50" />
      <p className="text-lg mb-2">{t(`empty.${type}.title`)}</p>
      <p className="text-sm mb-4">{t(`empty.${type}.description`)}</p>
      <Button variant="outline" onClick={onOpenSettings}>
        <Settings className="mr-2 h-4 w-4" />
        {t('empty.manageDirectories')}
      </Button>
    </div>
  );
}

/**
 * 分组媒体视图组件
 */
interface GroupedMediaViewProps {
  groups: MediaGroupItem[];
  onPhotoClick: (photo: Photo, index: number) => void;
  onVideoClick: (video: Video) => void;
  ffmpegVersion?: string | null;
}

function GroupedMediaView({ groups, onPhotoClick, onVideoClick, ffmpegVersion }: GroupedMediaViewProps) {
  const t = useTranslations('media');

  // 计算照片在全局列表中的索引
  const getGlobalPhotoIndex = (groupIndex: number, photoIndex: number): number => {
    let index = 0;
    for (let i = 0; i < groupIndex; i++) {
      index += groups[i].photos.length;
    }
    return index + photoIndex;
  };

  return (
    <div className="space-y-8">
      {groups.map((group, groupIndex) => (
        <div key={group.key} className="space-y-4">
          {/* 分组标题 */}
          <div className="flex items-center gap-3">
            <h3 className="text-lg font-semibold">{group.label}</h3>
            <span className="text-sm text-muted-foreground">
              {t('items', { count: group.photos.length + group.videos.length })}
            </span>
          </div>

          {/* 媒体网格 */}
          <div className="grid grid-cols-2 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-5 xl:grid-cols-6 gap-2">
            {/* 照片 */}
            {group.photos.map((photo, photoIndex) => {
              const authThumbnailUrl = getAuthenticatedThumbnailUrl(photo.thumbnailUrl);
              const authFullUrl = getAuthenticatedThumbnailUrl(photo.fullUrl || photo.thumbnailUrl.replace('/thumbnail', '/download'));
              return (
                <div
                  key={photo.id}
                  className="relative aspect-square cursor-pointer overflow-hidden rounded-lg bg-muted group"
                  onClick={() => onPhotoClick(
                    {
                      id: photo.id,
                      name: photo.name,
                      thumbnailUrl: authThumbnailUrl,
                      fullUrl: authFullUrl,
                      width: photo.width,
                      height: photo.height,
                      takenAt: photo.takenAt,
                      location: photo.location,
                      tags: photo.tags,
                    },
                    getGlobalPhotoIndex(groupIndex, photoIndex)
                  )}
                >
                  <img
                    src={authThumbnailUrl}
                    alt={photo.name}
                    className="h-full w-full object-cover transition-transform group-hover:scale-105"
                    loading="lazy"
                  />
                  <div className="absolute inset-0 bg-black/0 group-hover:bg-black/20 transition-colors" />
                </div>
              );
            })}

            {/* 视频 */}
            {group.videos.map((video) => {
              const posterUrl = ffmpegVersion
                ? `${video.thumbnailUrl}${video.thumbnailUrl.includes('?') ? '&' : '?'}v=${encodeURIComponent(ffmpegVersion)}`
                : video.thumbnailUrl;
              const authThumbnailUrl = getAuthenticatedThumbnailUrl(posterUrl);
              const authStreamUrl = getAuthenticatedThumbnailUrl(video.streamUrl);
              return (
                <div
                  key={video.id}
                  className="relative aspect-square cursor-pointer overflow-hidden rounded-lg bg-muted group"
                  onClick={() => onVideoClick({
                    id: video.id,
                    name: video.name,
                    thumbnailUrl: authThumbnailUrl,
                    streamUrl: authStreamUrl,
                    width: video.width,
                    height: video.height,
                    duration: video.duration,
                    createdAt: video.createdAt,
                  })}
                >
                  <img
                    src={authThumbnailUrl}
                    alt={video.name}
                    className="h-full w-full object-cover transition-transform group-hover:scale-105"
                    loading="lazy"
                  />
                  <div className="absolute inset-0 bg-black/0 group-hover:bg-black/20 transition-colors" />
                  {/* 视频时长标签 */}
                  <div className="absolute bottom-1 right-1 px-1.5 py-0.5 bg-black/70 text-white text-xs rounded">
                    {formatDuration(video.duration)}
                  </div>
                  {/* 播放图标 */}
                  <div className="absolute inset-0 flex items-center justify-center">
                    <div className="w-10 h-10 rounded-full bg-black/50 flex items-center justify-center">
                      <Film className="h-5 w-5 text-white" />
                    </div>
                  </div>
                </div>
              );
            })}
          </div>
        </div>
      ))}
    </div>
  );
}

/**
 * 格式化视频时长
 */
function formatDuration(seconds: number): string {
  const hours = Math.floor(seconds / 3600);
  const minutes = Math.floor((seconds % 3600) / 60);
  const secs = seconds % 60;

  if (hours > 0) {
    return `${hours}:${minutes.toString().padStart(2, '0')}:${secs.toString().padStart(2, '0')}`;
  }
  return `${minutes}:${secs.toString().padStart(2, '0')}`;
}
