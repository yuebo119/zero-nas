# ============================================
# Nexus NAS 前端 Docker 多阶段构建
# 基于 Node.js 20 构建，使用 standalone 模式运行
# ============================================

# Stage 1: 依赖安装
FROM node:20-alpine AS deps
WORKDIR /app

# 复制依赖描述文件
COPY package.json package-lock.json ./

# 安装生产 + 开发依赖（构建需要 devDependencies）
RUN npm ci

# Stage 2: 构建阶段
FROM node:20-alpine AS builder
WORKDIR /app

# 复制依赖
COPY --from=deps /app/node_modules ./node_modules
COPY . .

# 构建参数：允许在构建时注入环境变量
ARG NEXT_PUBLIC_API_URL=http://localhost:5000/api/v1
ENV NEXT_PUBLIC_API_URL=${NEXT_PUBLIC_API_URL}

# 构建 Next.js（standalone 模式）
RUN npm run build

# Stage 3: 运行阶段
FROM node:20-alpine AS runner
WORKDIR /app

# 安全：使用非 root 用户运行
RUN addgroup --system --gid 1001 nexus \
    && adduser --system --uid 1001 nexus

# 复制 standalone 产物
COPY --from=builder /app/public ./public
COPY --from=builder --chown=nexus:nexus /app/.next/standalone ./
COPY --from=builder --chown=nexus:nexus /app/.next/static ./.next/static

# 切换到非 root 用户
USER nexus

# 环境变量
ENV NODE_ENV=production \
    PORT=3000 \
    HOSTNAME="0.0.0.0"

EXPOSE 3000

CMD ["node", "server.js"]
