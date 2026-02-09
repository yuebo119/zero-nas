/**
 * 路由导航引用替换验证测试
 *
 * 验证所有前端组件已正确使用 next-intl 的本地化导航工具，
 * 而非直接使用 next/navigation 的 useRouter、usePathname、redirect。
 *
 * Requirements: 8.1, 8.3
 */
import * as fs from 'fs';
import * as path from 'path';

/**
 * 递归获取目录下所有 .ts/.tsx 文件
 */
function getAllTsFiles(dir: string, files: string[] = []): string[] {
  if (!fs.existsSync(dir)) return files;

  const entries = fs.readdirSync(dir, { withFileTypes: true });
  for (const entry of entries) {
    const fullPath = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      // 排除 node_modules、.next、__tests__ 目录
      if (!['node_modules', '.next', '__tests__'].includes(entry.name)) {
        getAllTsFiles(fullPath, files);
      }
    } else if (entry.isFile() && /\.(ts|tsx)$/.test(entry.name)) {
      files.push(fullPath);
    }
  }
  return files;
}

/**
 * 需要排除检查的文件路径模式
 * - middleware.ts: Next.js 中间件，使用 next-intl/middleware
 * - i18n/ 目录: 国际化配置文件本身
 */
const EXCLUDED_PATTERNS = [
  /middleware\.ts$/,
  /[/\\]i18n[/\\]/,
];

/**
 * 允许从 next/navigation 导入的符号
 * 这些不需要替换为 next-intl 版本
 */
const ALLOWED_NEXT_NAV_IMPORTS = [
  'useSearchParams',
  'useParams',
  'notFound',
  'useSelectedLayoutSegment',
  'useSelectedLayoutSegments',
  'ReadonlyURLSearchParams',
];

describe('路由导航引用验证', () => {
  const srcDir = path.resolve(__dirname, '../../');
  const allFiles = getAllTsFiles(srcDir);

  // 过滤掉排除的文件
  const filesToCheck = allFiles.filter(
    (file) => !EXCLUDED_PATTERNS.some((pattern) => pattern.test(file))
  );

  it('不应有文件从 next/link 导入 Link', () => {
    const violations: string[] = [];

    for (const file of filesToCheck) {
      const content = fs.readFileSync(file, 'utf-8');
      // 匹配 import ... from 'next/link' 或 "next/link"
      if (/from\s+['"]next\/link['"]/.test(content)) {
        const relativePath = path.relative(srcDir, file);
        violations.push(relativePath);
      }
    }

    expect(violations).toEqual([]);
  });

  it('不应有文件从 next/navigation 导入 useRouter', () => {
    const violations: string[] = [];

    for (const file of filesToCheck) {
      const content = fs.readFileSync(file, 'utf-8');
      // 检查是否从 next/navigation 导入了 useRouter
      const importMatch = content.match(
        /import\s+\{([^}]+)\}\s+from\s+['"]next\/navigation['"]/
      );
      if (importMatch) {
        const imports = importMatch[1].split(',').map((s) => s.trim());
        if (imports.includes('useRouter')) {
          const relativePath = path.relative(srcDir, file);
          violations.push(relativePath);
        }
      }
    }

    expect(violations).toEqual([]);
  });

  it('不应有文件从 next/navigation 导入 usePathname', () => {
    const violations: string[] = [];

    for (const file of filesToCheck) {
      const content = fs.readFileSync(file, 'utf-8');
      const importMatch = content.match(
        /import\s+\{([^}]+)\}\s+from\s+['"]next\/navigation['"]/
      );
      if (importMatch) {
        const imports = importMatch[1].split(',').map((s) => s.trim());
        if (imports.includes('usePathname')) {
          const relativePath = path.relative(srcDir, file);
          violations.push(relativePath);
        }
      }
    }

    expect(violations).toEqual([]);
  });

  it('不应有文件从 next/navigation 导入 redirect', () => {
    const violations: string[] = [];

    for (const file of filesToCheck) {
      const content = fs.readFileSync(file, 'utf-8');
      const importMatch = content.match(
        /import\s+\{([^}]+)\}\s+from\s+['"]next\/navigation['"]/
      );
      if (importMatch) {
        const imports = importMatch[1].split(',').map((s) => s.trim());
        if (imports.includes('redirect')) {
          const relativePath = path.relative(srcDir, file);
          violations.push(relativePath);
        }
      }
    }

    expect(violations).toEqual([]);
  });

  it('从 next/navigation 导入的符号应仅包含允许的符号', () => {
    const violations: { file: string; disallowedImports: string[] }[] = [];

    for (const file of filesToCheck) {
      const content = fs.readFileSync(file, 'utf-8');
      const importMatch = content.match(
        /import\s+\{([^}]+)\}\s+from\s+['"]next\/navigation['"]/
      );
      if (importMatch) {
        const imports = importMatch[1].split(',').map((s) => s.trim());
        const disallowed = imports.filter(
          (imp) => !ALLOWED_NEXT_NAV_IMPORTS.includes(imp)
        );
        if (disallowed.length > 0) {
          const relativePath = path.relative(srcDir, file);
          violations.push({ file: relativePath, disallowedImports: disallowed });
        }
      }
    }

    if (violations.length > 0) {
      const details = violations
        .map((v) => `  ${v.file}: [${v.disallowedImports.join(', ')}]`)
        .join('\n');
      fail(
        `以下文件从 next/navigation 导入了不允许的符号（应使用 @/i18n/navigation）:\n${details}`
      );
    }
  });

  it('使用 useRouter 的组件应从 @/i18n/navigation 导入', () => {
    const correctImports: string[] = [];

    for (const file of filesToCheck) {
      const content = fs.readFileSync(file, 'utf-8');
      // 检查是否从 @/i18n/navigation 导入了 useRouter
      if (/import\s+\{[^}]*useRouter[^}]*\}\s+from\s+['"]@\/i18n\/navigation['"]/.test(content)) {
        const relativePath = path.relative(srcDir, file);
        correctImports.push(relativePath);
      }
    }

    // 确保至少有一些文件正确使用了本地化 useRouter
    expect(correctImports.length).toBeGreaterThan(0);
  });

  it('ROUTES 常量不应包含 locale 前缀', () => {
    const constantsPath = path.resolve(srcDir, 'lib/constants.ts');
    if (!fs.existsSync(constantsPath)) return;

    const content = fs.readFileSync(constantsPath, 'utf-8');

    // 提取 ROUTES 对象中的所有路径值
    const routeMatches = content.matchAll(/:\s*['"]([^'"]+)['"]/g);
    for (const match of routeMatches) {
      const routePath = match[1];
      // 路由路径不应以 /zh-CN/ 或 /en/ 开头
      expect(routePath).not.toMatch(/^\/(zh-CN|en)\//);
    }
  });
});
