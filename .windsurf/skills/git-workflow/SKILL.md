---
name: git-workflow
description: Git 版本控制与团队协作工作流。当用户处理 Git 分支策略、编写提交信息、解决合并冲突、创建 PR、配置 Git hooks 或讨论版本控制最佳实践时自动调用。
---

# Git 工作流与版本控制

> 分支模型：Trunk-Based（短命分支）
> 提交规范：Conventional Commits

## 1. 分支策略

```
master ──────────────────────────── 可发布状态
  ├── feat/user-auth ──── PR ──── 合并删除
  ├── feat/order-page ─── PR ──── 合并删除
  └── fix/login-bug ───── PR ──── 合并删除
```

### 分支命名

| 类型 | 格式 | 示例 |
|------|------|------|
| 功能 | `feat/简短描述` | `feat/user-auth` |
| 修复 | `fix/简短描述` | `fix/login-redirect` |
| 热修复 | `hotfix/简短描述` | `hotfix/payment-crash` |
| 重构 | `refactor/简短描述` | `refactor/api-layer` |

### 规则

- **master 永远可发布** — 所有变更通过 PR 合并
- **分支生命周期 ≤ 3 天** — 避免长期分支导致合并地狱
- **合并后删除分支** — 保持仓库整洁
- **hotfix 从 master 拉取** — 修复后同时合并回 master

## 2. 提交信息规范

### 格式

```
<type>: <中文描述>

[可选的正文]

[可选的脚注]
```

### Type 列表

| Type | 用途 | 示例 |
|------|------|------|
| `feat` | 新功能 | `feat: 实现用户注册功能` |
| `fix` | Bug 修复 | `fix: 修复登录后未跳转到仪表盘` |
| `refactor` | 重构（不改功能） | `refactor: 提取用户验证逻辑到独立服务` |
| `perf` | 性能优化 | `perf: 用户列表查询增加索引` |
| `style` | 代码风格 | `style: 统一缩进为 2 空格` |
| `test` | 测试 | `test: 补充订单服务单元测试` |
| `docs` | 文档 | `docs: 更新 API 接口说明` |
| `chore` | 构建/工具 | `chore: 升级 Next.js 到 15.2` |
| `ci` | CI/CD | `ci: 添加 E2E 测试到 GitHub Actions` |

### 示例

```
feat: 实现用户注册功能

- 前端：注册表单 + Zod 验证
- 后端：/api/users POST 端点 + BCrypt 密码哈希
- 测试：注册流程 E2E 测试

Closes #42
```

```
fix: 修复分页查询总数不正确的问题

根因：WHERE 条件未应用到 COUNT 查询
修复：将过滤条件同时应用到数据查询和计数查询

Regression test: GetUsers_有过滤条件_返回正确总数
```

### 规则

- **描述部分必须中文**（type 前缀保留英文）
- **一个提交做一件事** — 不要混合功能和重构
- **不提交半成品** — 每个提交都应该可编译可运行
- **Bug 修复标注根因** — 在正文中说明原因

## 3. PR 规范

### PR 标题

```
feat: 实现用户认证模块
fix: 修复订单金额计算错误
```

### PR 描述模板

```markdown
## 变更说明
简要描述本 PR 的改动内容和目的。

## 变更类型
- [ ] 新功能
- [ ] Bug 修复
- [ ] 重构
- [ ] 文档更新

## 测试
- [ ] 单元测试通过
- [ ] 集成测试通过
- [ ] E2E 测试通过（如涉及 UI）
- [ ] 手动测试验证

## 截图（如涉及 UI）
[附上前后对比截图]

## 关联
Closes #issue_number
```

### PR 规则

- **CI 必须绿灯** — 测试和 lint 全部通过才能合并
- **至少 1 人 Review** — 不允许自己合并自己的 PR
- **Squash Merge** — 保持 master 历史线性
- **PR 范围小** — 单个 PR ≤ 500 行变更（不含生成代码）

## 4. 常见操作

### 拉取最新代码并变基

```bash
git fetch origin
git rebase origin/master
# 解决冲突后
git rebase --continue
```

### 修改最近一次提交

```bash
git add .
git commit --amend --no-edit  # 不改消息
git commit --amend            # 修改消息
```

### 交互式变基（整理提交历史）

```bash
git rebase -i HEAD~3  # 整理最近 3 个提交
# pick → squash/fixup/reword
```

### 撤销操作

```bash
# 撤销暂存区（保留文件修改）
git reset HEAD <file>

# 撤销最近一次提交（保留修改）
git reset --soft HEAD~1

# 撤销最近一次提交（丢弃修改）— 危险操作
git reset --hard HEAD~1

# 创建一个新的提交来撤销指定提交（安全）
git revert <commit-hash>
```

### 暂存工作区

```bash
git stash                    # 暂存当前修改
git stash pop                # 恢复并删除暂存
git stash list               # 查看暂存列表
git stash apply stash@{0}    # 恢复但不删除
```

## 5. .gitignore 要点

```gitignore
# 编辑器
.idea/
.vscode/
*.swp

# 依赖
node_modules/
.next/
bin/
obj/

# 环境
.env
.env.local
.env.production

# 构建产出
dist/
publish/

# 系统文件
.DS_Store
Thumbs.db

# 敏感数据
*.key
*.pem
```

## 速查

| 场景 | 命令 |
|------|------|
| 新功能开发 | `git checkout -b feat/xxx` |
| 提交变更 | `git commit -m "feat: 描述"` |
| 同步主分支 | `git rebase origin/master` |
| 合并前压缩 | `git rebase -i HEAD~N` |
| 紧急回滚 | `git revert HEAD` |
| 查看改动 | `git diff --stat` |
| 查看日志 | `git log --oneline -10` |
