# ============================================
# Zero-NAS 后端 Docker 多阶段构建
# 基于 .NET 11 SDK 构建，运行时使用 ASP.NET 精简镜像
# 注：.NET 11 已 GA，使用 11.0 稳定标签
# ============================================

# Stage 1: 构建阶段
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# 先复制 csproj 文件，利用 Docker 缓存层加速依赖恢复
COPY src/Nexus.API/Nexus.API.csproj src/Nexus.API/
COPY src/Nexus.Core/Nexus.Core.csproj src/Nexus.Core/
COPY src/Nexus.Infrastructure/Nexus.Infrastructure.csproj src/Nexus.Infrastructure/
COPY src/Nexus.Shared/Nexus.Shared.csproj src/Nexus.Shared/

RUN dotnet restore src/Nexus.API/Nexus.API.csproj

# 复制源代码并发布
COPY src/ src/
RUN dotnet publish src/Nexus.API/Nexus.API.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

# Stage 2: 运行阶段
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app

# 安全：使用非 root 用户运行
RUN groupadd -r nexus && useradd -r -g nexus -m nexus

# 创建数据和日志目录
RUN mkdir -p /app/data /app/logs /app/storage /app/backups \
    && chown -R nexus:nexus /app

# 复制发布产物
COPY --from=build --chown=nexus:nexus /app/publish .

# 切换到非 root 用户
USER nexus

# 环境变量
# NEXUS_STORAGE_PATH / NEXUS_DATA_PATH 是代码真正读取的路径来源
# （PathHelper.StorageRoot 与媒体/快照/WebDAV 根），必须指向挂载卷；
# 否则文件落在容器可写层，容器重建即丢失。
ENV ASPNETCORE_URLS=http://+:5000 \
    ASPNETCORE_ENVIRONMENT=Production \
    ConnectionStrings__DefaultConnection="Data Source=/app/data/nexus.db" \
    NEXUS_STORAGE_PATH=/app/storage \
    NEXUS_DATA_PATH=/app/data \
    Logging__LogPath=/app/logs

# 健康检查
HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
    CMD curl -sf http://localhost:5000/health/live || exit 1

EXPOSE 5000

ENTRYPOINT ["dotnet", "Nexus.API.dll"]
