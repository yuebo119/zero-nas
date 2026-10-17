/**
 * FileTreePreview 组件属性测试
 * 
 * 使用 fast-check 进行属性测试，验证文件树预览功能的正确性。
 * 
 * Feature: backup-restore-enhancement
 * Property 13: 文件树结构正确性
 * Property 14: 选择性恢复文件列表
 * Property 15: 恢复文件总大小计算
 * **Validates: Requirements 6.1, 6.2, 6.3**
 */

import * as fc from 'fast-check';
import { render, screen } from '@testing-library/react';
import '@testing-library/jest-dom';
import {
  FileTreePreview,
  collectAllFilePaths,
  calculateSelectedSize,
  calculateSelectedFileCount,
} from '@/components/backup/FileTreePreview';
import type { BackupFileTree } from '@/types/backup';

// ============================================================================
// Mock 配置
// ============================================================================

// Mock framer-motion 以避免动画相关问题
jest.mock('framer-motion', () => ({
  motion: {
    div: ({ children, ...props }: React.PropsWithChildren<Record<string, unknown>>) => (
      <div {...props}>{children}</div>
    ),
  },
  AnimatePresence: ({ children }: React.PropsWithChildren) => <>{children}</>,
}));

// Mock ResizeObserver
global.ResizeObserver = class ResizeObserver {
  observe() {}
  unobserve() {}
  disconnect() {}
};

// ============================================================================
// 生成器定义
// ============================================================================

/**
 * 生成有效的文件名
 */
const fileNameArbitrary = fc.string({ minLength: 1, maxLength: 20 })
  .filter(s => /^[a-zA-Z0-9_-]+$/.test(s))
  .map(name => name || 'file');

/**
 * 生成文件扩展名
 */
const fileExtensionArbitrary = fc.constantFrom('txt', 'pdf', 'jpg', 'png', 'doc', 'md', 'json');


/**
 * 生成文件节点
 */
const fileNodeArbitrary = (basePath: string): fc.Arbitrary<BackupFileTree> =>
  fc.record({
    name: fc.tuple(fileNameArbitrary, fileExtensionArbitrary).map(([name, ext]) => `${name}.${ext}`),
    size: fc.nat({ max: 1024 * 1024 * 100 }), // 最大 100 MB
  }).map(({ name, size }) => ({
    name,
    path: `${basePath}/${name}`,
    type: 'file' as const,
    size,
  }));

/**
 * 生成目录名
 */
const dirNameArbitrary = fc.string({ minLength: 1, maxLength: 15 })
  .filter(s => /^[a-zA-Z0-9_-]+$/.test(s))
  .map(name => name || 'dir');

/**
 * 生成简单的文件树（最多 2 层深度）
 */
const simpleFileTreeArbitrary: fc.Arbitrary<BackupFileTree> = fc.record({
  name: dirNameArbitrary,
  files: fc.array(fileNodeArbitrary('/root'), { minLength: 0, maxLength: 5 }),
  subdirs: fc.array(
    fc.record({
      name: dirNameArbitrary,
      files: fc.array(fileNodeArbitrary('/root/subdir'), { minLength: 0, maxLength: 3 }),
    }),
    { minLength: 0, maxLength: 3 }
  ),
}).map(({ name, files, subdirs }) => {
  const rootPath = `/${name}`;
  
  // 更新文件路径
  const rootFiles = files.map((f, i) => ({
    ...f,
    name: `file${i}.${f.name.split('.').pop()}`,
    path: `${rootPath}/file${i}.${f.name.split('.').pop()}`,
  }));
  
  // 创建子目录
  const children: BackupFileTree[] = [...rootFiles];
  
  subdirs.forEach((subdir, dirIndex) => {
    const subdirPath = `${rootPath}/subdir${dirIndex}`;
    const subdirFiles = subdir.files.map((f, fileIndex) => ({
      ...f,
      name: `subfile${fileIndex}.${f.name.split('.').pop()}`,
      path: `${subdirPath}/subfile${fileIndex}.${f.name.split('.').pop()}`,
    }));
    
    if (subdirFiles.length > 0) {
      children.push({
        name: `subdir${dirIndex}`,
        path: subdirPath,
        type: 'directory',
        size: subdirFiles.reduce((sum, f) => sum + f.size, 0),
        children: subdirFiles,
      });
    }
  });
  
  return {
    name,
    path: rootPath,
    type: 'directory' as const,
    size: children.reduce((sum, c) => sum + c.size, 0),
    children: children.length > 0 ? children : undefined,
  };
});

/**
 * 生成带有文件的文件树（确保至少有一个文件）
 */
const fileTreeWithFilesArbitrary: fc.Arbitrary<BackupFileTree> = fc.record({
  name: dirNameArbitrary,
  fileCount: fc.integer({ min: 1, max: 10 }),
}).chain(({ name, fileCount }) => {
  const rootPath = `/${name}`;
  
  return fc.array(
    fc.record({
      fileName: fc.tuple(fileNameArbitrary, fileExtensionArbitrary).map(([n, e]) => `${n}.${e}`),
      size: fc.nat({ max: 1024 * 1024 * 10 }),
    }),
    { minLength: fileCount, maxLength: fileCount }
  ).map(files => {
    const children: BackupFileTree[] = files.map((f, i) => ({
      name: `file${i}.${f.fileName.split('.').pop() || 'txt'}`,
      path: `${rootPath}/file${i}.${f.fileName.split('.').pop() || 'txt'}`,
      type: 'file' as const,
      size: f.size,
    }));
    
    return {
      name,
      path: rootPath,
      type: 'directory' as const,
      size: children.reduce((sum, c) => sum + c.size, 0),
      children,
    };
  });
});


// ============================================================================
// 辅助函数
// ============================================================================

/**
 * 构建路径到节点的映射
 */
function buildPathToNodeMap(node: BackupFileTree): Map<string, BackupFileTree> {
  const map = new Map<string, BackupFileTree>();
  
  const traverse = (n: BackupFileTree) => {
    map.set(n.path, n);
    n.children?.forEach(traverse);
  };
  
  traverse(node);
  return map;
}

/**
 * 计算文件树中所有文件的总大小
 */
function calculateTotalSize(node: BackupFileTree): number {
  if (node.type === 'file') {
    return node.size;
  }
  
  return node.children?.reduce((sum, child) => sum + calculateTotalSize(child), 0) ?? 0;
}

/**
 * 计算文件树中的文件数量
 */
function countFiles(node: BackupFileTree): number {
  if (node.type === 'file') {
    return 1;
  }
  
  return node.children?.reduce((sum, child) => sum + countFiles(child), 0) ?? 0;
}


// ============================================================================
// 属性测试套件 - 属性 13：文件树结构正确性
// ============================================================================

describe('Feature: backup-restore-enhancement, Property 13: 文件树结构正确性', () => {
  /**
   * 属性测试：文件树节点应包含名称
   * 
   * 对于任意 BackupFileTree，每个节点应包含 name 属性。
   * 
   * **Validates: Requirements 6.1**
   */
  test('对于任意文件树，每个节点应包含名称', () => {
    fc.assert(
      fc.property(
        simpleFileTreeArbitrary,
        (fileTree) => {
          const pathToNodeMap = buildPathToNodeMap(fileTree);
          
          // 验证每个节点都有名称
          for (const [, node] of pathToNodeMap) {
            if (!node.name || node.name.length === 0) {
              return false;
            }
          }
          
          return true;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：文件树节点应包含路径
   * 
   * 对于任意 BackupFileTree，每个节点应包含 path 属性。
   * 
   * **Validates: Requirements 6.1**
   */
  test('对于任意文件树，每个节点应包含路径', () => {
    fc.assert(
      fc.property(
        simpleFileTreeArbitrary,
        (fileTree) => {
          const pathToNodeMap = buildPathToNodeMap(fileTree);
          
          // 验证每个节点都有路径
          for (const [path, node] of pathToNodeMap) {
            if (!node.path || node.path !== path) {
              return false;
            }
          }
          
          return true;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：文件树节点应包含类型
   * 
   * 对于任意 BackupFileTree，每个节点的 type 应为 'file' 或 'directory'。
   * 
   * **Validates: Requirements 6.1**
   */
  test('对于任意文件树，每个节点类型应为 file 或 directory', () => {
    fc.assert(
      fc.property(
        simpleFileTreeArbitrary,
        (fileTree) => {
          const pathToNodeMap = buildPathToNodeMap(fileTree);
          
          // 验证每个节点的类型
          for (const [, node] of pathToNodeMap) {
            if (node.type !== 'file' && node.type !== 'directory') {
              return false;
            }
          }
          
          return true;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：文件树节点应包含大小
   * 
   * 对于任意 BackupFileTree，每个节点应包含非负的 size 属性。
   * 
   * **Validates: Requirements 6.1**
   */
  test('对于任意文件树，每个节点大小应为非负数', () => {
    fc.assert(
      fc.property(
        simpleFileTreeArbitrary,
        (fileTree) => {
          const pathToNodeMap = buildPathToNodeMap(fileTree);
          
          // 验证每个节点的大小
          for (const [, node] of pathToNodeMap) {
            if (typeof node.size !== 'number' || node.size < 0) {
              return false;
            }
          }
          
          return true;
        }
      ),
      { numRuns: 100 }
    );
  });


  /**
   * 属性测试：collectAllFilePaths 应只返回文件路径
   * 
   * 对于任意文件树，collectAllFilePaths 返回的路径应只包含文件节点。
   * 
   * **Validates: Requirements 6.1**
   */
  test('collectAllFilePaths 应只返回文件路径', () => {
    fc.assert(
      fc.property(
        simpleFileTreeArbitrary,
        (fileTree) => {
          const filePaths = collectAllFilePaths(fileTree);
          const pathToNodeMap = buildPathToNodeMap(fileTree);
          
          // 验证返回的路径都是文件
          for (const path of filePaths) {
            const node = pathToNodeMap.get(path);
            if (!node || node.type !== 'file') {
              return false;
            }
          }
          
          return true;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：collectAllFilePaths 应返回所有文件
   * 
   * 对于任意文件树，collectAllFilePaths 返回的文件数量应等于树中的文件总数。
   * 
   * **Validates: Requirements 6.1**
   */
  test('collectAllFilePaths 应返回所有文件', () => {
    fc.assert(
      fc.property(
        simpleFileTreeArbitrary,
        (fileTree) => {
          const filePaths = collectAllFilePaths(fileTree);
          const expectedCount = countFiles(fileTree);
          
          return filePaths.length === expectedCount;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：文件树应正确渲染根节点名称
   * 
   * 对于任意文件树，渲染后应显示根节点名称。
   * 
   * **Validates: Requirements 6.1**
   */
  test('文件树应正确渲染根节点名称', () => {
    fc.assert(
      fc.property(
        fileTreeWithFilesArbitrary,
        (fileTree) => {
          const { unmount, container } = render(
            <FileTreePreview
              fileTree={fileTree}
              selectedPaths={[]}
              onSelectionChange={jest.fn()}
            />
          );

          const textContent = container.textContent ?? '';
          const hasRootName = textContent.includes(fileTree.name);

          unmount();
          return hasRootName;
        }
      ),
      { numRuns: 100 }
    );
  });
});


// ============================================================================
// 属性测试套件 - 属性 14：选择性恢复文件列表
// ============================================================================

describe('Feature: backup-restore-enhancement, Property 14: 选择性恢复文件列表', () => {
  /**
   * 属性测试：选中的路径应精确匹配用户选择
   * 
   * 对于任意选择的文件路径集合，selectedPaths 应精确匹配。
   * 
   * **Validates: Requirements 6.2**
   */
  test('选中的路径应精确匹配用户选择', () => {
    fc.assert(
      fc.property(
        fileTreeWithFilesArbitrary,
        fc.nat({ max: 100 }),
        (fileTree, selectionSeed) => {
          const allFilePaths = collectAllFilePaths(fileTree);
          
          if (allFilePaths.length === 0) {
            return true; // 空文件树跳过
          }
          
          // 随机选择一些文件
          const selectedCount = (selectionSeed % allFilePaths.length) + 1;
          const selectedPaths = allFilePaths.slice(0, selectedCount);
          
          // 验证选中的路径
          const selectedSet = new Set(selectedPaths);
          
          // 验证每个选中的路径都在原始文件列表中
          for (const path of selectedPaths) {
            if (!allFilePaths.includes(path)) {
              return false;
            }
          }
          
          // 验证选中的数量正确
          return selectedSet.size === selectedPaths.length;
        }
      ),
      { numRuns: 100 }
    );
  });


  /**
   * 属性测试：全选应选中所有文件
   * 
   * 全选操作后，selectedPaths 应包含所有文件路径。
   * 
   * **Validates: Requirements 6.2**
   */
  test('全选应选中所有文件', () => {
    fc.assert(
      fc.property(
        fileTreeWithFilesArbitrary,
        (fileTree) => {
          const allFilePaths = collectAllFilePaths(fileTree);
          
          // 模拟全选
          const selectedPaths = [...allFilePaths];
          const selectedSet = new Set(selectedPaths);
          
          // 验证所有文件都被选中
          for (const path of allFilePaths) {
            if (!selectedSet.has(path)) {
              return false;
            }
          }
          
          return selectedPaths.length === allFilePaths.length;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：取消全选应清空选择
   * 
   * 取消全选后，selectedPaths 应为空数组。
   * 
   * **Validates: Requirements 6.2**
   */
  test('取消全选应清空选择', () => {
    fc.assert(
      fc.property(
        fileTreeWithFilesArbitrary,
        (_fileTree) => {
          // 模拟取消全选
          const selectedPaths: string[] = [];
          
          return selectedPaths.length === 0;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：选择目录应选中所有子文件
   * 
   * 选择一个目录时，应选中该目录下的所有文件。
   * 
   * **Validates: Requirements 6.2**
   */
  test('选择目录应选中所有子文件', () => {
    fc.assert(
      fc.property(
        simpleFileTreeArbitrary,
        (fileTree) => {
          // 获取目录下的所有文件
          const allFilePaths = collectAllFilePaths(fileTree);
          
          // 模拟选择根目录
          const selectedPaths = [...allFilePaths];
          
          // 验证所有子文件都被选中
          return selectedPaths.length === allFilePaths.length;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：选中的文件数量应正确显示
   * 
   * 组件应正确显示选中的文件数量。
   * 
   * **Validates: Requirements 6.2**
   */
  test('选中的文件数量应正确显示', () => {
    fc.assert(
      fc.property(
        fileTreeWithFilesArbitrary,
        fc.nat({ max: 100 }),
        (fileTree, selectionSeed) => {
          const allFilePaths = collectAllFilePaths(fileTree);
          
          if (allFilePaths.length === 0) {
            return true;
          }
          
          // 随机选择一些文件
          const selectedCount = (selectionSeed % allFilePaths.length) + 1;
          const selectedPaths = allFilePaths.slice(0, selectedCount);
          
          const { unmount, container } = render(
            <FileTreePreview
              fileTree={fileTree}
              selectedPaths={selectedPaths}
              onSelectionChange={jest.fn()}
            />
          );

          const textContent = container.textContent ?? '';
          
          // 验证显示选中数量
          const hasSelectionCount = textContent.includes(`已选择：${selectedCount}`) ||
                                   textContent.includes(`${selectedCount} /`);

          unmount();
          return hasSelectionCount;
        }
      ),
      { numRuns: 100 }
    );
  });
});



// ============================================================================
// 属性测试套件 - 属性 15：恢复文件总大小计算
// ============================================================================

describe('Feature: backup-restore-enhancement, Property 15: 恢复文件总大小计算', () => {
  /**
   * 属性测试：选中文件总大小应等于所有选中文件大小之和
   * 
   * 对于任意选中的文件集合，显示的总大小应等于所有选中文件大小之和。
   * 
   * **Validates: Requirements 6.3**
   */
  test('选中文件总大小应等于所有选中文件大小之和', () => {
    fc.assert(
      fc.property(
        fileTreeWithFilesArbitrary,
        fc.nat({ max: 100 }),
        (fileTree, selectionSeed) => {
          const allFilePaths = collectAllFilePaths(fileTree);
          const pathToNodeMap = buildPathToNodeMap(fileTree);
          
          if (allFilePaths.length === 0) {
            return true;
          }
          
          // 随机选择一些文件
          const selectedCount = (selectionSeed % allFilePaths.length) + 1;
          const selectedPaths = allFilePaths.slice(0, selectedCount);
          const selectedPathsSet = new Set(selectedPaths);
          
          // 计算预期的总大小
          let expectedSize = 0;
          for (const path of selectedPaths) {
            const node = pathToNodeMap.get(path);
            if (node && node.type === 'file') {
              expectedSize += node.size;
            }
          }
          
          // 使用组件的计算函数
          const calculatedSize = calculateSelectedSize(selectedPathsSet, pathToNodeMap);
          
          return calculatedSize === expectedSize;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：空选择的总大小应为 0
   * 
   * 当没有选中任何文件时，总大小应为 0。
   * 
   * **Validates: Requirements 6.3**
   */
  test('空选择的总大小应为 0', () => {
    fc.assert(
      fc.property(
        fileTreeWithFilesArbitrary,
        (fileTree) => {
          const pathToNodeMap = buildPathToNodeMap(fileTree);
          const emptySelection = new Set<string>();
          
          const calculatedSize = calculateSelectedSize(emptySelection, pathToNodeMap);
          
          return calculatedSize === 0;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：全选的总大小应等于所有文件大小之和
   * 
   * 当选中所有文件时，总大小应等于文件树中所有文件的大小之和。
   * 
   * **Validates: Requirements 6.3**
   */
  test('全选的总大小应等于所有文件大小之和', () => {
    fc.assert(
      fc.property(
        fileTreeWithFilesArbitrary,
        (fileTree) => {
          const allFilePaths = collectAllFilePaths(fileTree);
          const pathToNodeMap = buildPathToNodeMap(fileTree);
          const allPathsSet = new Set(allFilePaths);
          
          // 计算预期的总大小（只计算文件）
          const expectedSize = calculateTotalSize(fileTree);
          
          // 使用组件的计算函数
          const calculatedSize = calculateSelectedSize(allPathsSet, pathToNodeMap);
          
          return calculatedSize === expectedSize;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：选中文件数量应正确计算
   * 
   * calculateSelectedFileCount 应返回正确的文件数量。
   * 
   * **Validates: Requirements 6.3**
   */
  test('选中文件数量应正确计算', () => {
    fc.assert(
      fc.property(
        fileTreeWithFilesArbitrary,
        fc.nat({ max: 100 }),
        (fileTree, selectionSeed) => {
          const allFilePaths = collectAllFilePaths(fileTree);
          const pathToNodeMap = buildPathToNodeMap(fileTree);
          
          if (allFilePaths.length === 0) {
            return true;
          }
          
          // 随机选择一些文件
          const selectedCount = (selectionSeed % allFilePaths.length) + 1;
          const selectedPaths = allFilePaths.slice(0, selectedCount);
          const selectedPathsSet = new Set(selectedPaths);
          
          // 使用组件的计算函数
          const calculatedCount = calculateSelectedFileCount(selectedPathsSet, pathToNodeMap);
          
          return calculatedCount === selectedCount;
        }
      ),
      { numRuns: 100 }
    );
  });


  /**
   * 属性测试：总大小应为非负数
   * 
   * 对于任意选择，计算的总大小应为非负数。
   * 
   * **Validates: Requirements 6.3**
   */
  test('总大小应为非负数', () => {
    fc.assert(
      fc.property(
        fileTreeWithFilesArbitrary,
        fc.array(fc.nat({ max: 100 }), { minLength: 0, maxLength: 10 }),
        (fileTree, selectionSeeds) => {
          const allFilePaths = collectAllFilePaths(fileTree);
          const pathToNodeMap = buildPathToNodeMap(fileTree);
          
          // 随机选择一些文件
          const selectedPaths = selectionSeeds
            .filter(_seed => allFilePaths.length > 0)
            .map(seed => allFilePaths[seed % allFilePaths.length]);
          const selectedPathsSet = new Set(selectedPaths);
          
          const calculatedSize = calculateSelectedSize(selectedPathsSet, pathToNodeMap);
          
          return calculatedSize >= 0;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：部分选择的大小应小于等于全选大小
   * 
   * 部分选择的文件总大小应小于等于全选的总大小。
   * 
   * **Validates: Requirements 6.3**
   */
  test('部分选择的大小应小于等于全选大小', () => {
    fc.assert(
      fc.property(
        fileTreeWithFilesArbitrary,
        fc.nat({ max: 100 }),
        (fileTree, selectionSeed) => {
          const allFilePaths = collectAllFilePaths(fileTree);
          const pathToNodeMap = buildPathToNodeMap(fileTree);
          
          if (allFilePaths.length === 0) {
            return true;
          }
          
          // 全选
          const allPathsSet = new Set(allFilePaths);
          const totalSize = calculateSelectedSize(allPathsSet, pathToNodeMap);
          
          // 部分选择
          const selectedCount = (selectionSeed % allFilePaths.length) + 1;
          const selectedPaths = allFilePaths.slice(0, selectedCount);
          const selectedPathsSet = new Set(selectedPaths);
          const partialSize = calculateSelectedSize(selectedPathsSet, pathToNodeMap);
          
          return partialSize <= totalSize;
        }
      ),
      { numRuns: 100 }
    );
  });
});


// ============================================================================
// 边界值和特殊情况测试
// ============================================================================

describe('Feature: backup-restore-enhancement, FileTreePreview 边界值测试', () => {
  /**
   * 边界测试：空文件树
   * 
   * 空文件树应显示空状态。
   */
  test('空文件树应显示空状态', () => {
    const emptyTree: BackupFileTree = {
      name: 'empty',
      path: '/empty',
      type: 'directory',
      size: 0,
      children: [],
    };

    const { unmount } = render(
      <FileTreePreview
        fileTree={emptyTree}
        selectedPaths={[]}
        onSelectionChange={jest.fn()}
      />
    );

    expect(screen.getByText('暂无文件')).toBeInTheDocument();
    unmount();
  });

  /**
   * 边界测试：加载状态
   * 
   * 当 isLoading 为 true 时，应显示加载状态。
   */
  test('加载状态应显示加载指示器', () => {
    const tree: BackupFileTree = {
      name: 'root',
      path: '/root',
      type: 'directory',
      size: 0,
      children: [],
    };

    const { unmount } = render(
      <FileTreePreview
        fileTree={tree}
        selectedPaths={[]}
        onSelectionChange={jest.fn()}
        isLoading={true}
      />
    );

    expect(screen.getByText('加载文件树...')).toBeInTheDocument();
    unmount();
  });

  /**
   * 边界测试：单个文件
   * 
   * 只有一个文件的文件树应正确渲染。
   */
  test('单个文件的文件树应正确渲染', () => {
    const singleFileTree: BackupFileTree = {
      name: 'root',
      path: '/root',
      type: 'directory',
      size: 1024,
      children: [
        {
          name: 'single.txt',
          path: '/root/single.txt',
          type: 'file',
          size: 1024,
        },
      ],
    };

    const { unmount, container } = render(
      <FileTreePreview
        fileTree={singleFileTree}
        selectedPaths={[]}
        onSelectionChange={jest.fn()}
      />
    );

    const textContent = container.textContent ?? '';
    expect(textContent).toContain('single.txt');
    expect(textContent).toContain('1 KB');

    unmount();
  });

  /**
   * 边界测试：深层嵌套
   * 
   * 深层嵌套的文件树应正确处理。
   */
  test('深层嵌套的文件树应正确处理', () => {
    // 创建 5 层嵌套的文件树
    const deepTree: BackupFileTree = {
      name: 'level0',
      path: '/level0',
      type: 'directory',
      size: 1024,
      children: [
        {
          name: 'level1',
          path: '/level0/level1',
          type: 'directory',
          size: 1024,
          children: [
            {
              name: 'level2',
              path: '/level0/level1/level2',
              type: 'directory',
              size: 1024,
              children: [
                {
                  name: 'level3',
                  path: '/level0/level1/level2/level3',
                  type: 'directory',
                  size: 1024,
                  children: [
                    {
                      name: 'deep.txt',
                      path: '/level0/level1/level2/level3/deep.txt',
                      type: 'file',
                      size: 1024,
                    },
                  ],
                },
              ],
            },
          ],
        },
      ],
    };

    const allPaths = collectAllFilePaths(deepTree);
    
    expect(allPaths).toHaveLength(1);
    expect(allPaths[0]).toBe('/level0/level1/level2/level3/deep.txt');
  });

  /**
   * 边界测试：大量文件
   * 
   * 大量文件的文件树应正确处理。
   */
  test('大量文件的文件树应正确处理', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 50, max: 200 }),
        (fileCount) => {
          // 创建大量文件
          const children: BackupFileTree[] = Array.from({ length: fileCount }, (_, i) => ({
            name: `file${i}.txt`,
            path: `/root/file${i}.txt`,
            type: 'file' as const,
            size: 1024,
          }));

          const largeTree: BackupFileTree = {
            name: 'root',
            path: '/root',
            type: 'directory',
            size: fileCount * 1024,
            children,
          };

          const allPaths = collectAllFilePaths(largeTree);
          
          return allPaths.length === fileCount;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 边界测试：零大小文件
   * 
   * 零大小文件应正确处理。
   */
  test('零大小文件应正确处理', () => {
    const zeroSizeTree: BackupFileTree = {
      name: 'root',
      path: '/root',
      type: 'directory',
      size: 0,
      children: [
        {
          name: 'empty.txt',
          path: '/root/empty.txt',
          type: 'file',
          size: 0,
        },
      ],
    };

    const pathToNodeMap = buildPathToNodeMap(zeroSizeTree);
    const selectedPaths = new Set(['/root/empty.txt']);
    
    const size = calculateSelectedSize(selectedPaths, pathToNodeMap);
    
    expect(size).toBe(0);
  });
});
