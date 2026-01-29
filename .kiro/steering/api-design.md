---
inclusion: fileMatch
fileMatchPattern: "**/Endpoints/**,**/api/**,**/*Api*,**/*Endpoint*"
---

# API 设计规范

## 路由规范

```
/api/v1/auth/*          # 认证相关
/api/v1/files/*         # 文件管理
/api/v1/media/*         # 媒体中心
/api/v1/users/*         # 用户管理
/api/v1/system/*        # 系统设置
/api/v1/ai/*            # AI 功能
/hub/*                  # SignalR 实时通信
/scalar                 # API 文档
```

## 响应格式

### 成功响应

```json
{
  "success": true,
  "data": { },
  "message": "操作成功",
  "timestamp": "2025-01-29T10:30:00Z"
}
```

### 错误响应

```json
{
  "success": false,
  "error": {
    "code": "ERR_FILE_NOT_FOUND",
    "message": "文件不存在",
    "details": { "fileId": "xxx" },
    "suggestion": "请检查文件ID是否正确"
  },
  "timestamp": "2025-01-29T10:30:00Z",
  "traceId": "abc123def456"
}
```

## 分页参数

| 参数 | 类型 | 说明 |
|------|------|------|
| `page` | int | 页码，从1开始，默认1 |
| `pageSize` | int | 每页数量，默认20，最大100 |
| `sort` | string | 排序字段，`-createdAt` 表示倒序 |

### 分页响应

```json
{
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

## 认证方式

```
Authorization: Bearer <jwt_token>
```

## 核心接口速查

### 文件管理

| 方法 | 路径 | 说明 |
|------|------|------|
| GET | `/files` | 获取文件列表 |
| POST | `/files/upload` | 上传文件 |
| POST | `/files/upload/chunk` | 分片上传 |
| GET | `/files/{id}/download` | 下载文件 |
| GET | `/files/{id}/preview` | 预览文件 |
| POST | `/files/folder` | 创建文件夹 |
| PUT | `/files/{id}/rename` | 重命名 |
| POST | `/files/move` | 移动文件 |
| DELETE | `/files/{id}` | 删除（进回收站） |
| POST | `/files/{id}/share` | 创建分享链接 |

### 媒体中心

| 方法 | 路径 | 说明 |
|------|------|------|
| GET | `/media/photos` | 获取照片列表 |
| GET | `/media/videos` | 获取视频列表 |
| GET | `/media/photos/albums` | 获取相册列表 |
| POST | `/media/photos/search` | 语义化图片搜索 |
| GET | `/media/stream/{id}` | 视频流播放 |

## WebSocket 事件

连接地址: `ws://localhost:5000/hub/notifications`

### 服务端推送

| 事件 | 说明 |
|------|------|
| `file.created` | 文件创建通知 |
| `file.updated` | 文件更新通知 |
| `file.deleted` | 文件删除通知 |
| `upload.progress` | 上传进度通知 |
| `system.notification` | 系统通知 |

详细接口定义参考：`docs/06-API接口文档.md`
