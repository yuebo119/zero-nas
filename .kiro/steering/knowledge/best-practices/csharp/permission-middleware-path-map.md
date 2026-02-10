---
title: "路径-权限映射中间件 - 基于字典的声明式权限验证"
category: "best-practices"
tags: ["权限", "中间件", "RBAC", "路径映射", "声明式"]
tech_stack: "csharp"
scope: "universal"
inclusion: "manual"
file_match: ""
confidence: 2
created: "2026-02-09-23-05-10"
updated: "2026-02-09-23-05-10"
---

## 实践名称
路径-权限映射中间件

## 适用场景
基于角色的功能权限系统，需要在中间件层统一验证 API 端点的访问权限，区分读/写操作。

## 实现方式
1. 两个静态字典：`PathPermissionMap`（读权限）和 `WritePermissionMap`（写权限）
2. 公开路径白名单（`PublicPaths`）和自身访问路径（`SelfAccessPaths`）
3. Admin 角色直接放行，其他角色查字典匹配最长路径前缀
4. 根据 HTTP 方法（POST/PUT/PATCH/DELETE）判断是否为写操作
5. 权限拒绝时记录审计日志并返回 403 + 统一错误响应

## 代码
```csharp
private static readonly Dictionary<string, FeaturePermission> PathPermissionMap = new()
{
    ["/api/v1/files"] = FeaturePermission.FileRead,
    ["/api/v1/docker"] = FeaturePermission.DockerView,
};
private static readonly Dictionary<string, FeaturePermission> WritePermissionMap = new()
{
    ["/api/v1/files"] = FeaturePermission.FileWrite,
    ["/api/v1/docker"] = FeaturePermission.DockerManage,
};
```

## 收益说明
声明式配置权限规则，新增端点只需添加字典条目，无需修改验证逻辑。

## 更新历史
- 2026-02-09-23-05-10: 从 Nexus NAS 项目导入（PermissionMiddleware.cs）
