/**
 * AI 智能相册 Hook
 * 
 * 提供 AI 相册功能的数据获取和缓存管理
 * 
 * 缓存策略：
 * - 人物列表：staleTime 5分钟，gcTime 30分钟
 * - 人物详情：staleTime 5分钟，gcTime 30分钟
 * - 人物照片：staleTime 5分钟，gcTime 30分钟
 * - AI 状态：staleTime 30秒，gcTime 5分钟（需要较频繁更新）
 * - 模型状态：staleTime 1分钟，gcTime 10分钟
 * - 照片 AI 信息：staleTime 10分钟，gcTime 60分钟（较少变化）
 * 
 * 数据预取：
 * - 支持预取人物列表下一页数据
 * - 支持预取人物详情和照片
 * - 鼠标悬停时预取人物详情
 * 
 * 缓存失效：
 * - 数据变更后自动失效相关缓存
 * - 支持手动失效特定缓存
 * - 乐观更新减少等待时间
 */
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { useCallback } from 'react';
import { api } from '@/lib/api';
import type {
  Person,
  PersonsResponse,
  PersonPhotosResponse,
  AIProcessingStatus,
  ModelStatus,
  PhotoAIInfo,
  SemanticSearchResult,
  NamePersonRequest,
  MergePersonsRequest,
  SemanticSearchRequest,
  SingleModelDownloadProgress,
} from '@/types/ai';

// ============================================================================
// 缓存配置常量
// ============================================================================

/**
 * AI 相册缓存时间配置（毫秒）
 * 
 * staleTime: 数据被认为是新鲜的时间，在此期间不会重新获取
 * gcTime: 数据在缓存中保留的时间，超过后会被垃圾回收
 */
export const AI_CACHE_CONFIG = {
  /** 人物列表缓存配置 */
  persons: {
    staleTime: 5 * 60 * 1000,  // 5 分钟
    gcTime: 30 * 60 * 1000,    // 30 分钟
  },
  /** 人物详情缓存配置 */
  personDetail: {
    staleTime: 5 * 60 * 1000,  // 5 分钟
    gcTime: 30 * 60 * 1000,    // 30 分钟
  },
  /** 人物照片缓存配置 */
  personPhotos: {
    staleTime: 5 * 60 * 1000,  // 5 分钟
    gcTime: 30 * 60 * 1000,    // 30 分钟
  },
  /** AI 处理状态缓存配置（需要较频繁更新） */
  status: {
    staleTime: 30 * 1000,      // 30 秒
    gcTime: 5 * 60 * 1000,     // 5 分钟
  },
  /** 模型状态缓存配置 */
  modelStatus: {
    staleTime: 1 * 60 * 1000,  // 1 分钟
    gcTime: 10 * 60 * 1000,    // 10 分钟
  },
  /** 照片 AI 信息缓存配置（较少变化） */
  photoInfo: {
    staleTime: 10 * 60 * 1000, // 10 分钟
    gcTime: 60 * 60 * 1000,    // 60 分钟
  },
  /** 下载进度缓存配置（实时性要求高） */
  downloadProgress: {
    staleTime: 0,              // 始终重新获取
    gcTime: 1 * 60 * 1000,     // 1 分钟
  },
} as const;

// ============================================================================
// 查询键定义
// ============================================================================

/**
 * AI 相册查询键工厂
 * 用于生成一致的缓存键，支持精确的缓存失效
 */
export const AI_KEYS = {
  /** 所有 AI 相关查询的根键 */
  all: ['ai'] as const,
  /** 人物列表查询键 */
  persons: ['ai', 'persons'] as const,
  /** 带分页的人物列表查询键 */
  personsList: (page: number, pageSize: number) => 
    ['ai', 'persons', 'list', { page, pageSize }] as const,
  /** 人物详情查询键 */
  person: (id: string) => ['ai', 'person', id] as const,
  /** 人物照片查询键 */
  personPhotos: (id: string) => ['ai', 'person', id, 'photos'] as const,
  /** 带分页的人物照片查询键 */
  personPhotosList: (id: string, page: number, pageSize: number) => 
    ['ai', 'person', id, 'photos', { page, pageSize }] as const,
  /** AI 处理状态查询键 */
  status: ['ai', 'status'] as const,
  /** 模型状态查询键 */
  modelStatus: ['ai', 'models', 'status'] as const,
  /** 照片 AI 信息查询键 */
  photoInfo: (fileId: string) => ['ai', 'photo', fileId, 'info'] as const,
  /** 下载进度查询键 */
  downloadProgress: ['ai', 'models', 'download', 'progress'] as const,
} as const;

// ============================================================================
// 数据获取 Hooks
// ============================================================================

/**
 * 获取人物列表
 * 
 * 使用优化的缓存策略，支持分页
 * 
 * @param page - 页码，默认 1
 * @param pageSize - 每页数量，默认 20
 * @returns 人物列表查询结果
 */
export function usePersons(page = 1, pageSize = 20) {
  return useQuery({
    queryKey: AI_KEYS.personsList(page, pageSize),
    queryFn: async () => {
      const { data } = await api.get<{ success: boolean; data: PersonsResponse }>(
        '/ai/persons',
        { params: { page, pageSize } }
      );
      return data.data;
    },
    staleTime: AI_CACHE_CONFIG.persons.staleTime,
    gcTime: AI_CACHE_CONFIG.persons.gcTime,
  });
}

/**
 * 获取人物详情
 * 
 * 使用优化的缓存策略
 * 
 * @param id - 人物 ID
 * @returns 人物详情查询结果
 */
export function usePerson(id: string) {
  return useQuery({
    queryKey: AI_KEYS.person(id),
    queryFn: async () => {
      const { data } = await api.get<{ success: boolean; data: Person }>(
        `/ai/persons/${id}`
      );
      return data.data;
    },
    enabled: !!id,
    staleTime: AI_CACHE_CONFIG.personDetail.staleTime,
    gcTime: AI_CACHE_CONFIG.personDetail.gcTime,
  });
}

/**
 * 获取人物的照片
 * 
 * 使用优化的缓存策略，支持分页
 * 
 * @param id - 人物 ID
 * @param page - 页码，默认 1
 * @param pageSize - 每页数量，默认 20
 * @returns 人物照片查询结果
 */
export function usePersonPhotos(id: string, page = 1, pageSize = 20) {
  return useQuery({
    queryKey: AI_KEYS.personPhotosList(id, page, pageSize),
    queryFn: async () => {
      const { data } = await api.get<{ success: boolean; data: PersonPhotosResponse }>(
        `/ai/persons/${id}/photos`,
        { params: { page, pageSize } }
      );
      return data.data;
    },
    enabled: !!id,
    staleTime: AI_CACHE_CONFIG.personPhotos.staleTime,
    gcTime: AI_CACHE_CONFIG.personPhotos.gcTime,
  });
}

/**
 * 获取 AI 处理状态
 * 
 * 使用较短的缓存时间，因为处理状态需要较频繁更新
 * 
 * @returns AI 处理状态查询结果
 */
export function useAIStatus() {
  return useQuery({
    queryKey: AI_KEYS.status,
    queryFn: async () => {
      const { data } = await api.get<{ success: boolean; data: AIProcessingStatus }>(
        '/ai/status'
      );
      return data.data;
    },
    staleTime: AI_CACHE_CONFIG.status.staleTime,
    gcTime: AI_CACHE_CONFIG.status.gcTime,
    refetchInterval: 10000, // 每 10 秒刷新一次
  });
}

/**
 * 获取模型状态
 * 
 * 使用中等缓存时间，模型状态变化不频繁
 * 
 * @returns 模型状态查询结果
 */
export function useModelStatus() {
  return useQuery({
    queryKey: AI_KEYS.modelStatus,
    queryFn: async () => {
      const { data } = await api.get<{ success: boolean; data: ModelStatus }>(
        '/ai/models/status'
      );
      return data.data;
    },
    staleTime: AI_CACHE_CONFIG.modelStatus.staleTime,
    gcTime: AI_CACHE_CONFIG.modelStatus.gcTime,
  });
}

/**
 * 获取照片的 AI 信息
 * 
 * 使用较长的缓存时间，照片 AI 信息较少变化
 * 
 * @param fileId - 文件 ID
 * @returns 照片 AI 信息查询结果
 */
export function usePhotoAIInfo(fileId: string) {
  return useQuery({
    queryKey: AI_KEYS.photoInfo(fileId),
    queryFn: async () => {
      const { data } = await api.get<{ success: boolean; data: PhotoAIInfo }>(
        `/ai/photos/${fileId}/info`
      );
      return data.data;
    },
    enabled: !!fileId,
    staleTime: AI_CACHE_CONFIG.photoInfo.staleTime,
    gcTime: AI_CACHE_CONFIG.photoInfo.gcTime,
  });
}

// ============================================================================
// 数据变更 Hooks
// ============================================================================

/**
 * 为人物命名
 * 
 * 成功后会使相关缓存失效，并进行乐观更新
 */
export function useNamePerson() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async ({ id, name }: { id: string; name: string }) => {
      const { data } = await api.put<{ success: boolean; message: string }>(
        `/ai/persons/${id}/name`,
        { name } as NamePersonRequest
      );
      return data;
    },
    // 乐观更新：立即更新缓存中的人物名称
    onMutate: async ({ id, name }) => {
      // 取消正在进行的查询
      await queryClient.cancelQueries({ queryKey: AI_KEYS.person(id) });
      await queryClient.cancelQueries({ queryKey: AI_KEYS.persons });
      
      // 保存之前的数据用于回滚
      const previousPerson = queryClient.getQueryData<Person>(AI_KEYS.person(id));
      
      // 乐观更新人物详情
      if (previousPerson) {
        queryClient.setQueryData<Person>(AI_KEYS.person(id), {
          ...previousPerson,
          name,
        });
      }
      
      return { previousPerson };
    },
    // 错误时回滚
    onError: (_err, { id }, context) => {
      if (context?.previousPerson) {
        queryClient.setQueryData(AI_KEYS.person(id), context.previousPerson);
      }
    },
    // 成功或失败后都重新获取数据
    onSettled: (_, __, { id }) => {
      queryClient.invalidateQueries({ queryKey: AI_KEYS.persons });
      queryClient.invalidateQueries({ queryKey: AI_KEYS.person(id) });
    },
  });
}

/**
 * 合并人物
 * 
 * 成功后会使人物列表缓存失效
 */
export function useMergePersons() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (request: MergePersonsRequest) => {
      const { data } = await api.post<{ success: boolean; message: string; data: { mergedPersonId: string } }>(
        '/ai/persons/merge',
        request
      );
      return data;
    },
    onSuccess: (_result, request) => {
      // 使所有人物相关缓存失效
      queryClient.invalidateQueries({ queryKey: AI_KEYS.persons });
      
      // 移除被合并的人物缓存（personIds 中除第一个外的都是被合并的）
      const [targetPersonId, ...sourcePersonIds] = request.personIds;
      for (const personId of sourcePersonIds) {
        queryClient.removeQueries({ queryKey: AI_KEYS.person(personId) });
        queryClient.removeQueries({ queryKey: AI_KEYS.personPhotos(personId) });
      }
      
      // 使目标人物缓存失效
      if (targetPersonId) {
        queryClient.invalidateQueries({ queryKey: AI_KEYS.person(targetPersonId) });
        queryClient.invalidateQueries({ queryKey: AI_KEYS.personPhotos(targetPersonId) });
      }
    },
  });
}

/**
 * 语义搜索
 * 
 * 搜索结果不缓存，每次都发起新请求
 */
export function useSemanticSearch() {
  return useMutation({
    mutationFn: async (request: SemanticSearchRequest) => {
      const { data } = await api.post<{ success: boolean; data: SemanticSearchResult[] }>(
        '/ai/photos/search',
        request
      );
      return data.data;
    },
  });
}

/**
 * 处理单张照片
 * 
 * 成功后会使状态和照片信息缓存失效
 */
export function useProcessPhoto() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (fileId: string) => {
      const { data } = await api.post<{ success: boolean; message: string }>(
        `/ai/process/${fileId}`
      );
      return data;
    },
    onSuccess: (_, fileId) => {
      // 使状态缓存失效
      queryClient.invalidateQueries({ queryKey: AI_KEYS.status });
      // 使照片 AI 信息缓存失效
      queryClient.invalidateQueries({ queryKey: AI_KEYS.photoInfo(fileId) });
      // 处理后可能产生新人物，使人物列表缓存失效
      queryClient.invalidateQueries({ queryKey: AI_KEYS.persons });
    },
  });
}

/**
 * 触发单张照片的 OCR 文字识别
 * 识别结果写回媒体元数据，同时进入全文索引（可被全局搜索搜到）
 */
export function useRunOcr() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (fileId: string) => {
      const { data } = await api.post<{ success: boolean; data: { text: string; length: number } }>(
        `/ai/ocr/${fileId}`
      );
      return data.data;
    },
    onSuccess: (_, fileId) => {
      // OCR 文字已写回，刷新该照片的 AI 信息与全文检索结果
      queryClient.invalidateQueries({ queryKey: AI_KEYS.photoInfo(fileId) });
      queryClient.invalidateQueries({ queryKey: ['fulltext'] });
    },
  });
}

/**
 * 批量处理照片
 * 
 * 成功后会使状态和人物列表缓存失效
 */
export function useProcessBatch() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (batchSize: number = 10) => {
      const { data } = await api.post<{ success: boolean; message: string }>(
        '/ai/process/batch',
        null,
        { params: { batchSize } }
      );
      return data;
    },
    onSuccess: () => {
      // 使状态缓存失效
      queryClient.invalidateQueries({ queryKey: AI_KEYS.status });
      // 批量处理后可能产生新人物
      queryClient.invalidateQueries({ queryKey: AI_KEYS.persons });
    },
  });
}

/**
 * 重新聚类人脸
 * 
 * 成功后会使人物列表和状态缓存失效
 */
export function useReclusterFaces() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async () => {
      const { data } = await api.post<{ success: boolean; message: string }>(
        '/ai/recluster'
      );
      return data;
    },
    onSuccess: () => {
      // 重新聚类会改变人物数据，清除所有人物相关缓存
      queryClient.removeQueries({ queryKey: AI_KEYS.persons });
      queryClient.removeQueries({ queryKey: ['ai', 'person'] });
      queryClient.invalidateQueries({ queryKey: AI_KEYS.status });
    },
  });
}


/**
 * 下载所有 AI 模型
 * 
 * 成功后会使模型状态和下载进度缓存失效
 */
export function useDownloadModels() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async () => {
      const { data } = await api.post<{ success: boolean; message: string }>(
        '/ai/models/download'
      );
      return data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: AI_KEYS.modelStatus });
      queryClient.invalidateQueries({ queryKey: AI_KEYS.downloadProgress });
    },
  });
}

/**
 * 下载单个 AI 模型
 * 
 * 成功后会使模型状态和下载进度缓存失效
 */
export function useDownloadSingleModel() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (modelKey: string) => {
      const { data } = await api.post<{ success: boolean; message: string }>(
        `/ai/models/download/${modelKey}`
      );
      return data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: AI_KEYS.modelStatus });
      queryClient.invalidateQueries({ queryKey: AI_KEYS.downloadProgress });
    },
  });
}

/**
 * 获取所有模型下载进度
 * 
 * 使用实时性要求高的缓存配置
 * 
 * @param enabled - 是否启用查询
 * @returns 下载进度查询结果
 */
export function useAllModelsDownloadProgress(enabled = false) {
  return useQuery({
    queryKey: AI_KEYS.downloadProgress,
    queryFn: async () => {
      const { data } = await api.get<{ success: boolean; data: Record<string, SingleModelDownloadProgress> }>(
        '/ai/models/download/progress'
      );
      return data.data;
    },
    enabled,
    staleTime: AI_CACHE_CONFIG.downloadProgress.staleTime,
    gcTime: AI_CACHE_CONFIG.downloadProgress.gcTime,
    refetchInterval: enabled ? 1000 : false,
  });
}

/**
 * 获取模型下载进度（兼容旧接口）
 * 
 * @param enabled - 是否启用查询
 * @returns 下载进度查询结果
 */
export function useModelDownloadProgress(enabled = false) {
  return useAllModelsDownloadProgress(enabled);
}

/**
 * 重置模型下载状态
 * 
 * 成功后会使下载进度和模型状态缓存失效
 */
export function useResetDownloadProgress() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async () => {
      const { data } = await api.post<{ success: boolean; message: string }>(
        '/ai/models/download/reset'
      );
      return data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: AI_KEYS.downloadProgress });
      queryClient.invalidateQueries({ queryKey: AI_KEYS.modelStatus });
    },
  });
}

/**
 * 重新加载 AI 模型
 * 
 * 成功后会使模型状态和 AI 状态缓存失效
 */
export function useReloadModels() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async () => {
      const { data } = await api.post<{ 
        success: boolean; 
        message: string;
        data?: { loadedCount: number; totalCount: number; models: Record<string, boolean> };
      }>(
        '/ai/models/reload'
      );
      return data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: AI_KEYS.modelStatus });
      queryClient.invalidateQueries({ queryKey: AI_KEYS.status });
    },
  });
}

/**
 * 重置照片 AI 处理状态
 * 
 * 成功后会使状态和人物列表缓存失效
 */
export function useResetPhotosAIStatus() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async () => {
      const { data } = await api.post<{ 
        success: boolean; 
        message: string;
        data?: { resetCount: number };
      }>(
        '/ai/photos/reset'
      );
      return data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: AI_KEYS.status });
      queryClient.invalidateQueries({ queryKey: AI_KEYS.persons });
      // 清除所有照片 AI 信息缓存
      queryClient.removeQueries({ queryKey: ['ai', 'photo'] });
    },
  });
}


// ============================================================================
// 数据预取 Hooks
// ============================================================================

/**
 * 预取人物列表下一页数据
 * 
 * 用于实现无限滚动时的预加载，提升用户体验
 * 
 * @returns 预取函数
 */
export function usePrefetchPersons() {
  const queryClient = useQueryClient();

  return useCallback(
    async (page: number, pageSize = 20) => {
      await queryClient.prefetchQuery({
        queryKey: AI_KEYS.personsList(page, pageSize),
        queryFn: async () => {
          const { data } = await api.get<{ success: boolean; data: PersonsResponse }>(
            '/ai/persons',
            { params: { page, pageSize } }
          );
          return data.data;
        },
        staleTime: AI_CACHE_CONFIG.persons.staleTime,
      });
    },
    [queryClient]
  );
}

/**
 * 预取人物详情
 * 
 * 用于鼠标悬停时预加载人物详情，减少点击后的等待时间
 * 
 * @returns 预取函数
 */
export function usePrefetchPerson() {
  const queryClient = useQueryClient();

  return useCallback(
    async (personId: string) => {
      if (!personId) return;
      
      await queryClient.prefetchQuery({
        queryKey: AI_KEYS.person(personId),
        queryFn: async () => {
          const { data } = await api.get<{ success: boolean; data: Person }>(
            `/ai/persons/${personId}`
          );
          return data.data;
        },
        staleTime: AI_CACHE_CONFIG.personDetail.staleTime,
      });
    },
    [queryClient]
  );
}

/**
 * 预取人物照片
 * 
 * 用于预加载人物的照片列表
 * 
 * @returns 预取函数
 */
export function usePrefetchPersonPhotos() {
  const queryClient = useQueryClient();

  return useCallback(
    async (personId: string, page = 1, pageSize = 20) => {
      if (!personId) return;
      
      await queryClient.prefetchQuery({
        queryKey: AI_KEYS.personPhotosList(personId, page, pageSize),
        queryFn: async () => {
          const { data } = await api.get<{ success: boolean; data: PersonPhotosResponse }>(
            `/ai/persons/${personId}/photos`,
            { params: { page, pageSize } }
          );
          return data.data;
        },
        staleTime: AI_CACHE_CONFIG.personPhotos.staleTime,
      });
    },
    [queryClient]
  );
}

/**
 * 预取人物详情和照片（组合预取）
 * 
 * 用于鼠标悬停时同时预加载人物详情和照片
 * 
 * @returns 预取函数
 */
export function usePrefetchPersonWithPhotos() {
  const prefetchPerson = usePrefetchPerson();
  const prefetchPersonPhotos = usePrefetchPersonPhotos();

  return useCallback(
    async (personId: string) => {
      if (!personId) return;
      
      // 并行预取人物详情和照片
      await Promise.all([
        prefetchPerson(personId),
        prefetchPersonPhotos(personId, 1, 20),
      ]);
    },
    [prefetchPerson, prefetchPersonPhotos]
  );
}

// ============================================================================
// 缓存管理 Hooks
// ============================================================================

/**
 * AI 缓存管理 Hook
 * 
 * 提供手动管理缓存的方法，包括失效、清除和检查缓存状态
 * 
 * @returns 缓存管理方法
 */
export function useAICacheManager() {
  const queryClient = useQueryClient();

  /**
   * 使所有 AI 相关缓存失效
   */
  const invalidateAll = useCallback(async () => {
    await queryClient.invalidateQueries({ queryKey: AI_KEYS.all });
  }, [queryClient]);

  /**
   * 使人物列表缓存失效
   */
  const invalidatePersons = useCallback(async () => {
    await queryClient.invalidateQueries({ queryKey: AI_KEYS.persons });
  }, [queryClient]);

  /**
   * 使特定人物的缓存失效
   */
  const invalidatePerson = useCallback(async (personId: string) => {
    await queryClient.invalidateQueries({ queryKey: AI_KEYS.person(personId) });
    await queryClient.invalidateQueries({ queryKey: AI_KEYS.personPhotos(personId) });
  }, [queryClient]);

  /**
   * 使 AI 状态缓存失效
   */
  const invalidateStatus = useCallback(async () => {
    await queryClient.invalidateQueries({ queryKey: AI_KEYS.status });
  }, [queryClient]);

  /**
   * 使模型状态缓存失效
   */
  const invalidateModelStatus = useCallback(async () => {
    await queryClient.invalidateQueries({ queryKey: AI_KEYS.modelStatus });
  }, [queryClient]);

  /**
   * 清除所有 AI 相关缓存
   */
  const clearAll = useCallback(() => {
    queryClient.removeQueries({ queryKey: AI_KEYS.all });
  }, [queryClient]);

  /**
   * 检查缓存是否存在且新鲜
   */
  const isCacheFresh = useCallback((queryKey: readonly unknown[]) => {
    const state = queryClient.getQueryState(queryKey);
    if (!state) return false;
    
    const now = Date.now();
    const dataUpdatedAt = state.dataUpdatedAt;
    
    // 根据查询键类型获取对应的 staleTime
    let staleTime = AI_CACHE_CONFIG.persons.staleTime;
    if (queryKey.includes('status')) {
      staleTime = AI_CACHE_CONFIG.status.staleTime;
    } else if (queryKey.includes('models')) {
      staleTime = AI_CACHE_CONFIG.modelStatus.staleTime;
    } else if (queryKey.includes('photo') && queryKey.includes('info')) {
      staleTime = AI_CACHE_CONFIG.photoInfo.staleTime;
    }
    
    return now - dataUpdatedAt < staleTime;
  }, [queryClient]);

  /**
   * 获取缓存数据（如果存在）
   */
  const getCachedData = useCallback(<T>(queryKey: readonly unknown[]): T | undefined => {
    return queryClient.getQueryData<T>(queryKey);
  }, [queryClient]);

  /**
   * 设置缓存数据
   */
  const setCachedData = useCallback(<T>(queryKey: readonly unknown[], data: T) => {
    queryClient.setQueryData(queryKey, data);
  }, [queryClient]);

  /**
   * 当 SignalR 收到新人物通知时更新缓存
   */
  const onNewPersonDetected = useCallback(async (personId: string) => {
    // 使人物列表缓存失效，触发重新获取
    await queryClient.invalidateQueries({ queryKey: AI_KEYS.persons });
    
    // 预取新人物的详情
    await queryClient.prefetchQuery({
      queryKey: AI_KEYS.person(personId),
      queryFn: async () => {
        const { data } = await api.get<{ success: boolean; data: Person }>(
          `/ai/persons/${personId}`
        );
        return data.data;
      },
      staleTime: AI_CACHE_CONFIG.personDetail.staleTime,
    });
  }, [queryClient]);

  /**
   * 当 SignalR 收到处理进度更新时更新缓存
   */
  const onProcessingProgressUpdate = useCallback(async () => {
    // 使状态缓存失效
    await queryClient.invalidateQueries({ queryKey: AI_KEYS.status });
  }, [queryClient]);

  return {
    // 失效方法
    invalidateAll,
    invalidatePersons,
    invalidatePerson,
    invalidateStatus,
    invalidateModelStatus,
    // 清除方法
    clearAll,
    // 检查方法
    isCacheFresh,
    // 数据访问方法
    getCachedData,
    setCachedData,
    // SignalR 事件处理
    onNewPersonDetected,
    onProcessingProgressUpdate,
    // 导出查询键供外部使用
    keys: AI_KEYS,
  };
}

/**
 * 检查数据是否来自缓存
 * 
 * 用于属性测试验证缓存行为
 * 
 * @param queryKey - 查询键
 * @returns 是否来自缓存
 */
export function useIsCacheHit(queryKey: readonly unknown[]) {
  const queryClient = useQueryClient();
  
  return useCallback(() => {
    const state = queryClient.getQueryState(queryKey);
    if (!state) return false;
    
    // 如果数据存在且在 staleTime 内，则认为是缓存命中
    const now = Date.now();
    const dataUpdatedAt = state.dataUpdatedAt;
    
    // 使用默认的 staleTime 进行判断
    return state.data !== undefined && (now - dataUpdatedAt) < AI_CACHE_CONFIG.persons.staleTime;
  }, [queryClient, queryKey]);
}

/**
 * 获取缓存统计信息
 * 
 * 用于调试和监控缓存使用情况
 * 
 * @returns 缓存统计信息
 */
export function useAICacheStats() {
  const queryClient = useQueryClient();
  
  return useCallback(() => {
    const cache = queryClient.getQueryCache();
    const queries = cache.getAll();
    
    // 筛选 AI 相关的查询
    const aiQueries = queries.filter(query => 
      Array.isArray(query.queryKey) && query.queryKey[0] === 'ai'
    );
    
    const stats = {
      totalQueries: aiQueries.length,
      freshQueries: 0,
      staleQueries: 0,
      fetchingQueries: 0,
      errorQueries: 0,
      byType: {
        persons: 0,
        personDetail: 0,
        personPhotos: 0,
        status: 0,
        modelStatus: 0,
        photoInfo: 0,
      },
    };
    
    const now = Date.now();
    
    for (const query of aiQueries) {
      const state = query.state;
      
      // 统计状态
      if (state.fetchStatus === 'fetching') {
        stats.fetchingQueries++;
      }
      if (state.status === 'error') {
        stats.errorQueries++;
      }
      
      // 判断是否新鲜
      const dataUpdatedAt = state.dataUpdatedAt;
      const isFresh = dataUpdatedAt && (now - dataUpdatedAt) < AI_CACHE_CONFIG.persons.staleTime;
      if (isFresh) {
        stats.freshQueries++;
      } else if (state.data !== undefined) {
        stats.staleQueries++;
      }
      
      // 按类型统计
      const key = query.queryKey as readonly unknown[];
      if (key.includes('persons') && !key.includes('person')) {
        stats.byType.persons++;
      } else if (key.includes('person') && key.includes('photos')) {
        stats.byType.personPhotos++;
      } else if (key.includes('person')) {
        stats.byType.personDetail++;
      } else if (key.includes('status') && !key.includes('models')) {
        stats.byType.status++;
      } else if (key.includes('models')) {
        stats.byType.modelStatus++;
      } else if (key.includes('photo') && key.includes('info')) {
        stats.byType.photoInfo++;
      }
    }
    
    return stats;
  }, [queryClient]);
}
