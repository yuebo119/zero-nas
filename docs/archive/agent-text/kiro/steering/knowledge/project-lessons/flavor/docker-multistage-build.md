---
inclusion: manual
title: "Docker 多阶段构建优化 - 分离 restore/build/runtime 最大化层缓存"
category: "project-lessons"
tags: ["Docker", "multi-stage-build", "层缓存", "容器化", "Dockerfile", "standalone"]
tech_stack: "general"
scope: "project"
steering_mode: "manual"
file_match: ""
confidence: 2
created: "2026-02-09"
updated: "2026-02-09"
---

## 项目背景

Flavor CMS 需要容器化部署，后端 .NET 10 + 前端 Next.js 16 分别构建 Docker 镜像，通过 Docker Compose 编排。

## 教训描述

Docker 构建优化的核心是最大化利用层缓存。关键策略：
1. 将依赖还原（restore/npm ci）与源代码构建分离为独立阶段
2. 先复制依赖声明文件（.csproj/package.json），再复制源代码
3. 依赖不变时 restore 阶段命中缓存，跳过耗时的包下载
4. Next.js 使用 `output: 'standalone'` 生成独立 server.js，运行时不依赖 node_modules
5. .NET 运行时镜像使用 `aspnet:10.0`（非 SDK），体积更小
6. 使用非 root 用户运行（`USER $APP_UID`），提升安全性

## 改进建议

```dockerfile
# 后端三阶段：restore → build → runtime
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS restore
COPY Flavor.slnx ./
COPY src/Flavor.Api/Flavor.Api.csproj src/Flavor.Api/
RUN dotnet restore Flavor.slnx

FROM restore AS build
COPY src/ src/
RUN dotnet publish -c Release --no-restore -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
COPY --from=build /app/publish .
USER $APP_UID
```

## 适用场景

所有需要容器化部署的 .NET / Node.js 项目。依赖变更频率远低于源代码变更频率的项目收益最大。

## 更新历史
- 2026-02-09: 从 Flavor CMS 项目导入
