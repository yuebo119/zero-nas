---
title: "上传管理器队列模式 - 并发控制 + 分片上传 + 配额预检查"
category: "patterns"
tags: ["上传", "队列", "并发控制", "分片上传", "配额", "Zustand"]
tech_stack: "typescript"
scope: "universal"
inclusion: "manual"
file_match: ""
confidence: 2
created: "2026-02-09-23-05-10"
updated: "2026-02-09-23-05-10"
---

## 模式名称
上传管理器队列模式（Upload Manager Queue Pattern）

## 适用场景
文件管理系统需要处理多文件并发上传，支持大文件分片、暂停/恢复、配额预检查和进度追踪。

## 实现方式
1. Zustand Store 管理上传任务队列（pending/uploading/completed/error 状态）
2. `useUploadManager` Hook 封装上传逻辑，`maxConcurrent` 控制并发数
3. 小文件（<5MB）走普通上传，大文件走分片上传（5MB/片）
4. 上传前执行配额预检查（`quotaStore.canUpload()`）
5. `AbortController` 支持取消上传
6. 上传完成后自动 `invalidateQueries` 刷新文件列表

## 代码
```typescript
// 根据文件大小选择上传方式
if (nextTask.isChunked) {
  uploadChunkedFile(nextTask); // 分片上传
} else {
  uploadFile(nextTask);        // 普通上传
}
// 配额预检查
const result = quotaStore.canUpload(file.size);
if (!result.isAllowed) return { allowed: false };
```

## 更新历史
- 2026-02-09-23-05-10: 从 Nexus NAS 项目导入（useUploadManager.ts + uploadStore.ts）
