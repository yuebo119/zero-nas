/**
 * 用户过滤和搜索工具函数单元测试
 * 
 * 测试 filterUsers、searchUsers、generateSearchSuggestions 函数
 * Requirements: 7.1, 7.2, 7.3, 7.4
 */
import {
  filterUsers,
  searchUsers,
  generateSearchSuggestions,
  generateFilterTags,
  matchesSearchQuery,
  matchesRoleFilter,
  matchesStatusFilter,
  type FilterOptions,
} from '@/lib/userFilters';
import type { UserListItem } from '@/types/user';

// 测试用户数据
const mockUsers: UserListItem[] = [
  {
    id: '1',
    username: 'admin',
    email: 'admin@example.com',
    role: 'admin',
    storageQuota: 10737418240, // 10GB
    storageUsed: 5368709120, // 5GB
    storageUsagePercent: 50,
    isActive: true,
    createdAt: '2024-01-01T00:00:00Z',
  },
  {
    id: '2',
    username: 'john_doe',
    email: 'john@example.com',
    role: 'user',
    storageQuota: 5368709120, // 5GB
    storageUsed: 1073741824, // 1GB
    storageUsagePercent: 20,
    isActive: true,
    createdAt: '2024-01-02T00:00:00Z',
  },
  {
    id: '3',
    username: 'jane_smith',
    email: 'jane@example.com',
    role: 'user',
    storageQuota: 5368709120, // 5GB
    storageUsed: 2147483648, // 2GB
    storageUsagePercent: 40,
    isActive: false,
    createdAt: '2024-01-03T00:00:00Z',
  },
  {
    id: '4',
    username: 'bob_admin',
    email: 'bob@admin.org',
    role: 'admin',
    storageQuota: 10737418240, // 10GB
    storageUsed: 0,
    storageUsagePercent: 0,
    isActive: true,
    createdAt: '2024-01-04T00:00:00Z',
  },
  {
    id: '5',
    username: 'alice',
    email: 'alice@test.com',
    role: 'user',
    storageQuota: 5368709120, // 5GB
    storageUsed: 4294967296, // 4GB
    storageUsagePercent: 80,
    isActive: false,
    createdAt: '2024-01-05T00:00:00Z',
  },
];

describe('filterUsers', () => {
  describe('搜索关键词过滤', () => {
    it('应该按用户名模糊匹配过滤', () => {
      const result = filterUsers(mockUsers, { searchQuery: 'admin' });
      
      expect(result).toHaveLength(2);
      expect(result.map(u => u.username)).toContain('admin');
      expect(result.map(u => u.username)).toContain('bob_admin');
    });

    it('应该按邮箱模糊匹配过滤', () => {
      const result = filterUsers(mockUsers, { searchQuery: 'example.com' });
      
      expect(result).toHaveLength(3);
      expect(result.map(u => u.email)).toContain('admin@example.com');
      expect(result.map(u => u.email)).toContain('john@example.com');
      expect(result.map(u => u.email)).toContain('jane@example.com');
    });

    it('应该大小写不敏感', () => {
      const result = filterUsers(mockUsers, { searchQuery: 'ADMIN' });
      
      expect(result).toHaveLength(2);
    });

    it('空搜索关键词应该返回所有用户', () => {
      const result = filterUsers(mockUsers, { searchQuery: '' });
      
      expect(result).toHaveLength(mockUsers.length);
    });

    it('空格搜索关键词应该返回所有用户', () => {
      const result = filterUsers(mockUsers, { searchQuery: '   ' });
      
      expect(result).toHaveLength(mockUsers.length);
    });

    it('无匹配结果应该返回空数组', () => {
      const result = filterUsers(mockUsers, { searchQuery: 'nonexistent' });
      
      expect(result).toHaveLength(0);
    });
  });

  describe('角色筛选', () => {
    it('应该按管理员角色筛选', () => {
      const result = filterUsers(mockUsers, { role: 'admin' });
      
      expect(result).toHaveLength(2);
      expect(result.every(u => u.role === 'admin')).toBe(true);
    });

    it('应该按普通用户角色筛选', () => {
      const result = filterUsers(mockUsers, { role: 'user' });
      
      expect(result).toHaveLength(3);
      expect(result.every(u => u.role === 'user')).toBe(true);
    });

    it('空角色筛选应该返回所有用户', () => {
      const result = filterUsers(mockUsers, { role: '' });
      
      expect(result).toHaveLength(mockUsers.length);
    });

    it('undefined 角色筛选应该返回所有用户', () => {
      const result = filterUsers(mockUsers, { role: undefined });
      
      expect(result).toHaveLength(mockUsers.length);
    });
  });

  describe('状态筛选', () => {
    it('应该筛选激活用户', () => {
      const result = filterUsers(mockUsers, { status: true });
      
      expect(result).toHaveLength(3);
      expect(result.every(u => u.isActive === true)).toBe(true);
    });

    it('应该筛选禁用用户', () => {
      const result = filterUsers(mockUsers, { status: false });
      
      expect(result).toHaveLength(2);
      expect(result.every(u => u.isActive === false)).toBe(true);
    });

    it('空状态筛选应该返回所有用户', () => {
      const result = filterUsers(mockUsers, { status: '' });
      
      expect(result).toHaveLength(mockUsers.length);
    });

    it('undefined 状态筛选应该返回所有用户', () => {
      const result = filterUsers(mockUsers, { status: undefined });
      
      expect(result).toHaveLength(mockUsers.length);
    });
  });

  describe('组合筛选', () => {
    it('应该支持搜索 + 角色组合筛选', () => {
      const result = filterUsers(mockUsers, {
        searchQuery: 'admin',
        role: 'admin',
      });
      
      expect(result).toHaveLength(2);
      expect(result.every(u => u.role === 'admin')).toBe(true);
    });

    it('应该支持搜索 + 状态组合筛选', () => {
      const result = filterUsers(mockUsers, {
        searchQuery: 'example.com',
        status: true,
      });
      
      expect(result).toHaveLength(2);
      expect(result.every(u => u.isActive === true)).toBe(true);
    });

    it('应该支持角色 + 状态组合筛选', () => {
      const result = filterUsers(mockUsers, {
        role: 'user',
        status: false,
      });
      
      expect(result).toHaveLength(2);
      expect(result.every(u => u.role === 'user' && u.isActive === false)).toBe(true);
    });

    it('应该支持三个条件组合筛选', () => {
      const result = filterUsers(mockUsers, {
        searchQuery: 'example.com',
        role: 'user',
        status: true,
      });
      
      expect(result).toHaveLength(1);
      expect(result[0].username).toBe('john_doe');
    });

    it('组合筛选无匹配结果应该返回空数组', () => {
      const result = filterUsers(mockUsers, {
        searchQuery: 'admin',
        role: 'user',
      });
      
      expect(result).toHaveLength(0);
    });
  });

  describe('边界情况', () => {
    it('空用户列表应该返回空数组', () => {
      const result = filterUsers([], { searchQuery: 'test' });
      
      expect(result).toHaveLength(0);
    });

    it('无筛选条件应该返回所有用户', () => {
      const result = filterUsers(mockUsers, {});
      
      expect(result).toHaveLength(mockUsers.length);
    });
  });
});

describe('searchUsers', () => {
  it('应该按用户名模糊匹配', () => {
    const result = searchUsers(mockUsers, 'john');
    
    expect(result).toHaveLength(1);
    expect(result[0].username).toBe('john_doe');
  });

  it('应该按邮箱模糊匹配', () => {
    const result = searchUsers(mockUsers, '@test.com');
    
    expect(result).toHaveLength(1);
    expect(result[0].email).toBe('alice@test.com');
  });

  it('应该大小写不敏感', () => {
    const result = searchUsers(mockUsers, 'JOHN');
    
    expect(result).toHaveLength(1);
    expect(result[0].username).toBe('john_doe');
  });

  it('空查询应该返回所有用户', () => {
    const result = searchUsers(mockUsers, '');
    
    expect(result).toHaveLength(mockUsers.length);
  });

  it('空格查询应该返回所有用户', () => {
    const result = searchUsers(mockUsers, '   ');
    
    expect(result).toHaveLength(mockUsers.length);
  });

  it('无匹配结果应该返回空数组', () => {
    const result = searchUsers(mockUsers, 'xyz123');
    
    expect(result).toHaveLength(0);
  });

  it('应该同时匹配用户名和邮箱', () => {
    // 'admin' 同时出现在用户名和邮箱中
    const result = searchUsers(mockUsers, 'admin');
    
    expect(result).toHaveLength(2);
  });
});

describe('generateSearchSuggestions', () => {
  it('应该生成用户名前缀匹配的建议', () => {
    const result = generateSearchSuggestions(mockUsers, 'ad');
    
    expect(result.length).toBeGreaterThan(0);
    expect(result.some(s => s.type === 'user' && s.value === 'admin')).toBe(true);
  });

  it('应该生成邮箱前缀匹配的建议', () => {
    const result = generateSearchSuggestions(mockUsers, 'alice');
    
    expect(result.length).toBeGreaterThan(0);
    expect(result.some(s => s.type === 'email' && s.value === 'alice@test.com')).toBe(true);
  });

  it('应该大小写不敏感', () => {
    const result = generateSearchSuggestions(mockUsers, 'AD');
    
    expect(result.length).toBeGreaterThan(0);
    expect(result.some(s => s.value.toLowerCase().startsWith('ad'))).toBe(true);
  });

  it('空查询应该返回空数组', () => {
    const result = generateSearchSuggestions(mockUsers, '');
    
    expect(result).toHaveLength(0);
  });

  it('空格查询应该返回空数组', () => {
    const result = generateSearchSuggestions(mockUsers, '   ');
    
    expect(result).toHaveLength(0);
  });

  it('无匹配结果应该返回空数组', () => {
    const result = generateSearchSuggestions(mockUsers, 'xyz123');
    
    expect(result).toHaveLength(0);
  });

  it('应该限制最大建议数量', () => {
    const result = generateSearchSuggestions(mockUsers, 'a', 2);
    
    expect(result.length).toBeLessThanOrEqual(2);
  });

  it('建议应该包含用户 ID', () => {
    const result = generateSearchSuggestions(mockUsers, 'admin');
    
    expect(result.length).toBeGreaterThan(0);
    expect(result[0].userId).toBeDefined();
  });

  it('应该避免重复建议', () => {
    const result = generateSearchSuggestions(mockUsers, 'a');
    const values = result.map(s => s.value.toLowerCase());
    const uniqueValues = new Set(values);
    
    expect(values.length).toBe(uniqueValues.size);
  });
});

describe('matchesSearchQuery', () => {
  const user = mockUsers[0]; // admin

  it('应该匹配用户名', () => {
    expect(matchesSearchQuery(user, 'admin')).toBe(true);
  });

  it('应该匹配邮箱', () => {
    expect(matchesSearchQuery(user, 'example.com')).toBe(true);
  });

  it('应该大小写不敏感', () => {
    expect(matchesSearchQuery(user, 'ADMIN')).toBe(true);
  });

  it('空查询应该返回 true', () => {
    expect(matchesSearchQuery(user, '')).toBe(true);
  });

  it('不匹配应该返回 false', () => {
    expect(matchesSearchQuery(user, 'xyz')).toBe(false);
  });
});

describe('matchesRoleFilter', () => {
  const adminUser = mockUsers[0];
  const normalUser = mockUsers[1];

  it('应该匹配管理员角色', () => {
    expect(matchesRoleFilter(adminUser, 'admin')).toBe(true);
    expect(matchesRoleFilter(normalUser, 'admin')).toBe(false);
  });

  it('应该匹配普通用户角色', () => {
    expect(matchesRoleFilter(normalUser, 'user')).toBe(true);
    expect(matchesRoleFilter(adminUser, 'user')).toBe(false);
  });

  it('空角色应该返回 true', () => {
    expect(matchesRoleFilter(adminUser, '')).toBe(true);
    expect(matchesRoleFilter(normalUser, '')).toBe(true);
  });

  it('undefined 角色应该返回 true', () => {
    expect(matchesRoleFilter(adminUser, undefined)).toBe(true);
  });
});

describe('matchesStatusFilter', () => {
  const activeUser = mockUsers[0];
  const inactiveUser = mockUsers[2];

  it('应该匹配激活状态', () => {
    expect(matchesStatusFilter(activeUser, true)).toBe(true);
    expect(matchesStatusFilter(inactiveUser, true)).toBe(false);
  });

  it('应该匹配禁用状态', () => {
    expect(matchesStatusFilter(inactiveUser, false)).toBe(true);
    expect(matchesStatusFilter(activeUser, false)).toBe(false);
  });

  it('空状态应该返回 true', () => {
    expect(matchesStatusFilter(activeUser, '')).toBe(true);
    expect(matchesStatusFilter(inactiveUser, '')).toBe(true);
  });

  it('undefined 状态应该返回 true', () => {
    expect(matchesStatusFilter(activeUser, undefined)).toBe(true);
  });
});


describe('generateFilterTags', () => {
  describe('搜索关键词标签', () => {
    it('应该为搜索关键词生成标签', () => {
      const result = generateFilterTags({ searchQuery: 'admin' });
      
      expect(result).toHaveLength(1);
      expect(result[0]).toEqual({
        type: 'search',
        value: 'admin',
        label: '搜索: admin',
      });
    });

    it('应该去除搜索关键词两端空格', () => {
      const result = generateFilterTags({ searchQuery: '  admin  ' });
      
      expect(result).toHaveLength(1);
      expect(result[0].value).toBe('admin');
      expect(result[0].label).toBe('搜索: admin');
    });

    it('空搜索关键词不应该生成标签', () => {
      const result = generateFilterTags({ searchQuery: '' });
      
      expect(result).toHaveLength(0);
    });

    it('纯空格搜索关键词不应该生成标签', () => {
      const result = generateFilterTags({ searchQuery: '   ' });
      
      expect(result).toHaveLength(0);
    });
  });

  describe('角色筛选标签', () => {
    it('应该为管理员角色生成标签', () => {
      const result = generateFilterTags({ role: 'admin' });
      
      expect(result).toHaveLength(1);
      expect(result[0]).toEqual({
        type: 'role',
        value: 'admin',
        label: '角色: 管理员',
      });
    });

    it('应该为普通用户角色生成标签', () => {
      const result = generateFilterTags({ role: 'user' });
      
      expect(result).toHaveLength(1);
      expect(result[0]).toEqual({
        type: 'role',
        value: 'user',
        label: '角色: 普通用户',
      });
    });

    it('空角色筛选不应该生成标签', () => {
      const result = generateFilterTags({ role: '' });
      
      expect(result).toHaveLength(0);
    });

    it('undefined 角色筛选不应该生成标签', () => {
      const result = generateFilterTags({ role: undefined });
      
      expect(result).toHaveLength(0);
    });
  });

  describe('状态筛选标签', () => {
    it('应该为激活状态生成标签', () => {
      const result = generateFilterTags({ status: true });
      
      expect(result).toHaveLength(1);
      expect(result[0]).toEqual({
        type: 'status',
        value: 'true',
        label: '状态: 激活',
      });
    });

    it('应该为禁用状态生成标签', () => {
      const result = generateFilterTags({ status: false });
      
      expect(result).toHaveLength(1);
      expect(result[0]).toEqual({
        type: 'status',
        value: 'false',
        label: '状态: 禁用',
      });
    });

    it('空状态筛选不应该生成标签', () => {
      const result = generateFilterTags({ status: '' });
      
      expect(result).toHaveLength(0);
    });

    it('undefined 状态筛选不应该生成标签', () => {
      const result = generateFilterTags({ status: undefined });
      
      expect(result).toHaveLength(0);
    });
  });

  describe('组合筛选标签', () => {
    it('应该为多个筛选条件生成多个标签', () => {
      const result = generateFilterTags({
        searchQuery: 'test',
        role: 'admin',
        status: true,
      });
      
      expect(result).toHaveLength(3);
      expect(result.find(t => t.type === 'search')).toEqual({
        type: 'search',
        value: 'test',
        label: '搜索: test',
      });
      expect(result.find(t => t.type === 'role')).toEqual({
        type: 'role',
        value: 'admin',
        label: '角色: 管理员',
      });
      expect(result.find(t => t.type === 'status')).toEqual({
        type: 'status',
        value: 'true',
        label: '状态: 激活',
      });
    });

    it('应该按顺序生成标签：搜索、角色、状态', () => {
      const result = generateFilterTags({
        searchQuery: 'test',
        role: 'user',
        status: false,
      });
      
      expect(result).toHaveLength(3);
      expect(result[0].type).toBe('search');
      expect(result[1].type).toBe('role');
      expect(result[2].type).toBe('status');
    });

    it('部分筛选条件为空时只生成有效标签', () => {
      const result = generateFilterTags({
        searchQuery: '',
        role: 'admin',
        status: '',
      });
      
      expect(result).toHaveLength(1);
      expect(result[0].type).toBe('role');
    });
  });

  describe('边界情况', () => {
    it('空筛选条件应该返回空数组', () => {
      const result = generateFilterTags({});
      
      expect(result).toHaveLength(0);
    });

    it('所有筛选条件为空应该返回空数组', () => {
      const result = generateFilterTags({
        searchQuery: '',
        role: '',
        status: '',
      });
      
      expect(result).toHaveLength(0);
    });
  });
});
