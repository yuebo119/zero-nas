# 需求文档

## 简介

本文档定义了 Nexus NAS 权限配额系统的需求规格。该系统旨在提供细粒度的角色权限控制和存储配额管理功能，支持四级角色层级（Admin、Power、User、Guest），实现功能权限矩阵、资源级权限控制和灵活的配额策略。

## 术语表

- **Permission_System**: 权限管理系统，负责角色定义、功能权限和资源权限的管理
- **Quota_System**: 配额管理系统，负责存储空间限制、文件数量限制和单文件大小限制的管理
- **Role**: 用户角色，定义用户在系统中的权限级别
- **Feature_Permission**: 功能权限，控制用户对系统功能模块的访问
- **Resource_Permission**: 资源权限，控制用户对特定文件/文件夹的操作权限
- **Storage_Quota**: 存储配额，用户可使用的最大存储空间
- **Single_File_Limit**: 单文件大小限制，用户可上传的单个文件最大大小
- **Quota_Check_Service**: 配额检查服务，负责在文件操作前验证配额

## 需求

### 需求 1：角色层级管理

**用户故事：** 作为系统管理员，我希望能够定义和管理多级用户角色，以便实现细粒度的权限控制。

#### 验收标准

1. THE Permission_System SHALL 支持四种角色层级：Admin（管理员）、Power（高级用户）、User（普通用户）、Guest（访客）
2. THE Permission_System SHALL 为每个角色定义默认的功能权限集合
3. THE Permission_System SHALL 为每个角色定义默认的存储配额策略
4. WHEN 创建新用户时 THEN Permission_System SHALL 根据指定角色自动分配默认权限和配额
5. WHEN 用户角色变更时 THEN Permission_System SHALL 更新用户的功能权限但保留自定义配额设置

### 需求 2：功能权限矩阵

**用户故事：** 作为系统管理员，我希望不同角色对系统功能有不同的访问权限，以便保护敏感操作。

#### 验收标准

1. THE Permission_System SHALL 定义以下功能模块的权限：文件管理、分享、下载中心、AI相册、Docker管理、用户管理、系统设置、备份恢复、审计日志
2. WHEN Admin 角色用户访问系统时 THEN Permission_System SHALL 授予所有功能模块的完全访问权限
3. WHEN Power 角色用户访问系统时 THEN Permission_System SHALL 授予文件管理、分享、下载中心、AI相册的完全访问权限，但禁止用户管理、系统设置、备份恢复、审计日志的访问
4. WHEN User 角色用户访问系统时 THEN Permission_System SHALL 授予文件管理、分享、AI相册的基本访问权限，禁止下载中心、Docker管理、用户管理、系统设置、备份恢复、审计日志的访问
5. WHEN Guest 角色用户访问系统时 THEN Permission_System SHALL 仅授予文件管理的只读权限和有限的分享访问权限
6. WHEN 用户尝试访问无权限的功能模块时 THEN Permission_System SHALL 返回权限拒绝错误并记录审计日志

### 需求 3：资源级权限控制

**用户故事：** 作为用户，我希望能够对我的文件和文件夹设置细粒度的访问权限，以便与他人安全地共享资源。

#### 验收标准

1. THE Permission_System SHALL 支持五种资源权限级别：Read（读取）、Write（写入）、Delete（删除）、Share（分享）、Admin（管理）
2. WHEN 用户创建文件或文件夹时 THEN Permission_System SHALL 自动授予创建者 Admin 权限
3. WHEN 文件夹所有者设置权限时 THEN Permission_System SHALL 允许将 Read、Write、Delete、Share 权限授予其他用户
4. WHEN 用户尝试对文件执行操作时 THEN Permission_System SHALL 检查用户是否拥有相应的资源权限
5. IF 用户没有足够的资源权限 THEN Permission_System SHALL 拒绝操作并返回权限不足错误
6. WHEN 子文件夹未设置独立权限时 THEN Permission_System SHALL 继承父文件夹的权限设置
7. THE Permission_System SHALL 支持权限的批量设置和撤销

### 需求 4：存储配额管理

**用户故事：** 作为系统管理员，我希望能够为不同角色设置存储配额，以便合理分配系统存储资源。

#### 验收标准

1. THE Quota_System SHALL 支持以下配额属性：StorageLimit（总存储限制）、StorageUsed（已用存储）、FileCountLimit（文件数量限制）、SingleFileLimit（单文件大小限制）、UnlimitedStorage（无限存储标志）
2. THE Quota_System SHALL 为 Admin 角色设置无限存储配额
3. THE Quota_System SHALL 为 Power 角色设置默认 500GB 总存储和 10GB 单文件限制
4. THE Quota_System SHALL 为 User 角色设置默认 100GB 总存储和 2GB 单文件限制
5. THE Quota_System SHALL 为 Guest 角色设置默认 1GB 总存储和 100MB 单文件限制
6. WHEN 管理员修改用户配额时 THEN Quota_System SHALL 允许设置自定义配额值覆盖角色默认值
7. THE Quota_System SHALL 支持为特定用户启用无限存储标志

### 需求 5：配额检查与执行

**用户故事：** 作为用户，我希望在上传文件前能够知道是否有足够的配额，以便避免上传失败。

#### 验收标准

1. WHEN 用户发起文件上传请求时 THEN Quota_Check_Service SHALL 在上传开始前检查存储配额是否充足
2. WHEN 用户发起文件上传请求时 THEN Quota_Check_Service SHALL 检查单文件大小是否超过限制
3. IF 存储配额不足 THEN Quota_Check_Service SHALL 拒绝上传并返回配额不足错误，包含当前使用量和剩余空间
4. IF 单文件大小超过限制 THEN Quota_Check_Service SHALL 拒绝上传并返回文件过大错误，包含允许的最大文件大小
5. WHEN 用户执行文件复制或移动操作时 THEN Quota_Check_Service SHALL 检查目标位置的配额是否充足
6. THE Quota_System SHALL 定时（每小时）重新计算用户的实际存储使用量以确保数据准确性
7. WHEN 用户存储使用量达到配额的 80% 时 THEN Quota_System SHALL 发送警告通知
8. WHEN 用户存储使用量达到配额的 95% 时 THEN Quota_System SHALL 发送紧急通知

### 需求 6：配额使用统计与展示

**用户故事：** 作为用户，我希望能够清晰地看到我的存储配额使用情况，以便管理我的存储空间。

#### 验收标准

1. THE Quota_System SHALL 提供用户存储使用量的实时查询接口
2. WHEN 用户查看配额信息时 THEN Quota_System SHALL 显示总配额、已用空间、剩余空间、使用百分比
3. WHEN 用户查看配额信息时 THEN Quota_System SHALL 显示单文件大小限制
4. THE Quota_System SHALL 提供存储使用趋势数据（最近 30 天）
5. WHEN 管理员查看系统配额统计时 THEN Quota_System SHALL 显示所有用户的配额使用汇总

### 需求 7：角色数据持久化

**用户故事：** 作为系统，我需要将角色和权限配置持久化存储，以便系统重启后保持配置。

#### 验收标准

1. THE Permission_System SHALL 将角色定义存储在 Roles 表中，包含 Id、Name、Permissions（JSON）、DefaultQuota、SingleFileLimit 字段
2. THE Quota_System SHALL 将用户配额存储在 UserQuotas 表中，包含 UserId、StorageLimit、StorageUsed、SingleFileLimit、UnlimitedStorage、LastCalculated 字段
3. THE Permission_System SHALL 将文件夹权限存储在 FolderPermissions 表中，包含 FolderId、UserId、Permission 字段
4. WHEN 系统启动时 THEN Permission_System SHALL 从数据库加载角色和权限配置
5. WHEN 角色或权限配置变更时 THEN Permission_System SHALL 立即持久化到数据库

### 需求 8：前端权限集成

**用户故事：** 作为用户，我希望界面能够根据我的权限动态显示或隐藏功能，以便获得清晰的操作体验。

#### 验收标准

1. WHEN 用户登录成功时 THEN Permission_System SHALL 返回用户的完整权限信息
2. THE Permission_System SHALL 在前端提供权限检查工具函数
3. WHEN 用户没有某功能的访问权限时 THEN 前端 SHALL 隐藏或禁用相应的菜单项和按钮
4. WHEN 用户尝试通过 URL 直接访问无权限页面时 THEN 前端 SHALL 重定向到权限拒绝页面
5. THE Permission_System SHALL 在用户管理页面提供角色选择下拉框，支持 Admin、Power、User、Guest 四种角色
6. THE Quota_System SHALL 在用户管理页面提供配额设置滑块，支持自定义存储配额
7. THE Quota_System SHALL 在用户卡片和详情页显示存储使用进度条

### 需求 9：权限变更审计

**用户故事：** 作为系统管理员，我希望能够追踪所有权限变更操作，以便进行安全审计。

#### 验收标准

1. WHEN 用户角色被修改时 THEN Permission_System SHALL 记录审计日志，包含操作者、目标用户、原角色、新角色
2. WHEN 用户配额被修改时 THEN Quota_System SHALL 记录审计日志，包含操作者、目标用户、原配额、新配额
3. WHEN 文件夹权限被修改时 THEN Permission_System SHALL 记录审计日志，包含操作者、文件夹、目标用户、权限变更详情
4. THE Permission_System SHALL 支持按时间范围、操作类型、目标用户查询权限变更日志
