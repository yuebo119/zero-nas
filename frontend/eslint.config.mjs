/**
 * ESLint 配置（flat config，eslint 10 + Next 16）
 * 2026-10-17 重写：原 FlatCompat 桥接 eslintrc 格式的写法在 eslint 10 下触发
 * @eslint/eslintrc 的循环引用校验失败（"property 'react' closes the circle"），
 * 且 `next lint` 已在 Next 16 移除。改为原生 flat config：
 * - @next/eslint-plugin-next 的 core-web-vitals（Next 专属规则）
 * - eslint-plugin-react-hooks（react-hooks 规则，与原 next/core-web-vitals 覆盖对齐）
 * - typescript-eslint recommended（原 next/typescript 的对等物）
 */
import nextPlugin from "@next/eslint-plugin-next";
import reactHooks from "eslint-plugin-react-hooks";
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
  // React Hooks 规则（recommended-latest 档，与原 next/core-web-vitals 覆盖对齐）
  reactHooks.configs.flat["recommended-latest"],
  // TypeScript 规则（recommended 档，替代原 next/typescript）
  ...tseslint.configs.recommended,
  {
    rules: {
      // 允许使用 any 类型（开发阶段）
      "@typescript-eslint/no-explicit-any": "warn",
      // 允许未使用的变量（以下划线开头）
      "@typescript-eslint/no-unused-vars": [
        "warn",
        { argsIgnorePattern: "^_", varsIgnorePattern: "^_" },
      ],
      // 允许空接口
      "@typescript-eslint/no-empty-interface": "off",
      // 原 react/display-name 关闭项：flat config 未引入 eslint-plugin-react，该规则本就不激活
    },
  },
);
