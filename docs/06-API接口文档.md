# Nexus NAS API 接口文档

接口清单不再手工维护。运行时以 OpenAPI 为准：

- 开发环境启动后端后访问 `http://localhost:5000/scalar`。
- OpenAPI JSON 由 `builder.Services.AddOpenApi()` 生成，端点定义在各 `*Endpoints.cs`。

本文件只保留跨端点约定。

## 基础

- Base URL：`/api/v1`，业务路由统一前缀；仅 Development 的异常测试端点例外。
- 认证：`Authorization: Bearer <jwt_token>`；Cookie 认证与 CSRF 规则见认证中间件。
- 实时通信：SignalR 挂在 `/hubs/*`（不是 `/hub`）。

## 响应结构

成功与失败都返回 `ApiResponse<T>`：

```json
{ "success": true, "data": {}, "message": "操作成功", "timestamp": "2026-01-01T00:00:00Z" }
```

```json
{ "success": false, "error": { "code": "FILE_NOT_FOUND", "message": "文件不存在", "details": {} } }
```

字段名由 `ApiContractTests` 锁定；错误码注册表见 `ErrorCodes.cs`，规则见 `docs/08-错误码规范.md`。

## 分页

| 参数 | 类型 | 说明 |
|------|------|------|
| `page` | int | 从 1 开始，默认 1 |
| `pageSize` | int | 默认 20，最大 100 |
| `sort` | string | `-createdAt` 表示倒序 |

分页响应使用 `PagedResult<T>`：`items` + `pagination{page,pageSize,total,totalPages}`。
