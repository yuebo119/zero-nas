---
name: docker-deploy
description: Docker 容器化与 CI/CD 部署最佳实践。当用户配置 Docker、编写 Dockerfile、设置 docker-compose、配置 GitHub Actions、处理生产部署、管理环境配置或讨论 DevOps 流程时自动调用。覆盖 .NET + Next.js 双栈容器化方案。
---

# Docker 容器化与 CI/CD 部署

> 技术栈：Docker + docker-compose + GitHub Actions
> 目标：一键构建 · 环境一致 · 零停机部署

## 1. 后端 Dockerfile（.NET 10）

```dockerfile
# 构建阶段
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# 先复制 csproj 以利用 Docker 层缓存
# ⚠️ 将 MyApp 替换为实际项目名（通配符在部分 BuildKit 版本中不可靠）
COPY server/MyApp.Api/MyApp.Api.csproj ./server/MyApp.Api/
RUN dotnet restore server/MyApp.Api/MyApp.Api.csproj

# 复制源码并发布
COPY server/ ./server/
RUN dotnet publish server/MyApp.Api/MyApp.Api.csproj -c Release -o /app/publish --no-restore

# 运行阶段（最小镜像）
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# 安全：非 root 用户运行
RUN adduser --disabled-password --gecos "" appuser
USER appuser

COPY --from=build /app/publish .

# 健康检查（aspnet 镜像不含 curl，用 wget 或直接由编排工具管理）
HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:8080/health || exit 1

EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "MyApp.Api.dll"]
```

## 2. 前端 Dockerfile（Next.js）

```dockerfile
# 依赖安装阶段
FROM node:22-alpine AS deps
WORKDIR /app
COPY web/package.json web/package-lock.json ./
RUN npm ci --ignore-scripts

# 构建阶段
FROM node:22-alpine AS build
WORKDIR /app
COPY --from=deps /app/node_modules ./node_modules
COPY web/ .

# 构建时环境变量
ARG NEXT_PUBLIC_API_URL
ENV NEXT_PUBLIC_API_URL=$NEXT_PUBLIC_API_URL

RUN npm run build

# 运行阶段（standalone 模式）
FROM node:22-alpine AS runtime
WORKDIR /app

# 安全：非 root 用户
RUN addgroup --system appgroup && adduser --system appuser --ingroup appgroup
USER appuser

# 只复制 standalone 产出
COPY --from=build /app/.next/standalone ./
COPY --from=build /app/.next/static ./.next/static
COPY --from=build /app/public ./public

HEALTHCHECK --interval=30s --timeout=3s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:3000/ || exit 1

EXPOSE 3000
ENV PORT=3000 HOSTNAME="0.0.0.0"
CMD ["node", "server.js"]
```

### Next.js standalone 配置

```typescript
// next.config.ts
const nextConfig = {
  output: "standalone", // 启用 standalone 模式，减小镜像体积
};
export default nextConfig;
```

## 3. docker-compose

```yaml
# docker-compose.yml
services:
  api:
    build:
      context: .
      dockerfile: server/Dockerfile
    ports:
      - "8080:8080"
    environment:
      - ASPNETCORE_ENVIRONMENT=Production
      - ConnectionStrings__Default=Host=db;Database=myapp;Username=app;Password=${DB_PASSWORD}
      - Jwt__Key=${JWT_KEY}
      - Jwt__Issuer=${JWT_ISSUER}
    depends_on:
      db:
        condition: service_healthy
    restart: unless-stopped

  web:
    build:
      context: .
      dockerfile: web/Dockerfile
      args:
        # ⚠️ NEXT_PUBLIC_ 变量会内嵌到客户端 JS，必须用浏览器可达的外部地址
        # Docker 内部地址 http://api:8080 仅服务端可达，浏览器无法解析
        NEXT_PUBLIC_API_URL: ${PUBLIC_API_URL:-http://localhost:8080}
    ports:
      - "3000:3000"
    depends_on:
      - api
    restart: unless-stopped

  db:
    image: postgres:17-alpine
    volumes:
      - pgdata:/var/lib/postgresql/data
    environment:
      POSTGRES_DB: myapp
      POSTGRES_USER: app
      POSTGRES_PASSWORD: ${DB_PASSWORD}
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U app -d myapp"]
      interval: 10s
      timeout: 5s
      retries: 5
    restart: unless-stopped

volumes:
  pgdata:
```

### 开发环境

```yaml
# docker-compose.override.yml（开发环境自动叠加）
services:
  api:
    environment:
      - ASPNETCORE_ENVIRONMENT=Development
    volumes:
      - ./server:/src/server # 热重载
    ports:
      - "5000:8080"

  db:
    ports:
      - "5432:5432" # 暴露数据库端口供本地工具连接
```

## 4. GitHub Actions CI/CD

```yaml
# .github/workflows/ci.yml
name: CI/CD

on:
  push:
    branches: [master]
  pull_request:
    branches: [master]

jobs:
  # 后端测试
  backend-test:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: "10.0.x"
      - run: dotnet restore server/MyApp.Api/MyApp.Api.csproj
      - run: dotnet build server/MyApp.Api/MyApp.Api.csproj --no-restore
      - run: dotnet test server/MyApp.Tests/MyApp.Tests.csproj --collect:"XPlat Code Coverage"

  # 前端测试
  frontend-test:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-node@v4
        with:
          node-version: 22
          cache: npm
          cache-dependency-path: web/package-lock.json
      - run: npm ci
        working-directory: web
      - run: npm run lint
        working-directory: web
      - run: npm run test -- --coverage
        working-directory: web

  # E2E 测试
  e2e-test:
    runs-on: ubuntu-latest
    needs: [backend-test, frontend-test]
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-node@v4
        with:
          node-version: 22
      - run: npx playwright install --with-deps
      - run: npm ci
        working-directory: web
      - run: npx playwright test
        working-directory: web

  # 构建并推送镜像
  deploy:
    runs-on: ubuntu-latest
    needs: [e2e-test]
    if: github.ref == 'refs/heads/master'
    steps:
      - uses: actions/checkout@v4
      - uses: docker/setup-buildx-action@v3
      - uses: docker/login-action@v3
        with:
          registry: ghcr.io
          username: ${{ github.actor }}
          password: ${{ secrets.GITHUB_TOKEN }}
      - uses: docker/build-push-action@v6
        with:
          context: .
          file: server/Dockerfile
          push: true
          tags: ghcr.io/${{ github.repository }}/api:latest
          cache-from: type=gha
          cache-to: type=gha,mode=max
```

## 5. 环境配置管理

```
.env.example          ← 入 Git（模板，无真实值）
.env.local            ← 本地开发（不入 Git）
.env.production       ← 生产环境（不入 Git，由 CI/CD 注入）
```

### .env.example

```bash
# 数据库
DB_PASSWORD=
DATABASE_URL=

# JWT
JWT_KEY=
JWT_ISSUER=
JWT_AUDIENCE=

# 前端
NEXT_PUBLIC_API_URL=
# docker-compose 中浏览器可达的 API 外部地址（见 docker-compose.yml 注释）
PUBLIC_API_URL=

# 日志
LOG_LEVEL=Information
```

## 6. 生产部署检查清单

- [ ] Dockerfile 使用多阶段构建，最终镜像最小化
- [ ] 非 root 用户运行容器
- [ ] 健康检查已配置
- [ ] 环境变量通过 CI/CD secrets 注入，不硬编码
- [ ] 数据库连接使用连接池
- [ ] 日志输出到 stdout（容器最佳实践）
- [ ] HTTPS 由反向代理（Nginx/Caddy）终止
- [ ] 数据卷持久化（数据库、上传文件）
- [ ] 资源限制已设置（CPU/Memory limits）
- [ ] 自动重启策略 `restart: unless-stopped`
