# 实现计划: Nexus NAS

## 概述

本实现计划将 Nexus NAS 系统分解为可执行的编码任务，按照 Phase 1 (MVP) → Phase 2 (核心功能) → Phase 3 (智能化) → Phase 4 (高级功能) 的顺序逐步实现。每个任务都引用具体的需求，确保完整覆盖。

## 任务

### Phase 1: 基础架构与 MVP

- [x] 1. 后端项目搭建
  - [x] 1.1 创建 .NET 10 解决方案结构
    - 创建 Nexus.sln 和四个项目：Nexus.API、Nexus.Core、Nexus.Infrastructure、Nexus.Shared
    - 配置项目引用关系
    - _Requirements: 项目结构_
  
  - [x] 1.2 配置基础设施
    - 配置 Serilog 日志（控制台 + 文件）
    - 配置 Scalar API 文档
    - 配置 SQLite + EF Core 10
    - 配置 Hangfire 后台任务
    - 配置 SignalR 实时通信
    - _Requirements: 技术栈_
  
  - [x] 1.3 实现全局异常处理中间件
    - 创建 ErrorMiddleware.cs
    - 定义统一错误响应格式 ApiResponse<T>
    - 实现错误码映射
    - _Requirements: 错误处理_
  
  - [x] 1.4 编写基础设施单元测试
    - 测试日志配置
    - 测试数据库连接
    - _Requirements: 测试策略_

- [x] 2. 前端项目搭建
  - [x] 2.1 初始化 Next.js 15 项目
    - 使用 create-next-app 创建项目
    - 配置 TypeScript 5
    - 配置 Tailwind CSS 3
    - 安装 shadcn/ui 组件库
    - _Requirements: 技术栈_
  
  - [x] 2.2 配置状态管理和数据获取
    - 配置 Zustand 4 状态管理
    - 配置 TanStack Query 5
    - 创建 API 客户端 (lib/api.ts)
    - _Requirements: 技术栈_
  
  - [x] 2.3 创建项目目录结构
    - 创建 app/(auth)、app/(dashboard) 路由组
    - 创建 components、hooks、stores、types 目录
    - _Requirements: 项目结构_


- [x] 3. 数据库设计与实体
  - [x] 3.1 创建核心实体类
    - User.cs、FileItem.cs、MediaMetadata.cs、ShareLink.cs、AuditLog.cs
    - 配置实体关系和约束
    - _Requirements: 数据模型_
  
  - [x] 3.2 创建 DbContext 和配置
    - 创建 AppDbContext.cs
    - 配置实体映射 (Fluent API)
    - 创建初始迁移
    - _Requirements: 数据模型_
  
  - [x] 3.3 编写数据库集成测试
    - 测试实体 CRUD 操作
    - 测试级联删除
    - 测试唯一约束
    - _Requirements: 测试策略_

- [x] 4. 用户认证系统
  - [x] 4.1 实现认证服务 (后端)
    - 创建 IAuthService 接口和 AuthService 实现
    - 实现 JWT Token 生成和验证
    - 实现密码哈希 (bcrypt)
    - 实现登录失败锁定逻辑
    - _Requirements: 1.1, 1.2, 1.5, 1.6, 1.7, 17.2_
  
  - [x] 4.2 创建认证 API 端点
    - POST /api/v1/auth/login
    - POST /api/v1/auth/register
    - POST /api/v1/auth/refresh
    - POST /api/v1/auth/logout
    - _Requirements: 1.1, 1.3, 1.4, 1.6_
  
  - [x] 4.3 编写认证属性测试
    - **Property 22: 密码强度验证**
    - **Property 23: JWT Token 有效性**
    - **Validates: Requirements 1.1, 1.5**
  
  - [x] 4.4 实现前端认证
    - 创建 authStore.ts
    - 创建登录页面 /login
    - 创建注册页面 /register
    - 实现路由守卫
    - 实现 Token 自动刷新
    - _Requirements: 1.1, 1.6_
  
  - [x] 4.5 编写前端认证测试
    - 测试登录流程
    - 测试 Token 刷新
    - _Requirements: 测试策略_

- [x] 5. Checkpoint - 认证系统完成
  - 确保所有测试通过，如有问题请询问用户


- [x] 6. 基于操作系统的文件操作
  - [x] 6.1 实现路径工具类
    - 创建 PathHelper.cs
    - 实现虚拟路径 ↔ 物理路径转换
    - 实现目录遍历攻击检测
    - 实现文件名清理
    - _Requirements: 3.6, 3.7_
  
  - [x] 6.2 编写路径工具属性测试
    - **Property 3: 路径转换双向一致性**
    - **Property 4: 路径安全检查**
    - **Validates: Requirements 3.6, 3.7**
  
  - [x] 6.3 实现存储提供者
    - 创建 IStorageProvider 接口
    - 实现 LocalStorageProvider（文件读写、复制、移动）
    - 实现大文件流式复制（支持进度回调）
    - _Requirements: 3.1, 3.2, 3.3_
  
  - [x] 6.4 实现系统回收站集成
    - 创建 IRecycleBin 接口
    - 实现 WindowsRecycleBin（使用 SHFileOperation）
    - 实现 LinuxRecycleBin（使用 ~/.local/share/Trash）
    - _Requirements: 3.4, 3.5, 4.1_
  
  - [x] 6.5 编写存储操作属性测试
    - **Property 24: 文件移动原子性**
    - **Property 25: 文件复制完整性**
    - **Property 5: 回收站往返恢复**
    - **Validates: Requirements 2.7, 2.8, 4.1, 4.3**

- [x] 7. 文件管理基础功能
  - [x] 7.1 实现文件服务 (后端)
    - 创建 IFileService 接口和 FileService 实现
    - 实现文件列表查询（支持排序、筛选、分页）
    - 实现文件/文件夹 CRUD
    - 实现文件上传（普通上传 + 分片上传）
    - 实现文件下载
    - _Requirements: 2.1, 2.2, 2.3, 2.4, 2.5, 2.6, 2.7, 2.8, 2.10_
  
  - [x] 7.2 创建文件管理 API 端点
    - GET /api/v1/files
    - POST /api/v1/files/upload
    - POST /api/v1/files/upload/chunk
    - POST /api/v1/files/upload/merge
    - GET /api/v1/files/{id}/download
    - POST /api/v1/files/folder
    - PUT /api/v1/files/{id}/rename
    - POST /api/v1/files/move
    - POST /api/v1/files/copy
    - DELETE /api/v1/files/{id}
    - _Requirements: 2.1-2.10_
  
  - [x] 7.3 编写文件服务属性测试
    - **Property 1: 文件上传下载往返一致性**
    - **Property 2: 分片上传合并一致性**
    - **Property 6: 文件列表排序正确性**
    - **Validates: Requirements 2.2, 2.3, 2.4, 2.10**


  - [x] 7.4 实现前端文件管理
    - 创建 fileStore.ts
    - 创建 useFiles.ts Hook
    - 创建文件管理页面 /files
    - 实现文件列表视图（列表/网格切换）
    - 实现面包屑导航
    - 实现右键菜单
    - _Requirements: 2.1, 2.9_
  
  - [x] 7.5 实现文件上传组件
    - 创建 FileUploader 组件
    - 实现拖拽上传
    - 实现分片上传和进度显示
    - 实现上传队列管理
    - _Requirements: 2.2, 2.3, 18.1-18.6_
  
  - [x] 7.6 实现文件预览组件
    - 创建 FilePreview 组件
    - 支持图片预览
    - 支持视频预览
    - 支持 PDF 预览
    - _Requirements: 2.4_
  
  - [x] 7.7 编写前端文件管理测试
    - 测试文件列表渲染
    - 测试视图切换
    - 测试上传流程
    - _Requirements: 测试策略_

- [x] 8. 回收站功能
  - [x] 8.1 实现回收站 API
    - GET /api/v1/files/recycled
    - POST /api/v1/files/{id}/restore
    - DELETE /api/v1/files/recycled (清空回收站)
    - _Requirements: 4.2, 4.3, 4.5_
  
  - [x] 8.2 实现前端回收站页面
    - 创建回收站列表页面
    - 实现恢复和永久删除功能
    - _Requirements: 4.2, 4.3, 4.5_

- [x] 9. Checkpoint - 文件管理完成
  - 确保所有测试通过，如有问题请询问用户

- [x] 10. 主题系统
  - [x] 10.1 定义主题配置
    - 创建 themes.ts 定义三种主题配色
    - 定义 CSS 变量映射
    - _Requirements: 7.1, 7.5_
  
  - [x] 10.2 实现主题切换
    - 创建 themeStore.ts
    - 创建 ThemeProvider 组件
    - 创建 ThemeSwitcher 组件
    - 实现 localStorage 持久化
    - _Requirements: 7.2, 7.3, 7.4_
  
  - [x] 10.3 编写主题属性测试
    - **Property 10: 主题持久化往返**
    - **Validates: Requirements 7.3, 7.4**
  
  - [x] 10.4 实现亮色/暗色模式
    - 为每种主题添加亮色和暗色变体
    - 实现跟随系统偏好
    - _Requirements: 25.1-25.4_


- [x] 11. 仪表盘
  - [x] 11.1 实现系统状态 API
    - GET /api/v1/system/status (CPU、内存、磁盘、网络)
    - GET /api/v1/system/stats (用户数、文件数、存储统计)
    - _Requirements: 6.1, 6.2_
  
  - [x] 11.2 实现前端仪表盘页面
    - 创建仪表盘布局
    - 实现统计卡片组件 (StatsCard)
    - 实现存储环形图 (StorageChart)
    - 实现活动流组件 (ActivityFeed)
    - 实现系统健康指示器
    - _Requirements: 6.1, 6.2, 6.3, 6.4, 6.5_
  
  - [x] 11.3 实现资源告警
    - 检测资源使用超过阈值
    - 显示警告提示
    - _Requirements: 6.6_

- [x] 12. Checkpoint - MVP 完成
  - 确保所有测试通过，如有问题请询问用户

### Phase 2: 核心功能

- [x] 13. 文件分享功能
  - [x] 13.1 实现分享服务 (后端)
    - 创建 ShareLink 实体和仓储
    - 实现分享链接生成（唯一 Token）
    - 实现过期时间、密码、下载次数限制
    - _Requirements: 5.1, 5.2, 5.3, 5.4, 5.5_
  
  - [x] 13.2 创建分享 API 端点
    - POST /api/v1/files/{id}/share
    - GET /api/v1/share/{token}
    - DELETE /api/v1/share/{id}
    - _Requirements: 5.1-5.5_
  
  - [x] 13.3 编写分享属性测试
    - **Property 7: 分享链接唯一性**
    - **Property 8: 分享密码验证**
    - **Property 9: 分享访问计数**
    - **Validates: Requirements 5.1, 5.3, 5.5**
  
  - [x] 13.4 实现前端分享功能
    - 创建分享弹窗组件
    - 实现分享链接复制
    - 实现分享设置（过期时间、密码、下载次数）
    - 创建分享访问页面 /s/[token]
    - _Requirements: 5.1-5.5_

- [x] 14. 媒体中心
  - [x] 14.1 实现媒体服务 (后端)
    - 创建 IMediaService 接口和实现
    - 实现 EXIF 元数据提取
    - 实现缩略图生成（使用 ImageSharp）
    - 实现视频流（支持 Range 请求）
    - _Requirements: 8.2, 8.3, 8.4, 8.6_
  
  - [x] 14.2 创建媒体 API 端点
    - GET /api/v1/media/photos
    - GET /api/v1/media/videos
    - GET /api/v1/media/albums
    - POST /api/v1/media/albums
    - GET /api/v1/files/{id}/thumbnail
    - GET /api/v1/media/stream/{id}
    - _Requirements: 8.1-8.7_
  
  - [x] 14.3 编写媒体服务属性测试
    - **Property 11: 媒体元数据提取**
    - **Property 12: 缩略图生成**
    - **Property 13: 照片时间线分组**
    - **Validates: Requirements 8.2, 8.4, 8.5**
  
  - [x] 14.4 实现前端媒体中心
    - 创建照片墙页面 /media/photos（瀑布流布局）
    - 创建视频库页面 /media/videos
    - 实现图片查看器（支持缩放、切换）
    - 实现视频播放器
    - 实现时间线视图
    - 实现相册管理
    - _Requirements: 8.1, 8.3, 8.5, 8.7_


- [x] 15. 全局搜索
  - [x] 15.1 实现搜索服务 (后端)
    - 创建全文搜索索引
    - 实现文件、文件夹、设置搜索
    - 实现搜索建议和历史记录
    - _Requirements: 10.2, 10.4, 10.5_
  
  - [x] 15.2 创建搜索 API 端点
    - GET /api/v1/search?q={query}
    - GET /api/v1/search/suggestions
    - GET /api/v1/search/history
    - _Requirements: 10.2, 10.4, 10.5_
  
  - [x] 15.3 编写搜索属性测试
    - **Property 16: 全局搜索覆盖性**
    - **Property 17: 搜索响应时间**
    - **Validates: Requirements 10.2, 10.6**
  
  - [x] 15.4 实现前端全局搜索
    - 创建 GlobalSearch 组件
    - 实现 Cmd+K 快捷键触发
    - 实现搜索结果分类展示
    - 实现关键词高亮
    - 实现搜索历史
    - _Requirements: 10.1, 10.2, 10.3, 10.4_

- [x] 16. 用户管理
  - [x] 16.1 实现用户管理服务 (后端)
    - 实现用户 CRUD
    - 实现角色权限检查
    - 实现存储配额管理
    - _Requirements: 11.1, 11.2, 11.3, 11.4_
  
  - [x] 16.2 创建用户管理 API 端点
    - GET /api/v1/users
    - GET /api/v1/users/me
    - PUT /api/v1/users/me
    - PUT /api/v1/users/{id}/quota
    - PUT /api/v1/users/{id}/status
    - DELETE /api/v1/users/{id}
    - _Requirements: 11.1-11.6_
  
  - [x] 16.3 编写用户权限属性测试
    - **Property 18: 用户权限隔离**
    - **Property 19: 存储配额限制**
    - **Validates: Requirements 11.4, 11.6**
  
  - [x] 16.4 实现前端用户管理
    - 创建用户管理页面 /users（管理员）
    - 实现用户列表和搜索
    - 实现用户创建/编辑弹窗
    - 实现配额设置
    - 实现个人设置页面
    - _Requirements: 11.1-11.6_

- [x] 17. 实时通知
  - [x] 17.1 实现 SignalR Hub
    - 创建 NotificationHub
    - 实现文件夹订阅/取消订阅
    - 实现文件变更通知推送
    - 实现上传进度推送
    - 实现系统通知推送
    - _Requirements: 12.1, 12.2, 12.3, 12.4, 12.5_
  
  - [x] 17.2 编写实时通知属性测试
    - **Property 20: 实时通知推送**
    - **Validates: Requirements 12.2, 16.4**
  
  - [x] 17.3 实现前端实时通知
    - 创建 SignalR 客户端连接
    - 实现通知 Toast 显示
    - 实现文件列表自动刷新
    - 实现上传进度实时更新
    - _Requirements: 12.1-12.5_

- [x] 18. Checkpoint - 核心功能完成
  - 确保所有测试通过，如有问题请询问用户


### Phase 3: 智能化

- [x] 19. AI 智能相册
  - [x] 19.1 集成 ONNX Runtime
    - 配置 ONNX Runtime 依赖
    - 加载人脸检测模型 (YOLO)
    - 加载人脸识别模型 (FaceNet)
    - 加载图像嵌入模型 (CLIP)
    - _Requirements: 9.1_
  
  - [x] 19.2 实现 AI 服务
    - 创建 IAIService 接口和实现
    - 实现人脸检测
    - 实现人脸特征提取
    - 实现人脸聚类 (DBSCAN)
    - 实现图像语义嵌入
    - _Requirements: 9.2, 9.3, 9.6_
  
  - [x] 19.3 实现后台处理任务
    - 创建 PhotoProcessingJob
    - 新照片上传时异步处理
    - 提取人脸并聚类
    - _Requirements: 9.2, 9.3_
  
  - [x] 19.4 编写 AI 服务属性测试
    - **Property 14: 人脸聚类一致性**
    - **Property 15: 人物搜索完整性**
    - **Validates: Requirements 9.3, 9.5**
  
  - [x] 19.5 创建 AI 相册 API 端点
    - GET /api/v1/ai/persons (获取识别的人物列表)
    - PUT /api/v1/ai/persons/{id}/name (命名人物)
    - GET /api/v1/ai/persons/{id}/photos (获取人物照片)
    - POST /api/v1/media/photos/search (语义搜索)
    - _Requirements: 9.4, 9.5, 9.6_
  
  - [x] 19.6 实现前端 AI 相册
    - 创建 AI 相册页面 /ai-album
    - 实现人物分类展示
    - 实现人物命名功能
    - 实现语义搜索（如"海边日落"）
    - 实现自动分类标签展示
    - _Requirements: 9.3, 9.4, 9.5, 9.6_

- [x] 20. 存储分析
  - [x] 20.1 实现存储分析服务
    - 实现磁盘健康状态检测
    - 实现大文件扫描
    - 实现重复文件检测（基于哈希）
    - 实现临时文件识别
    - _Requirements: 22.1-22.7_
  
  - [x] 20.2 创建存储分析 API 端点
    - GET /api/v1/storage/status
    - GET /api/v1/storage/large-files
    - GET /api/v1/storage/duplicates
    - POST /api/v1/storage/cleanup
    - _Requirements: 22.4, 22.5, 22.6, 22.7_
  
  - [x] 20.3 实现前端存储管理
    - 创建存储管理页面 /storage
    - 实现磁盘状态卡片
    - 实现大文件列表
    - 实现重复文件检测结果
    - 实现一键清理功能
    - _Requirements: 22.1-22.7_

- [x] 21. Checkpoint - 智能化完成
  - 确保所有测试通过，如有问题请询问用户


### Phase 4: 高级功能

- [x] 22. 系统设置
  - [x] 22.1 实现系统设置服务
    - 实现系统配置 CRUD
    - 实现用户偏好设置
    - _Requirements: 14.1-14.6_
  
  - [x] 22.2 创建系统设置 API 端点
    - GET /api/v1/system/settings
    - PUT /api/v1/system/settings
    - _Requirements: 14.1-14.6_
  
  - [x] 22.3 实现前端系统设置
    - 创建设置页面 /settings
    - 实现系统配置面板（管理员）
    - 实现网络设置面板
    - 实现安全设置面板
    - 实现通知设置面板
    - 实现个人偏好设置
    - _Requirements: 14.1-14.6_

- [x] 23. 审计日志
  - [x] 23.1 实现审计日志服务
    - 创建 AuditMiddleware 记录所有操作
    - 实现日志查询和筛选
    - 实现日志导出 CSV
    - 实现日志自动清理
    - _Requirements: 15.1-15.5_
  
  - [x] 23.2 编写审计日志属性测试
    - **Property 21: 审计日志完整性**
    - **Validates: Requirements 15.1, 15.2**
  
  - [x] 23.3 创建审计日志 API 端点
    - GET /api/v1/audit/logs
    - GET /api/v1/audit/logs/export
    - _Requirements: 15.3, 15.4_
  
  - [x] 23.4 实现前端审计日志
    - 创建审计日志页面 /audit
    - 实现日志列表和筛选
    - 实现日志详情查看
    - 实现日志导出功能
    - _Requirements: 15.3, 15.4_

- [x] 24. Docker 管理
  - [x] 24.1 实现 Docker 服务
    - 集成 Docker.DotNet 库
    - 实现容器列表查询
    - 实现容器启停控制
    - 实现镜像管理
    - _Requirements: 19.1-19.7_
  
  - [x] 24.2 创建 Docker API 端点
    - GET /api/v1/docker/containers
    - POST /api/v1/docker/containers/{id}/start
    - POST /api/v1/docker/containers/{id}/stop
    - DELETE /api/v1/docker/containers/{id}
    - GET /api/v1/docker/images
    - POST /api/v1/docker/images/pull
    - _Requirements: 19.1-19.7_
  
  - [x] 24.3 实现前端 Docker 管理
    - 创建 Docker 管理页面 /docker
    - 实现容器列表和状态显示
    - 实现容器控制按钮
    - 实现镜像列表
    - _Requirements: 19.1-19.7_

- [x] 25. 下载中心
  - [x] 25.1 实现下载服务
    - 实现 HTTP/HTTPS 下载
    - 集成 BT 下载库
    - 实现下载任务管理
    - _Requirements: 20.1-20.7_
  
  - [x] 25.2 创建下载 API 端点
    - GET /api/v1/downloads
    - POST /api/v1/downloads
    - PUT /api/v1/downloads/{id}/pause
    - PUT /api/v1/downloads/{id}/resume
    - DELETE /api/v1/downloads/{id}
    - _Requirements: 20.1-20.7_
  
  - [x] 25.3 实现前端下载中心
    - 创建下载中心页面 /download
    - 实现新建下载弹窗
    - 实现下载列表和进度显示
    - 实现下载控制
    - _Requirements: 20.1-20.7_


- [x] 26. 备份恢复
  - [x] 26.1 实现备份服务
    - 实现定时备份计划
    - 实现增量备份
    - 实现版本历史管理
    - 实现数据恢复
    - _Requirements: 21.1-21.6_
  
  - [x] 26.2 创建备份 API 端点
    - GET /api/v1/backup/plans
    - POST /api/v1/backup/plans
    - GET /api/v1/backup/history
    - POST /api/v1/backup/restore
    - _Requirements: 21.1-21.6_
  
  - [x] 26.3 实现前端备份管理
    - 创建备份恢复页面 /backup
    - 实现备份计划配置
    - 实现备份历史列表
    - 实现一键恢复功能
    - _Requirements: 21.1-21.6_

- [x] 27. 安全中心
  - [x] 27.1 实现安全服务
    - 实现防火墙规则管理
    - 实现登录保护（失败锁定、IP 白名单）
    - 实现两步验证 (2FA)
    - _Requirements: 23.1-23.6_
  
  - [x] 27.2 创建安全 API 端点
    - GET /api/v1/security/status
    - GET /api/v1/security/firewall
    - PUT /api/v1/security/firewall
    - POST /api/v1/security/2fa/enable
    - _Requirements: 23.1-23.6_
  
  - [x] 27.3 实现前端安全中心
    - 创建安全中心页面 /security
    - 实现安全评分展示
    - 实现防火墙规则配置
    - 实现 2FA 设置
    - 实现安全事件列表
    - _Requirements: 23.1-23.6_

- [x] 28. PWA 支持
  - [x] 28.1 配置 PWA
    - 创建 manifest.json
    - 配置 Service Worker
    - 实现静态资源缓存
    - 实现离线页面
    - _Requirements: 13.1, 13.2, 13.3_
  
  - [x] 28.2 实现安装提示
    - 检测 PWA 安装状态
    - 显示安装提示
    - _Requirements: 13.4_

- [x] 29. 响应式设计优化
  - [x] 29.1 实现响应式布局
    - 优化桌面端布局 (1920px+)
    - 优化平板端布局 (768px-1919px)
    - 优化移动端布局 (320px-767px)
    - 实现侧边栏折叠/汉堡菜单
    - _Requirements: 24.1, 24.2_
  
  - [x] 29.2 实现触摸手势
    - 实现滑动操作
    - 实现长按操作
    - _Requirements: 24.3_

- [x] 30. 性能优化
  - [x] 30.1 后端性能优化
    - 添加数据库索引
    - 实现热点数据缓存
    - 优化 API 响应
    - _Requirements: 16.1-16.5_
  
  - [x] 30.2 前端性能优化
    - 实现虚拟滚动（大文件列表）
    - 实现图片懒加载
    - 实现代码分割
    - 优化首屏加载
    - _Requirements: 16.1, 16.2_

- [x] 31. Checkpoint - 全部功能完成
  - 确保所有测试通过，如有问题请询问用户

## 备注

- 所有测试任务均为必选，确保全面的测试覆盖
- 每个任务都引用了具体的需求编号，确保完整覆盖
- Checkpoint 任务用于阶段性验证，确保增量交付质量
- 属性测试验证通用正确性属性，每个测试运行 100 次迭代
