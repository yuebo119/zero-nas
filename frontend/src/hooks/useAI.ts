/**
 * AI 智能相册 Hook
 */
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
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
} from '@/types/ai';

// 查询键
const AI_KEYS = {
  persons: ['ai', 'persons'] as const,
  person: (id: string) => ['ai', 'person', id] as const,
  personPhotos: (id: string) => ['ai', 'person', id, 'photos'] as const,
  status: ['ai', 'status'] as const,
  modelStatus: ['ai', 'models', 'status'] as const,
  photoInfo: (fileId: string) => ['ai', 'photo', fileId, 'info'] as const,
};

/**
 * 获取人物列表
 */
export function usePersons(page = 1, pageSize = 20) {
  return useQuery({
    queryKey: [...AI_KEYS.persons, page, pageSize],
    queryFn: async () => {
      const { data } = await api.get<{ success: boolean; data: PersonsResponse }>(
        '/ai/persons',
        { params: { page, pageSize } }
      );
      return data.data;
    },
  });
}

/**
 * 获取人物详情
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
  });
}

/**
 * 获取人物的照片
 */
export function usePersonPhotos(id: string, page = 1, pageSize = 20) {
  return useQuery({
    queryKey: [...AI_KEYS.personPhotos(id), page, pageSize],
    queryFn: async () => {
      const { data } = await api.get<{ success: boolean; data: PersonPhotosResponse }>(
        `/ai/persons/${id}/photos`,
        { params: { page, pageSize } }
      );
      return data.data;
    },
    enabled: !!id,
  });
}

/**
 * 获取 AI 处理状态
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
    refetchInterval: 10000, // 每 10 秒刷新一次
  });
}

/**
 * 获取模型状态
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
  });
}

/**
 * 获取照片的 AI 信息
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
  });
}

/**
 * 为人物命名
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
    onSuccess: (_, variables) => {
      queryClient.invalidateQueries({ queryKey: AI_KEYS.persons });
      queryClient.invalidateQueries({ queryKey: AI_KEYS.person(variables.id) });
    },
  });
}

/**
 * 合并人物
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
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: AI_KEYS.persons });
    },
  });
}

/**
 * 语义搜索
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
      queryClient.invalidateQueries({ queryKey: AI_KEYS.status });
      queryClient.invalidateQueries({ queryKey: AI_KEYS.photoInfo(fileId) });
    },
  });
}

/**
 * 批量处理照片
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
      queryClient.invalidateQueries({ queryKey: AI_KEYS.status });
      queryClient.invalidateQueries({ queryKey: AI_KEYS.persons });
    },
  });
}

/**
 * 重新聚类人脸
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
      queryClient.invalidateQueries({ queryKey: AI_KEYS.persons });
      queryClient.invalidateQueries({ queryKey: AI_KEYS.status });
    },
  });
}
