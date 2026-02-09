/**
 * Jest 配置文件
 * 用于 Next.js 16 + React 19 + TypeScript 项目
 */
const nextJest = require('next/jest');

const createJestConfig = nextJest({
  // 提供 Next.js 应用的路径，用于加载 next.config.js 和 .env 文件
  dir: './',
});

/** @type {import('jest').Config} */
const customJestConfig = {
  // 设置测试环境
  testEnvironment: 'jsdom',

  // 设置模块路径别名
  moduleNameMapper: {
    '^@/(.*)$': '<rootDir>/src/$1',
  },

  // 设置测试文件匹配模式
  testMatch: [
    '**/__tests__/**/*.[jt]s?(x)',
    '**/?(*.)+(spec|test).[jt]s?(x)',
  ],

  // 设置覆盖率收集
  collectCoverageFrom: [
    'src/**/*.{js,jsx,ts,tsx}',
    '!src/**/*.d.ts',
    '!src/**/index.ts',
  ],

  // 设置测试前的初始化文件
  setupFilesAfterEnv: ['<rootDir>/jest.setup.js'],

  // 忽略的路径
  testPathIgnorePatterns: [
    '<rootDir>/node_modules/',
    '<rootDir>/.next/',
    '<rootDir>/e2e/',
  ],

  // 转换忽略
  // 注意：ESM 包（如 next-intl、use-intl）通过 next.config.ts 的 transpilePackages 配置，
  // next/jest 会自动将其加入转换白名单
  transformIgnorePatterns: [
    '^.+\\.module\\.(css|sass|scss)$',
  ],
};

module.exports = createJestConfig(customJestConfig);
