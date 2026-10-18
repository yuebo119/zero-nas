/**
 * useComposeTemplates Hook 单元测试
 * 测试模板列表查询、单个模板详情查询和模板部署 hooks
 *
 * **Validates: Requirements 6.1, 6.2, 6.3, 6.4, 6.5**
 */
import { renderHook, waitFor, act } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import React from 'react';
import {
  useComposeTemplates,
  useComposeTemplate,
  useDeployFromTemplate,
  TEMPLATE_KEYS,
} from '@/hooks/useComposeTemplates';
import { COMPOSE_KEYS } from '@/hooks/useCompose';
import type {
  ComposeTemplate,
  ComposeProject,
  DeployFromTemplateRequest,
} from '@/types/compose';

// Mock api 模块
jest.mock('@/lib/api', () => {
  const mockGet = jest.fn();
  const mockPost = jest.fn();

  return {
    api: {
      get: mockGet,
      post: mockPost,
    },
  };
});

// 获取 mock 函数引用
const getMockApi = () => {
  // eslint-disable-next-line @typescript-eslint/no-require-imports
  const { api } = require('@/lib/api');
  return api;
};

// 创建测试用的 QueryClient wrapper
const createWrapper = () => {
  const queryClient = new QueryClient({
    defaultOptions: {
      queries: {
        retry: false,
        gcTime: 0,
      },
    },
  });

  return {
    wrapper: ({ children }: { children: React.ReactNode }) =>
      React.createElement(QueryClientProvider, { client: queryClient }, children),
    queryClient,
  };
};

// ============================================
// 测试数据
// ============================================

/** 模拟 Nginx 模板 */
const nginxTemplate: ComposeTemplate = {
  id: 'tpl-nginx-001',
  name: 'Nginx',
  description: '高性能 Web 服务器和反向代理',
  category: 'Web 服务器',
  icon: 'nginx',
  composeContent: `version: '3.8'\nservices:\n  nginx:\n    image: nginx:\${NGINX_VERSION}\n    ports:\n      - "\${HTTP_PORT}:80"`,
  parameters: [
    {
      name: 'NGINX_VERSION',
      label: 'Nginx 版本',
      description: '选择 Nginx 镜像版本',
      defaultValue: 'latest',
      type: 'text',
    },
    {
      name: 'HTTP_PORT',
      label: 'HTTP 端口',
      description: '映射到主机的 HTTP 端口',
      defaultValue: '8080',
      type: 'port',
    },
  ],
};

/** 模拟 MySQL 模板 */
const mysqlTemplate: ComposeTemplate = {
  id: 'tpl-mysql-001',
  name: 'MySQL',
  description: '流行的关系型数据库',
  category: '数据库',
  icon: 'mysql',
  composeContent: `version: '3.8'\nservices:\n  mysql:\n    image: mysql:\${MYSQL_VERSION}\n    ports:\n      - "\${MYSQL_PORT}:3306"`,
  parameters: [
    {
      name: 'MYSQL_VERSION',
      label: 'MySQL 版本',
      description: '选择 MySQL 镜像版本',
      defaultValue: '8.0',
      type: 'text',
    },
    {
      name: 'MYSQL_PORT',
      label: 'MySQL 端口',
      description: '映射到主机的 MySQL 端口',
      defaultValue: '3306',
      type: 'port',
    },
    {
      name: 'MYSQL_ROOT_PASSWORD',
      label: 'Root 密码',
      description: 'MySQL root 用户密码',
      defaultValue: '',
      type: 'password',
    },
  ],
};

/** 模拟 Redis 模板 */
const redisTemplate: ComposeTemplate = {
  id: 'tpl-redis-001',
  name: 'Redis',
  description: '高性能键值存储数据库',
  category: '数据库',
  icon: 'redis',
  composeContent: `version: '3.8'\nservices:\n  redis:\n    image: redis:\${REDIS_VERSION}`,
  parameters: [
    {
      name: 'REDIS_VERSION',
      label: 'Redis 版本',
      description: '选择 Redis 镜像版本',
      defaultValue: '7-alpine',
      type: 'text',
    },
  ],
};

/** 所有模拟模板 */
const allTemplates: ComposeTemplate[] = [nginxTemplate, mysqlTemplate, redisTemplate];

/** 模拟部署成功后返回的项目 */
const deployedProject: ComposeProject = {
  id: 'proj-001',
  name: 'my-nginx',
  description: null,
  status: 'stopped',
  serviceCount: 1,
  runningServiceCount: 0,
  currentVersion: 1,
  createdAt: '2024-01-15T10:00:00Z',
  updatedAt: '2024-01-15T10:00:00Z',
  lastDeployedAt: null,
};

// ============================================
// 测试套件
// ============================================

describe('useComposeTemplates Hooks', () => {
  beforeEach(() => {
    jest.clearAllMocks();
  });

  // ============================================
  // TEMPLATE_KEYS 查询键测试
  // ============================================

  describe('TEMPLATE_KEYS 查询键常量', () => {
    /**
     * 测试：根键应包含 compose 和 templates
     */
    it('根键应包含 compose 和 templates', () => {
      expect(TEMPLATE_KEYS.all).toEqual(['compose', 'templates']);
    });

    /**
     * 测试：列表键应包含根键和 list 以及分类参数
     */
    it('列表键应包含根键和 list 以及分类参数', () => {
      expect(TEMPLATE_KEYS.list()).toEqual(['compose', 'templates', 'list', { category: undefined }]);
      expect(TEMPLATE_KEYS.list('数据库')).toEqual(['compose', 'templates', 'list', { category: '数据库' }]);
    });

    /**
     * 测试：详情键应包含根键和 detail 以及模板 ID
     */
    it('详情键应包含根键和 detail 以及模板 ID', () => {
      expect(TEMPLATE_KEYS.detail('tpl-001')).toEqual(['compose', 'templates', 'detail', 'tpl-001']);
    });
  });

  // ============================================
  // useComposeTemplates Hook 测试
  // ============================================

  describe('useComposeTemplates', () => {
    /**
     * 构造后端分页响应（ApiResponse 包装 PagedResult）
     */
    const pagedResponse = (items: ComposeTemplate[]) => ({
      data: {
        data: {
          items,
          pagination: { page: 1, pageSize: 20, total: items.length, totalPages: 1 },
        },
      },
    });

    /**
     * 测试：应成功获取所有模板列表
     * Requirements: 6.1, 6.2
     */
    it('应成功获取所有模板列表', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce(pagedResponse(allTemplates));

      const { wrapper } = createWrapper();
      const { result } = renderHook(() => useComposeTemplates(), { wrapper });

      await waitFor(() => {
        expect(result.current.isSuccess).toBe(true);
      });

      expect(result.current.data?.items).toEqual(allTemplates);
      expect(result.current.data?.items).toHaveLength(3);
      expect(mockApi.get).toHaveBeenCalledWith(
        '/docker/compose/templates',
        { params: { page: 1, pageSize: 20 } },
      );
    });

    /**
     * 测试：应支持按分类筛选模板
     * Requirements: 6.5
     */
    it('应支持按分类筛选模板', async () => {
      const mockApi = getMockApi();
      const dbTemplates = [mysqlTemplate, redisTemplate];
      mockApi.get.mockResolvedValueOnce(pagedResponse(dbTemplates));

      const { wrapper } = createWrapper();
      const { result } = renderHook(() => useComposeTemplates('数据库'), { wrapper });

      await waitFor(() => {
        expect(result.current.isSuccess).toBe(true);
      });

      expect(result.current.data?.items).toEqual(dbTemplates);
      expect(result.current.data?.items).toHaveLength(2);
      expect(mockApi.get).toHaveBeenCalledWith(
        '/docker/compose/templates',
        { params: { category: '数据库', page: 1, pageSize: 20 } },
      );
    });

    /**
     * 测试：不传分类参数时不应在请求中包含 category
     */
    it('不传分类参数时不应在请求中包含 category', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce(pagedResponse(allTemplates));

      const { wrapper } = createWrapper();
      renderHook(() => useComposeTemplates(), { wrapper });

      await waitFor(() => {
        expect(mockApi.get).toHaveBeenCalled();
      });

      expect(mockApi.get).toHaveBeenCalledWith(
        '/docker/compose/templates',
        { params: { page: 1, pageSize: 20 } },
      );
    });

    /**
     * 测试：API 请求失败时应返回错误状态
     */
    it('API 请求失败时应返回错误状态', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockRejectedValueOnce(new Error('网络错误'));

      const { wrapper } = createWrapper();
      const { result } = renderHook(() => useComposeTemplates(), { wrapper });

      await waitFor(() => {
        expect(result.current.isError).toBe(true);
      });

      expect(result.current.error).toBeDefined();
    });

    /**
     * 测试：返回空模板列表时应正常处理
     */
    it('返回空模板列表时应正常处理', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce(pagedResponse([]));

      const { wrapper } = createWrapper();
      const { result } = renderHook(() => useComposeTemplates(), { wrapper });

      await waitFor(() => {
        expect(result.current.isSuccess).toBe(true);
      });

      expect(result.current.data?.items).toEqual([]);
      expect(result.current.data?.items).toHaveLength(0);
    });

    /**
     * 测试：应携带分页参数请求对应页
     */
    it('应携带分页参数请求对应页', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce(pagedResponse(allTemplates));

      const { wrapper } = createWrapper();
      const { result } = renderHook(() => useComposeTemplates(undefined, 2, 10), { wrapper });

      await waitFor(() => {
        expect(result.current.isSuccess).toBe(true);
      });

      expect(mockApi.get).toHaveBeenCalledWith(
        '/docker/compose/templates',
        { params: { page: 2, pageSize: 10 } },
      );
    });
  });

  // ============================================
  // useComposeTemplate Hook 测试
  // ============================================

  describe('useComposeTemplate', () => {
    /**
     * 测试：应成功获取单个模板详情
     * Requirements: 6.2, 6.3
     */
    it('应成功获取单个模板详情', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce({ data: { data: nginxTemplate } });

      const { wrapper } = createWrapper();
      const { result } = renderHook(
        () => useComposeTemplate('tpl-nginx-001'),
        { wrapper },
      );

      await waitFor(() => {
        expect(result.current.isSuccess).toBe(true);
      });

      expect(result.current.data).toEqual(nginxTemplate);
      expect(result.current.data?.name).toBe('Nginx');
      expect(result.current.data?.parameters).toHaveLength(2);
      expect(mockApi.get).toHaveBeenCalledWith(
        '/docker/compose/templates/tpl-nginx-001',
      );
    });

    /**
     * 测试：id 为空字符串时不应发起请求
     */
    it('id 为空字符串时不应发起请求', () => {
      const mockApi = getMockApi();

      const { wrapper } = createWrapper();
      const { result } = renderHook(
        () => useComposeTemplate(''),
        { wrapper },
      );

      expect(result.current.fetchStatus).toBe('idle');
      expect(mockApi.get).not.toHaveBeenCalled();
    });

    /**
     * 测试：模板不存在时应返回错误
     */
    it('模板不存在时应返回错误', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockRejectedValueOnce({
        response: { status: 404, data: { code: 'COMPOSE_TEMPLATE_NOT_FOUND' } },
      });

      const { wrapper } = createWrapper();
      const { result } = renderHook(
        () => useComposeTemplate('non-existent-id'),
        { wrapper },
      );

      await waitFor(() => {
        expect(result.current.isError).toBe(true);
      });

      expect(result.current.error).toBeDefined();
    });
  });

  // ============================================
  // useDeployFromTemplate Hook 测试
  // ============================================

  describe('useDeployFromTemplate', () => {
    /**
     * 测试：应成功从模板部署项目
     * Requirements: 6.3, 6.4
     */
    it('应成功从模板部署项目', async () => {
      const mockApi = getMockApi();
      mockApi.post.mockResolvedValueOnce({ data: { data: deployedProject } });

      const { wrapper } = createWrapper();
      const { result } = renderHook(() => useDeployFromTemplate(), { wrapper });

      const deployRequest: DeployFromTemplateRequest = {
        projectName: 'my-nginx',
        parameters: {
          NGINX_VERSION: 'latest',
          HTTP_PORT: '8080',
        },
      };

      act(() => {
        result.current.mutate({
          templateId: 'tpl-nginx-001',
          request: deployRequest,
        });
      });

      await waitFor(() => {
        expect(result.current.isSuccess).toBe(true);
      });

      expect(result.current.data).toEqual(deployedProject);
      expect(mockApi.post).toHaveBeenCalledWith(
        '/docker/compose/templates/tpl-nginx-001/deploy',
        deployRequest,
      );
    });

    /**
     * 测试：部署成功后应刷新项目列表缓存
     * 验证使用 COMPOSE_KEYS.projects() 进行缓存失效
     */
    it('部署成功后应刷新项目列表缓存', async () => {
      const mockApi = getMockApi();
      mockApi.post.mockResolvedValueOnce({ data: { data: deployedProject } });

      const { wrapper, queryClient } = createWrapper();
      const invalidateSpy = jest.spyOn(queryClient, 'invalidateQueries');

      const { result } = renderHook(() => useDeployFromTemplate(), { wrapper });

      await act(async () => {
        await result.current.mutateAsync({
          templateId: 'tpl-nginx-001',
          request: {
            projectName: 'my-nginx',
            parameters: { NGINX_VERSION: 'latest', HTTP_PORT: '8080' },
          },
        });
      });

      // 验证刷新了项目列表缓存
      expect(invalidateSpy).toHaveBeenCalledWith({
        queryKey: COMPOSE_KEYS.projects(),
      });
    });

    /**
     * 测试：部署失败时应返回错误状态
     */
    it('部署失败时应返回错误状态', async () => {
      const mockApi = getMockApi();
      mockApi.post.mockRejectedValueOnce(new Error('部署失败'));

      const { wrapper } = createWrapper();
      const { result } = renderHook(() => useDeployFromTemplate(), { wrapper });

      act(() => {
        result.current.mutate({
          templateId: 'tpl-nginx-001',
          request: {
            projectName: 'my-nginx',
            parameters: { NGINX_VERSION: 'latest', HTTP_PORT: '8080' },
          },
        });
      });

      await waitFor(() => {
        expect(result.current.isError).toBe(true);
      });

      expect(result.current.error).toBeDefined();
    });

    /**
     * 测试：应正确传递模板参数到 API
     * Requirements: 6.4
     */
    it('应正确传递模板参数到 API', async () => {
      const mockApi = getMockApi();
      mockApi.post.mockResolvedValueOnce({ data: { data: deployedProject } });

      const { wrapper } = createWrapper();
      const { result } = renderHook(() => useDeployFromTemplate(), { wrapper });

      const customParams: DeployFromTemplateRequest = {
        projectName: 'custom-mysql',
        parameters: {
          MYSQL_VERSION: '8.0',
          MYSQL_PORT: '13306',
          MYSQL_ROOT_PASSWORD: 'my-secret-password',
        },
      };

      await act(async () => {
        await result.current.mutateAsync({
          templateId: 'tpl-mysql-001',
          request: customParams,
        });
      });

      expect(mockApi.post).toHaveBeenCalledWith(
        '/docker/compose/templates/tpl-mysql-001/deploy',
        customParams,
      );
    });
  });
});
