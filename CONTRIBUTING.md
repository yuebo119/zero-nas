# 贡献指南

感谢你愿意为 Zero-NAS 做贡献！本文说明提 Issue、开发环境、提交与 PR 流程。

## 报告问题与建议

- **缺陷**：使用仓库的「缺陷报告」Issue 模板，附复现步骤、期望行为、版本与部署方式；请先搜索是否已有同类 Issue。
- **功能建议**：使用「功能建议」模板，说明使用场景与问题，而不只是实现方案。
- **安全漏洞**：不要公开开 Issue，请按 [SECURITY.md](./SECURITY.md) 通过 GitHub 私密漏洞报告提交。

## 本地开发

环境要求：

- .NET 11 SDK
- Node.js 20+（CI 使用 Node.js 22）
- 可选：Docker（仅 Docker 管理功能/容器部署需要）

```bash
# 后端依赖与编译（Debug 不需要 ImageSharp 许可）
dotnet restore backend/src/Nexus.slnx
dotnet build backend/src/Nexus.slnx

# 前端依赖
cd frontend && npm ci
```

> ImageSharp 4.x 只有 Release 构建和 Docker 镜像构建需要 `sixlabors.lic`，本地开发与 PR CI 使用 Debug 配置。需要 Release 构建时按 [部署运维文档](./docs/07-部署运维文档.md) 申请免费开源许可，且**不要提交许可文件**。

## 开发与验证

```bash
# 后端全量测试
dotnet test backend/src/Nexus.slnx

# 前端静态检查（i18n 键 + TypeScript + oxlint）
cd frontend && npm run verify

# 前端单元测试
cd frontend && npm test

# 前端生产构建
cd frontend && npm run build
```

- 修复缺陷必须带回归测试（修复前失败、修复后通过）。
- 新增行为改动相关测试；不要通过删除测试、弱化断言或压制警告取得通过。
- 代码风格、命名与审查要点见 [开发规范](./docs/10-开发规范.md)。

## 分支与提交

- 从 `main` Fork 并创建分支：`feat/xxx` 或 `fix/xxx`。
- 提交信息使用 Conventional Commits：`<type>(<scope>): <subject>`，`type` 取 `feat|fix|docs|style|refactor|perf|test|chore|ci`。
- 一次提交只做一件事，不夹带无关清理。
- 不要提交 `.env`、`sixlabors.lic`、`.db` 数据库、日志或任何密钥/令牌。

## Pull Request

1. 推送分支后，向 `main` 创建 Pull Request，并填写模板中的变更说明与验证命令。
2. 等待 CI（`ci.yml`：后端构建与测试、前端构建与测试）全部通过。
3. 等待维护者审查。`main` 分支受保护：**只有仓库所有者可以直接推送与合并**，其他贡献者必须通过 PR（需 CODEOWNERS 审查与至少 1 个批准）。
4. 涉及不兼容变更、配置键、数据库迁移或升级步骤时，在 PR 中明确说明并同步更新文档。

## 发布

版本号规则、发布前检查与自动化发布流程见 [发布流程](./docs/release-process.md)。发布 tag 与发布操作仅由维护者执行。
