# 🚀 Nexus NAS - 现代化个人云存储系统

<p align="center">
  <img src="https://img.shields.io/badge/.NET-10-512BD4?style=flat-square&logo=dotnet" />
  <img src="https://img.shields.io/badge/Next.js-15-000000?style=flat-square&logo=next.js" />
  <img src="https://img.shields.io/badge/React-19-61DAFB?style=flat-square&logo=react" />
  <img src="https://img.shields.io/badge/SQLite-3-003B57?style=flat-square&logo=sqlite" />
  <img src="https://img.shields.io/badge/TypeScript-5-3178C6?style=flat-square&logo=typescript" />
  <img src="https://img.shields.io/badge/Tailwind-3-06B6D4?style=flat-square&logo=tailwindcss" />
</p>

<p align="center">
  <b>美观 · 智能 · 安全 · 跨平台</b>
</p>

<p align="center">
  <a href="#-核心亮点">核心亮点</a> •
  <a href="#-技术栈">技术栈</a> •
  <a href="#-快速开始">快速开始</a> •
  <a href="#-文档">文档</a> •
  <a href="#-原型预览">原型预览</a> •
  <a href="#-开发计划">开发计划</a>
</p>

---

## ✨ 核心亮点

### 🔄 基于操作系统的文件操作（差异化亮点）
不同于传统NAS的虚拟文件系统，Nexus 直接使用操作系统原生 API 管理文件：

- ✅ **物理文件优先** - 真实文件存储于磁盘，数据库仅保存元数据
- ✅ **系统原生操作** - Copy/Move/Delete 使用 Windows/Linux 原生 API，性能极致
- ✅ **系统回收站集成** - 删除的文件进入系统回收站，可跨工具恢复
- ✅ **实时文件监听** - 监听文件系统变化，自动同步数据库状态
- ✅ **符号链接支持** - 完整支持软链接/硬链接，节省存储空间
- ✅ **跨平台兼容** - Windows、Linux、macOS 统一操作体验

> 💡 **为什么选择 OS 原生操作？** 你的文件就是真实的文件，不再被锁定在封闭的系统中！

---

### 🎨 三种主题一键切换（用户体验亮点）
业界首创贴边隐藏式主题切换器，毫秒级切换不同视觉风格：

| 主题 | 风格 | 适用场景 |
|------|------|----------|
| **SpaceOS** | 流体渐变 + 高级玻璃拟态 + 发光效果 | 桌面环境，科技感 |
| **Apple** | macOS 风格 + 精致圆角 + 呼吸灯 | 苹果生态用户 |
| **Minimal** | 纯白极简 + 无动画 + 清爽干净 | 专注工作，低干扰 |

- 🎯 右下角贴边细条设计，鼠标移入展开切换
- ⚡ 主题切换无刷新，CSS Variables 毫秒级响应
- 💾 自动记忆用户偏好，下次访问自动应用

---

### 🤖 AI 智能相册（技术亮点）
本地 AI 模型，保护隐私的同时提供智能化体验：

- **人脸识别分类** - 自动识别照片中的人物，按人脸聚类
- **图像语义搜索** - 输入 "海边的日落"，找到对应图片
- **智能标签生成** - AI 自动分析图片内容，生成标签
- **场景自动分类** - 人物、风景、文档、美食自动归类
- **本地模型推理** - ONNX Runtime 本地运行，无需上传云端

> 🔒 **隐私优先** - 所有 AI 处理都在本地完成，你的照片永远不会离开你的设备！

---

### 📱 PWA 离线可用（产品亮点）
像原生应用一样的使用体验：

- **桌面安装** - 支持安装为 Windows/macOS/Linux 桌面应用
- **离线访问** - 已缓存的文件离线可浏览，网络恢复后自动同步
- **后台同步** - 上传任务后台执行，关闭页面不中断
- **推送通知** - 文件分享、任务完成实时推送
- **系统集成** - 支持文件右键 "发送到 Nexus" 快捷操作

---

## 🚀 更多功能

### 🔍 现代化交互
- **全局搜索** - `Cmd+K` 呼出，支持文件/设置/应用搜索
- **拖拽操作** - 全页面拖放上传，进度可视化
- **实时通知** - SignalR 推送文件变更通知
- **响应式设计** - 从手机到 4K 屏幕完美适配

### 🔒 企业级安全
- **多层级权限** - 读/写/删除/分享细粒度控制
- **审计日志** - 完整的操作追踪
- **端到端加密** - 敏感文件客户端加密

### 🐳 丰富应用生态
- **Docker 管理** - 可视化容器管理
- **下载中心** - BT/磁力/HTTP 下载
- **媒体中心** - 照片墙、视频库、音乐播放
- **备份恢复** - 增量备份、版本历史

---

## 🛠️ 技术栈

### 后端
| 技术 | 版本 | 用途 |
|------|------|------|
| .NET | 10 | 运行时 |
| ASP.NET Core Minimal API | 10 | API框架 |
| Entity Framework Core | 10 | ORM |
| Dapper | 2.x | 高性能查询 |
| SignalR | 10 | 实时通信 |
| Hangfire | 1.8+ | 后台任务 |
| SQLite | 3.x | 数据库 |
| Scalar | latest | API文档 |
| Serilog | 4.x | 日志记录 |

### 前端
| 技术 | 版本 | 用途 |
|------|------|------|
| Next.js | 15 | React框架 |
| React | 19 | UI库 |
| TypeScript | 5.x | 类型安全 |
| shadcn/ui | latest | 组件库 |
| Tailwind CSS | 3.x | 样式 |
| Zustand | 4.x | 状态管理 |
| TanStack Query | 5.x | 数据获取 |
| Framer Motion | 11.x | 动画 |
| Recharts | 2.x | 图表 |

### AI/ML
| 技术 | 用途 |
|------|------|
| ONNX Runtime | 模型推理 |
| FaceNet/YOLO | 人脸识别 |
| CLIP | 图像语义搜索 |

---

## 🚀 快速开始

### 环境要求
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js 20+](https://nodejs.org/)
- [Docker](https://www.docker.com/) (可选)

### 1. 克隆项目
```bash
git clone https://github.com/yourusername/nexus-nas.git
cd nexus-nas
```

### 2. 一键启动（推荐）

**Windows 用户：**
```bash
# 双击运行或在命令行执行
start.bat
```

**PowerShell 用户：**
```powershell
.\start.ps1
```

**开发模式（支持热重载）：**
```bash
dev.bat
```

脚本会自动：
- ✅ 检查 .NET SDK 和 Node.js 环境
- ✅ 安装前端依赖（首次运行）
- ✅ 构建后端项目
- ✅ 启动后端 API (http://localhost:5000)
- ✅ 启动前端应用 (http://localhost:3000)
- ✅ 自动打开浏览器

### 3. 手动启动

**启动后端：**
```bash
cd backend/src/Nexus.API
dotnet restore
dotnet run
```
后端服务将在 `http://localhost:5000` 启动

**启动前端：**
```bash
cd frontend
npm install
npm run dev
```
前端开发服务器将在 `http://localhost:3000` 启动

### 4. 停止服务
```bash
# Windows
stop.bat

# 或手动关闭启动的终端窗口
```

### 5. Docker 一键启动
```bash
docker-compose up -d
```

### 服务地址

| 服务 | 地址 | 说明 |
|------|------|------|
| 前端应用 | http://localhost:3000 | Next.js 应用 |
| 后端 API | http://localhost:5000 | .NET API |
| API 文档 | http://localhost:5000/scalar | Scalar 交互式文档 |

---

## 📚 文档

项目文档位于 `docs/` 目录：

| 文档 | 描述 |
|------|------|
| [01-需求文档.md](./docs/01-需求文档.md) | 完整的功能需求和非功能需求 |
| [02-设计方案文档.md](./docs/02-设计方案文档.md) | 系统架构、数据库、OS文件操作设计 |
| [03-任务分解文档.md](./docs/03-任务分解文档.md) | 详细的任务分解和排期 |
| [04-测试策略文档.md](./docs/04-测试策略文档.md) | 单元测试、集成测试、E2E、性能测试策略 |
| [05-项目完善建议清单.md](./docs/05-项目完善建议清单.md) | 项目审视与完善建议 |

---

## 🎨 原型预览

项目包含三个主题风格的高保真可交互原型：

### 完善版原型（推荐）

| 主题 | 文件路径 | 特点 |
|------|----------|------|
| **🌌 SpaceOS** | `prototypes/1-SpaceOS设计语言-完善版.html` | 流体渐变背景、高级玻璃拟态、发光效果、丰富动画 |
| **🍎 Apple** | `prototypes/2-Apple级质感-完善版.html` | macOS风格、精致圆角、呼吸灯、极简交互 |
| **⬜ Minimal** | `prototypes/3-极简风格-完善版.html` | 纯白极简、黑白灰配色、无动画、清爽干净 |

### 设计原则对比

| 特性 | SpaceOS | Apple | Minimal |
|------|---------|-------|---------|
| **背景** | 深色流体渐变 | 深灰渐变 | 纯白 |
| **卡片** | 玻璃拟态 + 发光 | 玻璃拟态 + 阴影 | 白底 + 细边框 |
| **圆角** | 20px | 16px | 12px |
| **动画** | 丰富 (扫光/呼吸/生长) | 中等 (呼吸灯/弹性) | 无 |
| **色彩** | 蓝紫渐变 | 蓝色为主 | 纯黑白灰 |

**交互说明**：每个原型右下角有彩色细条，鼠标移入可展开主题切换器，点击切换不同主题。

---

## 📅 开发计划

```
Phase 1: 基础架构 (Week 1-2)
├── 后端: .NET 10 + Minimal API + EF Core
├── 前端: Next.js 15 + shadcn/ui 初始化
├── 数据库: SQLite 迁移脚本
└── 主题系统: 三种主题切换实现

Phase 2: 核心功能 (Week 3-6)
├── 用户认证: JWT + 登录/注册
├── 文件管理: 上传/下载/删除/预览
├── 仪表盘: 系统监控 + 存储分析
└── PWA: Service Worker + Manifest

Phase 3: 高级功能 (Week 7-9)
├── 媒体中心: 照片墙、视频库
├── 全局搜索: Cmd+K 呼出
├── 用户权限: 多用户 + 权限控制
└── 系统设置: 主题/网络/安全

Phase 4: 智能化 (Week 10-12)
├── AI相册: 人脸识别自动分类
├── 存储分析: 热力图、清理建议
├── Docker管理: 可视化容器管理
└── 下载中心: BT/磁力/HTTP

Phase 5: 完善优化 (Week 13-14)
├── 安全中心: 防火墙、病毒扫描
├── 审计日志: 操作追踪
├── 备份恢复: 增量备份、版本历史
└── 性能优化: 缓存、索引、代码分割
```

---

## 🏗️ 项目结构

```
nexus-nas/
├── backend/                    # .NET 10 API
│   ├── src/
│   │   ├── Nexus.API/          # API入口
│   │   ├── Nexus.Core/         # 核心业务
│   │   ├── Nexus.Infrastructure/ # 基础设施
│   │   ├── Nexus.AI/           # AI功能模块
│   │   └── Nexus.Shared/       # 共享库
│   └── tests/
│
├── frontend/                   # Next.js 15
│   ├── src/
│   │   ├── app/                # App Router
│   │   ├── components/         # 组件
│   │   ├── hooks/              # 自定义Hooks
│   │   ├── stores/             # 状态管理
│   │   └── types/              # 类型定义
│   └── public/
│
├── docs/                       # 项目文档
│   ├── 01-需求文档.md
│   ├── 02-设计方案文档.md
│   ├── 03-任务分解文档.md
│   ├── 04-测试策略文档.md
│   └── 05-项目完善建议清单.md
│
├── prototypes/                 # 原型设计
│   ├── 1-SpaceOS设计语言-完善版.html    # 推荐预览
│   ├── 2-Apple级质感-完善版.html        # 推荐预览
│   ├── 3-极简风格-完善版.html           # 推荐预览
│   ├── 1-SpaceOS设计语言.html           # 原始版本
│   ├── 2-Apple级质感.html               # 原始版本
│   └── 3-极简风格.html                  # 原始版本
│
├── ai-models/                  # AI模型文件
└── docker-compose.yml
```

---

## 🌟 四大核心亮点

### 1️⃣ 基于操作系统的文件操作（差异化亮点）

**为什么这是革命性的？**

传统NAS使用虚拟文件系统，你的文件被锁定在封闭的数据库中。Nexus 打破这一限制：

```
┌─────────────────────────────────────────────────────────────────────┐
│                      传统 NAS vs Nexus NAS                          │
├─────────────────────────────────────────────────────────────────────┤
│  传统 NAS                                                            │
│  ├── 文件存储在数据库Blob中 ❌                                        │
│  ├── 必须通过Web界面访问 ❌                                          │
│  ├── 删除后无法恢复 ❌                                               │
│  └── 迁移数据困难 ❌                                                 │
│                                                                     │
│  Nexus NAS ✅                                                        │
│  ├── 文件就是真实的磁盘文件                                          │
│  ├── 可以用Finder/资源管理器直接访问                                  │
│  ├── 删除后进系统回收站，随时恢复                                     │
│  └── 随时可以把文件夹拷走，零成本迁移                                 │
└─────────────────────────────────────────────────────────────────────┘
```

**技术实现：**
- 虚拟路径 ↔ 物理路径智能转换
- Windows SHFileOperation / Linux trash-cli 原生API
- FileSystemWatcher 实时监听同步
- 跨平台路径规范化处理

---

### 2️⃣ 三种主题一键切换（用户体验亮点）

**贴边隐藏式主题切换器 - 业界首创交互设计**

```
默认状态:                鼠标移入:
┌────────────────────┐   ┌───────────────────────────┐
│                    │   │                           │
│                    │   │                           │
│                    │   │     ┌─────────────────┐   │
│               │    │   │     │ [SpaceOS]       │   │
│               │    │ → │     │ [Apple] [Minimal]│  │
│               │    │   │     └─────────────────┘   │
│               │    │   │                           │
└───────────────┴────┘   └───────────────────────────┘
   4px渐变细条                  完整切换按钮
```

**三种风格，一种品质：**

| 主题 | 背景 | 卡片 | 动效 | 适合 |
|------|------|------|------|------|
| **SpaceOS** | 流体渐变 `#1a1a1f` | 玻璃拟态 `blur(40px)` | 扫光/呼吸灯 | 桌面/科技感 |
| **Apple** | 深灰渐变 `#1c1c1e` | macOS 风格 | 弹性动画 | 苹果用户 |
| **Minimal** | 纯白 `#fafafa` | 细边框 | 无动画 | 专注/办公 |

---

### 3️⃣ AI 智能相册（技术亮点）

**本地 AI，隐私零担忧**

```
上传照片 → 本地AI处理 → 自动分类/打标签/识别人脸
     ↑                              ↓
     └──────── 不上传云端 ──────────┘
```

**AI 能力矩阵：**

| 功能 | 技术 | 效果 |
|------|------|------|
| 人脸识别 | FaceNet / YOLO | 准确率 > 95% |
| 图像搜索 | CLIP 语义模型 | 自然语言搜图 |
| 场景分类 | ONNX Runtime | 人物/风景/文档/美食 |
| 标签生成 | 轻量级CNN | 自动提取关键词 |

**使用场景：**
- 搜索 "海边的日落" → 自动找到对应照片
- 查看 "小明" 的所有照片 → 人脸识别聚类
- 浏览 "风景" 相册 → AI 自动分类

---

### 4️⃣ PWA 离线可用（产品亮点）

**像原生应用一样的体验**

**桌面安装：**
```bash
Chrome/Edge → 地址栏右侧 "安装" 按钮 → 桌面生成 Nexus 图标
```

**离线能力：**
```
在线状态:              离线状态:
┌─────────────┐        ┌─────────────┐
│ 🟢 已连接    │   →    │ 🟡 离线模式  │
│             │        │             │
│ 浏览文件 ✓  │        │ 浏览缓存 ✓  │
│ 上传下载 ✓  │        │ 查看已下载 ✓ │
│ 实时同步 ✓  │        │ 自动待上传 ⏳ │
└─────────────┘        └─────────────┘
```

**系统集成：**
- Windows: 右键文件 → "发送到 Nexus"
- macOS: Finder 共享扩展
- 通知中心: 上传完成/分享请求实时推送

---

## 🧪 测试

项目采用多层级测试策略：

- **单元测试**: xUnit (后端) + Vitest (前端) - 目标覆盖率 85%
- **集成测试**: WebApplicationFactory + MSW - 目标覆盖率 70%
- **E2E测试**: Playwright - 核心流程 100% 覆盖
- **性能测试**: k6 + Lighthouse CI
- **安全测试**: Trivy + 渗透测试

运行测试：
```bash
# 后端测试
cd backend
dotnet test

# 前端测试
cd frontend
npm test

# E2E测试
npm run test:e2e
```

---

## 🤝 贡献指南

1. Fork 项目
2. 创建功能分支 (`git checkout -b feature/AmazingFeature`)
3. 提交更改 (`git commit -m 'Add some AmazingFeature'`)
4. 推送到分支 (`git push origin feature/AmazingFeature`)
5. 创建 Pull Request

请阅读 [开发规范](./docs/10-开发规范.md) 了解代码规范。

---

## 📄 许可证

本项目采用 [MIT](LICENSE) 许可证

---

## 🙏 致谢

- [shadcn/ui](https://ui.shadcn.com/) - 精美的组件库
- [Next.js](https://nextjs.org/) - 强大的React框架
- [.NET](https://dotnet.microsoft.com/) - 高性能后端平台

---

<p align="center">
  Made with ❤️ for personal cloud storage
</p>
