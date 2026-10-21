/**
 * 分享功能 Hook
 * 提供分享链接的创建、获取、验证和下载功能
 */

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { get, post, put, del } from "@/lib/api";
import type {
  ShareLinkDto,
  ShareInfo,
  CreateShareRequest,
  UpdateShareRequest,
  PaginationDto,
} from "@/types/file";

/**
 * 分享列表响应
 */
interface ShareListResponse {
  items: ShareLinkDto[];
  pagination: PaginationDto;
}

/**
 * 批量分享请求
 */
interface CreateBatchShareRequest {
  fileIds: string[];
  password?: string;
  expiresAt?: string;
  maxDownloads?: number;
}

/**
 * 分享 API 函数
 */
const shareApi = {
  /** 创建分享链接 */
  create: (data: CreateShareRequest) =>
    post<ShareLinkDto>("/share", data),

  /** 创建批量分享链接（多文件打包为 ZIP） */
  createBatch: (data: CreateBatchShareRequest) =>
    post<ShareLinkDto>("/share/batch", data),

  /** 获取用户的分享列表 */
  getList: (page = 1, pageSize = 20) =>
    get<ShareListResponse>("/share", { page, pageSize }),

  /** 获取分享信息（公开访问） */
  getInfo: (token: string) =>
    get<ShareInfo>(`/share/${token}`),

  /** 验证分享密码 */
  verifyPassword: (token: string, password: string) =>
    post<boolean>(`/share/${token}/verify`, { password }),

  /** 更新分享链接 */
  update: (shareId: string, data: UpdateShareRequest) =>
    put<ShareLinkDto>(`/share/${shareId}`, data),

  /** 删除分享链接 */
  delete: (shareId: string) =>
    del<void>(`/share/${shareId}`),
};

/**
 * 获取用户分享列表 Hook
 */
export function useShareList(page = 1, pageSize = 20) {
  return useQuery({
    queryKey: ["shares", page, pageSize],
    queryFn: () => shareApi.getList(page, pageSize),
  });
}

/**
 * 获取分享信息 Hook（公开访问）
 */
export function useShareInfo(token: string) {
  return useQuery({
    queryKey: ["share", token],
    queryFn: () => shareApi.getInfo(token),
    enabled: !!token,
  });
}

/**
 * 创建分享链接 Hook
 */
export function useCreateShare() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: shareApi.create,
    onSuccess: () => {
      // 刷新分享列表
      queryClient.invalidateQueries({ queryKey: ["shares"] });
      // 刷新文件列表（更新 isShared 状态）
      queryClient.invalidateQueries({ queryKey: ["files"] });
    },
  });
}

/**
 * 创建批量分享链接 Hook（多文件打包为 ZIP）
 */
export function useCreateBatchShare() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: shareApi.createBatch,
    onSuccess: () => {
      // 刷新分享列表
      queryClient.invalidateQueries({ queryKey: ["shares"] });
      // 刷新文件列表
      queryClient.invalidateQueries({ queryKey: ["files"] });
    },
  });
}

/**
 * 验证分享密码 Hook
 */
export function useVerifySharePassword() {
  return useMutation({
    mutationFn: ({ token, password }: { token: string; password: string }) =>
      shareApi.verifyPassword(token, password),
  });
}

/**
 * 更新分享链接 Hook
 */
export function useUpdateShare() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: ({
      shareId,
      data,
    }: {
      shareId: string;
      data: UpdateShareRequest;
    }) => shareApi.update(shareId, data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ["shares"] });
    },
  });
}

/**
 * 删除分享链接 Hook
 */
export function useDeleteShare() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: shareApi.delete,
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ["shares"] });
      queryClient.invalidateQueries({ queryKey: ["files"] });
    },
  });
}

/**
 * 获取分享下载 URL
 *
 * 传入 fileName 时把文件名拼进 URL 末段：忽略 Content-Disposition 的客户端
 * （旧浏览器、部分下载管理器、地址栏另存为）会拿末段当文件名，
 * 否则会存成无扩展名的 "download"。响应头仍然照常返回真实文件名。
 */
export function getShareDownloadUrl(
  token: string,
  password?: string,
  fileName?: string
): string {
  const baseUrl = process.env.NEXT_PUBLIC_API_URL || "http://localhost:5000/api/v1";
  let url = `${baseUrl}/share/${token}/download`;
  if (fileName) {
    url += `/${encodeURIComponent(fileName)}`;
  }
  if (password) {
    url += `?password=${encodeURIComponent(password)}`;
  }
  return url;
}

/**
 * 复制分享链接到剪贴板
 */
export async function copyShareLink(token: string): Promise<boolean> {
  const baseUrl = typeof window !== "undefined" ? window.location.origin : "";
  const shareUrl = `${baseUrl}/s/${token}`;
  
  try {
    await navigator.clipboard.writeText(shareUrl);
    return true;
  } catch {
    // 降级方案：使用 execCommand
    const textArea = document.createElement("textarea");
    textArea.value = shareUrl;
    document.body.appendChild(textArea);
    textArea.select();
    const success = document.execCommand("copy");
    document.body.removeChild(textArea);
    return success;
  }
}
