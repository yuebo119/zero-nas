# 实现计划: 权限配额系统

## 概述

本实现计划将权限配额系统的设计分解为可执行的编码任务。采用增量开发方式，每个任务都建立在前一个任务的基础上，确保代码始终处于可运行状态。

## 任务

- [x] 1. 数据库模型和迁移
  - [x] 1.1 创建角色和权限枚举类型
    - 在 `Nexus.Core/Entities` 中创建 `UserRole` 枚举（Admin=0, Power=1, User=2, Guest=3）
    - 创建 `FeaturePermission` 位标志枚举，包含所有功能权限
    - 创建 `ResourcePermission` 位标志枚举（Read, Write, Delete, Share, Admin）
    - 更新现有 `User.cs` 中的 `UserRole` 枚举以支持四级角色
    - _需求: 1.1, 2.1, 3.1_

  - [x] 1.2 创建 Role 实体和 UserQuota 实体
    - 在 `Nexus.Core/Entities` 中创建 `Role.cs` 实体类
    - 创建 `UserQuota.cs` 实体类，包含 StorageLimit、StorageUsed、SingleFileLimit、UnlimitedStorage 等属性
    - 创建 `FolderPermission.cs` 实体类
    - 创建 `StorageUsageHistory.cs` 实体类
    - _需求: 4.1, 7.1, 7.2, 7.3_

  - [x] 1.3 更新 AppDbContext 配置
    - 在 `AppDbContext.cs` 中添加 Roles、UserQuotas、FolderPermissions、StorageUsageHistory 的 DbSet
    - 配置实体映射、索引和关系
    - 添加种子数据：四种系统角色的默认配置
    - _需求: 7.1, 7.2, 7.3, 7.4_

  - [x] 1.4 编写单元测试验证实体配置
    - 测试枚举值正确性
    - 测试实体属性和计算属性
    - 测试角色默认配额值
    - _需求: 1.1, 4.2, 4.3, 4.4, 4.5_

- [x] 2. 检查点 - 确保数据库模型正确
  - 运行所有测试，确保通过
  - 如有问题，询问用户

- [x] 3. 核心服务层实现
  - [x] 3.1 创建 DTO 类型
    - 在 `Nexus.Core/DTOs` 中创建 `PermissionDTOs.cs`，包含 UserQuotaDto、QuotaCheckResult、FolderPermissionDto 等
    - 创建请求和响应 DTO：UpdateQuotaRequest、SetFolderPermissionRequest 等
    - _需求: 6.2, 6.3_

  - [x] 3.2 创建 IRoleService 接口和实现
    - 在 `Nexus.Core/Interfaces` 中创建 `IRoleService.cs`
    - 在 `Nexus.Core/Services` 中创建 `RoleService.cs`
    - 实现获取角色默认权限和配额的方法
    - 实现角色定义的 CRUD 操作
    - _需求: 1.2, 1.3_

  - [x] 3.3 编写 RoleService 单元测试
    - 测试角色默认权限获取
    - 测试角色默认配额获取
    - _需求: 1.2, 1.3_

  - [x] 3.4 编写 RoleService 属性测试
    - **Property 2: 角色默认配置完整性**
    - **Property 12: 角色默认配额正确性**
    - _需求: 1.2, 1.3, 4.2, 4.3, 4.4, 4.5_

  - [x] 3.5 创建 IPermissionService 接口和实现
    - 在 `Nexus.Core/Interfaces` 中创建 `IPermissionService.cs`
    - 在 `Nexus.Core/Services` 中创建 `PermissionService.cs`
    - 实现功能权限检查方法 `HasFeaturePermissionAsync`
    - 实现资源权限检查方法 `HasResourcePermissionAsync`
    - 实现权限继承逻辑
    - 实现文件夹权限的 CRUD 操作
    - _需求: 2.2, 2.3, 2.4, 2.5, 3.2, 3.3, 3.4, 3.5, 3.6, 3.7_

  - [x] 3.6 编写 PermissionService 单元测试
    - 测试功能权限检查
    - 测试资源权限检查
    - 测试权限继承
    - 测试权限授予和撤销
    - _需求: 2.2, 2.3, 2.4, 2.5, 3.2, 3.3, 3.4, 3.5, 3.6, 3.7_

  - [x] 3.7 编写 PermissionService 属性测试
    - **Property 5: 角色权限矩阵正确性**
    - **Property 7: 资源创建者自动获得管理权限**
    - **Property 9: 资源权限检查正确性**
    - **Property 10: 权限继承正确性**
    - _需求: 2.2, 2.3, 2.4, 2.5, 3.2, 3.4, 3.5, 3.6_

  - [x] 3.8 创建 IQuotaService 接口和实现
    - 在 `Nexus.Core/Interfaces` 中创建 `IQuotaService.cs`
    - 在 `Nexus.Core/Services` 中创建 `QuotaService.cs`
    - 实现配额检查方法 `CheckStorageQuotaAsync`、`CheckSingleFileLimitAsync`、`PreCheckUploadAsync`
    - 实现存储消费和释放方法 `ConsumeStorageAsync`、`ReleaseStorageAsync`
    - 实现配额更新方法 `UpdateUserQuotaAsync`
    - 实现配额重新计算方法 `RecalculateStorageUsedAsync`
    - 实现配额警告检查方法 `CheckAndNotifyQuotaWarningsAsync`
    - _需求: 4.6, 4.7, 5.1, 5.2, 5.3, 5.4, 5.5, 5.7, 5.8, 6.1, 6.2, 6.3_

  - [x] 3.9 编写 QuotaService 单元测试
    - 测试配额检查逻辑
    - 测试存储消费和释放
    - 测试无限存储标志处理
    - 测试配额警告阈值
    - _需求: 5.1, 5.2, 5.3, 5.4, 5.7, 5.8_

  - [x] 3.10 编写 QuotaService 属性测试
    - **Property 14: 无限存储标志正确性**
    - **Property 15: 上传预检查正确性**
    - **Property 16: 配额错误响应完整性**
    - **Property 18: 配额警告阈值正确性**
    - _需求: 4.7, 5.1, 5.2, 5.3, 5.4, 5.7, 5.8_

- [x] 4. 检查点 - 确保核心服务正确
  - 运行所有测试，确保通过
  - 如有问题，询问用户

- [x] 5. 数据访问层实现
  - [x] 5.1 创建 IRoleRepository 和实现
    - 在 `Nexus.Core/Interfaces` 中创建 `IRoleRepository.cs`
    - 在 `Nexus.Infrastructure/Data` 中创建 `RoleRepository.cs`
    - 实现角色的 CRUD 操作
    - 添加缓存支持
    - _需求: 7.1, 7.4_

  - [x] 5.2 创建 IQuotaRepository 和实现
    - 在 `Nexus.Core/Interfaces` 中创建 `IQuotaRepository.cs`
    - 在 `Nexus.Infrastructure/Data` 中创建 `QuotaRepository.cs`
    - 实现用户配额的 CRUD 操作
    - 实现存储使用历史记录
    - _需求: 7.2_

  - [x] 5.3 创建 IFolderPermissionRepository 和实现
    - 在 `Nexus.Core/Interfaces` 中创建 `IFolderPermissionRepository.cs`
    - 在 `Nexus.Infrastructure/Data` 中创建 `FolderPermissionRepository.cs`
    - 实现文件夹权限的 CRUD 操作
    - 实现批量操作支持
    - _需求: 7.3, 3.7_

  - [x] 5.4 编写 Repository 集成测试
    - 测试数据持久化正确性
    - 测试缓存行为
    - **Property 20: 配置持久化正确性**
    - _需求: 7.5_

- [x] 6. API 端点实现
  - [x] 6.1 创建权限验证中间件
    - 在 `Nexus.API/Middleware` 中创建 `PermissionMiddleware.cs`
    - 实现基于角色的功能权限验证
    - 实现权限拒绝时的审计日志记录
    - _需求: 2.6, 9.1_

  - [x] 6.2 创建 PermissionEndpoints
    - 在 `Nexus.API/Endpoints` 中创建 `PermissionEndpoints.cs`
    - 实现 GET /api/v1/permissions/me - 获取当前用户权限
    - 实现 GET /api/v1/permissions/folders/{folderId} - 获取文件夹权限
    - 实现 POST /api/v1/permissions/folders/{folderId} - 设置文件夹权限
    - 实现 DELETE /api/v1/permissions/folders/{folderId}/{userId} - 移除文件夹权限
    - 实现 POST /api/v1/permissions/folders/batch - 批量设置权限
    - _需求: 3.3, 3.7_

  - [x] 6.3 创建 QuotaEndpoints
    - 在 `Nexus.API/Endpoints` 中创建 `QuotaEndpoints.cs`
    - 实现 GET /api/v1/quota/me - 获取当前用户配额
    - 实现 GET /api/v1/quota/check - 预检查上传配额
    - 实现 GET /api/v1/quota/trend - 获取存储使用趋势
    - 实现 PUT /api/v1/users/{userId}/quota - 更新用户配额（管理员）
    - 实现 GET /api/v1/quota/stats - 获取系统配额统计（管理员）
    - _需求: 5.1, 5.2, 6.1, 6.2, 6.3, 6.4, 6.5_

  - [x] 6.4 更新 UserEndpoints 支持新角色
    - 更新创建用户接口支持四种角色
    - 更新用户角色变更接口
    - 在登录响应中包含完整权限信息
    - _需求: 1.4, 1.5, 8.1_

  - [x] 6.5 更新 FileEndpoints 集成配额检查
    - 在上传接口中集成配额预检查
    - 在复制/移动接口中集成配额检查
    - 在删除接口中集成配额释放
    - _需求: 5.1, 5.2, 5.5_

  - [x] 6.6 编写 API 端点集成测试
    - 测试权限验证中间件
    - 测试配额检查端点
    - 测试权限管理端点
    - **Property 6: 无权限访问拒绝**
    - **Property 21: 登录响应权限完整性**
    - _需求: 2.6, 8.1_

- [x] 7. 检查点 - 确保 API 端点正确
  - 运行所有测试，确保通过
  - 如有问题，询问用户

- [x] 8. 审计日志集成
  - [x] 8.1 扩展审计日志服务
    - 在 `AuditService.cs` 中添加权限变更日志方法
    - 添加配额变更日志方法
    - 添加文件夹权限变更日志方法
    - _需求: 9.1, 9.2, 9.3_

  - [x] 8.2 更新审计日志查询接口
    - 支持按操作类型筛选权限变更日志
    - 支持按目标用户筛选
    - 支持按时间范围筛选
    - _需求: 9.4_

  - [x] 8.3 编写审计日志测试
    - **Property 22: 权限变更审计完整性**
    - _需求: 9.1, 9.2, 9.3_

- [x] 9. 后台任务实现
  - [x] 9.1 创建配额重新计算任务
    - 在 `Nexus.Infrastructure/Jobs` 中创建 `QuotaRecalculationJob.cs`
    - 使用 Hangfire 配置每小时执行
    - 实现批量重新计算所有用户的存储使用量
    - _需求: 5.6_

  - [x] 9.2 创建配额警告通知任务
    - 在 `Nexus.Infrastructure/Jobs` 中创建 `QuotaWarningJob.cs`
    - 检查所有用户的配额使用情况
    - 发送 80% 和 95% 阈值通知
    - _需求: 5.7, 5.8_

  - [x] 9.3 创建存储使用历史记录任务
    - 在 `Nexus.Infrastructure/Jobs` 中创建 `StorageUsageHistoryJob.cs`
    - 每天记录所有用户的存储使用量
    - 用于趋势统计
    - _需求: 6.4_

- [x] 10. 检查点 - 确保后端功能完整
  - 运行所有测试，确保通过
  - 如有问题，询问用户

- [x] 11. 前端类型定义
  - [x] 11.1 更新用户类型定义
    - 在 `frontend/src/types/user.ts` 中更新 `UserRole` 类型支持四种角色
    - 添加 `FeaturePermission` 类型定义
    - 添加 `ResourcePermission` 类型定义
    - 添加 `UserQuota` 类型定义
    - 添加 `QuotaCheckResult` 类型定义
    - _需求: 1.1, 4.1_

  - [x] 11.2 创建权限相关类型
    - 在 `frontend/src/types` 中创建 `permission.ts`
    - 定义 `FolderPermission` 类型
    - 定义权限相关的请求和响应类型
    - _需求: 3.1_

- [x] 12. 前端状态管理
  - [x] 12.1 创建权限状态 Store
    - 在 `frontend/src/stores` 中创建 `permissionStore.ts`
    - 实现权限加载和缓存
    - 实现权限检查方法
    - _需求: 8.2_

  - [x] 12.2 创建配额状态 Store
    - 在 `frontend/src/stores` 中创建 `quotaStore.ts`
    - 实现配额加载和刷新
    - 实现配额检查方法
    - _需求: 6.1, 6.2_

  - [x] 12.3 编写 Store 单元测试
    - 测试权限检查逻辑
    - 测试配额检查逻辑
    - _需求: 8.2_

- [x] 13. 前端 Hooks 实现
  - [x] 13.1 创建 usePermissions Hook
    - 在 `frontend/src/hooks` 中创建 `usePermissions.ts`
    - 实现 `can`、`canAny`、`canAll` 方法
    - 实现角色检查方法 `isAdmin`、`isPower`、`isUser`、`isGuest`
    - _需求: 8.2_

  - [x] 13.2 创建 useQuota Hook
    - 在 `frontend/src/hooks` 中创建 `useQuota.ts`
    - 实现配额信息获取
    - 实现 `canUpload` 方法
    - 实现 `isNearLimit`、`isAtLimit` 计算属性
    - _需求: 6.1, 6.2, 6.3_

  - [x] 13.3 创建 useFolderPermissions Hook
    - 在 `frontend/src/hooks` 中创建 `useFolderPermissions.ts`
    - 实现文件夹权限的 CRUD 操作
    - _需求: 3.3, 3.7_

  - [x] 13.4 编写 Hooks 单元测试
    - 测试 usePermissions Hook
    - 测试 useQuota Hook
    - 测试 useFolderPermissions Hook
    - _需求: 8.2_

- [x] 14. 前端权限工具函数
  - [x] 14.1 更新 permissions.ts 工具函数
    - 更新 `frontend/src/lib/permissions.ts`
    - 添加四种角色的权限映射
    - 添加功能权限检查函数
    - 添加资源权限检查函数
    - _需求: 8.2_

  - [x] 14.2 编写权限工具函数测试
    - 测试权限映射正确性
    - 测试权限检查函数
    - _需求: 8.2_

- [x] 15. 检查点 - 确保前端基础设施正确
  - 运行所有测试，确保通过
  - 如有问题，询问用户

- [x] 16. 前端组件实现
  - [x] 16.1 创建角色选择组件
    - 在 `frontend/src/components/users` 中创建 `RoleSelector.tsx`
    - 支持 Admin、Power、User、Guest 四种角色选择
    - 显示角色描述和默认配额信息
    - _需求: 8.5_

  - [x] 16.2 创建配额设置组件
    - 在 `frontend/src/components/users` 中创建 `QuotaSettings.tsx`
    - 实现存储配额滑块
    - 实现单文件限制设置
    - 实现无限存储开关
    - _需求: 8.6_

  - [x] 16.3 更新用户卡片组件
    - 更新 `UserCard.tsx` 显示新角色标签
    - 更新存储使用进度条样式
    - 添加配额警告指示器
    - _需求: 8.7_

  - [x] 16.4 更新创建用户对话框
    - 更新 `CreateUserDialog.tsx` 支持四种角色选择
    - 添加配额设置选项
    - _需求: 8.5, 8.6_

  - [x] 16.5 更新编辑用户对话框
    - 更新 `EditUserDialog.tsx` 支持角色变更
    - 添加配额编辑功能
    - _需求: 8.5, 8.6_

  - [x] 16.6 创建文件夹权限管理组件
    - 在 `frontend/src/components/files` 中创建 `FolderPermissionManager.tsx`
    - 显示当前文件夹的权限列表
    - 支持添加、编辑、删除权限
    - _需求: 3.3, 3.7_

  - [x] 16.7 编写组件测试
    - 测试 RoleSelector 组件
    - 测试 QuotaSettings 组件
    - 测试 FolderPermissionManager 组件
    - _需求: 8.5, 8.6_

- [x] 17. 前端路由保护
  - [x] 17.1 创建权限路由守卫
    - 在 `frontend/src/components/auth` 中创建 `PermissionGuard.tsx`
    - 实现基于权限的路由保护
    - 无权限时重定向到权限拒绝页面
    - _需求: 8.4_

  - [x] 17.2 创建权限拒绝页面
    - 在 `frontend/src/app/(dashboard)` 中创建 `access-denied/page.tsx`
    - 显示友好的权限拒绝信息
    - 提供返回首页链接
    - _需求: 8.4_

  - [x] 17.3 更新侧边栏菜单
    - 更新 `Sidebar.tsx` 根据权限显示/隐藏菜单项
    - 禁用无权限的菜单项
    - _需求: 8.3_

  - [x] 17.4 编写路由保护测试
    - 测试权限路由守卫
    - 测试菜单项显示逻辑
    - _需求: 8.3, 8.4_

- [x] 18. 前端配额展示
  - [x] 18.1 创建配额信息卡片
    - 在 `frontend/src/components/users` 中创建 `QuotaInfoCard.tsx`
    - 显示总配额、已用空间、剩余空间、使用百分比
    - 显示单文件大小限制
    - _需求: 6.2, 6.3_

  - [x] 18.2 创建存储使用趋势图表
    - 在 `frontend/src/components/users` 中创建 `StorageTrendChart.tsx`
    - 使用 Recharts 显示最近 30 天的存储使用趋势
    - _需求: 6.4_

  - [x] 18.3 更新用户详情面板
    - 更新 `UserDetailPanel.tsx` 显示完整配额信息
    - 添加存储使用趋势图表
    - _需求: 6.2, 6.3, 6.4_

  - [x] 18.4 编写配额展示组件测试
    - 测试 QuotaInfoCard 组件
    - 测试 StorageTrendChart 组件
    - _需求: 6.2, 6.3, 6.4_

- [x] 19. 上传配额集成
  - [x] 19.1 更新上传管理器
    - 更新 `useUploadManager.ts` 集成配额预检查
    - 在上传前检查存储配额和单文件限制
    - 显示配额不足错误提示
    - _需求: 5.1, 5.2, 5.3, 5.4_

  - [x] 19.2 更新文件上传组件
    - 更新文件上传组件显示配额信息
    - 添加配额警告提示
    - _需求: 5.1, 5.2_

  - [x] 19.3 编写上传配额集成测试
    - 测试配额预检查逻辑
    - 测试错误提示显示
    - _需求: 5.1, 5.2, 5.3, 5.4_

- [x] 20. 最终检查点 - 确保所有功能正确
  - 运行所有后端测试
  - 运行所有前端测试
  - 如有问题，询问用户

## 备注

- 所有任务都是必需的，确保代码质量
- 每个任务都引用了具体的需求以确保可追溯性
- 检查点用于确保增量验证
- 属性测试验证通用正确性属性
- 单元测试验证具体示例和边界情况
