# 需求文档：Docker Compose 支持

## 简介

为 Nexus NAS 的 Docker 管理模块添加完整的 Docker Compose 支持功能。用户可以通过 Web 界面管理 Compose 文件、部署多容器应用、监控服务状态、查看实时日志，并使用预置模板一键部署常用应用。该功能基于现有的 Docker 管理基础设施（Docker.DotNet、SignalR、Minimal API）进行扩展。

## 术语表

- **Compose_Service**: Docker Compose 管理服务，负责 Compose 项目的生命周期管理
- **Compose_Project**: 一个 Docker Compose 项目，包含 compose 文件、环境变量和相关配置
- **Compose_File_Validator**: Compose 文件验证器，负责 YAML 语法和 Compose 规范验证
- **Template_Service**: 模板服务，管理预置的 Compose 应用模板
- **Compose_Log_Hub**: SignalR Hub，负责推送 Compose 项目的实时日志流
- **Environment_Manager**: 环境变量管理器，负责 .env 文件的读写和变量替换

## 需求

### 需求 1：Compose 文件管理

**用户故事：** 作为管理员，我希望能够上传、编辑和删除 Docker Compose 文件，以便集中管理多容器应用的配置。

#### 验收标准

1.1 WHEN 管理员上传一个 Compose 文件 THEN Compose_Service SHALL 将文件内容存储到数据库并关联到一个 Compose_Project 记录
1.2 WHEN 管理员通过内置编辑器修改 Compose 文件内容 THEN Compose_Service SHALL 保存修改后的内容并更新 Compose_Project 的修改时间
1.3 WHEN 管理员删除一个未运行的 Compose_Project THEN Compose_Service SHALL 移除该项目的所有关联数据（文件内容、环境变量、部署历史）
1.4 IF 管理员尝试删除一个正在运行的 Compose_Project THEN Compose_Service SHALL 拒绝删除操作并返回错误提示
1.5 WHEN 管理员创建 Compose_Project 时未指定项目名称 THEN Compose_Service SHALL 根据 Compose 文件中的首个服务名称自动生成项目名称
1.6 THE Compose_File_Validator SHALL 在保存前验证 Compose 文件的 YAML 语法正确性

### 需求 2：Compose 文件验证与预览

**用户故事：** 作为管理员，我希望在部署前能够验证 Compose 文件的语法并预览将要创建的服务，以便确认配置正确。

#### 验收标准

2.1 WHEN 管理员提交 Compose 文件内容进行验证 THEN Compose_File_Validator SHALL 检查 YAML 语法和 Docker Compose 规范合规性并返回验证结果
2.2 WHEN Compose 文件验证通过 THEN Compose_Service SHALL 解析并返回服务列表预览，包含每个服务的镜像、端口映射、卷挂载和依赖关系
2.3 IF Compose 文件包含语法错误 THEN Compose_File_Validator SHALL 返回错误位置（行号）和错误描述
2.4 THE Compose_File_Validator SHALL 支持 Docker Compose 规范 v3.x 版本的文件格式
2.5 WHEN 管理员在编辑器中编辑 Compose 文件 THEN Compose_File_Validator SHALL 提供 YAML 语法高亮显示

### 需求 3：Compose 项目部署

**用户故事：** 作为管理员，我希望能够一键部署、停止和重启 Compose 项目，以便快速管理多容器应用的生命周期。

#### 验收标准

3.1 WHEN 管理员对一个已验证的 Compose_Project 执行部署操作 THEN Compose_Service SHALL 执行等效于 `docker compose up -d` 的操作并创建所有定义的服务
3.2 WHEN 管理员对一个运行中的 Compose_Project 执行停止操作 THEN Compose_Service SHALL 执行等效于 `docker compose down` 的操作并移除所有关联容器
3.3 WHEN 管理员对一个运行中的 Compose_Project 执行重启操作 THEN Compose_Service SHALL 依次执行停止和启动操作
3.4 WHILE Compose_Project 正在部署 THEN Compose_Log_Hub SHALL 通过 SignalR 实时推送部署进度和日志
3.5 IF 部署过程中某个服务启动失败 THEN Compose_Service SHALL 记录失败原因并在部署结果中标记该服务的状态为失败
3.6 WHEN 部署完成 THEN Compose_Service SHALL 更新 Compose_Project 的状态和最后部署时间

### 需求 4：Compose 项目状态监控

**用户故事：** 作为管理员，我希望能够查看 Compose 项目中每个服务的运行状态和日志，以便监控应用健康状况。

#### 验收标准

4.1 WHEN 管理员查看 Compose_Project 详情 THEN Compose_Service SHALL 返回项目中所有服务的当前状态（运行中、已停止、错误）
4.2 WHEN 管理员查看某个服务的日志 THEN Compose_Service SHALL 返回该服务容器的最近日志内容
4.3 WHEN 管理员开启实时日志流 THEN Compose_Log_Hub SHALL 通过 SignalR 持续推送该服务的新日志行
4.4 WHEN 管理员关闭实时日志流 THEN Compose_Log_Hub SHALL 停止推送并释放相关资源
4.5 THE Compose_Service SHALL 为每个服务提供资源使用概览（CPU、内存使用率）

### 需求 5：环境变量管理

**用户故事：** 作为管理员，我希望能够为 Compose 项目管理环境变量（.env 文件），以便在不修改 Compose 文件的情况下配置应用参数。

#### 验收标准

5.1 WHEN 管理员为 Compose_Project 添加环境变量 THEN Environment_Manager SHALL 将变量存储并关联到该项目
5.2 WHEN Compose_Project 部署时 THEN Environment_Manager SHALL 将存储的环境变量注入到 Compose 执行上下文中
5.3 WHEN 管理员编辑环境变量 THEN Environment_Manager SHALL 更新存储的变量值
5.4 WHEN 管理员导入 .env 文件 THEN Environment_Manager SHALL 解析文件内容并批量添加环境变量
5.5 WHEN 管理员导出环境变量 THEN Environment_Manager SHALL 生成标准 .env 格式的文件内容
5.6 THE Environment_Manager SHALL 在 UI 中对敏感变量值（包含 PASSWORD、SECRET、KEY、TOKEN 关键词的变量名）进行掩码显示

### 需求 6：Compose 模板库

**用户故事：** 作为管理员，我希望能够从预置模板库中选择常用应用进行一键部署，以便快速搭建服务而无需手动编写 Compose 文件。

#### 验收标准

6.1 THE Template_Service SHALL 提供预置的 Compose 应用模板，包含 Nginx、MySQL、Redis、PostgreSQL、WordPress、Gitea、Portainer 和 Nextcloud
6.2 WHEN 管理员浏览模板库 THEN Template_Service SHALL 显示每个模板的名称、描述、图标、分类和所需配置参数
6.3 WHEN 管理员选择一个模板进行部署 THEN Template_Service SHALL 生成预填充的 Compose 文件和环境变量配置
6.4 WHEN 管理员自定义模板参数（如端口、密码、数据目录）THEN Template_Service SHALL 将参数替换到生成的 Compose 文件和环境变量中
6.5 THE Template_Service SHALL 对模板按分类（数据库、Web 服务器、开发工具、应用平台）进行组织

### 需求 7：服务扩缩容

**用户故事：** 作为管理员，我希望能够调整 Compose 项目中某个服务的副本数量，以便根据负载动态扩展或缩减服务实例。

#### 验收标准

7.1 WHEN 管理员为某个服务指定新的副本数量 THEN Compose_Service SHALL 执行等效于 `docker compose up --scale service=N` 的操作
7.2 WHEN 扩缩容操作完成 THEN Compose_Service SHALL 更新服务的当前副本数量并返回操作结果
7.3 IF 管理员指定的副本数量小于 0 或大于 10 THEN Compose_Service SHALL 拒绝操作并返回参数范围错误

### 需求 8：Compose 项目更新与回滚

**用户故事：** 作为管理员，我希望能够更新 Compose 项目的配置并在出现问题时回滚到之前的版本，以便安全地进行配置变更。

#### 验收标准

8.1 WHEN 管理员修改 Compose 文件并重新部署 THEN Compose_Service SHALL 保存当前版本为历史记录后再执行部署
8.2 WHEN 管理员查看 Compose_Project 的版本历史 THEN Compose_Service SHALL 返回所有历史版本的列表，包含版本号、修改时间和修改摘要
8.3 WHEN 管理员选择回滚到某个历史版本 THEN Compose_Service SHALL 使用该版本的 Compose 文件和环境变量重新部署项目
8.4 THE Compose_Service SHALL 保留最近 20 个版本的历史记录
8.5 IF 回滚部署失败 THEN Compose_Service SHALL 保留当前运行状态不变并返回失败原因

### 需求 9：实时日志流

**用户故事：** 作为管理员，我希望能够通过 Web 界面实时查看 Compose 项目中各服务的日志输出，以便及时发现和排查问题。

#### 验收标准

9.1 WHEN 管理员订阅某个服务的日志流 THEN Compose_Log_Hub SHALL 通过 SignalR 建立连接并开始推送实时日志
9.2 WHEN 新的日志行产生 THEN Compose_Log_Hub SHALL 在 500ms 内将日志推送到已订阅的客户端
9.3 WHEN 管理员取消订阅日志流 THEN Compose_Log_Hub SHALL 断开连接并释放服务端资源
9.4 THE Compose_Log_Hub SHALL 支持同时订阅同一项目中多个服务的日志流
9.5 THE 日志显示组件 SHALL 支持 ANSI 颜色代码渲染
9.6 THE 日志显示组件 SHALL 支持自动滚动到最新日志和暂停滚动功能

### 需求 10：Compose 项目列表与概览

**用户故事：** 作为管理员，我希望能够在一个统一的界面中查看所有 Compose 项目的状态概览，以便快速了解系统中多容器应用的整体运行情况。

#### 验收标准

10.1 THE Compose_Service SHALL 在 Docker 管理页面中提供 Compose 标签页，显示所有项目的列表
10.2 THE 项目列表 SHALL 显示每个项目的名称、状态（运行中/已停止/部分运行）、服务数量、创建时间和最后部署时间
10.3 WHEN 管理员搜索项目 THEN Compose_Service SHALL 根据项目名称进行模糊匹配过滤
10.4 WHEN 管理员点击项目行 THEN 系统 SHALL 展开显示该项目的服务详情列表
