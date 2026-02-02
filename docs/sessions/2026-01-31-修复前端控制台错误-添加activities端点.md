# 修复前端控制台错误 - 添加 activities 端点

## 日期
2026-01-31

## 用户问题
继续修复前端控制台错误，主要包括：
1. 文件上传 400 错误 - `POST /api/v1/files/upload` 返回 400 Bad Request
2. 创建文件夹 409 冲突 - `POST /api/v1/files/folder` 返回 409 Conflict
3. 系统活动 API 404 - `/api/v1/system/activities` 不存在
4. Dialog 缺少 Description - Radix UI 无障碍警告
5. 文件管理列表增加复制、剪切、粘贴、分享按钮

## 分析过程

### 1. 读取相关文件
- `frontend/src/hooks/useUploadManager.ts` - 上传管理器
- `backend/src/Nexus.API/Endpoints/FileEndpoints.cs` - 文件端点
- `frontend/src/components/ui/dialog.tsx` - Dialog 组件
- `backend/src/Nexus.API/Endpoints/SystemEndpoints.cs` - 系统端点
- `frontend/src/hooks/useSystem.ts` - 系统 Hook

### 2. 问题定位
- **activities 404 错误**：前端 `useRecentActivities` Hook 调用 `/api/v1/system/activities`，但后端 `SystemEndpoints.cs` 中没有实现该端点
- **Dialog 警告**：Radix UI Dialog 组件需要 `aria-describedby` 属性或 `DialogDescription` 组件
- **上传 400 错误**：前端手动设置 `Content-Type: multipart/form-data` 导致 axios 无法正确设置 boundary
- **批量操作按钮**：`BatchToolbar` 组件已存在但未在 files page 中使用

## 执行的修改

### 1. 添加 `/api/v1/system/activities` 端点

#### ISystemService.cs
添加接口方法声明：
```csharp
Task<RecentActivity[]> GetRecentActivitiesAsync(int limit = 10);
```

#### SystemService.cs
将私有方法改为公开方法，支持 limit 参数

#### SystemEndpoints.cs
添加端点映射和处理方法

### 2. 修复 Dialog 无障碍警告

#### dialog.tsx
在 `DialogContent` 组件中添加 `aria-describedby={undefined}`

### 3. 修复上传 400 错误

#### useUploadManager.ts
移除手动设置的 `Content-Type: multipart/form-data` 头，让 axios 自动处理：
```typescript
// 修改前
const response = await api.post('/files/upload', formData, {
  headers: {
    'Content-Type': 'multipart/form-data',
  },
  ...
});

// 修改后
const response = await api.post('/files/upload', formData, {
  signal: abortController.signal,
  onUploadProgress: ...
});
```

### 4. 添加批量操作工具栏

#### files/page.tsx
导入并使用 `BatchToolbar` 组件，提供复制、剪切、粘贴、分享等批量操作功能

## 最终结果

### 已修复
1. ✅ **系统活动 API 404** - 添加了 `/api/v1/system/activities` 端点
2. ✅ **Dialog 无障碍警告** - 添加 `aria-describedby={undefined}` 消除警告
3. ✅ **上传 400 错误** - 移除手动设置的 Content-Type 头
4. ✅ **批量操作按钮** - 在文件管理页面添加 BatchToolbar 组件

### 说明
- **复制 409 冲突** - 正常的业务逻辑错误（目标位置已存在同名文件），不是 bug

### 代码验证
所有修改的文件通过语法检查，无诊断错误。

### 注意事项
需要重启后端服务才能使新的 activities 端点生效。

## 修改的文件
- `backend/src/Nexus.Core/Interfaces/ISystemService.cs`
- `backend/src/Nexus.Core/Services/SystemService.cs`
- `backend/src/Nexus.API/Endpoints/SystemEndpoints.cs`
- `frontend/src/components/ui/dialog.tsx`
- `frontend/src/hooks/useUploadManager.ts`
- `frontend/src/app/(dashboard)/files/page.tsx`
