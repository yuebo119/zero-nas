# 实现计划：Docker 管理页面增强

## 概述

本实现计划将 Docker 管理页面增强功能分解为可执行的编码任务，按优先级顺序实现。

## 任务

- [x] 1. 扩展后端 Docker 服务接口
  - [x] 1.1 添加容器详情 API
    - 在 `IDockerService` 中添加 `GetContainerDetailAsync` 方法
    - 返回完整的容器配置信息（环境变量、卷挂载、网络配置等）
    - _需求: 3.2_
  
  - [x] 1.2 添加网络管理 API
    - 添加 `GetNetworksAsync`、`CreateNetworkAsync`、`RemoveNetworkAsync` 方法
    - 在 `DockerEndpoints.cs` 中添加对应端点
    - _需求: 6.1, 6.3, 6.4_
  
  - [x] 1.3 添加卷管理 API
    - 添加 `GetVolumesAsync`、`CreateVolumeAsync`、`RemoveVolumeAsync` 方法
    - 在 `DockerEndpoints.cs` 中添加对应端点
    - _需求: 7.1, 7.3, 7.4_
  
  - [x] 1.4 添加镜像搜索 API
    - 添加 `SearchImagesAsync` 方法
    - 在 `DockerEndpoints.cs` 中添加搜索端点
    - _需求: 5.1_
  
  - [x] 1.5 添加批量操作 API
    - 添加 `BatchOperationAsync` 方法
    - 支持批量启动、停止、重启、删除容器
    - _需求: 8.6_

- [x] 2. 检查点 - 确保后端 API 测试通过
  - 运行后端单元测试
  - 如有问题，询问用户

- [x] 3. 扩展前端类型定义
  - [x] 3.1 添加容器详情类型
    - 在 `types/docker.ts` 中添加 `ContainerDetail`、`ContainerConfig` 等类型
    - _需求: 3.2_
  
  - [x] 3.2 添加网络和卷类型
    - 添加 `DockerNetwork`、`DockerVolume` 类型
    - _需求: 6.1, 7.1_
  
  - [x] 3.3 添加镜像搜索类型
    - 添加 `ImageSearchResult` 类型
    - _需求: 5.1_

- [x] 4. 扩展前端 Hooks
  - [x] 4.1 添加容器详情 Hook
    - 在 `useDocker.ts` 中添加 `useContainerDetail` Hook
    - _需求: 3.2_
  
  - [x] 4.2 添加网络管理 Hooks
    - 添加 `useNetworks`、`useCreateNetwork`、`useRemoveNetwork` Hooks
    - _需求: 6.1, 6.3, 6.4_
  
  - [x] 4.3 添加卷管理 Hooks
    - 添加 `useVolumes`、`useCreateVolume`、`useRemoveVolume` Hooks
    - _需求: 7.1, 7.3, 7.4_
  
  - [x] 4.4 添加镜像搜索 Hook
    - 添加 `useSearchImages` Hook
    - _需求: 5.1_
  
  - [x] 4.5 添加批量操作 Hook
    - 添加 `useBatchContainerOperation` Hook
    - _需求: 8.6_

- [x] 5. 实现容器详情面板
  - [x] 5.1 创建 ContainerDetailPanel 组件
    - 创建 `frontend/src/components/docker/ContainerDetailPanel.tsx`
    - 实现可展开的详情面板
    - 显示端口映射、环境变量、卷挂载、网络配置
    - _需求: 3.1, 3.2, 3.3, 3.4, 3.5, 3.6, 3.7_
  
  - [x] 5.2 集成到 ContainerList 组件
    - 修改 `ContainerList.tsx` 支持行点击展开详情
    - _需求: 3.1_

- [x] 6. 检查点 - 确保容器详情功能正常
  - 测试容器详情面板展开/收起
  - 如有问题，询问用户

- [x] 7. 实现创建容器功能
  - [x] 7.1 创建 CreateContainerDialog 组件
    - 创建 `frontend/src/components/docker/CreateContainerDialog.tsx`
    - 实现分步表单：基本信息 → 端口映射 → 环境变量 → 卷挂载 → 确认
    - _需求: 2.1, 2.2, 2.3, 2.4, 2.5, 2.6, 2.7_
  
  - [x] 7.2 创建端口映射配置组件
    - 创建 `PortMappingConfig.tsx` 子组件
    - 支持添加/删除端口映射
    - _需求: 2.3_
  
  - [x] 7.3 创建环境变量配置组件
    - 创建 `EnvironmentConfig.tsx` 子组件
    - 支持添加/删除环境变量
    - _需求: 2.4_
  
  - [x] 7.4 创建卷挂载配置组件
    - 创建 `VolumeMountConfig.tsx` 子组件
    - 支持添加/删除卷挂载
    - _需求: 2.5_

- [x] 8. 增强拉取镜像对话框
  - [x] 8.1 添加镜像搜索功能
    - 修改 `PullImageDialog.tsx`
    - 添加搜索输入框和搜索结果列表
    - _需求: 5.1, 5.2, 5.3_
  
  - [x] 8.2 添加标签选择功能
    - 显示镜像的可用标签列表
    - 支持选择要拉取的标签
    - _需求: 5.4, 5.5_

- [x] 9. 检查点 - 确保创建容器和拉取镜像功能正常
  - 测试创建容器流程
  - 测试镜像搜索和拉取
  - 如有问题，询问用户

- [x] 10. 实现网络管理功能
  - [x] 10.1 创建 NetworkList 组件
    - 创建 `frontend/src/components/docker/NetworkList.tsx`
    - 显示网络列表（名称、驱动、作用域、容器数）
    - _需求: 6.1, 6.2_
  
  - [x] 10.2 创建 CreateNetworkDialog 组件
    - 创建 `frontend/src/components/docker/CreateNetworkDialog.tsx`
    - 支持配置网络名称和驱动
    - _需求: 6.3_
  
  - [x] 10.3 添加网络标签页到 Docker 页面
    - 修改 `docker/page.tsx` 添加网络标签页
    - _需求: 6.1_

- [x] 11. 实现卷管理功能
  - [x] 11.1 创建 VolumeList 组件
    - 创建 `frontend/src/components/docker/VolumeList.tsx`
    - 显示卷列表（名称、驱动、挂载点、大小）
    - _需求: 7.1, 7.2_
  
  - [x] 11.2 创建 CreateVolumeDialog 组件
    - 创建 `frontend/src/components/docker/CreateVolumeDialog.tsx`
    - 支持配置卷名称和驱动
    - _需求: 7.3_
  
  - [x] 11.3 添加卷标签页到 Docker 页面
    - 修改 `docker/page.tsx` 添加卷标签页
    - _需求: 7.1_

- [x] 12. 检查点 - 确保网络和卷管理功能正常
  - 测试网络列表和创建
  - 测试卷列表和创建
  - 如有问题，询问用户

- [x] 13. 实现 UI 优化
  - [x] 13.1 添加容器搜索和筛选
    - 在 ContainerList 上方添加搜索框
    - 添加状态筛选下拉框
    - _需求: 8.2_
  
  - [x] 13.2 添加批量操作功能
    - 添加复选框支持多选容器
    - 添加批量操作工具栏
    - _需求: 8.6_
  
  - [x] 13.3 优化响应式布局
    - 调整移动端布局
    - 优化表格在小屏幕上的显示
    - _需求: 8.1_
  
  - [x] 13.4 优化加载状态和错误处理
    - 添加操作加载状态指示
    - 优化错误提示显示
    - _需求: 8.3, 8.4_
  
  - [x] 13.5 添加统计卡片点击跳转
    - 点击统计卡片跳转到对应列表
    - _需求: 8.5_

- [x] 14. 更新组件导出
  - [x] 14.1 更新 index.ts 导出
    - 更新 `frontend/src/components/docker/index.ts`
    - 导出所有新创建的组件
    - _需求: 全部_

- [x] 15. 最终检查点 - 确保所有功能正常
  - 运行前端测试
  - 手动测试所有功能
  - 如有问题，询问用户

## 备注

- 容器终端功能（需求 1）和 Docker Compose 支持（需求 4）由于复杂度较高，暂时不在本次迭代中实现
- 所有任务都是必需的，确保代码质量
- 检查点用于确保增量进度的正确性
