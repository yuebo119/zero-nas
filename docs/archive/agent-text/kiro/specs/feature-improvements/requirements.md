# 需求文档

## 简介

本文档定义了 Nexus NAS 系统的功能改进需求，涵盖仪表盘数据加载修复、文件管理页面增强、媒体中心改进以及用户管理页面优化。这些改进旨在提升系统的可用性、功能完整性和用户体验。

## 术语表

- **Dashboard（仪表盘）**: 系统概览页面，显示 CPU、内存、磁盘、网络等系统资源使用情况
- **File_Explorer（文件管理器）**: 文件浏览、上传、下载、管理的核心模块
- **File_Preview（文件预览）**: 支持图片、视频、PDF 等文件的在线预览组件
- **Breadcrumb_Navigation（面包屑导航）**: 显示当前目录路径的导航组件
- **Root_Directory（根目录）**: 用户可配置的文件存储起始目录
- **File_Sync（文件同步）**: 将物理文件系统与数据库元数据进行同步的功能
- **File_Share（文件分享）**: 生成分享链接供他人访问文件的功能
- **Media_Center（媒体中心）**: 管理照片、视频等媒体文件的模块
- **Media_Directory（媒体目录）**: 用户指定的媒体文件扫描目录
- **User_Management（用户管理）**: 管理员管理系统用户的模块
- **Batch_Operation（批量操作）**: 对多个选中项目执行统一操作的功能
- **System_Service（系统服务）**: 后端提供系统状态信息的服务层
- **API_Endpoint（API 端点）**: 后端提供的 RESTful 接口

## 需求

### 需求 1：仪表盘数据加载修复

**用户故事：** 作为系统管理员，我希望仪表盘能够正常加载和显示系统状态数据，以便我可以实时监控系统资源使用情况。

#### 验收标准

1. WHEN 用户访问仪表盘页面 THEN Dashboard SHALL 成功调用系统状态 API 并显示 CPU、内存、磁盘、网络使用率
2. WHEN 系统状态 API 返回数据 THEN Dashboard SHALL 在 2 秒内完成数据渲染
3. WHEN 系统状态 API 调用失败 THEN Dashboard SHALL 显示友好的错误提示并提供重试按钮
4. WHILE 仪表盘页面处于活动状态 THEN Dashboard SHALL 每 5 秒自动刷新系统状态数据
5. WHEN 存储分布数据加载时 THEN Dashboard SHALL 从 API 获取真实的文件类型分布数据而非模拟数据
6. WHEN 最近活动数据加载时 THEN Dashboard SHALL 显示真实的用户操作记录
7. WHEN 数据正在加载 THEN Dashboard SHALL 显示加载骨架屏而非空白内容
8. WHEN 系统资源使用超过阈值 THEN ResourceAlerts 组件 SHALL 显示相应的警告信息

### 需求 2：文件预览功能修复

**用户故事：** 作为用户，我希望能够在线预览文件内容，以便我无需下载即可查看文件。

#### 验收标准

1. WHEN 用户点击可预览的文件 THEN File_Preview SHALL 正确加载并显示文件内容
2. WHEN 预览图片文件时 THEN File_Preview SHALL 支持缩放、旋转操作，并正确显示图片
3. WHEN 预览视频文件时 THEN File_Preview SHALL 提供播放控制（播放/暂停、进度条、音量）
4. WHEN 预览 PDF 文件时 THEN File_Preview SHALL 在 iframe 中正确渲染 PDF 内容
5. IF 文件预览 API 返回错误 THEN File_Preview SHALL 显示明确的错误信息并提供下载选项
6. WHEN 预览大文件时 THEN File_Preview SHALL 显示加载进度指示器
7. WHEN 预览对话框打开 THEN File_Preview SHALL 支持键盘导航（左右箭头切换文件、Escape 关闭）
8. IF 文件类型不支持预览 THEN File_Preview SHALL 显示文件信息并提供下载按钮

### 需求 3：文件管理导航栏增强

**用户故事：** 作为用户，我希望在文件管理页面看到当前所在目录的完整路径，以便我可以清楚地知道自己的位置并快速导航。

#### 验收标准

1. THE File_Explorer SHALL 在页面顶部显示面包屑导航栏，标注当前目录路径
2. WHEN 用户点击面包屑中的任意目录 THEN File_Explorer SHALL 导航到该目录
3. WHEN 用户处于根目录时 THEN Breadcrumb_Navigation SHALL 显示"根目录"或用户配置的根目录名称
4. WHEN 目录路径过长时 THEN Breadcrumb_Navigation SHALL 使用省略号折叠中间路径，保留首尾目录
5. WHEN 用户悬停在被折叠的路径上时 THEN Breadcrumb_Navigation SHALL 显示完整路径的工具提示
6. THE Breadcrumb SHALL 包含返回上级目录的快捷按钮

### 需求 4：可配置根目录

**用户故事：** 作为用户，我希望能够指定文件管理的根目录，以便我可以管理特定的文件夹而非整个系统。

#### 验收标准

1. THE File_Explorer SHALL 提供根目录配置入口（设置按钮或首次访问引导）
2. WHEN 用户首次访问文件管理页面且未配置根目录 THEN File_Explorer SHALL 显示配置向导要求用户指定根目录
3. WHEN 用户配置根目录时 THEN System_Service SHALL 验证目录路径的有效性和可访问性
4. IF 配置的根目录路径无效或不可访问 THEN System_Service SHALL 返回明确的错误信息
5. WHEN 根目录配置成功后 THEN File_Explorer SHALL 将该目录作为文件浏览的起始点
6. THE File_Explorer SHALL 支持用户随时修改根目录配置
7. WHEN 根目录配置变更时 THEN File_Explorer SHALL 持久化保存配置到用户设置中

### 需求 5：文件同步功能

**用户故事：** 作为用户，我希望能够同步物理文件系统与数据库，以便数据库中的文件元数据与实际文件保持一致。

#### 验收标准

1. THE File_Explorer SHALL 在工具栏提供"同步"按钮
2. WHEN 用户点击同步按钮 THEN File_Sync SHALL 扫描当前目录下的所有物理文件
3. WHEN 发现物理文件存在但数据库中不存在的文件 THEN File_Sync SHALL 将该文件添加到数据库
4. WHEN 发现数据库中存在但物理文件已删除的记录 THEN File_Sync SHALL 从数据库中移除该记录
5. WHEN 发现文件属性（大小、修改时间）变化 THEN File_Sync SHALL 更新数据库中的元数据
6. WHILE 同步进行中 THEN File_Explorer SHALL 显示同步进度和状态
7. WHEN 同步完成 THEN File_Explorer SHALL 显示同步结果摘要（新增、删除、更新的文件数量）
8. IF 同步过程中发生错误 THEN File_Sync SHALL 记录错误并继续处理其他文件

### 需求 6：文件分享功能

**用户故事：** 作为用户，我希望能够生成文件分享链接，以便我可以方便地与他人共享文件。

#### 验收标准

1. THE File_Explorer SHALL 在文件右键菜单和工具栏提供"分享"选项
2. WHEN 用户选择分享文件 THEN File_Share SHALL 显示分享配置对话框
3. THE File_Share SHALL 支持设置分享链接的过期时间（1天、7天、30天、永不过期）
4. THE File_Share SHALL 支持设置分享链接的访问密码（可选）
5. THE File_Share SHALL 支持设置分享链接的下载次数限制（可选）
6. WHEN 分享链接创建成功 THEN File_Share SHALL 显示可复制的分享链接
7. WHEN 访问者通过分享链接访问文件 THEN System_Service SHALL 验证链接有效性、密码和下载次数
8. IF 分享链接已过期或下载次数已用尽 THEN System_Service SHALL 返回链接失效提示
9. THE File_Explorer SHALL 提供管理已创建分享链接的界面（查看、删除分享）

### 需求 7：文件多选与批量操作

**用户故事：** 作为用户，我希望能够批量选择和操作多个文件，以便高效地管理大量文件。

#### 验收标准

1. THE File_Explorer SHALL 在文件列表提供多选复选框
2. THE File_Explorer SHALL 在工具栏提供全选/取消全选按钮
3. WHEN 选中一个或多个文件 THEN File_Explorer SHALL 显示批量操作工具栏
4. THE Batch_Toolbar SHALL 包含：复制、剪切、删除、下载、分享操作
5. WHEN 用户执行批量复制 THEN System SHALL 将选中文件复制到剪贴板
6. WHEN 用户执行批量剪切 THEN System SHALL 将选中文件标记为剪切状态
7. WHEN 用户执行批量删除 THEN System SHALL 显示确认对话框并执行删除
8. WHEN 用户选中多个文件并点击下载 THEN System SHALL 将文件打包为 ZIP 格式下载
9. THE ZIP_Download SHALL 保留原始文件的目录结构

### 需求 8：媒体中心目录配置

**用户故事：** 作为用户，我希望在首次进入媒体中心时设置媒体文件目录，以便系统知道从哪里扫描媒体文件。

#### 验收标准

1. WHEN 用户首次访问媒体中心且未配置媒体目录 THEN Media_Center SHALL 显示目录配置向导
2. THE Media_Center SHALL 支持用户选择或输入媒体文件存储目录路径
3. WHEN 用户配置媒体目录时 THEN System_Service SHALL 验证目录路径的有效性
4. IF 配置的媒体目录路径无效 THEN System_Service SHALL 返回明确的错误信息
5. THE Media_Center SHALL 支持配置多个媒体目录（照片目录、视频目录可分开配置）
6. WHEN 媒体目录配置成功后 THEN Media_Center SHALL 持久化保存配置
7. THE Media_Center SHALL 在设置页面提供修改媒体目录的入口

### 需求 9：媒体文件自动扫描与分组

**用户故事：** 作为用户，我希望系统自动扫描指定目录下的媒体文件并按分组展示，以便我无需手动添加每个媒体文件。

#### 验收标准

1. WHEN 媒体目录配置完成后 THEN Media_Center SHALL 自动开始扫描媒体文件
2. WHILE 扫描进行中 THEN Media_Center SHALL 显示扫描进度（已扫描文件数、预计剩余时间）
3. WHEN 扫描发现图片文件 THEN Media_Center SHALL 提取 EXIF 元数据（拍摄时间、位置、相机信息）
4. WHEN 扫描发现视频文件 THEN Media_Center SHALL 提取视频元数据（时长、分辨率、编码格式）
5. WHEN 扫描完成 THEN Media_Center SHALL 显示扫描结果摘要
6. THE Media_Center SHALL 支持手动触发重新扫描
7. THE Media_Center SHALL 按日期自动分组展示媒体文件（按年/月/日）
8. THE Media_Center SHALL 支持按文件夹分组展示媒体文件
9. WHEN 用户切换分组方式 THEN Media_Center SHALL 重新组织并展示媒体文件
10. IF 扫描过程中发生错误 THEN Media_Center SHALL 记录错误日志并继续处理其他文件

### 需求 10：用户管理操作按钮增强

**用户故事：** 作为管理员，我希望用户管理页面提供更便捷的操作按钮，以便我可以快速执行用户管理操作。

#### 验收标准

1. THE User_Management SHALL 在每个用户行显示常用操作按钮（编辑、重置密码、禁用/启用、删除）
2. THE User_Management SHALL 在页面顶部提供"创建用户"按钮
3. WHEN 用户点击"编辑"按钮 THEN User_Management SHALL 打开用户编辑对话框
4. WHEN 用户点击"重置密码"按钮 THEN User_Management SHALL 打开密码重置对话框
5. WHEN 用户点击"禁用/启用"按钮 THEN User_Management SHALL 切换用户状态并显示确认提示
6. WHEN 用户点击"删除"按钮 THEN User_Management SHALL 显示删除确认对话框
7. THE User_Management SHALL 在操作按钮上显示工具提示说明按钮功能
8. THE Action_Buttons SHALL 对当前登录用户禁用删除和禁用操作
9. IF 操作执行失败 THEN User_Management SHALL 显示明确的错误信息

### 需求 11：用户管理多选操作

**用户故事：** 作为管理员，我希望能够批量选择和操作多个用户，以便我可以高效地管理大量用户。

#### 验收标准

1. THE User_Management SHALL 在用户列表每行提供复选框用于选择
2. THE User_Management SHALL 在表头提供全选/取消全选复选框
3. WHEN 有用户被选中时 THEN User_Management SHALL 显示批量操作工具栏
4. THE Batch_Operation SHALL 支持批量禁用选中的用户
5. THE Batch_Operation SHALL 支持批量启用选中的用户
6. THE Batch_Operation SHALL 支持批量删除选中的用户
7. THE Batch_Operation SHALL 支持批量修改选中用户的角色
8. WHEN 执行批量操作前 THEN User_Management SHALL 显示确认对话框，列出将受影响的用户数量
9. WHILE 批量操作执行中 THEN User_Management SHALL 显示操作进度
10. WHEN 批量操作完成 THEN User_Management SHALL 显示操作结果摘要
11. IF 批量操作中部分用户操作失败 THEN User_Management SHALL 显示失败详情
12. THE Batch_Operations SHALL 排除当前登录用户，防止管理员禁用或删除自己
13. WHEN 选中用户数量变化 THEN Batch_Toolbar SHALL 实时更新显示选中数量
