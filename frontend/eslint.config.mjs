import { dirname } from "path";
import { fileURLToPath } from "url";
import { FlatCompat } from "@eslint/eslintrc";

const __filename = fileURLToPath(import.meta.url);
const __dirname = dirname(__filename);

const compat = new FlatCompat({
  baseDirectory: __dirname,
});

const eslintConfig = [
  ...compat.extends("next/core-web-vitals", "next/typescript"),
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
      // React 组件必须有显示名称
      "react/display-name": "off",
    },
  },
];

export default eslintConfig;
