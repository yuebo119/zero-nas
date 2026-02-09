# 需求文档：容器终端 (WebTerminal)

## 简介

为 Nexus NAS 的 Docker 管理模块新增容器终端功能，允许管理员通过 Web 界面直接访问运行中容器的交互式终端（等同于 `docker exec -it`）。前端使用 xterm.js 终端模拟器，后端通过 SignalR WebSocket 与 Docker Engine API 进行双向数据流转发，实现实时的终端输入输出。

## 术语表

- **Terminal_Hub**: 后端 SignalR Hub，负责管理终端 WebSocket 连接和消息转发
- **Terminal_Service**: 后端服务，负责与 Docker Engine 交互，管理 exec 实例的生命周期
- **Session_Manager**: 后端组件，负责跟踪和管理所有活跃的终端会话
- **Terminal_Component**: 前端 xterm.js 终端 UI 组件，渲染终端界面并处理用户输入
- **Terminal_Store**: 前端 Zustand 状态管理，维护终端会话列表和连接状态
- **Terminal_Session**: 一个完整的终端连接实例，包含 exec ID、容器 ID、shell 类型和连接状态
- **Exec_Instance**: Docker Engine 中通过 exec create 创建的命令执行实例
- **Resize_Message**: 终端窗口大小变更时发送的行列数消息

## 需求

### 需求 1：终端会话创建

**用户故事：** 作为管理员，我希望能够为运行中的容器创建交互式终端会话，以便直接在 Web 界面中执行命令。

#### 验收标准

1. WHEN 管理员请求为一个运行中的容器创建终端会话, THE Terminal_Service SHALL 通过 Docker Engine API 创建一个 Exec_Instance 并返回包含会话 ID 的 Terminal_Session 对象
2. WHEN 管理员指定 shell 类型（/bin/bash、/bin/sh 或 /bin/zsh）, THE Terminal_Service SHALL 使用指定的 shell 创建 Exec_Instance
3. WHEN 管理员未指定 shell 类型, THE Terminal_Service SHALL 按照 /bin/bash → /bin/sh 的顺序自动检测容器中可用的 shell
4. IF 目标容器未处于运行状态, THEN THE Terminal_Service SHALL 返回错误码 TERM_001 和描述信息"容器未运行，无法创建终端会话"
5. IF Docker Engine 不可用, THEN THE Terminal_Service SHALL 返回错误码 TERM_002 和描述信息"Docker 服务不可用"
6. WHEN 终端会话创建成功, THE Session_Manager SHALL 将该 Terminal_Session 注册到活跃会话列表中

### 需求 2：终端实时双向通信

**用户故事：** 作为管理员，我希望终端输入和输出能够实时双向传输，以获得流畅的命令行交互体验。

#### 验收标准

1. WHEN 用户在 Terminal_Component 中输入字符, THE Terminal_Hub SHALL 在 50ms 内将输入数据转发至对应的 Exec_Instance 标准输入流
2. WHEN Exec_Instance 产生标准输出或标准错误输出, THE Terminal_Hub SHALL 在 50ms 内将输出数据转发至对应的 Terminal_Component
3. THE Terminal_Hub SHALL 使用二进制消息格式传输终端数据以支持完整的 ANSI 转义序列和 UTF-8 编码
4. WHEN 多个终端会话同时活跃, THE Terminal_Hub SHALL 确保每个会话的数据流独立传输，互不干扰

### 需求 3：终端窗口大小自适应

**用户故事：** 作为管理员，我希望终端窗口能够自适应浏览器窗口大小变化，以获得最佳的显示效果。

#### 验收标准

1. WHEN 浏览器窗口大小发生变化, THE Terminal_Component SHALL 重新计算终端的行数和列数
2. WHEN Terminal_Component 检测到行列数变化, THE Terminal_Hub SHALL 将新的行列数通过 Resize_Message 发送至 Exec_Instance
3. WHEN Exec_Instance 收到 Resize_Message, THE Terminal_Service SHALL 调用 Docker Engine API 的 exec resize 接口更新终端尺寸
4. THE Terminal_Component SHALL 使用 xterm.js 的 FitAddon 实现自动尺寸适配

### 需求 4：多终端会话管理

**用户故事：** 作为管理员，我希望能够同时打开多个终端会话并在它们之间切换，以便同时操作多个容器。

#### 验收标准

1. THE Session_Manager SHALL 支持同时维护多个活跃的 Terminal_Session
2. WHEN 管理员请求终端会话列表, THE Session_Manager SHALL 返回所有活跃会话的信息，包含会话 ID、容器 ID、容器名称、shell 类型和创建时间
3. WHEN 管理员切换到另一个终端会话, THE Terminal_Component SHALL 保留之前会话的终端缓冲区内容
4. WHEN 管理员关闭一个终端会话, THE Terminal_Service SHALL 终止对应的 Exec_Instance 并释放相关资源
5. WHEN 管理员关闭一个终端会话, THE Session_Manager SHALL 从活跃会话列表中移除该 Terminal_Session

### 需求 5：终端连接断开与重连

**用户故事：** 作为管理员，我希望终端在网络断开后能够自动重连，以避免因短暂的网络波动而丢失工作进度。

#### 验收标准

1. WHEN SignalR 连接断开, THE Terminal_Store SHALL 将对应会话的连接状态更新为"断开"
2. WHEN SignalR 连接断开, THE Terminal_Component SHALL 在终端界面显示断开提示信息
3. WHEN SignalR 连接断开, THE Terminal_Hub SHALL 在 3 秒后开始自动重连，采用指数退避策略，最大重连间隔为 30 秒
4. WHEN SignalR 重连成功, THE Terminal_Service SHALL 检查原有 Exec_Instance 是否仍然存活
5. IF 原有 Exec_Instance 仍然存活, THEN THE Terminal_Hub SHALL 重新附加到该 Exec_Instance 的数据流
6. IF 原有 Exec_Instance 已终止, THEN THE Terminal_Service SHALL 创建新的 Exec_Instance 并通知 Terminal_Component 会话已重建
7. WHEN 重连成功, THE Terminal_Component SHALL 清除断开提示并恢复正常交互

### 需求 6：安全控制

**用户故事：** 作为系统管理员，我希望终端功能仅限管理员使用，以防止未授权用户访问容器内部。

#### 验收标准

1. THE Terminal_Hub SHALL 在 WebSocket 连接建立时验证用户的 JWT Token 和管理员角色
2. IF 用户未通过身份验证或不具备管理员角色, THEN THE Terminal_Hub SHALL 拒绝连接并返回 401 状态码
3. WHEN 终端会话创建时, THE Terminal_Service SHALL 记录审计日志，包含用户 ID、容器 ID、shell 类型和操作时间
4. WHEN 终端会话关闭时, THE Terminal_Service SHALL 记录审计日志，包含用户 ID、会话 ID、会话持续时间和关闭原因

### 需求 7：终端历史记录

**用户故事：** 作为管理员，我希望能够保存终端会话的最近输出内容，以便在重连后查看之前的操作记录。

#### 验收标准

1. WHILE 终端会话处于活跃状态, THE Session_Manager SHALL 在服务端缓存最近 50KB 的终端输出数据
2. WHEN 终端会话重连成功, THE Terminal_Hub SHALL 将缓存的历史输出数据发送至 Terminal_Component
3. WHEN 终端会话关闭, THE Session_Manager SHALL 清除该会话的缓存数据
4. THE Session_Manager SHALL 使用环形缓冲区存储历史数据以控制内存使用

### 需求 8：前端终端 UI

**用户故事：** 作为管理员，我希望拥有一个美观且功能完善的终端界面，以获得接近原生终端的使用体验。

#### 验收标准

1. THE Terminal_Component SHALL 使用 xterm.js 5.x 渲染终端界面，支持 256 色和 TrueColor 显示
2. THE Terminal_Component SHALL 支持终端文本选择和复制到剪贴板功能
3. THE Terminal_Component SHALL 提供终端工具栏，包含会话信息显示、shell 类型选择、断开/重连按钮和关闭按钮
4. WHEN 管理员在容器详情页点击"终端"按钮, THE Terminal_Component SHALL 在容器详情面板底部以可拖拽调整高度的面板形式打开
5. THE Terminal_Component SHALL 适配当前系统主题（SpaceOS / Apple / Minimal），终端背景色和前景色与主题协调
6. WHEN 终端面板打开时, THE Terminal_Component SHALL 自动聚焦到终端输入区域

### 需求 9：资源清理与超时

**用户故事：** 作为系统管理员，我希望系统能够自动清理空闲的终端会话，以防止资源泄漏。

#### 验收标准

1. WHILE 终端会话在 30 分钟内无任何输入操作, THE Session_Manager SHALL 将该会话标记为空闲
2. WHEN 会话被标记为空闲, THE Terminal_Hub SHALL 向 Terminal_Component 发送空闲警告通知
3. IF 空闲会话在收到警告后 5 分钟内仍无输入操作, THEN THE Terminal_Service SHALL 自动关闭该终端会话
4. WHEN 用户断开 SignalR 连接且 60 秒内未重连, THE Session_Manager SHALL 自动清理该用户的所有终端会话
5. WHEN 应用程序关闭时, THE Session_Manager SHALL 终止所有活跃的 Exec_Instance 并释放所有资源
