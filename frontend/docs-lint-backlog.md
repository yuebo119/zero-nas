# 前端 lint 与导出审计遗留清单

> 2026-10-17 全量升级后的 lint 整改记录，2026-12-02 起 lint 工具由 ESLint + typescript-eslint 迁移到 oxlint（TypeScript 7 兼容；React Compiler 规则按第二节继续关闭）。规则名已按 oxlint 命名重列，迁移前的 ESLint 规则名在括号内标注便于追溯。
> 当前状态：**0 错误 0 警告**（oxlint，130 条规则）。
> 复跑命令：`npm run lint`（oxlint src）、`npx knip --include exports`（未使用导出）。

## 一、已完成（0 错误的由来）

| 项 | 数量 | 处置 |
|---|---|---|
| `react/rules-of-hooks`（原 react-hooks/rules-of-hooks）条件调用 | 1 | 真 bug：FileTreePreview 的 useTranslations 在 early return 之后，已提到组件顶部 |
| `typescript/no-require-imports`（原 @typescript-eslint/no-require-imports） | 4 | 2 处 jest.mock 工厂内（提升约束下 require 是唯一正确写法）加 disable 注释；2 处普通函数内改为顶层 import |
| `no-unused-vars`（原 unused-imports/no-unused-vars） | 175 | 全部处理：59 个整行导入由 autofix 移除，116 个绑定按语义保持原则改名 `_` 前缀（`const spy = jest.spyOn(...)` 等初始化工具有副作用，删行会改变测试行为，`_` 前缀是配置豁免模式认可的约定） |
| React Compiler 规则错误 | 102 | 见下方遗留项，规则集已回退到经典基线 |

2026-12-02 迁移 oxlint 时另清理 76 条存量警告：61 条未使用导入由 `oxlint --fix-suggestions` 自动修复，8 条手动修复（lucide `Infinity` 图标改名 `InfinityIcon`），5 条按文件豁免（4 处控制字符正则、1 处全角空格测试）。豁免配置见 `.oxlintrc.json` 的 `overrides`。

## 二、遗留项：React Compiler 规则（102 处，未采纳）

eslint-plugin-react-hooks 7.x 的 recommended 预设打包了 React Compiler 规则，oxlint 的 react 插件同样提供。本项目未启用 React Compiler（next.config 无 reactCompiler 配置），历史基线（next/core-web-vitals）为经典两条（rules-of-hooks + exhaustive-deps），故 `.oxlintrc.json` 只启用经典两条，Compiler 规则全部 off。存量发现登记如下（规则名迁移前为 react-hooks/*，现为 react/*），待项目采纳 React Compiler 时开启并整改：

| 规则 | 数量 | 含义 |
|---|---|---|
| `react/set-state-in-effect` | 60 | effect 中直接 setState（数据获取应迁到 React Query/事件处理器） |
| `react/preserve-manual-memoization` | 13 | 手动 memo 与编译器优化冲突 |
| `react/immutability` | 12 | 对 props/state 的直接修改 |
| `react/refs` | 11 | render 期间读写 ref |
| `react/static-components` | 6 | 组件定义位置不符合编译器要求 |
| `react/void-use-memo` | 1 | useEffect 返回值非清理函数 |
| `react/purity` | 1 | 渲染期间调用不纯函数 |

整改方向：项目已引入 TanStack Query，set-state-in-effect 的 60 处多数是把数据获取搬进 Query 的候选；immutability/refs 需要逐组件审查。

## 三、warn 级规则（当前 0 告警）

迁移前清单记录的 48 个警告（exhaustive-deps 28、no-img-element 19、no-explicit-any 1）已在后续整改与 oxlint 迁移中清零。当前 `.oxlintrc.json` 仍保留 warn 级配置，新增违规会在 `npm run lint` 中提示：

| 规则 | 级别 | 说明 |
|---|---|---|
| `react/exhaustive-deps`（原 react-hooks/exhaustive-deps） | warn | 依赖数组完整性，逐 case 判断（经典基线即为 warn） |
| `nextjs/no-img-element`（原 @next/next/no-img-element） | off（按文件豁免 14 个） | 建议改用 next/image；豁免文件为带 access token 的跨域图片与自定义尺寸场景 |
| `typescript/no-explicit-any`（原 @typescript-eslint/no-explicit-any） | warn | 开发阶段有意放宽（配置注释已说明） |
| `no-unused-vars` | warn | 带 `^_` 忽略模式，与迁移前 unused-imports 规则语义对齐 |

## 四、遗留项：knip 未使用导出（约 180 个命名导出，保留）

`npx knip --include exports`（配置见 knip.json，测试文件已设为入口）报约 250 个未使用导出。已清理 18 个 `export default X` 冗余行（同文件命名导出才是被消费侧，全仓零 default 式 import）。其余保留的原因：

- ** barrel 再导出（约 54 个）**：knip 对 `@/components/*` 目录导入的解析有漏（曾误删导致 3 处编译错误后回退），barrel 是项目既有的导入约定，保留
- **组件命名导出（约 180 个）**：多数文件同时有命名导出与 default 导出，消费方用 default；命名侧是 React 社区常见双出口约定，保留以便后续按命名导入

如需继续清理，按 knip 输出逐文件确认消费方后处理；处理 barrel 前务必先跑 `npx tsc --noEmit` 基线。
