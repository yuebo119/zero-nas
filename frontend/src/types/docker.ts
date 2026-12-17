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
interface PortMapping {
  privatePort: number;
  publicPort: number | null;
  type: string;
}

// 容器资源使用情况
interface ContainerResourceUsage {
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

// ============================================
// 容器详情相关类型
// ============================================

// 容器配置
interface ContainerConfig {
  hostname: string;
  user: string;
  workingDir: string;
  entrypoint: string[];
  cmd: string[];
  env: string[];
}

// 网络信息
interface NetworkInfo {
  networkId: string;
  endpointId: string;
  gateway: string;
  ipAddress: string;
  ipPrefixLen: number;
  macAddress: string;
}

// 端口绑定
interface PortBinding {
  hostIp: string;
  hostPort: string;
}

// 网络设置
interface NetworkSettings {
  networks: Record<string, NetworkInfo>;
  ports: Record<string, PortBinding[]>;
}

// 挂载点
interface Mount {
  type: string;
  source: string;
  destination: string;
  mode: string;
  rw: boolean;
}

// 重启策略
interface RestartPolicy {
  name: string;
  maximumRetryCount: number;
}

// 主机配置
interface HostConfig {
  memory: number;
  memorySwap: number;
  cpuShares: number;
  nanoCpus: number;
  restartPolicy: RestartPolicy;
  binds: string[];
  networkMode: string;
}

// 容器详情
export interface ContainerDetail extends Container {
  config: ContainerConfig;
  networkSettings: NetworkSettings;
  mounts: Mount[];
  hostConfig: HostConfig;
}

// ============================================
// 网络管理相关类型
// ============================================

// Docker 网络
export interface DockerNetwork {
  id: string;
  name: string;
  driver: string;
  scope: string;
  containerCount: number;
  created: string;
}

// IPAM 池配置
interface IpamPoolConfig {
  subnet: string;
  gateway: string;
  ipRange?: string;
}

// IPAM 配置
interface IpamConfig {
  driver: string;
  config: IpamPoolConfig[];
}

// 容器端点
interface ContainerEndpoint {
  name: string;
  endpointId: string;
  macAddress: string;
  ipv4Address: string;
  ipv6Address: string;
}

// 网络详情
export interface NetworkDetail {
  id: string;
  name: string;
  driver: string;
  scope: string;
  ipam: IpamConfig;
  containers: Record<string, ContainerEndpoint>;
  created: string;
  internal: boolean;
  attachable: boolean;
  labels: Record<string, string>;
}

// 创建网络请求
export interface CreateNetworkRequest {
  name: string;
  driver?: string;
  subnet?: string;
  gateway?: string;
  internal?: boolean;
  attachable?: boolean;
  labels?: Record<string, string>;
}

// 创建网络结果
export interface CreateNetworkResult {
  success: boolean;
  networkId?: string;
  message?: string;
}

// ============================================
// 卷管理相关类型
// ============================================

// Docker 卷
export interface DockerVolume {
  name: string;
  driver: string;
  mountpoint: string;
  size: number;
  created: string;
  inUse: boolean;
}

// 卷详情
export interface VolumeDetail {
  name: string;
  driver: string;
  mountpoint: string;
  labels: Record<string, string>;
  scope: string;
  created: string;
  options?: Record<string, string>;
  usedByContainers: string[];
}

// 创建卷请求
export interface CreateVolumeRequest {
  name: string;
  driver?: string;
  labels?: Record<string, string>;
  driverOpts?: Record<string, string>;
}

// 创建卷结果
export interface CreateVolumeResult {
  success: boolean;
  volumeName?: string;
  message?: string;
}

// ============================================
// 镜像搜索相关类型
// ============================================

// 镜像搜索结果
export interface ImageSearchResult {
  name: string;
  description: string;
  starCount: number;
  isOfficial: boolean;
  isAutomated: boolean;
}

// ============================================
// 批量操作相关类型
// ============================================

// 批量操作请求
export interface BatchContainerOperationRequest {
  containerIds: string[];
  operation: 'start' | 'stop' | 'restart' | 'remove';
}

// 单个容器操作结果
interface ContainerOperationResultItem {
  containerId: string;
  containerName: string;
  success: boolean;
  message?: string;
}

// 批量操作结果
export interface BatchContainerOperationResult {
  success: boolean;
  totalCount: number;
  successCount: number;
  failedCount: number;
  results: ContainerOperationResultItem[];
}

// ============================================
// 容器运行时探测与安装相关类型
// ============================================

export type ContainerRuntimeKind = 'docker' | 'wslc';

export type ContainerRuntimeState =
  | 'ready'
  | 'docker-stopped'
  | 'wslc-only'
  | 'not-installed';

export interface DockerRuntimeStatus {
  installed: boolean;
  daemonAvailable: boolean;
  desktopInstalled: boolean;
  executablePath: string | null;
  version: string | null;
  endpoint: string | null;
}

export interface WslcRuntimeStatus {
  platformSupported: boolean;
  installed: boolean;
  version: string | null;
  executablePath: string | null;
  wslInstalled: boolean;
  wslVersion: string | null;
  wslExecutablePath: string | null;
}

export interface RuntimeInstallOption {
  runtime: ContainerRuntimeKind;
  displayName: string;
  sourceName: string;
  sourceUrl: string;
  command: string;
  autoInstallSupported: boolean;
  requiresAdmin: boolean;
}

export interface ContainerRuntimeInfo {
  platform: string;
  architecture: string;
  state: ContainerRuntimeState;
  activeRuntime: ContainerRuntimeKind | 'none';
  dockerManagerAvailable: boolean;
  docker: DockerRuntimeStatus;
  wslc: WslcRuntimeStatus;
  installOptions: RuntimeInstallOption[];
}

export type RuntimeInstallState =
  | 'idle'
  | 'downloading'
  | 'installing'
  | 'configuring'
  | 'completed'
  | 'failed'
  | 'cancelled';

export interface RuntimeInstallProgress {
  state: RuntimeInstallState;
  runtime: string;
  downloadedBytes: number;
  totalBytes: number;
  percent: number;
  message: string;
  error: string | null;
  sourceUrl: string | null;
  version: string | null;
  startedAt: string | null;
  completedAt: string | null;
}
