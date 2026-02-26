---
name: api-design
description: RESTful API 设计规范与最佳实践。当用户设计 API 端点、定义请求/响应格式、处理分页排序过滤、设计错误响应、讨论 API 版本控制或编写 API 文档时自动调用。独立于具体框架的通用设计原则。
---

# RESTful API 设计规范

> 适用于：ASP.NET Core Minimal API / Next.js API Routes
> 命名约定：URL `kebab-case` · JSON 字段 `camelCase`

## 1. URL 设计

### 资源命名

```
GET    /api/users                 获取用户列表
GET    /api/users/123             获取单个用户
POST   /api/users                 创建用户
PUT    /api/users/123             全量更新用户
PATCH  /api/users/123             部分更新用户
DELETE /api/users/123             删除用户
GET    /api/users/123/orders      获取用户的订单
POST   /api/users/123/orders      为用户创建订单
```

### URL 规则

- **资源名用复数名词** — `/users`、`/orders`、`/products`
- **嵌套不超过 2 层** — `/users/123/orders` 可以，更深的用查询参数
- **使用 `kebab-case`** — `/user-profiles`、`/order-items`
- **ID 用路径参数** — `/users/{id}` 而非 `/users?id=123`
- **操作用子资源 POST** — `/orders/123/cancel` 而非 `/cancelOrder`
- **禁止动词** — 不要 `/getUsers`、`/createOrder`、`/deleteItem`

## 2. HTTP 方法与状态码

### 方法语义

| 方法 | 幂等 | 安全 | 用途 |
|------|------|------|------|
| GET | 是 | 是 | 查询资源 |
| POST | 否 | 否 | 创建资源或触发操作 |
| PUT | 是 | 否 | 全量替换 |
| PATCH | 否 | 否 | 部分更新 |
| DELETE | 是 | 否 | 删除资源 |

### 状态码速查

| 状态码 | 含义 | 使用场景 |
|--------|------|---------|
| 200 | OK | GET/PUT/PATCH/DELETE 成功 |
| 201 | Created | POST 创建成功（含 Location 头） |
| 204 | No Content | DELETE 成功无返回体 |
| 400 | Bad Request | 请求参数无效 |
| 401 | Unauthorized | 未认证（缺少或无效 token） |
| 403 | Forbidden | 已认证但权限不足 |
| 404 | Not Found | 资源不存在 |
| 409 | Conflict | 资源冲突（重复创建） |
| 422 | Unprocessable | 语义错误（业务校验失败） |
| 429 | Too Many Requests | 限流 |
| 500 | Internal Error | 未预期的服务端异常 |

## 3. 请求与响应格式

### 单个资源

```json
{
  "id": 123,
  "name": "张三",
  "email": "zhang@test.com",
  "createdAt": "2025-01-15T08:30:00Z"
}
```

### 分页列表

```json
{
  "items": [],
  "total": 100,
  "page": 1,
  "size": 20,
  "totalPages": 5,
  "hasNext": true
}
```

### 创建成功

```
HTTP 201 Created
Location: /api/users/123

{ "id": 123 }
```

### 错误响应（RFC 9457 Problem Details）

```json
{
  "type": "https://api.example.com/errors/validation",
  "title": "请求参数无效",
  "status": 400,
  "detail": "提交的数据未通过验证",
  "instance": "/api/users",
  "errors": {
    "email": ["邮箱格式无效"],
    "password": ["密码至少 8 个字符"]
  }
}
```

## 4. 分页、排序、过滤

### 分页参数

```
GET /api/users?page=1&size=20

page — 页码（从 1 开始，默认 1）
size — 每页大小（默认 20，最大 100）
```

### 排序参数

```
GET /api/users?sort=createdAt:desc
GET /api/users?sort=name:asc,createdAt:desc

格式：field:direction（asc 或 desc）
多字段用逗号分隔
```

### 过滤参数

```
GET /api/users?status=active&role=admin
GET /api/users?search=张三
GET /api/users?createdAfter=2025-01-01&createdBefore=2025-12-31
```

### 字段选择（可选）

```
GET /api/users?fields=id,name,email
```

## 5. 版本控制

### 推荐：URL 前缀

```
/api/v1/users
/api/v2/users
```

### 版本策略

- 新增字段**不算**破坏性变更，无需新版本
- 删除字段、修改类型、改变语义**是**破坏性变更
- 同时维护**最多 2 个版本**，旧版本标记废弃日期
- 破坏性变更时，旧版本保持**至少 6 个月**兼容

## 6. 认证与授权

### Token 传递

```
Authorization: Bearer eyJhbGciOiJIUzI1NiIs...
```

### 端点权限标注

```csharp
// 公开端点 — 显式标注
group.MapPost("/login", Login).AllowAnonymous();
group.MapPost("/register", Register).AllowAnonymous();

// 需认证（默认）
group.MapGet("/", GetUsers).RequireAuthorization();

// 需特定角色
group.MapDelete("/{id}", DeleteUser).RequireAuthorization("Admin");
```

## 7. 批量操作

```
POST   /api/users/batch          批量创建
PATCH  /api/users/batch          批量更新
POST   /api/users/batch-delete   批量删除（用 POST 而非 DELETE，因为部分代理会丢弃 DELETE body）
```

```json
// 批量请求体
{
  "ids": [1, 2, 3],
  "action": "delete"
}

// 批量响应
{
  "succeeded": [1, 2],
  "failed": [
    { "id": 3, "error": "资源不存在" }
  ]
}
```

## 8. 日期与时间

- **存储和传输** — 统一 UTC + ISO 8601 格式 `2025-01-15T08:30:00Z`
- **JSON 字段名** — 用 `At` 后缀：`createdAt`、`updatedAt`、`deletedAt`
- **前端展示** — 转换为用户本地时区
- **查询参数** — 日期用 `yyyy-MM-dd`，完整时间用 ISO 8601

## 9. HATEOAS（可选）

```json
{
  "id": 123,
  "name": "张三",
  "_links": {
    "self": { "href": "/api/users/123" },
    "orders": { "href": "/api/users/123/orders" },
    "update": { "href": "/api/users/123", "method": "PUT" }
  }
}
```

## 设计检查清单

- [ ] URL 使用复数名词，无动词
- [ ] HTTP 方法语义正确
- [ ] 状态码准确（不要所有错误都返回 500）
- [ ] 错误响应遵循 Problem Details 格式
- [ ] 分页 API 有 total 和 hasNext
- [ ] 日期统一 UTC + ISO 8601
- [ ] 敏感数据不出现在 URL 或日志中
- [ ] 公开端点显式标注 AllowAnonymous
- [ ] 响应不包含内部实现细节
