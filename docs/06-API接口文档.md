# Nexus NAS API 接口文档

> **OpenAPI 3.0.3** 规范定义  
> **Base URL**: `http://localhost:5000/api/v1`  
> **WebSocket**: `ws://localhost:5000/hub`

---

## 📋 目录

- [通用规范](#通用规范)
- [认证模块](#认证模块)
- [文件管理](#文件管理)
- [媒体中心](#媒体中心)
- [用户管理](#用户管理)
- [系统管理](#系统管理)
- [WebSocket 事件](#websocket-事件)

---

## 通用规范

### 请求/响应格式

**成功响应**:
```json
{
  "success": true,
  "data": { },
  "message": "操作成功",
  "timestamp": "2025-01-29T10:30:00Z"
}
```

**错误响应**:
```json
{
  "success": false,
  "error": {
    "code": "ERR_FILE_NOT_FOUND",
    "message": "文件不存在",
    "details": { "fileId": "xxx" }
  },
  "timestamp": "2025-01-29T10:30:00Z"
}
```

### 认证方式

使用 Bearer Token:
```
Authorization: Bearer <jwt_token>
```

### 分页参数

| 参数 | 类型 | 说明 |
|------|------|------|
| `page` | integer | 页码，从1开始，默认1 |
| `pageSize` | integer | 每页数量，默认20，最大100 |
| `sort` | string | 排序字段，如 `-createdAt` 表示倒序 |

**分页响应**:
```json
{
  "success": true,
  "data": {
    "items": [],
    "pagination": {
      "page": 1,
      "pageSize": 20,
      "total": 100,
      "totalPages": 5
    }
  }
}
```

---

## 认证模块

### POST /auth/login
**用户登录**

**Request**:
```json
{
  "username": "string",    // 必填，3-50字符
  "password": "string",    // 必填，8-100字符
  "rememberMe": false      // 可选，记住登录状态
}
```

**Response 200**:
```json
{
  "success": true,
  "data": {
    "user": {
      "id": "usr_xxx",
      "username": "alice",
      "email": "alice@example.com",
      "avatar": "https://...",
      "role": "user",
      "storageQuota": 10737418240,
      "storageUsed": 2147483648
    },
    "tokens": {
      "accessToken": "eyJhbG...",
      "refreshToken": "eyJhbG...",
      "expiresIn": 3600
    }
  }
}
```

**Error Codes**:
- `AUTH_INVALID_CREDENTIALS` - 用户名或密码错误
- `AUTH_ACCOUNT_LOCKED` - 账号已锁定

---

### POST /auth/register
**用户注册**

**Request**:
```json
{
  "username": "string",    // 必填，3-20字符，字母数字下划线
  "email": "string",       // 必填，有效邮箱格式
  "password": "string"     // 必填，8-100字符，需包含大小写字母和数字
}
```

**Response 201**:
```json
{
  "success": true,
  "data": {
    "id": "usr_xxx",
    "username": "alice",
    "email": "alice@example.com",
    "createdAt": "2025-01-29T10:30:00Z"
  },
  "message": "注册成功"
}
```

**Error Codes**:
- `AUTH_USERNAME_EXISTS` - 用户名已存在
- `AUTH_EMAIL_EXISTS` - 邮箱已被注册
- `AUTH_WEAK_PASSWORD` - 密码强度不足

---

### POST /auth/refresh
**刷新 Token**

**Request**:
```json
{
  "refreshToken": "string"
}
```

**Response 200**:
```json
{
  "success": true,
  "data": {
    "accessToken": "eyJhbG...",
    "refreshToken": "eyJhbG...",
    "expiresIn": 3600
  }
}
```

---

### POST /auth/logout
**用户登出**

**Response 200**:
```json
{
  "success": true,
  "message": "登出成功"
}
```

---

### POST /auth/forgot-password
**忘记密码**

**Request**:
```json
{
  "email": "string"
}
```

**Response 200**:
```json
{
  "success": true,
  "message": "重置链接已发送至邮箱"
}
```

---

### POST /auth/reset-password
**重置密码**

**Request**:
```json
{
  "token": "string",       // 邮箱中的重置令牌
  "newPassword": "string"  // 新密码
}
```

---

## 文件管理

### GET /files
**获取文件列表**

**Query Parameters**:
| 参数 | 类型 | 说明 |
|------|------|------|
| `folderId` | string | 文件夹ID，不传表示根目录 |
| `search` | string | 搜索关键词 |
| `type` | string | 文件类型过滤: image/video/audio/document/other |
| `sortBy` | string | 排序: name/size/updatedAt |
| `sortOrder` | string | 排序方向: asc/desc |
| `page` | integer | 页码 |
| `pageSize` | integer | 每页数量 |

**Response 200**:
```json
{
  "success": true,
  "data": {
    "items": [
      {
        "id": "file_xxx",
        "name": "document.pdf",
        "type": "file",
        "mimeType": "application/pdf",
        "size": 1048576,
        "extension": "pdf",
        "parentId": "folder_yyy",
        "path": "/documents/document.pdf",
        "thumbnailUrl": "/api/v1/files/file_xxx/thumbnail",
        "isShared": false,
        "createdAt": "2025-01-20T10:00:00Z",
        "updatedAt": "2025-01-25T14:30:00Z",
        "createdBy": {
          "id": "usr_xxx",
          "username": "alice",
          "avatar": "https://..."
        }
      },
      {
        "id": "folder_yyy",
        "name": "Photos",
        "type": "folder",
        "itemCount": 25,
        "size": 0,
        "path": "/Photos",
        "createdAt": "2025-01-15T08:00:00Z",
        "updatedAt": "2025-01-28T16:00:00Z"
      }
    ],
    "breadcrumbs": [
      { "id": "root", "name": "根目录" },
      { "id": "folder_xxx", "name": "Documents" }
    ],
    "pagination": {
      "page": 1,
      "pageSize": 20,
      "total": 50,
      "totalPages": 3
    }
  }
}
```

---

### POST /files/upload
**上传文件**

**Content-Type**: `multipart/form-data`

**Request Body**:
| 字段 | 类型 | 说明 |
|------|------|------|
| `file` | File | 文件内容 |
| `folderId` | string | 目标文件夹ID，不传上传到根目录 |
| `override` | boolean | 是否覆盖同名文件，默认false |

**Response 201**:
```json
{
  "success": true,
  "data": {
    "id": "file_xxx",
    "name": "uploaded.pdf",
    "size": 1048576,
    "mimeType": "application/pdf",
    "path": "/uploaded.pdf",
    "createdAt": "2025-01-29T10:30:00Z"
  },
  "message": "上传成功"
}
```

**Error Codes**:
- `FILE_TOO_LARGE` - 文件超过大小限制
- `FILE_TYPE_NOT_ALLOWED` - 不支持的文件类型
- `STORAGE_QUOTA_EXCEEDED` - 存储空间不足

---

### POST /files/upload/chunk
**分片上传**

**Request**:
```json
{
  "fileId": "string",      // 文件唯一标识
  "chunkIndex": 0,         // 当前分片索引
  "totalChunks": 10,       // 总分片数
  "chunk": "base64..."     // 分片数据
}
```

**Response 200**:
```json
{
  "success": true,
  "data": {
    "chunkIndex": 0,
    "receivedChunks": 1,
    "totalChunks": 10,
    "progress": 10
  }
}
```

---

### POST /files/upload/merge
**合并分片**

**Request**:
```json
{
  "fileId": "string",
  "fileName": "string",
  "folderId": "string"
}
```

---

### GET /files/{id}/download
**下载文件**

**Response**: `application/octet-stream` 或对应 MIME 类型

**Headers**:
```
Content-Disposition: attachment; filename="document.pdf"
Content-Length: 1048576
```

---

### GET /files/{id}/preview
**预览文件**

根据文件类型返回不同格式：
- **图片**: 返回缩略图或原图
- **视频**: 返回视频流
- **PDF/文档**: 返回预览HTML或转换后的图片

**Query Parameters**:
| 参数 | 类型 | 说明 |
|------|------|------|
| `size` | string | 缩略图尺寸: small/medium/large |

---

### POST /files/folder
**创建文件夹**

**Request**:
```json
{
  "name": "string",        // 文件夹名称
  "parentId": "string"     // 父文件夹ID，不传创建在根目录
}
```

**Response 201**:
```json
{
  "success": true,
  "data": {
    "id": "folder_xxx",
    "name": "New Folder",
    "type": "folder",
    "parentId": "folder_yyy",
    "path": "/Documents/New Folder",
    "createdAt": "2025-01-29T10:30:00Z"
  }
}
```

---

### PUT /files/{id}/rename
**重命名文件/文件夹**

**Request**:
```json
{
  "newName": "string"
}
```

---

### POST /files/move
**移动文件/文件夹**

**Request**:
```json
{
  "itemIds": ["file_xxx", "folder_yyy"],
  "targetFolderId": "folder_zzz"
}
```

---

### POST /files/copy
**复制文件/文件夹**

**Request**:
```json
{
  "itemIds": ["file_xxx"],
  "targetFolderId": "folder_zzz",
  "overwrite": false
}
```

---

### DELETE /files/{id}
**删除文件/文件夹**

**Query Parameters**:
| 参数 | 类型 | 说明 |
|------|------|------|
| `permanent` | boolean | 是否永久删除，默认false（进入回收站） |

**Response 200**:
```json
{
  "success": true,
  "message": "文件已移至回收站"
}
```

---

### GET /files/recycled
**获取回收站文件列表**

**Response 200**:
```json
{
  "success": true,
  "data": {
    "items": [
      {
        "id": "file_xxx",
        "name": "deleted.pdf",
        "originalPath": "/documents/deleted.pdf",
        "deletedAt": "2025-01-28T10:00:00Z",
        "expiresAt": "2025-02-28T10:00:00Z",
        "daysRemaining": 30
      }
    ]
  }
}
```

---

### POST /files/{id}/restore
**从回收站恢复**

**Response 200**:
```json
{
  "success": true,
  "message": "文件已恢复"
}
```

---

### POST /files/{id}/share
**创建分享链接**

**Request**:
```json
{
  "expiresIn": 86400,      // 过期时间（秒），可选
  "password": "string",    // 访问密码，可选
  "permissions": "read",   // 权限: read/download
  "maxDownloads": 10       // 最大下载次数，可选
}
```

**Response 201**:
```json
{
  "success": true,
  "data": {
    "id": "share_xxx",
    "token": "abc123",
    "url": "http://localhost:3000/s/abc123",
    "expiresAt": "2025-01-30T10:30:00Z",
    "accessCount": 0
  }
}
```

---

### GET /files/{id}/thumbnail
**获取缩略图**

**Query Parameters**:
| 参数 | 类型 | 说明 |
|------|------|------|
| `size` | string | 尺寸: 64/128/256/512，默认256 |

**Response**: 图片二进制数据

---

## 媒体中心

### GET /media/photos
**获取照片列表**

**Query Parameters**:
| 参数 | 类型 | 说明 |
|------|------|------|
| `albumId` | string | 相册ID |
| `personId` | string | 人物ID（人脸识别） |
| `dateFrom` | string | 开始日期 (YYYY-MM-DD) |
| `dateTo` | string | 结束日期 (YYYY-MM-DD) |
| `tag` | string | 标签筛选 |

**Response 200**:
```json
{
  "success": true,
  "data": {
    "items": [
      {
        "id": "file_xxx",
        "url": "/api/v1/files/file_xxx/preview",
        "thumbnailUrl": "/api/v1/files/file_xxx/thumbnail",
        "width": 1920,
        "height": 1080,
        "takenAt": "2025-01-20T14:30:00Z",
        "location": {
          "latitude": 39.9042,
          "longitude": 116.4074,
          "name": "北京市"
        },
        "faces": [
          { "personId": "person_xxx", "name": "Alice", "confidence": 0.95 }
        ],
        "tags": ["风景", "海边", "日落"]
      }
    ]
  }
}
```

---

### GET /media/videos
**获取视频列表**

**Response 200**:
```json
{
  "success": true,
  "data": {
    "items": [
      {
        "id": "file_xxx",
        "name": "vacation.mp4",
        "thumbnailUrl": "/api/v1/files/file_xxx/thumbnail",
        "duration": 120,
        "width": 1920,
        "height": 1080,
        "format": "mp4",
        "size": 52428800
      }
    ]
  }
}
```

---

### GET /media/photos/albums
**获取相册列表**

**Response 200**:
```json
{
  "success": true,
  "data": {
    "items": [
      {
        "id": "album_xxx",
        "name": "2025年春节",
        "coverUrl": "/api/v1/files/file_xxx/thumbnail",
        "photoCount": 128,
        "createdAt": "2025-02-01T00:00:00Z"
      },
      {
        "id": "person_yyy",
        "name": "Alice",
        "type": "person",
        "coverUrl": "/api/v1/faces/person_yyy/avatar",
        "photoCount": 56
      }
    ]
  }
}
```

---

### POST /media/photos/albums
**创建相册**

**Request**:
```json
{
  "name": "string",
  "description": "string",
  "photoIds": ["file_xxx", "file_yyy"]
}
```

---

### GET /media/stream/{id}
**视频流播放**

支持 HTTP Range 请求，实现断点续播和拖动进度。

**Response**: `video/mp4` 等视频流

---

### POST /media/photos/search
**语义化图片搜索**

**Request**:
```json
{
  "query": "海边的日落",
  "limit": 20
}
```

**Response 200**:
```json
{
  "success": true,
  "data": {
    "query": "海边的日落",
    "results": [
      {
        "id": "file_xxx",
        "url": "/api/v1/files/file_xxx/preview",
        "similarity": 0.89,
        "caption": "海边日落风景照"
      }
    ]
  }
}
```

---

## 用户管理

### GET /users
**获取用户列表（管理员）**

**Query Parameters**:
| 参数 | 类型 | 说明 |
|------|------|------|
| `role` | string | 角色筛选: admin/user |
| `status` | string | 状态: active/inactive |

**Response 200**:
```json
{
  "success": true,
  "data": {
    "items": [
      {
        "id": "usr_xxx",
        "username": "alice",
        "email": "alice@example.com",
        "avatar": "https://...",
        "role": "user",
        "status": "active",
        "storageQuota": 10737418240,
        "storageUsed": 2147483648,
        "lastLoginAt": "2025-01-29T08:00:00Z",
        "createdAt": "2025-01-01T00:00:00Z"
      }
    ]
  }
}
```

---

### GET /users/me
**获取当前用户信息**

**Response 200**:
```json
{
  "success": true,
  "data": {
    "id": "usr_xxx",
    "username": "alice",
    "email": "alice@example.com",
    "avatar": "https://...",
    "role": "user",
    "storageQuota": 10737418240,
    "storageUsed": 2147483648,
    "storageUsagePercent": 20,
    "preferences": {
      "theme": "spaceos",
      "language": "zh-CN",
      "notifications": true
    }
  }
}
```

---

### PUT /users/me
**更新当前用户信息**

**Request**:
```json
{
  "username": "string",
  "avatar": "string",
  "preferences": {
    "theme": "spaceos",
    "language": "zh-CN"
  }
}
```

---

### PUT /users/me/password
**修改密码**

**Request**:
```json
{
  "currentPassword": "string",
  "newPassword": "string"
}
```

---

### PUT /users/{id}/quota
**设置用户存储配额（管理员）**

**Request**:
```json
{
  "storageQuota": 21474836480  // 20GB
}
```

---

### PUT /users/{id}/status
**设置用户状态（管理员）**

**Request**:
```json
{
  "status": "active",  // active/inactive
  "reason": "string"
}
```

---

### DELETE /users/{id}
**删除用户（管理员）**

**Query Parameters**:
| 参数 | 类型 | 说明 |
|------|------|------|
| `deleteFiles` | boolean | 是否同时删除用户文件 |

---

## 系统管理

### GET /system/status
**获取系统状态**

**Response 200**:
```json
{
  "success": true,
  "data": {
    "version": "1.0.0",
    "uptime": 86400,
    "status": "healthy",
    "components": {
      "database": "connected",
      "storage": "available",
      "aiService": "running"
    },
    "resources": {
      "cpu": {
        "usage": 25,
        "cores": 8
      },
      "memory": {
        "used": 4294967296,
        "total": 17179869184,
        "usagePercent": 25
      },
      "disk": {
        "used": 107374182400,
        "total": 536870912000,
        "usagePercent": 20
      }
    }
  }
}
```

---

### GET /system/stats
**获取系统统计**

**Response 200**:
```json
{
  "success": true,
  "data": {
    "users": {
      "total": 10,
      "active": 8,
      "newToday": 2
    },
    "files": {
      "total": 10000,
      "totalSize": 107374182400,
      "uploadedToday": 150
    },
    "storage": {
      "total": 536870912000,
      "used": 107374182400,
      "free": 429496729600
    }
  }
}
```

---

### GET /system/logs
**获取系统日志（管理员）**

**Query Parameters**:
| 参数 | 类型 | 说明 |
|------|------|------|
| `level` | string | 级别: debug/info/warning/error |
| `from` | string | 开始时间 |
| `to` | string | 结束时间 |
| `limit` | integer | 返回条数 |

---

### GET /system/settings
**获取系统设置**

**Response 200**:
```json
{
  "success": true,
  "data": {
    "siteName": "Nexus NAS",
    "allowRegistration": true,
    "defaultStorageQuota": 10737418240,
    "maxFileSize": 1073741824,
    "allowedFileTypes": ["*"],
    "maintenanceMode": false
  }
}
```

---

### PUT /system/settings
**更新系统设置（管理员）**

**Request**:
```json
{
  "siteName": "My NAS",
  "allowRegistration": false,
  "defaultStorageQuota": 5368709120,
  "maxFileSize": 2147483648
}
```

---

## WebSocket 事件

连接地址: `ws://localhost:5000/hub/notifications`

### 客户端发送事件

#### subscribe
**订阅文件变更通知**

```json
{
  "type": "subscribe",
  "payload": {
    "folderId": "folder_xxx"
  }
}
```

#### unsubscribe
**取消订阅**

```json
{
  "type": "unsubscribe",
  "payload": {
    "folderId": "folder_xxx"
  }
}
```

#### ping
**心跳检测**

```json
{
  "type": "ping"
}
```

### 服务端推送事件

#### file.created
**文件创建通知**

```json
{
  "type": "file.created",
  "payload": {
    "id": "file_xxx",
    "name": "new-file.pdf",
    "folderId": "folder_yyy",
    "createdBy": {
      "id": "usr_xxx",
      "username": "alice"
    },
    "timestamp": "2025-01-29T10:30:00Z"
  }
}
```

#### file.updated
**文件更新通知**

```json
{
  "type": "file.updated",
  "payload": {
    "id": "file_xxx",
    "name": "renamed-file.pdf",
    "changes": ["name"],
    "timestamp": "2025-01-29T10:30:00Z"
  }
}
```

#### file.deleted
**文件删除通知**

```json
{
  "type": "file.deleted",
  "payload": {
    "id": "file_xxx",
    "name": "deleted-file.pdf",
    "folderId": "folder_yyy",
    "timestamp": "2025-01-29T10:30:00Z"
  }
}
```

#### upload.progress
**上传进度通知**

```json
{
  "type": "upload.progress",
  "payload": {
    "fileId": "upload_xxx",
    "fileName": "large-file.zip",
    "progress": 45,
    "uploadedBytes": 2147483648,
    "totalBytes": 5368709120,
    "speed": 10485760
  }
}
```

#### upload.completed
**上传完成通知**

```json
{
  "type": "upload.completed",
  "payload": {
    "fileId": "upload_xxx",
    "file": {
      "id": "file_xxx",
      "name": "large-file.zip",
      "size": 5368709120,
      "path": "/uploads/large-file.zip"
    }
  }
}
```

#### system.notification
**系统通知**

```json
{
  "type": "system.notification",
  "payload": {
    "id": "notif_xxx",
    "level": "info",  // info/warning/error
    "title": "存储空间不足",
    "message": "您的存储空间已使用90%，请及时清理",
    "timestamp": "2025-01-29T10:30:00Z"
  }
}
```

---

## 错误码参考

详见 [06-错误码规范.md](./06-错误码规范.md)

---

## 更新日志

| 版本 | 日期 | 更新内容 |
|------|------|----------|
| 1.0.0 | 2025-01-29 | 初始版本定义 |

---

**文档版本**: 1.0.0  
**最后更新**: 2025-01-29
