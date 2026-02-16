/**
 * 用户过滤和搜索属性测试
 * 
 * 使用 fast-check 进行属性测试，验证用户过滤和搜索功能的正确性。
 * 
 * Feature: user-management-redesign
 * Property 19: 搜索过滤正确性
 * Property 20: 搜索建议匹配
 * Property 21: 筛选条件过滤正确性
 * Validates: Requirements 7.1, 7.2, 7.3, 7.4
 */

import * as fc from 'fast-check';
import {
  filterUsers,
  searchUsers,
  generateSearchSuggestions,
  matchesSearchQuery,
  matchesRoleFilter,
  matchesStatusFilter,
  type FilterOptions,
} from '@/lib/userFilters';
import type { UserListItem, UserRole } from '@/types/user';

// ============================================================================
// 辅助生成器
// ============================================================================

/**
 * 用户角色生成器
 */
const userRoleArb: fc.Arbitrary<UserRole> = fc.constantFrom('admin', 'user');

/**
 * 用户名生成器
 * 生成有效的用户名（字母、数字、下划线，3-32字符）
 */
const usernameArb = fc.stringMatching(/^[a-zA-Z][a-zA-Z0-9_]{2,31}$/);

/**
 * 邮箱生成器
 * 生成有效的邮箱地址
 */
const emailArb = fc.emailAddress();

/**
 * 有效日期生成器
 * 生成有效的 ISO 日期字符串（使用时间戳范围）
 */
const validDateArb = fc.integer({
  min: new Date('2020-01-01').getTime(),
  max: new Date('2030-12-31').getTime(),
}).map(timestamp => new Date(timestamp).toISOString());

/**
 * 用户列表项生成器
 * 生成完整的用户列表项数据
 */
const userListItemArb: fc.Arbitrary<UserListItem> = fc.record({
  id: fc.uuid(),
  username: usernameArb,
  email: emailArb,
  avatar: fc.option(fc.webUrl(), { nil: undefined }),
  role: userRoleArb,
  storageQuota: fc.integer({ min: 1024 * 1024, max: 1024 * 1024 * 1024 * 100 }), // 1MB - 100GB
  storageUsed: fc.integer({ min: 0, max: 1024 * 1024 * 1024 * 50 }), // 0 - 50GB
  storageUsagePercent: fc.integer({ min: 0, max: 100 }),
  isActive: fc.boolean(),
  lastLoginAt: fc.option(validDateArb, { nil: undefined }),
  createdAt: validDateArb,
});

/**
 * 用户列表生成器
 * 生成不重复的用户列表
 */
const userListArb = fc.array(userListItemArb, { minLength: 0, maxLength: 50 });

/**
 * 搜索关键词生成器
 * 生成各种搜索关键词（包括空字符串、空白字符、正常字符串）
 */
const searchQueryArb = fc.oneof(
  fc.constant(''),
  fc.constant('   '),
  fc.string({ minLength: 1, maxLength: 20 }),
  fc.stringMatching(/^[a-zA-Z0-9]{1,20}$/)
);

/**
 * 搜索前缀生成器
 * 生成用于搜索建议的前缀
 */
const searchPrefixArb = fc.stringMatching(/^[a-zA-Z0-9]{1,10}$/);

// ============================================================================
// Property 19: 搜索过滤正确性
// ============================================================================

/**
 * Property 19: 搜索过滤正确性
 * 
 * *对于任意* 搜索关键词和用户列表，过滤结果应只包含用户名或邮箱匹配该关键词的用户，
 * 不匹配的用户不应出现在结果中。
 * 
 * **Validates: Requirements 7.1**
 */
describe('Property 19: 搜索过滤正确性', () => {
  // ============================================================================
  // 属性 19.1：搜索结果中的所有用户都应该匹配搜索关键词
  // ============================================================================
  
  /**
   * 属性测试：搜索结果完整性
   * 
   * 对于任意搜索关键词和用户列表，搜索结果中的每个用户
   * 都应该在用户名或邮箱中包含该关键词（大小写不敏感）。
   * 
   * **Validates: Requirements 7.1**
   */
  test('搜索结果中的所有用户都应该匹配搜索关键词', () => {
    fc.assert(
      fc.property(userListArb, searchQueryArb, (users, query) => {
        const results = searchUsers(users, query);
        
        // 空查询应返回所有用户
        if (!query || query.trim() === '') {
          return results.length === users.length;
        }
        
        const normalizedQuery = query.toLowerCase().trim();
        
        // 验证每个结果都匹配搜索条件
        return results.every(user => {
          const usernameMatch = user.username.toLowerCase().includes(normalizedQuery);
          const emailMatch = user.email.toLowerCase().includes(normalizedQuery);
          return usernameMatch || emailMatch;
        });
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 19.2：不匹配的用户不应出现在搜索结果中
  // ============================================================================
  
  /**
   * 属性测试：搜索结果排除性
   * 
   * 对于任意搜索关键词和用户列表，不匹配该关键词的用户
   * 不应该出现在搜索结果中。
   * 
   * **Validates: Requirements 7.1**
   */
  test('不匹配的用户不应出现在搜索结果中', () => {
    fc.assert(
      fc.property(userListArb, searchQueryArb, (users, query) => {
        const results = searchUsers(users, query);
        const resultIds = new Set(results.map(u => u.id));
        
        // 空查询应返回所有用户
        if (!query || query.trim() === '') {
          return results.length === users.length;
        }
        
        const normalizedQuery = query.toLowerCase().trim();
        
        // 验证不匹配的用户不在结果中
        return users.every(user => {
          const usernameMatch = user.username.toLowerCase().includes(normalizedQuery);
          const emailMatch = user.email.toLowerCase().includes(normalizedQuery);
          const shouldBeInResults = usernameMatch || emailMatch;
          const isInResults = resultIds.has(user.id);
          
          // 如果不应该在结果中，则确实不在结果中
          return shouldBeInResults === isInResults;
        });
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 19.3：搜索是大小写不敏感的
  // ============================================================================
  
  /**
   * 属性测试：搜索大小写不敏感性
   * 
   * 对于任意搜索关键词，无论使用大写、小写还是混合大小写，
   * 搜索结果应该相同。
   * 
   * **Validates: Requirements 7.1**
   */
  test('搜索是大小写不敏感的', () => {
    fc.assert(
      fc.property(
        userListArb,
        fc.stringMatching(/^[a-zA-Z0-9]{1,10}$/),
        (users, query) => {
          const lowerResults = searchUsers(users, query.toLowerCase());
          const upperResults = searchUsers(users, query.toUpperCase());
          const mixedResults = searchUsers(users, query);
          
          // 所有变体应返回相同数量的结果
          if (lowerResults.length !== upperResults.length || 
              lowerResults.length !== mixedResults.length) {
            return false;
          }
          
          // 所有变体应返回相同的用户
          const lowerIds = new Set(lowerResults.map(u => u.id));
          const upperIds = new Set(upperResults.map(u => u.id));
          const mixedIds = new Set(mixedResults.map(u => u.id));
          
          return lowerResults.every(u => upperIds.has(u.id) && mixedIds.has(u.id));
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 19.4：空查询返回所有用户
  // ============================================================================
  
  /**
   * 属性测试：空查询返回完整列表
   * 
   * 对于任意用户列表，空查询（空字符串或仅空白字符）
   * 应该返回所有用户。
   * 
   * **Validates: Requirements 7.1**
   */
  test('空查询返回所有用户', () => {
    fc.assert(
      fc.property(
        userListArb,
        fc.constantFrom('', '   ', '\t', '\n', '  \t  '),
        (users, emptyQuery) => {
          const results = searchUsers(users, emptyQuery);
          return results.length === users.length;
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 19.5：matchesSearchQuery 与 searchUsers 结果一致
  // ============================================================================
  
  /**
   * 属性测试：辅助函数一致性
   * 
   * 对于任意用户和搜索关键词，matchesSearchQuery 的结果
   * 应该与 searchUsers 的结果一致。
   * 
   * **Validates: Requirements 7.1**
   */
  test('matchesSearchQuery 与 searchUsers 结果一致', () => {
    fc.assert(
      fc.property(userListArb, searchQueryArb, (users, query) => {
        const searchResults = searchUsers(users, query);
        const searchResultIds = new Set(searchResults.map(u => u.id));
        
        // 验证每个用户的 matchesSearchQuery 结果与 searchUsers 一致
        return users.every(user => {
          const matches = matchesSearchQuery(user, query);
          const inResults = searchResultIds.has(user.id);
          return matches === inResults;
        });
      }),
      { numRuns: 100 }
    );
  });
});


// ============================================================================
// Property 20: 搜索建议匹配
// ============================================================================

/**
 * Property 20: 搜索建议匹配
 * 
 * *对于任意* 输入前缀和用户列表，搜索建议应只包含以该前缀开头的用户名或邮箱。
 * 
 * **Validates: Requirements 7.2**
 */
describe('Property 20: 搜索建议匹配', () => {
  // ============================================================================
  // 属性 20.1：搜索建议中的所有项都应该以输入前缀开头
  // ============================================================================
  
  /**
   * 属性测试：搜索建议前缀匹配
   * 
   * 对于任意输入前缀和用户列表，生成的搜索建议中的每个项
   * 都应该以该前缀开头（大小写不敏感）。
   * 
   * **Validates: Requirements 7.2**
   */
  test('搜索建议中的所有项都应该以输入前缀开头', () => {
    fc.assert(
      fc.property(userListArb, searchPrefixArb, (users, prefix) => {
        const suggestions = generateSearchSuggestions(users, prefix);
        const normalizedPrefix = prefix.toLowerCase().trim();
        
        // 验证每个建议都以前缀开头
        return suggestions.every(suggestion => {
          const normalizedValue = suggestion.value.toLowerCase();
          return normalizedValue.startsWith(normalizedPrefix);
        });
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 20.2：空前缀不返回任何建议
  // ============================================================================
  
  /**
   * 属性测试：空前缀无建议
   * 
   * 对于任意用户列表，空前缀（空字符串或仅空白字符）
   * 不应该返回任何搜索建议。
   * 
   * **Validates: Requirements 7.2**
   */
  test('空前缀不返回任何建议', () => {
    fc.assert(
      fc.property(
        userListArb,
        fc.constantFrom('', '   ', '\t', '\n'),
        (users, emptyPrefix) => {
          const suggestions = generateSearchSuggestions(users, emptyPrefix);
          return suggestions.length === 0;
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 20.3：搜索建议数量不超过最大限制
  // ============================================================================
  
  /**
   * 属性测试：搜索建议数量限制
   * 
   * 对于任意用户列表和最大建议数量，生成的搜索建议数量
   * 不应该超过指定的最大值。
   * 
   * **Validates: Requirements 7.2**
   */
  test('搜索建议数量不超过最大限制', () => {
    fc.assert(
      fc.property(
        userListArb,
        searchPrefixArb,
        fc.integer({ min: 1, max: 20 }),
        (users, prefix, maxSuggestions) => {
          const suggestions = generateSearchSuggestions(users, prefix, maxSuggestions);
          return suggestions.length <= maxSuggestions;
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 20.4：搜索建议类型正确
  // ============================================================================
  
  /**
   * 属性测试：搜索建议类型正确性
   * 
   * 对于任意搜索建议，类型为 'user' 的建议应该对应用户名，
   * 类型为 'email' 的建议应该对应邮箱。
   * 
   * **Validates: Requirements 7.2**
   */
  test('搜索建议类型正确', () => {
    fc.assert(
      fc.property(userListArb, searchPrefixArb, (users, prefix) => {
        const suggestions = generateSearchSuggestions(users, prefix);
        
        return suggestions.every(suggestion => {
          if (suggestion.type === 'user') {
            // 用户类型建议应该是用户名
            return users.some(u => u.username === suggestion.value);
          } else if (suggestion.type === 'email') {
            // 邮箱类型建议应该是邮箱
            return users.some(u => u.email === suggestion.value);
          }
          return true;
        });
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 20.5：搜索建议不包含重复值
  // ============================================================================
  
  /**
   * 属性测试：搜索建议唯一性
   * 
   * 对于任意用户列表和前缀，生成的搜索建议中
   * 不应该包含重复的值。
   * 
   * **Validates: Requirements 7.2**
   */
  test('搜索建议不包含重复值', () => {
    fc.assert(
      fc.property(userListArb, searchPrefixArb, (users, prefix) => {
        const suggestions = generateSearchSuggestions(users, prefix);
        const values = suggestions.map(s => s.value.toLowerCase());
        const uniqueValues = new Set(values);
        
        return values.length === uniqueValues.size;
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 20.6：搜索建议关联正确的用户 ID
  // ============================================================================
  
  /**
   * 属性测试：搜索建议用户 ID 关联正确性
   * 
   * 对于任意搜索建议，如果包含 userId，该 ID 应该对应
   * 拥有该用户名或邮箱的用户。
   * 
   * **Validates: Requirements 7.2**
   */
  test('搜索建议关联正确的用户 ID', () => {
    fc.assert(
      fc.property(userListArb, searchPrefixArb, (users, prefix) => {
        const suggestions = generateSearchSuggestions(users, prefix);
        
        return suggestions.every(suggestion => {
          if (!suggestion.userId) {
            return true;
          }
          
          const user = users.find(u => u.id === suggestion.userId);
          if (!user) {
            return false;
          }
          
          // 验证建议值与用户的用户名或邮箱匹配
          return user.username === suggestion.value || user.email === suggestion.value;
        });
      }),
      { numRuns: 100 }
    );
  });
});


// ============================================================================
// Property 21: 筛选条件过滤正确性
// ============================================================================

/**
 * Property 21: 筛选条件过滤正确性
 * 
 * *对于任意* 角色或状态筛选条件，过滤结果应只包含满足该条件的用户，
 * 组合筛选时应满足所有条件。
 * 
 * **Validates: Requirements 7.3, 7.4**
 */
describe('Property 21: 筛选条件过滤正确性', () => {
  // ============================================================================
  // 属性 21.1：角色筛选结果中的所有用户都应该匹配指定角色
  // ============================================================================
  
  /**
   * 属性测试：角色筛选正确性
   * 
   * 对于任意角色筛选条件和用户列表，过滤结果中的每个用户
   * 都应该具有指定的角色。
   * 
   * **Validates: Requirements 7.3**
   */
  test('角色筛选结果中的所有用户都应该匹配指定角色', () => {
    fc.assert(
      fc.property(userListArb, userRoleArb, (users, role) => {
        const filters: FilterOptions = { role };
        const results = filterUsers(users, filters);
        
        // 验证每个结果都匹配角色条件
        return results.every(user => user.role === role);
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 21.2：状态筛选结果中的所有用户都应该匹配指定状态
  // ============================================================================
  
  /**
   * 属性测试：状态筛选正确性
   * 
   * 对于任意状态筛选条件和用户列表，过滤结果中的每个用户
   * 都应该具有指定的激活状态。
   * 
   * **Validates: Requirements 7.4**
   */
  test('状态筛选结果中的所有用户都应该匹配指定状态', () => {
    fc.assert(
      fc.property(userListArb, fc.boolean(), (users, status) => {
        const filters: FilterOptions = { status };
        const results = filterUsers(users, filters);
        
        // 验证每个结果都匹配状态条件
        return results.every(user => user.isActive === status);
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 21.3：组合筛选结果应满足所有条件
  // ============================================================================
  
  /**
   * 属性测试：组合筛选正确性
   * 
   * 对于任意组合筛选条件（搜索关键词 + 角色 + 状态），
   * 过滤结果中的每个用户都应该满足所有指定的条件。
   * 
   * **Validates: Requirements 7.3, 7.4**
   */
  test('组合筛选结果应满足所有条件', () => {
    fc.assert(
      fc.property(
        userListArb,
        fc.option(searchQueryArb, { nil: undefined }),
        fc.option(userRoleArb, { nil: undefined }),
        fc.option(fc.boolean(), { nil: undefined }),
        (users, searchQuery, role, status) => {
          const filters: FilterOptions = {
            searchQuery: searchQuery ?? undefined,
            role: role ?? '',
            status: status ?? '',
          };
          const results = filterUsers(users, filters);
          
          // 验证每个结果都满足所有条件
          return results.every(user => {
            // 检查搜索条件
            if (searchQuery && searchQuery.trim() !== '') {
              const query = searchQuery.toLowerCase().trim();
              const usernameMatch = user.username.toLowerCase().includes(query);
              const emailMatch = user.email.toLowerCase().includes(query);
              if (!usernameMatch && !emailMatch) {
                return false;
              }
            }
            
            // 检查角色条件
            if (role !== undefined && role !== '') {
              if (user.role !== role) {
                return false;
              }
            }
            
            // 检查状态条件
            if (status !== undefined && status !== '') {
              if (user.isActive !== status) {
                return false;
              }
            }
            
            return true;
          });
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 21.4：空筛选条件返回所有用户
  // ============================================================================
  
  /**
   * 属性测试：空筛选返回完整列表
   * 
   * 对于任意用户列表，当所有筛选条件都为空时，
   * 应该返回所有用户。
   * 
   * **Validates: Requirements 7.3, 7.4**
   */
  test('空筛选条件返回所有用户', () => {
    fc.assert(
      fc.property(userListArb, (users) => {
        const emptyFilters: FilterOptions = {
          searchQuery: '',
          role: '',
          status: '',
        };
        const results = filterUsers(users, emptyFilters);
        
        return results.length === users.length;
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 21.5：matchesRoleFilter 与 filterUsers 角色筛选结果一致
  // ============================================================================
  
  /**
   * 属性测试：角色筛选辅助函数一致性
   * 
   * 对于任意用户和角色筛选条件，matchesRoleFilter 的结果
   * 应该与 filterUsers 的角色筛选结果一致。
   * 
   * **Validates: Requirements 7.3**
   */
  test('matchesRoleFilter 与 filterUsers 角色筛选结果一致', () => {
    fc.assert(
      fc.property(
        userListArb,
        fc.option(userRoleArb, { nil: '' as UserRole | '' }),
        (users, role) => {
          const filters: FilterOptions = { role };
          const filterResults = filterUsers(users, filters);
          const filterResultIds = new Set(filterResults.map(u => u.id));
          
          // 验证每个用户的 matchesRoleFilter 结果与 filterUsers 一致
          return users.every(user => {
            const matches = matchesRoleFilter(user, role);
            const inResults = filterResultIds.has(user.id);
            return matches === inResults;
          });
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 21.6：matchesStatusFilter 与 filterUsers 状态筛选结果一致
  // ============================================================================
  
  /**
   * 属性测试：状态筛选辅助函数一致性
   * 
   * 对于任意用户和状态筛选条件，matchesStatusFilter 的结果
   * 应该与 filterUsers 的状态筛选结果一致。
   * 
   * **Validates: Requirements 7.4**
   */
  test('matchesStatusFilter 与 filterUsers 状态筛选结果一致', () => {
    fc.assert(
      fc.property(
        userListArb,
        fc.option(fc.boolean(), { nil: '' as boolean | '' }),
        (users, status) => {
          const filters: FilterOptions = { status };
          const filterResults = filterUsers(users, filters);
          const filterResultIds = new Set(filterResults.map(u => u.id));
          
          // 验证每个用户的 matchesStatusFilter 结果与 filterUsers 一致
          return users.every(user => {
            const matches = matchesStatusFilter(user, status);
            const inResults = filterResultIds.has(user.id);
            return matches === inResults;
          });
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 21.7：筛选结果是原列表的子集
  // ============================================================================
  
  /**
   * 属性测试：筛选结果子集性
   * 
   * 对于任意筛选条件，过滤结果应该是原用户列表的子集，
   * 即结果中的每个用户都应该存在于原列表中。
   * 
   * **Validates: Requirements 7.3, 7.4**
   */
  test('筛选结果是原列表的子集', () => {
    fc.assert(
      fc.property(
        userListArb,
        fc.option(searchQueryArb, { nil: undefined }),
        fc.option(userRoleArb, { nil: undefined }),
        fc.option(fc.boolean(), { nil: undefined }),
        (users, searchQuery, role, status) => {
          const filters: FilterOptions = {
            searchQuery: searchQuery ?? undefined,
            role: role ?? '',
            status: status ?? '',
          };
          const results = filterUsers(users, filters);
          const originalIds = new Set(users.map(u => u.id));
          
          // 验证结果中的每个用户都在原列表中
          return results.every(user => originalIds.has(user.id));
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 21.8：筛选结果不包含不满足条件的用户
  // ============================================================================
  
  /**
   * 属性测试：筛选结果排除性
   * 
   * 对于任意筛选条件，不满足条件的用户不应该出现在结果中。
   * 
   * **Validates: Requirements 7.3, 7.4**
   */
  test('筛选结果不包含不满足条件的用户', () => {
    fc.assert(
      fc.property(
        userListArb,
        fc.option(searchQueryArb, { nil: undefined }),
        fc.option(userRoleArb, { nil: undefined }),
        fc.option(fc.boolean(), { nil: undefined }),
        (users, searchQuery, role, status) => {
          const filters: FilterOptions = {
            searchQuery: searchQuery ?? undefined,
            role: role ?? '',
            status: status ?? '',
          };
          const results = filterUsers(users, filters);
          const resultIds = new Set(results.map(u => u.id));
          
          // 验证不满足条件的用户不在结果中
          return users.every(user => {
            // 检查用户是否满足所有条件
            let shouldBeIncluded = true;
            
            // 检查搜索条件
            if (searchQuery && searchQuery.trim() !== '') {
              const query = searchQuery.toLowerCase().trim();
              const usernameMatch = user.username.toLowerCase().includes(query);
              const emailMatch = user.email.toLowerCase().includes(query);
              if (!usernameMatch && !emailMatch) {
                shouldBeIncluded = false;
              }
            }
            
            // 检查角色条件
            if (shouldBeIncluded && role !== undefined && role !== '') {
              if (user.role !== role) {
                shouldBeIncluded = false;
              }
            }
            
            // 检查状态条件
            if (shouldBeIncluded && status !== undefined && status !== '') {
              if (user.isActive !== status) {
                shouldBeIncluded = false;
              }
            }
            
            const isInResults = resultIds.has(user.id);
            return shouldBeIncluded === isInResults;
          });
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 21.9：筛选操作是幂等的
  // ============================================================================
  
  /**
   * 属性测试：筛选幂等性
   * 
   * 对于任意筛选条件，对同一用户列表多次应用相同的筛选条件，
   * 结果应该相同。
   * 
   * **Validates: Requirements 7.3, 7.4**
   */
  test('筛选操作是幂等的', () => {
    fc.assert(
      fc.property(
        userListArb,
        fc.option(searchQueryArb, { nil: undefined }),
        fc.option(userRoleArb, { nil: undefined }),
        fc.option(fc.boolean(), { nil: undefined }),
        fc.integer({ min: 1, max: 5 }),
        (users, searchQuery, role, status, repeatCount) => {
          const filters: FilterOptions = {
            searchQuery: searchQuery ?? undefined,
            role: role ?? '',
            status: status ?? '',
          };
          
          // 第一次筛选
          const firstResults = filterUsers(users, filters);
          
          // 多次重复筛选
          for (let i = 0; i < repeatCount; i++) {
            const results = filterUsers(users, filters);
            
            // 验证结果数量相同
            if (results.length !== firstResults.length) {
              return false;
            }
            
            // 验证结果内容相同
            const resultIds = new Set(results.map(u => u.id));
            if (!firstResults.every(u => resultIds.has(u.id))) {
              return false;
            }
          }
          
          return true;
        }
      ),
      { numRuns: 100 }
    );
  });
});


// ============================================================================
// Property 22: 筛选标签生成正确性
// ============================================================================

import { generateFilterTags } from '@/lib/userFilters';
import type { FilterCondition } from '@/types/user';

/**
 * Property 22: 筛选标签生成正确性
 * 
 * *对于任意* 筛选条件组合，生成的筛选标签列表应与当前激活的筛选条件一一对应。
 * 
 * **Validates: Requirements 7.5**
 */
describe('Property 22: 筛选标签生成正确性', () => {
  // ============================================================================
  // 辅助生成器
  // ============================================================================
  
  /**
   * 搜索关键词生成器（包括空值和有效值）
   */
  const searchQueryFilterArb = fc.oneof(
    fc.constant(undefined),
    fc.constant(''),
    fc.constant('   '),
    fc.stringMatching(/^[a-zA-Z0-9]{1,20}$/),
    fc.string({ minLength: 1, maxLength: 30 })
  );
  
  /**
   * 角色筛选生成器（包括空值和有效值）
   */
  const roleFilterArb: fc.Arbitrary<UserRole | '' | undefined> = fc.oneof(
    fc.constant(undefined),
    fc.constant('' as const),
    fc.constant('admin' as const),
    fc.constant('user' as const)
  );
  
  /**
   * 状态筛选生成器（包括空值和有效值）
   */
  const statusFilterArb: fc.Arbitrary<boolean | '' | undefined> = fc.oneof(
    fc.constant(undefined),
    fc.constant('' as const),
    fc.constant(true),
    fc.constant(false)
  );
  
  /**
   * 完整筛选选项生成器
   */
  const filterOptionsArb: fc.Arbitrary<FilterOptions> = fc.record({
    searchQuery: fc.option(searchQueryFilterArb, { nil: undefined }),
    role: fc.option(roleFilterArb, { nil: undefined }),
    status: fc.option(statusFilterArb, { nil: undefined }),
  }).map(opts => ({
    searchQuery: opts.searchQuery ?? undefined,
    role: opts.role ?? undefined,
    status: opts.status ?? undefined,
  }));
  
  // ============================================================================
  // 辅助函数
  // ============================================================================
  
  /**
   * 计算激活的筛选条件数量
   */
  function countActiveFilters(filters: FilterOptions): number {
    let count = 0;
    
    // 搜索关键词
    if (filters.searchQuery && filters.searchQuery.trim() !== '') {
      count++;
    }
    
    // 角色筛选
    if (filters.role !== undefined && filters.role !== '') {
      count++;
    }
    
    // 状态筛选
    if (filters.status !== undefined && filters.status !== '') {
      count++;
    }
    
    return count;
  }
  
  /**
   * 检查筛选条件是否激活
   */
  function isFilterActive(filters: FilterOptions, type: 'search' | 'role' | 'status'): boolean {
    switch (type) {
      case 'search':
        return !!(filters.searchQuery && filters.searchQuery.trim() !== '');
      case 'role':
        return filters.role !== undefined && filters.role !== '';
      case 'status':
        return filters.status !== undefined && filters.status !== '';
      default:
        return false;
    }
  }
  
  // ============================================================================
  // 属性 22.1：生成的标签数量应该等于激活的筛选条件数量
  // ============================================================================
  
  /**
   * 属性测试：标签数量与激活条件数量一致
   * 
   * 对于任意筛选条件组合，生成的标签数量应该等于激活的筛选条件数量。
   * 
   * **Validates: Requirements 7.5**
   */
  test('生成的标签数量应该等于激活的筛选条件数量', () => {
    fc.assert(
      fc.property(filterOptionsArb, (filters) => {
        const tags = generateFilterTags(filters);
        const activeCount = countActiveFilters(filters);
        
        return tags.length === activeCount;
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 22.2：每个激活的筛选条件都应该有对应的标签
  // ============================================================================
  
  /**
   * 属性测试：激活条件与标签一一对应
   * 
   * 对于任意筛选条件组合，每个激活的筛选条件都应该有对应类型的标签。
   * 
   * **Validates: Requirements 7.5**
   */
  test('每个激活的筛选条件都应该有对应的标签', () => {
    fc.assert(
      fc.property(filterOptionsArb, (filters) => {
        const tags = generateFilterTags(filters);
        const tagTypes = new Set(tags.map(t => t.type));
        
        // 检查搜索条件
        const searchActive = isFilterActive(filters, 'search');
        const hasSearchTag = tagTypes.has('search');
        if (searchActive !== hasSearchTag) {
          return false;
        }
        
        // 检查角色条件
        const roleActive = isFilterActive(filters, 'role');
        const hasRoleTag = tagTypes.has('role');
        if (roleActive !== hasRoleTag) {
          return false;
        }
        
        // 检查状态条件
        const statusActive = isFilterActive(filters, 'status');
        const hasStatusTag = tagTypes.has('status');
        if (statusActive !== hasStatusTag) {
          return false;
        }
        
        return true;
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 22.3：空筛选条件不应该生成标签
  // ============================================================================
  
  /**
   * 属性测试：空筛选条件无标签
   * 
   * 对于空筛选条件（所有条件都为空或未定义），不应该生成任何标签。
   * 
   * **Validates: Requirements 7.5**
   */
  test('空筛选条件不应该生成标签', () => {
    fc.assert(
      fc.property(
        fc.constantFrom(
          {},
          { searchQuery: '' },
          { searchQuery: '   ' },
          { role: '' as const },
          { status: '' as const },
          { searchQuery: '', role: '' as const, status: '' as const },
          { searchQuery: '   ', role: '' as const, status: '' as const },
          { searchQuery: undefined, role: undefined, status: undefined },
        ),
        (emptyFilters: FilterOptions) => {
          const tags = generateFilterTags(emptyFilters);
          return tags.length === 0;
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 22.4：标签的类型应该与筛选条件类型一致
  // ============================================================================
  
  /**
   * 属性测试：标签类型正确性
   * 
   * 对于任意筛选条件组合，生成的标签类型应该只包含 'search'、'role'、'status' 三种。
   * 
   * **Validates: Requirements 7.5**
   */
  test('标签的类型应该与筛选条件类型一致', () => {
    fc.assert(
      fc.property(filterOptionsArb, (filters) => {
        const tags = generateFilterTags(filters);
        const validTypes = new Set(['search', 'role', 'status']);
        
        // 验证所有标签类型都是有效的
        return tags.every(tag => validTypes.has(tag.type));
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 22.5：标签值应该与筛选条件值一致
  // ============================================================================
  
  /**
   * 属性测试：标签值正确性
   * 
   * 对于任意筛选条件组合，生成的标签值应该与对应的筛选条件值一致。
   * 
   * **Validates: Requirements 7.5**
   */
  test('标签值应该与筛选条件值一致', () => {
    fc.assert(
      fc.property(filterOptionsArb, (filters) => {
        const tags = generateFilterTags(filters);
        
        for (const tag of tags) {
          switch (tag.type) {
            case 'search':
              // 搜索标签值应该是去除空白后的搜索关键词
              if (tag.value !== filters.searchQuery?.trim()) {
                return false;
              }
              break;
            case 'role':
              // 角色标签值应该是角色值
              if (tag.value !== filters.role) {
                return false;
              }
              break;
            case 'status':
              // 状态标签值应该是状态值的字符串形式
              if (tag.value !== String(filters.status)) {
                return false;
              }
              break;
          }
        }
        
        return true;
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 22.6：标签应该包含可读的显示标签
  // ============================================================================
  
  /**
   * 属性测试：标签显示文本非空
   * 
   * 对于任意筛选条件组合，生成的每个标签都应该有非空的显示标签。
   * 
   * **Validates: Requirements 7.5**
   */
  test('标签应该包含可读的显示标签', () => {
    fc.assert(
      fc.property(filterOptionsArb, (filters) => {
        const tags = generateFilterTags(filters);
        
        // 验证每个标签都有非空的显示标签
        return tags.every(tag => {
          return typeof tag.label === 'string' && tag.label.trim().length > 0;
        });
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 22.7：标签不应该重复
  // ============================================================================
  
  /**
   * 属性测试：标签唯一性
   * 
   * 对于任意筛选条件组合，生成的标签列表中不应该有重复的类型。
   * 
   * **Validates: Requirements 7.5**
   */
  test('标签不应该重复', () => {
    fc.assert(
      fc.property(filterOptionsArb, (filters) => {
        const tags = generateFilterTags(filters);
        const types = tags.map(t => t.type);
        const uniqueTypes = new Set(types);
        
        // 标签类型应该唯一
        return types.length === uniqueTypes.size;
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 22.8：标签生成是幂等的
  // ============================================================================
  
  /**
   * 属性测试：标签生成幂等性
   * 
   * 对于任意筛选条件组合，多次调用 generateFilterTags 应该返回相同的结果。
   * 
   * **Validates: Requirements 7.5**
   */
  test('标签生成是幂等的', () => {
    fc.assert(
      fc.property(
        filterOptionsArb,
        fc.integer({ min: 2, max: 5 }),
        (filters, repeatCount) => {
          const firstTags = generateFilterTags(filters);
          
          for (let i = 0; i < repeatCount; i++) {
            const tags = generateFilterTags(filters);
            
            // 验证标签数量相同
            if (tags.length !== firstTags.length) {
              return false;
            }
            
            // 验证标签内容相同
            for (let j = 0; j < tags.length; j++) {
              if (tags[j].type !== firstTags[j].type ||
                  tags[j].value !== firstTags[j].value ||
                  tags[j].label !== firstTags[j].label) {
                return false;
              }
            }
          }
          
          return true;
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 22.9：角色标签应该包含正确的角色显示名称
  // ============================================================================
  
  /**
   * 属性测试：角色标签显示名称正确性
   * 
   * 对于任意角色筛选条件，生成的角色标签应该包含正确的中文显示名称。
   * 
   * **Validates: Requirements 7.5**
   */
  test('角色标签应该包含正确的角色显示名称', () => {
    const roleLabels: Record<UserRole, string> = {
      admin: '管理员',
      power: '高级用户',
      user: '普通用户',
      guest: '访客',
    };
    
    fc.assert(
      fc.property(
        fc.constantFrom('admin' as const, 'user' as const),
        (role) => {
          const filters: FilterOptions = { role };
          const tags = generateFilterTags(filters);
          const roleTag = tags.find(t => t.type === 'role');
          
          if (!roleTag) {
            return false;
          }
          
          // 验证标签包含正确的角色显示名称
          return roleTag.label.includes(roleLabels[role]);
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 22.10：状态标签应该包含正确的状态显示名称
  // ============================================================================
  
  /**
   * 属性测试：状态标签显示名称正确性
   * 
   * 对于任意状态筛选条件，生成的状态标签应该包含正确的中文显示名称。
   * 
   * **Validates: Requirements 7.5**
   */
  test('状态标签应该包含正确的状态显示名称', () => {
    const statusLabels: Record<string, string> = {
      true: '激活',
      false: '禁用',
    };
    
    fc.assert(
      fc.property(fc.boolean(), (status) => {
        const filters: FilterOptions = { status };
        const tags = generateFilterTags(filters);
        const statusTag = tags.find(t => t.type === 'status');
        
        if (!statusTag) {
          return false;
        }
        
        // 验证标签包含正确的状态显示名称
        return statusTag.label.includes(statusLabels[String(status)]);
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 22.11：搜索标签应该包含搜索关键词
  // ============================================================================
  
  /**
   * 属性测试：搜索标签内容正确性
   * 
   * 对于任意非空搜索关键词，生成的搜索标签应该包含该关键词。
   * 
   * **Validates: Requirements 7.5**
   */
  test('搜索标签应该包含搜索关键词', () => {
    fc.assert(
      fc.property(
        fc.stringMatching(/^[a-zA-Z0-9]{1,20}$/),
        (searchQuery) => {
          const filters: FilterOptions = { searchQuery };
          const tags = generateFilterTags(filters);
          const searchTag = tags.find(t => t.type === 'search');
          
          if (!searchTag) {
            return false;
          }
          
          // 验证标签包含搜索关键词
          return searchTag.label.includes(searchQuery.trim());
        }
      ),
      { numRuns: 100 }
    );
  });
});
