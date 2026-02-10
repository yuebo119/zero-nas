/**
 * Compose 项目搜索过滤属性测试
 *
 * 使用 fast-check 进行属性测试，验证 ComposeProjectList 组件中的搜索过滤逻辑。
 * 提取搜索过滤为纯函数进行测试，无需渲染组件。
 *
 * Feature: docker-compose-support, Property 18: 项目搜索过滤
 * Validates: Requirements 10.3
 */

import * as fc from 'fast-check';
import type { ComposeProject, ComposeProjectStatus } from '@/types/compose';

// ============================================
// 提取自 ComposeProjectList.tsx 的纯搜索过滤函数
// 与组件中 useMemo 内的逻辑完全一致
// ============================================

/**
 * 按关键词过滤 Compose 项目列表
 * 根据项目名称进行不区分大小写的模糊匹配
 *
 * @param projects - 项目列表
 * @param searchKeyword - 搜索关键词
 * @returns 过滤后的项目列表
 */
function filterProjects(
  projects: ComposeProject[] | undefined,
  searchKeyword: string,
): ComposeProject[] {
  if (!projects) return [];
  if (!searchKeyword) return projects;
  const keyword = searchKeyword.toLowerCase();
  return projects.filter((p) => p.name.toLowerCase().includes(keyword));
}

// ============================================
// 测试辅助：生成器
// ============================================

/** 有效的项目状态集合 */
const PROJECT_STATUSES: ComposeProjectStatus[] = [
  'running',
  'stopped',
  'partial',
  'error',
];

/** 生成随机项目状态 */
const statusArb: fc.Arbitrary<ComposeProjectStatus> = fc.constantFrom(
  ...PROJECT_STATUSES,
);

/**
 * 生成随机 ISO 8601 日期字符串
 * 使用整数时间戳方式生成，避免 fc.date() 在 shrink 阶段产生 Invalid Date
 */
const isoDateArb: fc.Arbitrary<string> = fc
  .integer({
    min: new Date('2000-01-01T00:00:00.000Z').getTime(),
    max: new Date('2099-12-31T23:59:59.999Z').getTime(),
  })
  .map((ts) => new Date(ts).toISOString());

/** 生成随机 ComposeProject 对象 */
const composeProjectArb: fc.Arbitrary<ComposeProject> = fc.record({
  id: fc.uuid(),
  name: fc.string({ minLength: 1, maxLength: 50 }),
  description: fc.option(fc.string({ maxLength: 100 }), { nil: null }),
  status: statusArb,
  serviceCount: fc.nat({ max: 20 }),
  runningServiceCount: fc.nat({ max: 20 }),
  currentVersion: fc.nat({ max: 100 }),
  createdAt: isoDateArb,
  updatedAt: isoDateArb,
  lastDeployedAt: fc.option(isoDateArb, { nil: null }),
});

/** 生成随机项目列表 */
const projectListArb: fc.Arbitrary<ComposeProject[]> = fc.array(
  composeProjectArb,
  { minLength: 0, maxLength: 30 },
);

/** 生成非空搜索关键词 */
const nonEmptyKeywordArb: fc.Arbitrary<string> = fc.string({
  minLength: 1,
  maxLength: 20,
});

// ============================================
// 属性测试
// ============================================

describe('Feature: docker-compose-support, Property 18: 项目搜索过滤', () => {
  /**
   * 属性测试：过滤结果精确性（Precision）
   *
   * 对于任意项目列表和任意非空搜索关键词，过滤结果中的每个项目名称
   * 应包含该关键词（不区分大小写）。
   *
   * **Validates: Requirements 10.3**
   */
  test('过滤结果中的每个项目名称应包含搜索关键词（不区分大小写）', () => {
    fc.assert(
      fc.property(projectListArb, nonEmptyKeywordArb, (projects, keyword) => {
        const filtered = filterProjects(projects, keyword);
        const lowerKeyword = keyword.toLowerCase();

        // 精确性：过滤结果中的每个项目名称都应包含关键词
        return filtered.every((p) =>
          p.name.toLowerCase().includes(lowerKeyword),
        );
      }),
      { numRuns: 100 },
    );
  });

  /**
   * 属性测试：过滤结果完备性（Recall）
   *
   * 对于任意项目列表和任意非空搜索关键词，原始列表中名称包含该关键词的项目
   * 应全部出现在过滤结果中。
   *
   * **Validates: Requirements 10.3**
   */
  test('原始列表中名称包含关键词的项目应全部出现在过滤结果中', () => {
    fc.assert(
      fc.property(projectListArb, nonEmptyKeywordArb, (projects, keyword) => {
        const filtered = filterProjects(projects, keyword);
        const lowerKeyword = keyword.toLowerCase();

        // 找出原始列表中所有应该匹配的项目
        const expectedMatches = projects.filter((p) =>
          p.name.toLowerCase().includes(lowerKeyword),
        );

        // 完备性：所有应匹配的项目都应出现在过滤结果中
        return expectedMatches.every((expected) =>
          filtered.some((f) => f.id === expected.id),
        );
      }),
      { numRuns: 100 },
    );
  });

  /**
   * 属性测试：过滤结果数量等于匹配数量
   *
   * 对于任意项目列表和任意非空搜索关键词，过滤结果的数量应等于
   * 原始列表中名称包含该关键词的项目数量。
   * 这是精确性和完备性的推论。
   *
   * **Validates: Requirements 10.3**
   */
  test('过滤结果数量应等于原始列表中匹配项目的数量', () => {
    fc.assert(
      fc.property(projectListArb, nonEmptyKeywordArb, (projects, keyword) => {
        const filtered = filterProjects(projects, keyword);
        const lowerKeyword = keyword.toLowerCase();

        const expectedCount = projects.filter((p) =>
          p.name.toLowerCase().includes(lowerKeyword),
        ).length;

        return filtered.length === expectedCount;
      }),
      { numRuns: 100 },
    );
  });

  /**
   * 属性测试：空关键词返回全部项目
   *
   * 对于任意项目列表，当搜索关键词为空字符串时，
   * 过滤结果应与原始列表完全一致。
   *
   * **Validates: Requirements 10.3**
   */
  test('空关键词应返回全部项目', () => {
    fc.assert(
      fc.property(projectListArb, (projects) => {
        const filtered = filterProjects(projects, '');
        return filtered.length === projects.length;
      }),
      { numRuns: 100 },
    );
  });

  /**
   * 属性测试：undefined 项目列表返回空数组
   *
   * 当项目列表为 undefined 时，无论搜索关键词是什么，
   * 过滤结果应为空数组。
   *
   * **Validates: Requirements 10.3**
   */
  test('undefined 项目列表应返回空数组', () => {
    fc.assert(
      fc.property(fc.string(), (keyword) => {
        const filtered = filterProjects(undefined, keyword);
        return filtered.length === 0;
      }),
      { numRuns: 100 },
    );
  });

  /**
   * 属性测试：大小写不敏感性
   *
   * 对于任意项目列表和任意非空搜索关键词，使用关键词的大写、小写和原始形式
   * 进行搜索应返回相同的结果集。
   *
   * **Validates: Requirements 10.3**
   */
  test('搜索应不区分大小写', () => {
    fc.assert(
      fc.property(projectListArb, nonEmptyKeywordArb, (projects, keyword) => {
        const filteredOriginal = filterProjects(projects, keyword);
        const filteredLower = filterProjects(projects, keyword.toLowerCase());
        const filteredUpper = filterProjects(projects, keyword.toUpperCase());

        // 三种形式的搜索结果数量应相同
        return (
          filteredOriginal.length === filteredLower.length &&
          filteredOriginal.length === filteredUpper.length
        );
      }),
      { numRuns: 100 },
    );
  });

  /**
   * 属性测试：过滤结果保持原始顺序
   *
   * 对于任意项目列表和任意非空搜索关键词，过滤结果中项目的相对顺序
   * 应与原始列表中的顺序一致。
   *
   * **Validates: Requirements 10.3**
   */
  test('过滤结果应保持原始列表中的相对顺序', () => {
    fc.assert(
      fc.property(projectListArb, nonEmptyKeywordArb, (projects, keyword) => {
        const filtered = filterProjects(projects, keyword);

        // 获取过滤结果中每个项目在原始列表中的索引
        const originalIndices = filtered.map((f) =>
          projects.findIndex((p) => p.id === f.id),
        );

        // 索引应严格递增（保持原始顺序）
        for (let i = 1; i < originalIndices.length; i++) {
          if (originalIndices[i] <= originalIndices[i - 1]) {
            return false;
          }
        }
        return true;
      }),
      { numRuns: 100 },
    );
  });

  /**
   * 属性测试：过滤结果是原始列表的子集
   *
   * 对于任意项目列表和任意搜索关键词，过滤结果中的每个项目
   * 都应存在于原始列表中。
   *
   * **Validates: Requirements 10.3**
   */
  test('过滤结果应是原始列表的子集', () => {
    fc.assert(
      fc.property(projectListArb, fc.string(), (projects, keyword) => {
        const filtered = filterProjects(projects, keyword);

        // 过滤结果中的每个项目都应在原始列表中找到
        return filtered.every((f) => projects.some((p) => p.id === f.id));
      }),
      { numRuns: 100 },
    );
  });

  /**
   * 属性测试：已知匹配项目一定出现在结果中
   *
   * 对于任意项目列表，如果我们从某个项目名称中提取子串作为搜索关键词，
   * 该项目一定出现在过滤结果中。
   *
   * **Validates: Requirements 10.3**
   */
  test('使用项目名称的子串搜索时该项目一定出现在结果中', () => {
    // 生成至少包含一个项目的列表，且项目名称非空
    const nonEmptyProjectListArb = fc.array(composeProjectArb, {
      minLength: 1,
      maxLength: 20,
    });

    fc.assert(
      fc.property(nonEmptyProjectListArb, (projects) => {
        // 随机选择一个项目
        const targetProject = projects[0];
        const name = targetProject.name;

        // 如果名称为空则跳过
        if (name.length === 0) return true;

        // 使用项目名称的第一个字符作为搜索关键词
        const keyword = name.charAt(0);
        const filtered = filterProjects(projects, keyword);

        // 目标项目一定出现在过滤结果中
        return filtered.some((f) => f.id === targetProject.id);
      }),
      { numRuns: 100 },
    );
  });
});
