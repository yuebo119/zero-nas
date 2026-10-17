// Docker Compose 管理相关类型定义
// 与后端 Nexus.Core/DTOs/ComposeDTOs.cs 对应

import type { Pagination } from './file';

// ============================================
// 项目状态枚举
// ============================================

/** Compose 项目运行状态 */
export type ComposeProjectStatus = 'running' | 'stopped' | 'partial' | 'error';

/** Compose 服务运行状态 */
export type ComposeServiceStatus = 'running' | 'stopped' | 'error';

/** 部署阶段 */
export type ComposeDeployStage = 'pulling' | 'creating' | 'starting' | 'completed' | 'failed';

/** 模板参数类型 */
export type TemplateParameterType = 'text' | 'password' | 'number' | 'port';

/** 模板分类 */
export type TemplateCategory = '数据库' | 'Web 服务器' | '开发工具' | '应用平台';

// ============================================
// 项目相关类型
// ============================================

/**
 * Compose 项目列表项
 * 对应后端 ComposeProjectDto
 */
export interface ComposeProject {
  /** 项目唯一标识 */
  id: string;
  /** 项目名称 */
  name: string;
  /** 项目描述 */
  description: string | null;
  /** 项目运行状态 */
  status: ComposeProjectStatus;
  /** 项目中定义的服务总数 */
  serviceCount: number;
  /** 当前正在运行的服务数量 */
  runningServiceCount: number;
  /** 当前版本号 */
  currentVersion: number;
  /** 创建时间（ISO 8601 格式） */
  createdAt: string;
  /** 最后更新时间（ISO 8601 格式） */
  updatedAt: string;
  /** 最后部署时间（ISO 8601 格式），未部署过则为 null */
  lastDeployedAt: string | null;
}

/**
 * Compose 项目分页响应（后端 GET /docker/compose/projects 返回 PagedResult）
 */
export interface ComposeProjectsResponse {
  items: ComposeProject[];
  pagination: Pagination;
}

/**
 * Compose 模板分页响应（后端 GET /docker/compose/templates 返回 PagedResult）
 */
export interface ComposeTemplatesResponse {
  items: ComposeTemplate[];
  pagination: Pagination;
}

/**
 * Compose 项目详情
 * 对应后端 ComposeProjectDetailDto，包含完整的 Compose 文件内容和服务列表
 */
export interface ComposeProjectDetail extends ComposeProject {
  /** Compose 文件 YAML 内容 */
  composeContent: string;
  /** 项目中所有服务的当前状态列表 */
  services: ComposeService[];
}

// ============================================
// 服务相关类型
// ============================================

/**
 * Compose 服务状态信息
 * 对应后端 ComposeServiceDto
 */
export interface ComposeService {
  /** 服务名称 */
  name: string;
  /** 服务使用的镜像 */
  image: string;
  /** 服务运行状态 */
  status: ComposeServiceStatus;
  /** 期望的副本数量 */
  replicas: number;
  /** 当前正在运行的副本数量 */
  runningReplicas: number;
  /** 端口映射列表（格式如 "8080:80"） */
  ports: string[];
  /** CPU 使用率百分比，未运行时为 null */
  cpuPercent: number | null;
  /** 内存使用量（字节），未运行时为 null */
  memoryUsage: number | null;
}

/**
 * 服务日志
 * 对应后端 ComposeServiceLogsDto
 */
export interface ComposeServiceLogs {
  /** 所属项目 ID */
  projectId: string;
  /** 服务名称 */
  serviceName: string;
  /** 日志内容 */
  logs: string;
  /** 日志获取时间（ISO 8601 格式） */
  timestamp: string;
}

// ============================================
// 环境变量相关类型
// ============================================

/**
 * Compose 环境变量
 * 对应后端 ComposeEnvVarDto
 */
export interface ComposeEnvVar {
  /** 变量名 */
  key: string;
  /** 变量值 */
  value: string;
  /** 是否为敏感变量（包含 PASSWORD/SECRET/KEY/TOKEN 关键词） */
  isSensitive: boolean;
}

// ============================================
// 验证相关类型
// ============================================

/**
 * Compose 文件验证结果
 * 对应后端 ComposeValidationResult
 */
export interface ComposeValidationResult {
  /** 验证是否通过 */
  isValid: boolean;
  /** 验证错误列表 */
  errors: ComposeValidationError[];
  /** 服务预览列表，验证通过时返回 */
  servicePreviews: ComposeServicePreview[] | null;
}

/**
 * Compose 验证错误
 * 对应后端 ComposeValidationError
 */
export interface ComposeValidationError {
  /** 错误所在行号 */
  line: number;
  /** 错误描述信息 */
  message: string;
}

/**
 * Compose 服务预览（验证时返回）
 * 对应后端 ComposeServicePreview
 */
export interface ComposeServicePreview {
  /** 服务名称 */
  name: string;
  /** 服务使用的镜像 */
  image: string;
  /** 端口映射列表 */
  ports: string[];
  /** 卷挂载列表 */
  volumes: string[];
  /** 依赖的其他服务列表 */
  dependsOn: string[];
}

// ============================================
// 版本历史相关类型
// ============================================

/**
 * Compose 版本历史记录
 * 对应后端 ComposeVersionDto
 */
export interface ComposeVersion {
  /** 版本记录唯一标识 */
  id: string;
  /** 版本号 */
  versionNumber: number;
  /** 修改摘要 */
  changeSummary: string | null;
  /** 版本创建时间（ISO 8601 格式） */
  createdAt: string;
}

/**
 * Compose 版本详情（包含完整内容，用于回滚预览）
 * 对应后端 ComposeVersionDetailDto
 */
export interface ComposeVersionDetail extends ComposeVersion {
  /** 该版本的 Compose 文件 YAML 内容 */
  composeContent: string;
  /** 该版本的环境变量快照（JSON 格式） */
  envSnapshot: string | null;
}

// ============================================
// 模板相关类型
// ============================================

/**
 * Compose 应用模板
 * 对应后端 ComposeTemplateDto
 */
export interface ComposeTemplate {
  /** 模板唯一标识 */
  id: string;
  /** 模板名称 */
  name: string;
  /** 模板描述 */
  description: string;
  /** 模板分类（数据库、Web 服务器、开发工具、应用平台） */
  category: string;
  /** 模板图标标识 */
  icon: string;
  /** 模板 Compose 文件 YAML 内容 */
  composeContent: string;
  /** 模板可配置参数列表 */
  parameters: TemplateParameter[];
}

/**
 * 模板参数定义
 * 对应后端 TemplateParameterDto
 */
export interface TemplateParameter {
  /** 参数名称（用于占位符替换） */
  name: string;
  /** 参数显示标签 */
  label: string;
  /** 参数描述说明 */
  description: string;
  /** 参数默认值 */
  defaultValue: string;
  /** 参数类型（text/password/number/port） */
  type: TemplateParameterType;
}

// ============================================
// SignalR 推送相关类型
// ============================================

/**
 * 部署进度信息（通过 SignalR 实时推送）
 * 对应后端 ComposeDeployProgressDto
 */
export interface ComposeDeployProgress {
  /** 项目 ID */
  projectId: string;
  /** 当前部署阶段 */
  stage: ComposeDeployStage;
  /** 进度描述信息 */
  message: string;
  /** 进度百分比（0-100） */
  progressPercent: number;
}

/**
 * 服务日志条目（通过 SignalR 实时推送）
 * 对应后端 ComposeLogEntryDto
 */
export interface ComposeLogEntry {
  /** 项目 ID */
  projectId: string;
  /** 服务名称 */
  serviceName: string;
  /** 日志行内容 */
  line: string;
  /** 日志时间戳（ISO 8601 格式） */
  timestamp: string;
}

/**
 * 服务状态变更通知（通过 SignalR 实时推送）
 * 对应后端 ComposeServiceStatusChangedDto
 */
export interface ComposeServiceStatusChanged {
  /** 项目 ID */
  projectId: string;
  /** 服务名称 */
  serviceName: string;
  /** 变更前状态 */
  oldStatus: ComposeServiceStatus;
  /** 变更后状态 */
  newStatus: ComposeServiceStatus;
  /** 状态变更时间（ISO 8601 格式） */
  timestamp: string;
}

// ============================================
// 请求类型
// ============================================

/**
 * 创建 Compose 项目请求
 * 对应后端 CreateComposeProjectRequest
 */
export interface CreateComposeProjectRequest {
  /** 项目名称（可选，不指定时根据首个服务名称自动生成） */
  name?: string;
  /** 项目描述 */
  description?: string;
  /** Compose 文件 YAML 内容 */
  composeContent: string;
  /** 初始环境变量列表 */
  environment?: ComposeEnvVar[];
}

/**
 * 更新 Compose 项目请求
 * 对应后端 UpdateComposeProjectRequest
 */
export interface UpdateComposeProjectRequest {
  /** 更新后的项目名称 */
  name?: string;
  /** 更新后的项目描述 */
  description?: string;
  /** 更新后的 Compose 文件 YAML 内容 */
  composeContent?: string;
}

/**
 * 从模板部署请求
 * 对应后端 DeployFromTemplateRequest
 */
export interface DeployFromTemplateRequest {
  /** 新项目名称 */
  projectName: string;
  /** 模板参数值映射（参数名 -> 参数值） */
  parameters: Record<string, string>;
}

/**
 * 扩缩容请求
 * 对应后端 ScaleServiceRequest
 */
export interface ScaleServiceRequest {
  /** 目标副本数量（有效范围：0-10） */
  replicas: number;
}

// ============================================
// CLI 执行相关类型
// ============================================

/**
 * Compose CLI 执行结果
 * 对应后端 ComposeExecutionResult
 */
export interface ComposeExecutionResult {
  /** 执行是否成功 */
  success: boolean;
  /** 进程退出码 */
  exitCode: number;
  /** 标准输出内容 */
  output: string;
  /** 标准错误输出内容 */
  error: string;
  /** 执行耗时（毫秒） */
  durationMs: number;
}

// ============================================
// 辅助类型
// ============================================

/**
 * Compose 项目搜索/过滤参数
 */
export interface ComposeProjectFilter {
  /** 搜索关键词（按项目名称模糊匹配） */
  keyword?: string;
  /** 按状态过滤 */
  status?: ComposeProjectStatus;
}

/**
 * Compose 服务日志查询参数
 */
export interface ComposeServiceLogQuery {
  /** 返回的日志行数（默认 100） */
  tail?: number;
}

/**
 * SignalR Hub 事件名称常量
 * 用于前端订阅 ComposeHub 推送事件
 */
export const ComposeHubEvents = {
  /** 部署进度推送 */
  OnDeployProgress: 'OnDeployProgress',
  /** 部署完成推送 */
  OnDeployCompleted: 'OnDeployCompleted',
  /** 部署失败推送 */
  OnDeployFailed: 'OnDeployFailed',
  /** 服务日志推送 */
  OnServiceLog: 'OnServiceLog',
  /** 服务状态变更推送 */
  OnServiceStatusChanged: 'OnServiceStatusChanged',
} as const;

/**
 * SignalR Hub 方法名称常量
 * 用于前端调用 ComposeHub 服务端方法
 */
export const ComposeHubMethods = {
  /** 订阅项目事件 */
  SubscribeToProject: 'SubscribeToProject',
  /** 取消订阅项目事件 */
  UnsubscribeFromProject: 'UnsubscribeFromProject',
  /** 订阅服务日志流 */
  SubscribeToServiceLogs: 'SubscribeToServiceLogs',
  /** 取消订阅服务日志流 */
  UnsubscribeFromServiceLogs: 'UnsubscribeFromServiceLogs',
} as const;
