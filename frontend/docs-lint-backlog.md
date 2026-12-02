# 前端 lint 与导出审计遗留清单

> 2026-10-17 全量升级后的 lint 整改记录，2026-12-02 起 lint 工具由 ESLint + typescript-eslint 迁移到 oxlint（TypeScript 7 兼容；React Compiler 规则按第二节继续关闭）。
> 当前状态：**0 错误 0 警告**（oxlint，130 条规则）。
> 复跑命令：`npm run lint`（oxlint src）、`npx knip --include exports`（未使用导出）。

## 一、已完成（0 错误的由来）

| 项 | 数量 | 处置 |
|---|---|---|
| react-hooks/rules-of-hooks 条件调用 | 1 | 真 bug：FileTreePreview 的 useTranslations 在 early return 之后，已提到组件顶部 |
| @typescript-eslint/no-require-imports | 4 | 2 处 jest.mock 工厂内（提升约束下 require 是唯一正确写法）加 disable 注释；2 处普通函数内改为顶层 import |
| unused-imports/no-unused-vars | 175 | 全部处理：59 个整行导入由 autofix 移除，116 个绑定按语义保持原则改名 `_` 前缀（`const spy = jest.spyOn(...)` 等初始化工具有副作用，删行会改变测试行为，`_` 前缀是配置豁免模式认可的约定） |
| React Compiler 规则错误 | 102 | 见下方遗留项，规则集已回退到经典基线 |

## 二、遗留项：React Compiler 规则（102 处，未采纳）

eslint-plugin-react-hooks 7.x 的 recommended 预设打包了 React Compiler 规则。本项目未启用 React Compiler（next.config 无 reactCompiler 配置），历史基线（next/core-web-vitals）为经典两条（rules-of-hooks + exhaustive-deps），故 eslint.config.mjs 只启用经典两条。Compiler 规则的存量发现登记如下，待项目采纳 React Compiler 时开启并整改：

| 规则 | 数量 | 含义 |
|---|---|---|
| react-hooks/set-state-in-effect | 60 | effect 中直接 setState（数据获取应迁到 React Query/事件处理器） |
| react-hooks/preserve-manual-memoization | 13 | 手动 memo 与编译器优化冲突 |
| react-hooks/immutability | 12 | 对 props/state 的直接修改 |
| react-hooks/refs | 11 | render 期间读写 ref |
| react-hooks/static-components | 6 | 组件定义位置不符合编译器要求 |
| react-hooks/void-use-memo | 1 | useEffect 返回值非清理函数 |
| react-hooks/purity | 1 | 渲染期间调用不纯函数 |

整改方向：项目已引入 TanStack Query，set-state-in-effect 的 60 处多数是把数据获取搬进 Query 的候选；immutability/refs 需要逐组件审查。

## 三、遗留项：48 个警告（设计内 warn 级）

| 规则 | 数量 | 说明 |
|---|---|---|
| react-hooks/exhaustive-deps | 28 | 依赖数组完整性，逐 case 判断（经典基线即为 warn） |
| @next/next/no-img-element | 19 | 建议改用 next/image（性能），涉及自定义尺寸/灯箱场景需逐处评估 |
| @typescript-eslint/no-explicit-any | 1 | 开发阶段有意放宽（配置注释已说明） |

## 四、遗留项：knip 未使用导出（约 180 个命名导出，保留）

`npx knip --include exports`（配置见 knip.json，测试文件已设为入口）报约 250 个未使用导出。已清理 18 个 `export default X` 冗余行（同文件命名导出才是被消费侧，全仓零 default 式 import）。其余保留的原因：

- ** barrel 再导出（约 54 个）**：knip 对 `@/components/*` 目录导入的解析有漏（曾误删导致 3 处编译错误后回退），barrel 是项目既有的导入约定，保留
- **组件命名导出（约 180 个）**：多数文件同时有命名导出与 default 导出，消费方用 default；命名侧是 React 社区常见双出口约定，保留以便后续按命名导入

如需继续清理，按 knip 输出逐文件确认消费方后处理；处理 barrel 前务必先跑 `npx tsc --noEmit` 基线。
