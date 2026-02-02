// Docker 管理相关类型定义

// Docker 统计概览
export interface DockerStats {
  runningContainers: number;
  pausedContainers: number;
  stoppedContainers: number;
  totalContainers: number;
  totalImages: number;
  totalImageSize: number;
}

// 端口映射
export interface PortMapping {
  privatePort: number;
  publicPort: number | null;
  type: string;
}

// 容器资源使用情况
export interface ContainerResourceUsage {
  cpuPercent: number;
  memoryUsage: number;
  memoryLimit: number;
  memoryPercent: number;
  networkRx: number;
  networkTx: number;
}

// 容器信息
export interface Container {
  id: string;
  name: string;
  image: string;
  imageId: string;
  status: string;
  state: string;
  created: string;
  ports: PortMapping[];
  resourceUsage: ContainerResourceUsage | null;
}

// 镜像信息
export interface DockerImage {
  id: string;
  repoTags: string[];
  size: number;
  created: string;
  containers: number;
}

// 容器日志
export interface ContainerLogs {
  containerId: string;
  logs: string;
  timestamp: string;
}

// Docker 操作结果
export interface DockerOperationResult {
  success: boolean;
  message?: string;
  containerId?: string;
}

// 拉取镜像请求
export interface PullImageRequest {
  imageName: string;
  tag?: string;
}

// 创建容器请求
export interface CreateContainerRequest {
  name: string;
  image: string;
  ports?: PortMappingRequest[];
  environment?: Record<string, string>;
  volumes?: VolumeMountRequest[];
  autoStart?: boolean;
}

// 端口映射请求
export interface PortMappingRequest {
  containerPort: number;
  hostPort: number;
  protocol?: string;
}

// 卷挂载请求
export interface VolumeMountRequest {
  hostPath: string;
  containerPath: string;
  readOnly?: boolean;
}
