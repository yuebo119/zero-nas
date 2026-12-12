---
inclusion: manual
---

# Git 工作流规范

## 分支策略 (Git Flow)

```
main (生产分支)
  ↑
release/v1.0.0 (发布分支)
  ↑
develop (开发分支)
  ↑
feature/auth (功能分支)
bugfix/login-issue
hotfix/security-patch
```

## 分支命名

| 分支类型 | 命名格式 | 示例 |
|----------|----------|------|
| 功能分支 | `feature/{功能描述}` | `feature/user-auth` |
| 修复分支 | `bugfix/{问题描述}` | `bugfix/file-upload-timeout` |
| 热修复 | `hotfix/{问题描述}` | `hotfix/security-patch` |
| 发布分支 | `release/{版本号}` | `release/v1.0.0` |

## 工作流步骤

```bash
# 1. 从 develop 创建功能分支
git checkout develop
git pull origin develop
git checkout -b feature/my-feature

# 2. 开发并提交
git add .
git commit -m "feat: add user authentication"

# 3. 推送到远程
git push origin feature/my-feature

# 4. 创建 Pull Request (合并到 develop)

# 5. 代码审查通过后合并 (Squash Merge)

# 6. 删除功能分支
git branch -d feature/my-feature
```

## Commit Message 规范

格式：`<type>(<scope>): <subject>`

### Type

| 类型 | 说明 |
|------|------|
| `feat` | 新功能 |
| `fix` | 修复 bug |
| `docs` | 文档更新 |
| `style` | 代码格式调整 |
| `refactor` | 重构 |
| `perf` | 性能优化 |
| `test` | 测试相关 |
| `chore` | 构建/工具相关 |

### Scope

- `auth` - 认证模块
- `files` - 文件管理
- `media` - 媒体中心
- `users` - 用户管理
- `api` - API 相关
- `ui` - 界面相关

### 示例

```bash
feat(files): add batch download support
fix(auth): resolve token refresh issue
docs(readme): update installation guide
refactor(api): optimize file upload endpoint
```

## 代码审查清单

### 功能性
- [ ] 代码实现了预期功能
- [ ] 处理了边界情况和错误情况

### 可读性
- [ ] 代码易于理解
- [ ] 命名清晰、有意义
- [ ] 适当的注释

### 性能
- [ ] 没有明显的性能问题
- [ ] 数据库查询优化
- [ ] 避免 N+1 查询

### 安全性
- [ ] 输入验证
- [ ] SQL 注入防护
- [ ] XSS 防护

### 测试
- [ ] 有相应的单元测试
- [ ] 所有测试通过

详细规范参考：`docs/10-开发规范.md`
