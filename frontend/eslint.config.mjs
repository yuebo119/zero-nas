/**
 * ESLint 配置（flat config，eslint 10 + Next 16）
 * 2026-10-17 重写：原 FlatCompat 桥接 eslintrc 格式的写法在 eslint 10 下触发
 * @eslint/eslintrc 的循环引用校验失败（"property 'react' closes the circle"），
 * 且 `next lint` 已在 Next 16 移除。改为原生 flat config。
 *
 * react-hooks 规则集说明：eslint-plugin-react-hooks 7.x 的 recommended 预设
 * 打包了 React Compiler 规则（set-state-in-effect/immutability/refs 等）。
 * 本项目未启用 React Compiler，历史基线（next/core-web-vitals）为经典两条
 * （rules-of-hooks + exhaustive-deps），故此处只启用经典两条；
 * Compiler 规则的存量发现（102 处）登记在 docs/lint-backlog.md，
 * 待项目采纳 React Compiler 时再开启并整改。
 */
import nextPlugin from "@next/eslint-plugin-next";
import reactHooks from "eslint-plugin-react-hooks";
import unusedImports from "eslint-plugin-unused-imports";
import tseslint from "typescript-eslint";

export default tseslint.config(
  {
    ignores: [
      ".next/**",
      "node_modules/**",
      "out/**",
      "build/**",
      "coverage/**",
      "next-env.d.ts",
      "*.config.js",
      "*.config.mjs",
    ],
  },
  // Next 专属规则（core-web-vitals 档）
  nextPlugin.configs["core-web-vitals"],
  // React Hooks 经典规则（与升级前 next/core-web-vitals 覆盖一致）
  {
    plugins: { "react-hooks": reactHooks },
    rules: {
      "react-hooks/rules-of-hooks": "error",
      "react-hooks/exhaustive-deps": "warn",
    },
  },
  // TypeScript 规则（recommended 档，替代原 next/typescript）
  ...tseslint.configs.recommended,
  {
    plugins: {
      "unused-imports": unusedImports,
    },
    rules: {
      // 允许使用 any 类型（开发阶段）
      "@typescript-eslint/no-explicit-any": "warn",
      // 关闭 tseslint recommended 自带版，改用 unused-imports 版（autofix 可靠）
      "@typescript-eslint/no-unused-vars": "off",
      "unused-imports/no-unused-vars": [
        "warn",
        { argsIgnorePattern: "^_", varsIgnorePattern: "^_" },
      ],
      // 允许空接口
      "@typescript-eslint/no-empty-interface": "off",
      // 原 react/display-name 关闭项：flat config 未引入 eslint-plugin-react，该规则本就不激活
    },
  },
  // 带 access token 的跨域 API 图片豁免 next/image 规则。
  // 这些 URL 形如 http://localhost:5000/api/v1/files/{id}/thumbnail?token=xxx：
  // next/image 的服务端优化器会把带 token 的 URL 整体缓存（token 泄漏风险），
  // 且用户每次重新登录 token 变化都会导致缓存失效；这些图片本身已由
  // LazyImage 或原生 loading="lazy" 做懒加载，优化收益有限。
  // 新增 <img> 若不属于此类，应改回 <Image /> 并从这里移除对应文件。
  {
    files: [
      // 方括号与圆括号在 glob 里是元字符，需转义才能匹配字面路径
      "src/app/\\[locale\\]/\\(dashboard\\)/media/page.tsx",
      "src/components/ai/PersonCard.tsx",
      "src/components/ai/SemanticSearch.tsx",
      "src/components/ai/TagsView.tsx",
      "src/components/common/GlobalSearch.tsx",
      "src/components/files/FileGridItem.tsx",
      "src/components/files/FilePreview.tsx",
      "src/components/layout/DashboardSidebar.tsx",
      "src/components/media/PhotoGrid.tsx",
      "src/components/media/PhotoViewer.tsx",
      "src/components/media/VideoGrid.tsx",
      "src/components/users/UserCard.tsx",
      "src/components/users/UserProfileHeader.tsx",
      "src/components/users/UserTableRow.tsx",
    ],
    rules: {
      "@next/next/no-img-element": "off",
    },
  },
);
