# 需求文档

## 简介

本文档定义了 Nexus NAS 系统中 Docker 管理页面的功能增强需求。基于现有的容器和镜像基础管理功能，扩展实现容器终端、Docker Compose 支持、创建容器对话框、容器详情面板、镜像搜索、网络管理、卷管理等高级功能，并优化整体用户体验。

## 术语表

- **Docker_Service**: Docker 后端服务，负责与 Docker 守护进程通信
- **Container_Terminal**: 容器终端组件，通过 WebSocket 提供实时命令行交互
- **Container_Manager**: 容器管理模块，处理容器的创建、启动、停止等操作
- **Image_Manager**: 镜像管理模块，处理镜像的拉取、删除、搜索等操作
- **Network_Manager**: 网络管理模块，处理 Docker 网络的查看和管理
- **Volume_Manager**: 卷管理模块，处理 Docker 卷的查看和管理
- **Compose_Manager**: Docker Compose 管理模块，处理 Compose 文件的解析和部署
- **SignalR_Hub**: SignalR 实时通信中心，用于容器终端的双向通信

## 需求

### 需求 1：容器终端功能

**用户故事：** 作为系统管理员，我希望能够进入容器执行命令，以便进行调试和管理操作。

#### 验收标准

1. WHEN 用户点击容器的终端按钮 THEN Container_Terminal SHALL 打开一个终端对话框并建立 WebSocket 连接
2. WHEN WebSocket 连接建立成功 THEN Container_Terminal SHALL 在容器内启动一个交互式 shell（/bin/bash 或 /bin/sh）
3. WHEN 用户在终端输入命令 THEN Container_Terminal SHALL 通过 WebSocket 发送命令到容器并实时显示输出
4. WHEN 容器输出数据 THEN Container_Terminal SHALL 实时渲染输出内容，支持 ANSI 颜色代码
5. WHEN 用户关闭终端对话框 THEN Container_Terminal SHALL 断开 WebSocket 连接并清理资源
6. IF WebSocket 连接断开 THEN Container_Terminal SHALL 显示断开提示并提供重连选项

### 需求 2：创建容器对话框

**用户故事：** 作为系统管理员，我希望能够通过图形界面创建新容器，以便快速部署应用。

#### 验收标准

1. WHEN 用户点击创建容器按钮 THEN Container_Manager SHALL 打开创建容器对话框
2. WHEN 用户填写容器配置 THEN Container_Manager SHALL 支持配置容器名称、镜像、端口映射、环境变量、卷挂载
3. WHEN 用户添加端口映射 THEN Container_Manager SHALL 支持动态添加多个端口映射配置（主机端口:容器端口/协议）
4. WHEN 用户添加环境变量 THEN Container_Manager SHALL 支持动态添加多个键值对形式的环境变量
5. WHEN 用户添加卷挂载 THEN Container_Manager SHALL 支持动态添加多个卷挂载配置（主机路径:容器路径:读写模式）
6. WHEN 用户提交创建请求 THEN Container_Manager SHALL 验证配置并创建容器
7. IF 创建成功 THEN Container_Manager SHALL 关闭对话框并刷新容器列表
8. IF 创建失败 THEN Container_Manager SHALL 显示错误信息并保留用户输入

### 需求 3：容器详情面板

**用户故事：** 作为系统管理员，我希望能够查看容器的完整配置信息，以便了解容器的运行状态和配置。

#### 验收标准

1. WHEN 用户点击容器名称或详情按钮 THEN Container_Manager SHALL 打开容器详情面板
2. WHEN 详情面板打开 THEN Container_Manager SHALL 显示容器基本信息（ID、名称、镜像、状态、创建时间）
3. WHEN 详情面板打开 THEN Container_Manager SHALL 显示容器网络配置（IP 地址、端口映射、网络模式）
4. WHEN 详情面板打开 THEN Container_Manager SHALL 显示容器存储配置（挂载的卷、绑定挂载）
5. WHEN 详情面板打开 THEN Container_Manager SHALL 显示容器环境变量列表
6. WHEN 容器正在运行 THEN Container_Manager SHALL 显示实时资源使用情况（CPU、内存、网络 I/O）

### 需求 4：镜像搜索功能

**用户故事：** 作为系统管理员，我希望能够从 Docker Hub 搜索镜像，以便快速找到需要的镜像。

#### 验收标准

1. WHEN 用户在拉取镜像对话框输入搜索关键词 THEN Image_Manager SHALL 从 Docker Hub 搜索匹配的镜像
2. WHEN 搜索完成 THEN Image_Manager SHALL 显示搜索结果列表，包含镜像名称、描述、星标数、官方标识
3. WHEN 用户选择搜索结果中的镜像 THEN Image_Manager SHALL 自动填充镜像名称到输入框
4. WHEN 搜索过程中 THEN Image_Manager SHALL 显示加载状态
5. IF 搜索失败 THEN Image_Manager SHALL 显示错误提示

### 需求 5：Docker Compose 支持

**用户故事：** 作为系统管理员，我希望能够通过 Docker Compose 文件部署多容器应用，以便简化复杂应用的部署。

#### 验收标准

1. WHEN 用户点击 Compose 部署按钮 THEN Compose_Manager SHALL 打开 Compose 部署对话框
2. WHEN 用户上传或粘贴 Compose 文件内容 THEN Compose_Manager SHALL 解析并验证 YAML 格式
3. WHEN Compose 文件有效 THEN Compose_Manager SHALL 显示将要创建的服务列表预览
4. WHEN 用户确认部署 THEN Compose_Manager SHALL 按照 Compose 文件创建所有服务
5. WHEN 部署过程中 THEN Compose_Manager SHALL 显示每个服务的部署进度
6. IF 部署失败 THEN Compose_Manager SHALL 显示失败原因并支持回滚已创建的容器

### 需求 6：网络管理

**用户故事：** 作为系统管理员，我希望能够查看和管理 Docker 网络，以便配置容器间的网络通信。

#### 验收标准

1. WHEN 用户切换到网络标签页 THEN Network_Manager SHALL 显示所有 Docker 网络列表
2. WHEN 显示网络列表 THEN Network_Manager SHALL 显示网络名称、驱动类型、子网、网关、连接的容器数
3. WHEN 用户点击创建网络按钮 THEN Network_Manager SHALL 打开创建网络对话框
4. WHEN 用户填写网络配置 THEN Network_Manager SHALL 支持配置网络名称、驱动类型、子网、网关
5. WHEN 用户删除网络 THEN Network_Manager SHALL 检查是否有容器连接，并提示确认
6. IF 网络有容器连接 THEN Network_Manager SHALL 阻止删除并显示连接的容器列表

### 需求 7：卷管理

**用户故事：** 作为系统管理员，我希望能够查看和管理 Docker 卷，以便管理容器的持久化存储。

#### 验收标准

1. WHEN 用户切换到卷标签页 THEN Volume_Manager SHALL 显示所有 Docker 卷列表
2. WHEN 显示卷列表 THEN Volume_Manager SHALL 显示卷名称、驱动类型、挂载点、创建时间、使用的容器数
3. WHEN 用户点击创建卷按钮 THEN Volume_Manager SHALL 打开创建卷对话框
4. WHEN 用户填写卷配置 THEN Volume_Manager SHALL 支持配置卷名称、驱动类型、驱动选项
5. WHEN 用户删除卷 THEN Volume_Manager SHALL 检查是否有容器使用，并提示确认
6. IF 卷正在被使用 THEN Volume_Manager SHALL 阻止删除并显示使用该卷的容器列表
7. WHEN 用户点击清理未使用卷按钮 THEN Volume_Manager SHALL 删除所有未被任何容器使用的卷

### 需求 8：UI 优化与响应式布局

**用户故事：** 作为用户，我希望 Docker 管理页面在各种设备上都能良好显示，以便在不同场景下使用。

#### 验收标准

1. WHEN 页面在移动设备上显示 THEN Docker_Service SHALL 使用适合移动端的布局（卡片式列表替代表格）
2. WHEN 页面在平板设备上显示 THEN Docker_Service SHALL 使用中等密度的布局
3. WHEN 页面在桌面设备上显示 THEN Docker_Service SHALL 使用完整的表格布局
4. WHEN 数据正在加载 THEN Docker_Service SHALL 显示骨架屏加载状态
5. WHEN 操作正在执行 THEN Docker_Service SHALL 显示操作进度指示器
6. IF 操作失败 THEN Docker_Service SHALL 显示友好的错误提示并提供重试选项
7. WHEN 容器状态变化 THEN Docker_Service SHALL 使用动画过渡效果平滑更新 UI
