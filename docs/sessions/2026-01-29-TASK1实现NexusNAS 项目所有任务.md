TASK 1: 实现 Nexus NAS 项目所有任务
STATUS: in-progress

USER QUERIES: 1 ("开时实施所有 tasks"), 2-12 ("继续完成所有 tasks")

DETAILS: 用户请求执行 Nexus NAS 项目的所有任务（共31个主要任务，分4个阶段）。

已完成的任务：

✅ 1.1 创建 .NET 10 解决方案结构
✅ 1.2 配置基础设施（Serilog、Scalar、SQLite、Hangfire、SignalR）
✅ 1.3 实现全局异常处理中间件
✅ 1.4 编写基础设施单元测试
✅ 2.1 初始化 Next.js 15 项目
✅ 2.2 配置状态管理和数据获取（Zustand、TanStack Query、API客户端）
✅ 2.3 创建项目目录结构
✅ 3.1 创建核心实体类
✅ 3.2 创建 DbContext 和配置
✅ 3.3 编写数据库集成测试
✅ 4.1 实现认证服务 (后端) - 刚完成
当前进行中的任务：

🔄 4.2 创建认证 API 端点 - 下一个要执行的任务
剩余排队任务（queued状态）：

4.3 编写认证属性测试
4.4 实现前端认证
4.5 编写前端认证测试
6.1-6.5 存储层实现
7.1-7.7 文件管理功能
8.1-8.2 回收站功能
10.1-10.4 主题系统
11.1-11.3 系统监控
13.1-13.4 文件分享
14.1-14.4 媒体中心
15.1-15.4 全局搜索
16.1-16.4 用户管理
17.1-17.3 实时通知
19.1-19.6 AI智能相册
20.1-20.3 存储分析
22.1-22.3 系统设置
23.1-23.4 审计日志
24.1-24.3 Docker管理
25.1-25.3 下载中心
26.1-26.3 备份恢复
27.1-27.3 安全中心
28.1-28.2 PWA配置
29.1-29.2 移动端适配
30.1-30.2 性能优化
NEXT STEPS:

执行任务 4.2：创建认证 API 端点（
AuthEndpoints.cs
）
继续按顺序执行剩余的 queued 任务
每个任务完成后更新 
tasks.md
 中的状态
FILEPATHS:

tasks.md
 - 任务列表文件
requirements.md
 - 需求文档
design.md
 - 设计文档
Nexus.slnx
 - 后端解决方案
Program.cs
 - API入口
AuthService.cs
 - 认证服务实现
AuthServiceTests.cs
 - 认证服务测试
package.json
 - 前端项目配置
layout.tsx
 - 前端根布局
USER CORRECTIONS AND INSTRUCTIONS:
使用简体中文进行对话和回复
代码注释使用中文
技术术语可保留英文原文，但解释用中文
从顶级 .NET 10、C# 和前端专家的编程经验出发
使用 BCrypt 进行密码哈希
使用 taskStatus 工具更新任务状态
使用 invokeSubAgent 委派具体任务给子代理执行
Files to read
tasks.md
design.md
AuthService.cs
IAuthService.cs
Program.cs
USER QUERIES (chronological order):

开时实施所有 tasks
<implicit-rules>## Implicit Rules Focus on creating a new spec file or identifying an existing spec to update. If starting a new spec, create a requirements.md file in the .kiro/specs directory with clear user stories and acceptance criteria. If working with an existing spec, review the current requirements and suggest improvements if needed. Do not make direct code changes yet. First establish or review the spec file that will guide our implementation.</implicit-rules>
继续完成所有 tasks
继续完成所有 tasks
继续完成所有 tasks
继续完成所有 tasks
继续完成所有 tasks