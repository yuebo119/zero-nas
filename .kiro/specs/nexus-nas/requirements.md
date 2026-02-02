# 需求文档

## 简介

Nexus NAS 是一个现代化个人云存储系统，为个人/家庭用户提供私有云存储解决方案。系统核心特性包括：基于操作系统的原生文件操作、三种主题风格切换、AI 智能相册、PWA 离线支持。

## 术语表

- **Nexus_System**: Nexus NAS 系统整体
- **File_Service**: 文件管理服务，负责文件的 CRUD 操作
- **Auth_Service**: 认证服务，负责用户登录、注册、Token 管理
- **Media_Service**: 媒体服务，负责照片、视频、音频的处理和展示
- **Storage_Provider**: 存储提供者，封装操作系统原生文件操作
- **Recycle_Bin**: 回收站，集成操作系统回收站功能
- **Theme_System**: 主题系统，支持 SpaceOS/Apple/Minimal 三种主题
- **AI_Service**: AI 服务，提供人脸识别、图像分类、语义搜索功能
- **SignalR_Hub**: 实时通信中心，提供 WebSocket 实时推送
- **Path_Helper**: 路径工具，负责虚拟路径与物理路径转换
- **Upload_Center**: 上传中心，管理文件上传队列和进度
- **Docker_Service**: Docker 服务，管理容器和镜像
- **Download_Center**: 下载中心，管理 BT/磁力/HTTP 下载任务
- **Backup_Service**: 备份服务，负责数据备份和恢复
- **Storage_Analyzer**: 存储分析器，分析磁盘使用和清理建议
- **Security_Center**: 安全中心，管理防火墙、病毒扫描、登录保护
- **File_System_Monitor**: 文件系统监听器，监听文件变化并同步数据库

## 需求

### 需求 1：用户认证

**用户故事：** 作为用户，我希望能够安全地登录和注册系统，以便访问我的私有文件存储空间。

#### 验收标准

1. WHEN 用户提交有效的用户名和密码 THEN Auth_Service SHALL 验证凭据并返回 JWT Token
2. WHEN 用户提交无效的凭据 THEN Auth_Service SHALL 返回认证失败错误码 AUTH_INVALID_CREDENTIALS
3. WHEN 用户注册时用户名已存在 THEN Auth_Service SHALL 返回错误码 AUTH_USERNAME_EXISTS
4. WHEN 用户注册时邮箱已被使用 THEN Auth_Service SHALL 返回错误码 AUTH_EMAIL_EXISTS
5. WHEN 用户密码强度不足（少于8字符或缺少大小写字母和数字） THEN Auth_Service SHALL 返回错误码 AUTH_WEAK_PASSWORD
6. WHEN Access Token 过期 THEN Auth_Service SHALL 支持使用 Refresh Token 获取新的 Access Token
7. WHEN 用户连续登录失败超过5次 THEN Auth_Service SHALL 锁定账号15分钟

### 需求 2：文件管理基础

**用户故事：** 作为用户，我希望能够上传、下载、浏览和管理我的文件，以便组织和访问我的数据。

#### 验收标准

1. WHEN 用户请求文件列表 THEN File_Service SHALL 返回指定目录下的文件和文件夹列表，包含名称、大小、类型、修改时间
2. WHEN 用户上传文件 THEN File_Service SHALL 将文件保存到物理磁盘并在数据库中创建元数据记录
3. WHEN 用户上传大文件（超过10MB） THEN File_Service SHALL 支持分片上传和断点续传
4. WHEN 用户下载文件 THEN File_Service SHALL 返回文件流并设置正确的 Content-Disposition 头
5. WHEN 用户创建文件夹 THEN File_Service SHALL 在物理磁盘创建目录并记录元数据
6. WHEN 用户重命名文件或文件夹 THEN File_Service SHALL 同时更新物理文件名和数据库记录
7. WHEN 用户移动文件 THEN Storage_Provider SHALL 使用操作系统原生 API 执行移动操作
8. WHEN 用户复制文件 THEN Storage_Provider SHALL 使用操作系统原生 API 执行复制操作，支持进度回调
9. THE File_Service SHALL 支持列表视图和网格视图两种展示模式
10. THE File_Service SHALL 支持按名称、大小、修改时间排序

### 需求 3：基于操作系统的文件操作

**用户故事：** 作为用户，我希望文件操作直接使用操作系统原生 API，以便文件存储在真实磁盘上且可被其他工具访问。

#### 验收标准

1. THE Storage_Provider SHALL 将用户文件存储在可配置的物理磁盘路径下
2. WHEN 执行文件复制操作 THEN Storage_Provider SHALL 调用操作系统原生复制 API（Windows: CopyFileEx, Linux: copy_file_range）
3. WHEN 执行文件移动操作 THEN Storage_Provider SHALL 调用操作系统原生移动 API（Windows: MoveFileEx, Linux: rename）
4. WHEN 用户删除文件 THEN Storage_Provider SHALL 将文件移动到操作系统回收站而非直接删除
5. WHEN 用户选择永久删除 THEN Storage_Provider SHALL 绕过回收站直接删除文件
6. THE Path_Helper SHALL 将用户虚拟路径转换为物理路径，格式为 {StorageRoot}/users/{userId}/{virtualPath}
7. WHEN 路径包含目录遍历攻击字符（如 ../） THEN Path_Helper SHALL 拒绝该路径并抛出安全异常
8. THE Storage_Provider SHALL 支持创建软链接和硬链接
9. WHEN 文件系统发生变化（外部工具修改） THEN File_System_Monitor SHALL 检测变化并同步更新数据库

### 需求 4：回收站功能

**用户故事：** 作为用户，我希望删除的文件进入系统回收站，以便我可以恢复误删的文件。

#### 验收标准

1. WHEN 用户删除文件 THEN Recycle_Bin SHALL 将文件移动到操作系统回收站
2. WHEN 用户查看回收站 THEN Recycle_Bin SHALL 返回已删除文件列表，包含原始路径、删除时间、剩余保留天数
3. WHEN 用户恢复文件 THEN Recycle_Bin SHALL 将文件从回收站恢复到原始位置
4. IF 原始位置已存在同名文件 THEN Recycle_Bin SHALL 提示用户选择覆盖或重命名
5. WHEN 用户清空回收站 THEN Recycle_Bin SHALL 永久删除回收站中的所有文件
6. THE Recycle_Bin SHALL 在数据库中记录删除操作以便追踪

### 需求 5：文件分享

**用户故事：** 作为用户，我希望能够生成文件分享链接，以便与他人共享文件。

#### 验收标准

1. WHEN 用户创建分享链接 THEN File_Service SHALL 生成唯一的分享 Token 和访问 URL
2. WHERE 用户设置过期时间 THEN File_Service SHALL 在过期后拒绝访问该分享链接
3. WHERE 用户设置访问密码 THEN File_Service SHALL 要求访问者输入正确密码才能下载
4. WHERE 用户设置最大下载次数 THEN File_Service SHALL 在达到次数后禁用该分享链接
5. THE File_Service SHALL 记录分享链接的访问次数和访问时间

### 需求 6：仪表盘

**用户故事：** 作为用户，我希望在仪表盘看到系统状态概览，以便了解存储使用情况和系统健康状态。

#### 验收标准

1. THE Nexus_System SHALL 在仪表盘显示 CPU、内存、磁盘、网络的实时使用率
2. THE Nexus_System SHALL 以环形图展示存储空间使用情况和文件类型分布
3. THE Nexus_System SHALL 显示最近的文件操作活动流
4. THE Nexus_System SHALL 提供上传、新建、搜索的快捷操作入口
5. THE Nexus_System SHALL 显示系统健康状态指示器
6. WHEN 系统资源使用率超过阈值（如磁盘使用超过90%） THEN Nexus_System SHALL 显示警告提示

### 需求 7：主题系统

**用户故事：** 作为用户，我希望能够在三种主题风格之间切换，以便获得个性化的视觉体验。

#### 验收标准

1. THE Theme_System SHALL 支持 SpaceOS（流体渐变深色）、Apple（macOS 风格）、Minimal（极简浅色）三种主题
2. WHEN 用户切换主题 THEN Theme_System SHALL 立即应用新主题样式，无需刷新页面
3. THE Theme_System SHALL 将用户主题偏好持久化存储到 localStorage
4. WHEN 用户重新访问系统 THEN Theme_System SHALL 自动应用上次选择的主题
5. THE Theme_System SHALL 为每种主题定义完整的颜色变量：背景色、侧边栏色、卡片色、主色、次色、文字色、边框色、圆角

### 需求 8：媒体中心

**用户故事：** 作为用户，我希望能够浏览和播放我的照片、视频和音乐，以便享受多媒体内容。

#### 验收标准

1. THE Media_Service SHALL 以瀑布流布局展示照片墙
2. THE Media_Service SHALL 提取并显示照片的 EXIF 元数据（拍摄时间、位置、设备）
3. THE Media_Service SHALL 支持视频流播放，包括 HTTP Range 请求实现拖动进度
4. THE Media_Service SHALL 自动生成图片和视频的缩略图
5. THE Media_Service SHALL 支持按日期时间线浏览照片
6. WHEN 用户播放视频 THEN Media_Service SHALL 返回支持断点续播的视频流
7. THE Media_Service SHALL 支持创建和管理相册

### 需求 9：AI 智能相册

**用户故事：** 作为用户，我希望系统能够自动识别照片中的人脸并分类，以便快速找到特定人物的照片。

#### 验收标准

1. THE AI_Service SHALL 使用 ONNX Runtime 加载人脸检测和识别模型
2. WHEN 新照片上传 THEN AI_Service SHALL 异步检测照片中的人脸并提取特征向量
3. THE AI_Service SHALL 使用聚类算法（DBSCAN）将相似人脸分组为同一人物
4. THE AI_Service SHALL 支持用户为识别出的人物命名
5. WHEN 用户搜索人物名称 THEN Media_Service SHALL 返回该人物的所有照片
6. THE AI_Service SHALL 支持基于 CLIP 模型的语义化图片搜索（如搜索"海边日落"）

### 需求 10：全局搜索

**用户故事：** 作为用户，我希望能够快速搜索文件和设置，以便高效地找到所需内容。

#### 验收标准

1. WHEN 用户按下 Cmd+K（Mac）或 Ctrl+K（Windows） THEN Nexus_System SHALL 打开全局搜索弹窗
2. THE Nexus_System SHALL 支持搜索文件、文件夹、设置项、应用
3. THE Nexus_System SHALL 在搜索结果中高亮匹配的关键词
4. THE Nexus_System SHALL 记录并显示最近的搜索历史
5. THE Nexus_System SHALL 提供搜索建议和自动补全
6. WHEN 搜索文件 THEN File_Service SHALL 在 500ms 内返回搜索结果

### 需求 11：用户管理

**用户故事：** 作为管理员，我希望能够管理系统用户和权限，以便控制资源访问。

#### 验收标准

1. THE Nexus_System SHALL 支持管理员（Admin）和普通用户（User）两种角色
2. THE Admin SHALL 能够创建、编辑、禁用、删除用户账号
3. THE Admin SHALL 能够为每个用户设置存储配额
4. WHEN 用户存储使用量超过配额 THEN File_Service SHALL 拒绝新的上传请求
5. THE Nexus_System SHALL 记录用户的登录时间和操作日志
6. THE User SHALL 只能访问和操作自己的文件，除非文件被分享

### 需求 12：实时通知

**用户故事：** 作为用户，我希望能够实时收到文件变更和系统通知，以便及时了解重要事件。

#### 验收标准

1. THE SignalR_Hub SHALL 支持客户端订阅指定文件夹的变更通知
2. WHEN 文件被创建、修改或删除 THEN SignalR_Hub SHALL 向订阅者推送变更事件
3. WHEN 文件上传进行中 THEN SignalR_Hub SHALL 推送上传进度更新
4. WHEN 系统资源告警 THEN SignalR_Hub SHALL 向管理员推送系统通知
5. THE SignalR_Hub SHALL 支持心跳检测以维持连接

### 需求 13：PWA 支持

**用户故事：** 作为用户，我希望能够将系统安装为桌面应用并支持离线访问，以便在各种网络条件下使用。

#### 验收标准

1. THE Nexus_System SHALL 提供有效的 PWA manifest.json 配置
2. THE Nexus_System SHALL 使用 Service Worker 缓存静态资源
3. WHEN 网络不可用 THEN Nexus_System SHALL 显示已缓存的页面和数据
4. THE Nexus_System SHALL 支持浏览器安装提示
5. WHEN 用户安装 PWA THEN Nexus_System SHALL 提供原生应用般的体验

### 需求 14：系统设置

**用户故事：** 作为管理员，我希望能够配置系统参数，以便根据需求调整系统行为。

#### 验收标准

1. THE Admin SHALL 能够配置站点名称和基本信息
2. THE Admin SHALL 能够开启或关闭用户注册功能
3. THE Admin SHALL 能够设置默认存储配额和最大文件大小限制
4. THE Admin SHALL 能够配置允许上传的文件类型
5. THE Admin SHALL 能够开启维护模式，此时普通用户无法访问系统
6. THE User SHALL 能够配置个人偏好：主题、语言、通知设置

### 需求 15：审计日志

**用户故事：** 作为管理员，我希望能够查看系统操作日志，以便追踪用户行为和排查问题。

#### 验收标准

1. THE Nexus_System SHALL 记录所有用户操作，包括登录、文件操作、设置变更
2. THE Nexus_System SHALL 记录操作时间、操作用户、操作类型、操作对象、操作结果
3. THE Admin SHALL 能够按时间范围、用户、操作类型筛选日志
4. THE Admin SHALL 能够导出日志为 CSV 格式
5. THE Nexus_System SHALL 自动清理超过保留期限的日志

### 需求 16：性能要求

**用户故事：** 作为用户，我希望系统响应迅速，以便获得流畅的使用体验。

#### 验收标准

1. THE Nexus_System SHALL 在 2 秒内完成页面首屏加载
2. THE Nexus_System SHALL 支持 10000+ 文件列表的流畅滚动（使用虚拟滚动）
3. THE File_Service SHALL 在 500ms 内返回搜索结果
4. THE SignalR_Hub SHALL 在 1 秒内推送实时数据更新
5. THE Nexus_System SHALL 达到 99.9% 的系统可用性

### 需求 17：安全要求

**用户故事：** 作为用户，我希望系统安全可靠，以便保护我的数据隐私。

#### 验收标准

1. THE Nexus_System SHALL 强制使用 HTTPS 加密传输
2. THE Auth_Service SHALL 使用 bcrypt 算法加密存储密码
3. THE Nexus_System SHALL 防护 SQL 注入攻击
4. THE Nexus_System SHALL 防护 XSS 跨站脚本攻击
5. THE Nexus_System SHALL 防护 CSRF 跨站请求伪造攻击
6. THE Path_Helper SHALL 防护目录遍历攻击

### 需求 18：上传中心

**用户故事：** 作为用户，我希望有一个专门的上传中心来管理所有上传任务，以便追踪上传进度和状态。

#### 验收标准

1. THE Upload_Center SHALL 支持拖拽文件到指定区域进行上传
2. THE Upload_Center SHALL 支持文件夹整体上传
3. THE Upload_Center SHALL 显示上传队列，包含文件名、进度、速度、剩余时间
4. WHEN 上传进行中 THEN Upload_Center SHALL 支持暂停和恢复单个上传任务
5. WHEN 上传完成 THEN Upload_Center SHALL 显示完成状态并提供快速定位到文件的入口
6. THE Upload_Center SHALL 支持全部暂停和全部继续操作

### 需求 19：Docker 管理

**用户故事：** 作为管理员，我希望能够管理 Docker 容器和镜像，以便部署和运行各种应用服务。

#### 验收标准

1. THE Docker_Service SHALL 显示容器统计：运行中、已暂停、总数、镜像数
2. THE Docker_Service SHALL 列出所有容器，显示名称、镜像、状态、资源使用
3. WHEN 容器运行中 THEN Docker_Service SHALL 显示 CPU 和内存使用率
4. THE Admin SHALL 能够启动、停止、重启、删除容器
5. THE Admin SHALL 能够进入容器终端执行命令
6. THE Admin SHALL 能够拉取新镜像和删除未使用镜像
7. THE Docker_Service SHALL 支持通过 Compose 文件创建容器组

### 需求 20：下载中心

**用户故事：** 作为用户，我希望能够管理 BT/磁力/HTTP 下载任务，以便下载网络资源到 NAS。

#### 验收标准

1. THE Download_Center SHALL 支持 HTTP/HTTPS 直链下载
2. THE Download_Center SHALL 支持 BT 种子文件下载
3. THE Download_Center SHALL 支持磁力链接下载
4. THE Download_Center SHALL 显示下载统计：下载中数量、已完成数量、总下载量、当前速度
5. WHEN 下载进行中 THEN Download_Center SHALL 显示进度、速度、剩余时间、种子健康度（BT）
6. THE Download_Center SHALL 支持暂停、恢复、删除下载任务
7. WHEN 下载完成 THEN Download_Center SHALL 将文件移动到指定目录

### 需求 21：备份恢复

**用户故事：** 作为用户，我希望能够自动备份重要数据并在需要时恢复，以便防止数据丢失。

#### 验收标准

1. THE Backup_Service SHALL 支持创建定时备份计划（每日/每周/每月）
2. THE Backup_Service SHALL 支持增量备份，只备份变更的文件
3. THE Backup_Service SHALL 保留文件的多个历史版本
4. WHEN 用户请求恢复 THEN Backup_Service SHALL 支持恢复到指定时间点
5. THE Backup_Service SHALL 显示备份历史和备份大小
6. THE Admin SHALL 能够配置备份保留策略（保留天数、最大版本数）

### 需求 22：存储分析

**用户故事：** 作为用户，我希望能够分析存储使用情况，以便优化存储空间。

#### 验收标准

1. THE Storage_Analyzer SHALL 显示磁盘总容量、已用空间、可用空间、健康状态
2. THE Storage_Analyzer SHALL 显示磁盘温度和运行时间
3. THE Storage_Analyzer SHALL 显示实时读写速度
4. THE Storage_Analyzer SHALL 扫描并列出大文件，按大小排序
5. THE Storage_Analyzer SHALL 检测重复文件并计算可节省空间
6. THE Storage_Analyzer SHALL 识别临时文件和缓存文件
7. THE Storage_Analyzer SHALL 提供一键清理功能，清理重复文件和临时文件

### 需求 23：安全中心

**用户故事：** 作为管理员，我希望有一个安全中心来管理系统安全设置，以便保护系统免受威胁。

#### 验收标准

1. THE Security_Center SHALL 显示安全评分和安全建议
2. THE Security_Center SHALL 支持配置防火墙规则
3. THE Security_Center SHALL 支持文件病毒扫描
4. THE Security_Center SHALL 支持配置登录保护（失败锁定、IP 白名单）
5. THE Security_Center SHALL 支持启用两步验证（2FA）
6. THE Security_Center SHALL 显示最近的安全事件和告警

### 需求 24：响应式设计

**用户故事：** 作为用户，我希望在不同设备上都能良好使用系统，以便随时随地访问我的文件。

#### 验收标准

1. THE Nexus_System SHALL 支持桌面端（1920px+）、平板端（768px-1919px）、移动端（320px-767px）三种布局
2. WHEN 屏幕宽度小于 768px THEN Nexus_System SHALL 将侧边栏折叠为底部导航或汉堡菜单
3. THE Nexus_System SHALL 在移动端支持触摸手势操作（滑动、长按）
4. THE Nexus_System SHALL 在所有设备上保持一致的功能可用性
5. THE Nexus_System SHALL 支持浏览器：Chrome 90+、Edge 90+、Safari 15+、Firefox 90+

### 需求 25：亮色/暗色模式

**用户故事：** 作为用户，我希望能够在亮色和暗色模式之间切换，以便在不同光线环境下舒适使用。

#### 验收标准

1. THE Theme_System SHALL 在每种主题（SpaceOS/Apple/Minimal）下支持亮色和暗色两种模式
2. WHEN 用户切换亮暗模式 THEN Theme_System SHALL 立即应用新样式
3. THE Theme_System SHALL 支持跟随系统偏好自动切换亮暗模式
4. THE Theme_System SHALL 持久化用户的亮暗模式偏好
