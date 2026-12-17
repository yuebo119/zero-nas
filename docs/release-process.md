# 发布流程

> 适用范围：Zero-NAS 的 GitHub Release 与 GHCR 容器镜像发布。
> 版本号单一事实源是仓库根目录的 [VERSION](../VERSION)，[frontend/package.json](../frontend/package.json) 的 `version` 必须与之保持一致；后端程序集版本由 [backend/Directory.Build.props](../backend/Directory.Build.props) 读取 `VERSION`。

## 1. 原则

| 原则 | 落地方式 |
|------|----------|
| 发布提交可追溯 | annotated tag 指向发布提交；镜像 label 带 `version` 与 `revision` |
| 门禁先于产物 | `release.yml` 复用 `ci.yml` 全量验证（后端测试 + 前端 verify/test/build） |
| 外发需审批 | `publish` job 绑定 `production` 环境，需仓库所有者审批后执行 |
| 产物可校验 | 镜像带 SemVer、次版本与 `latest` 标签，job summary 记录 digest |
| 历史不重写 | 已推送 tag 只增不改；撤回通过发布更高补丁版本，不删 tag、不 force push |

## 2. 版本号（SemVer 2.0）

当前处于 `0.x` 阶段：

| 变更类型 | 版本位 | 例子 |
|----------|--------|------|
| 不兼容的公开 API、配置或行为变更 | `0.MINOR.0` | 0.1.0 → 0.2.0 |
| 向后兼容的新功能 | `0.MINOR.0` | 0.1.0 → 0.2.0 |
| 向后兼容的缺陷修复 | `0.MINOR.PATCH` | 0.2.0 → 0.2.1 |
| 预发布 | 后缀 | `0.2.0-rc.1` |

从 `1.0.0` 起按标准 SemVer：不兼容变更升 major，新功能升 minor，修复升 patch。公开契约包括 HTTP API 路径/响应结构、环境变量与配置键、数据库结构与迁移行为、脚本/部署约定。

发布版本需同步的位置：

1. `VERSION`（仓库根目录）
2. `frontend/package.json` 的 `version`
3. `CHANGELOG.md`（「未发布」→ `## vX.Y.Z（YYYY-MM-DD）`，并新开空的「未发布」）
4. `docs/releases/vX.Y.Z.md`（GitHub Release 正文）
5. git tag `vX.Y.Z`

后端程序集版本自动从 `VERSION` 读取，无需手改。

## 3. 发布前检查

按顺序执行，任一项不满足即停止：

1. 工作树干净（`git status` 无未提交改动），位于 `main` 且与远端同步。
2. 上述版本位置已同步；`docs/releases/vX.Y.Z.md` 已按 [发布说明约定](./releases/README.md) 写好。
3. 本地全量验证通过：
   ```bash
   dotnet test backend/src/Nexus.slnx
   cd frontend && npm run verify && npm test && npm run build
   ```
4. 不兼容项、配置键变更、数据库迁移与默认口令/安全策略变化已写入发布说明。
5. 涉及发布工作流或 Docker 构建时，确认仓库/`production` 环境已配置 `SIXLABORS_LICENSE_KEY`（获取方式见 [部署运维文档](./07-部署运维文档.md)「ImageSharp 许可配置」）。

## 4. 发布步骤

### 4.1 提交版本与日志

修改 `VERSION`、`frontend/package.json`、`CHANGELOG.md`，新增 `docs/releases/vX.Y.Z.md`，然后提交：

```bash
git add VERSION frontend/package.json CHANGELOG.md docs/releases/vX.Y.Z.md
git commit -m "chore: 发布 vX.Y.Z"
```

发布提交必须是普通提交，不 amend、不 rebase。记下完整提交哈希。

### 4.2 打 tag

```bash
git tag -a vX.Y.Z -m "vX.Y.Z"
git rev-list -n1 vX.Y.Z   # 必须等于 4.1 的发布提交哈希
```

### 4.3 推送（逐项授权）

| 动作 | 命令 / 位置 | 授权 |
|------|-------------|------|
| 推送提交与 tag | `git push origin main --follow-tags` | 单独确认 |
| 补发已有 tag | GitHub Actions → Release → Run workflow，输入不带 `v` 的版本号 | 单独确认 |

### 4.4 GitHub Actions 自动发布

推送 `v*` tag 后 `.github/workflows/release.yml` 自动运行：

| 环节 | 说明 |
|------|------|
| 验证 | 复用 `.github/workflows/ci.yml`：后端 Debug 构建 + 单元/集成测试；前端 `npm run verify` + Jest + `next build` |
| 审批 | `publish` job 绑定 `production` 环境，等待仓库所有者（`yuebo119`）批准，未批准不执行 |
| 版本校验 | tag（或手动输入）== `VERSION` == `frontend/package.json`，符合 SemVer，且 `docs/releases/vX.Y.Z.md` 存在 |
| 镜像构建 | 构建并推送后端、前端镜像到 GHCR，`linux/amd64` |
| GitHub Release | 以 `docs/releases/vX.Y.Z.md` 为正文创建 Release；带 `-` 的版本标记为 prerelease |

镜像与标签：

| 镜像 | 稳定版标签 | 预发布标签 |
|------|------------|------------|
| `ghcr.io/yuebo119/zero-nas-backend` | `X.Y.Z`、`X.Y`、`latest` | `X.Y.Z`、`X.Y` |
| `ghcr.io/yuebo119/zero-nas-frontend` | `X.Y.Z`、`X.Y`、`latest` | `X.Y.Z`、`X.Y` |

镜像标签不带 `v` 前缀（例如 `0.1.0`、`0.1`、`latest`）。镜像构建需要 `SIXLABORS_LICENSE_KEY`（repository 或 `production` 环境 secret，值为 `sixlabors.lic` 完整内容）；未配置时 `publish` 会明确失败，PR CI 不受影响。

前置配置（仓库设置，一次性）：

1. Secrets：`SIXLABORS_LICENSE_KEY`
2. Environments → `production`：required reviewer `yuebo119`（已配置）
3. Rulesets → `main-protection`：仅所有者可直推/合并；其他人只能通过 PR，且需 CODEOWNERS 审查、1 个批准、CI 检查通过

### 4.5 发布后核对

1. GitHub Release 的 tag、标题、正文与 prerelease 标记正确。
2. GHCR 两个镜像的版本/次版本/`latest` 标签齐全，digest 与 Actions job summary 一致。
3. 使用新版本部署验证：`docker compose pull && docker compose up -d`（或按 [部署运维文档](./07-部署运维文档.md) 部署），检查 `/health/live`、登录与一次上传/下载。
4. 若发现遗漏，按第 5 节处理。

## 5. 撤回与修复

| 情形 | 动作 |
|------|------|
| 镜像或 Release 有缺陷 | 修复后发布更高补丁版本；不移动已推送 tag，不 force push |
| tag 打错（尚未推送） | 本地删除 tag 后重新打 |
| 缺少许可 secret 导致 publish 失败 | 配置 `SIXLABORS_LICENSE_KEY` 后在 Actions 手动运行 Release 工作流补发 |
| 需要回退部署 | 将部署镜像改回上一版本 tag，随后发布修复版本 |

## 6. 禁止事项

- 不在脏工作树或未通过 CI 的提交上打发布 tag。
- 不移动、删除已推送的 tag，不对 `main` 强推或硬重置。
- 不把 `sixlabors.lic`、`.env`、SQLite 数据库、日志或任何密钥提交进仓库。
- 不自行合并他人 PR、不自行推送 tag 或触发发布；外发动作需单独授权。
