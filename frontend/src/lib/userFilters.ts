/**
 * 用户过滤和搜索工具函数
 * 
 * 实现用户列表的搜索、筛选和建议功能
 * Requirements: 7.1, 7.2, 7.3, 7.4, 7.5
 */

import type { FilterCondition, UserListItem, UserRole, UserSearchSuggestion } from '@/types/user';

/**
 * 筛选选项接口
 */
export interface FilterOptions {
  /** 搜索关键词 */
  searchQuery?: string;
  /** 角色筛选 */
  role?: UserRole | '';
  /** 状态筛选（true=激活, false=禁用, ''=全部） */
  status?: boolean | '';
}

/**
 * 过滤用户列表
 * 
 * 支持按搜索关键词、角色、状态进行组合筛选
 * 
 * @param users - 用户列表
 * @param filters - 筛选选项
 * @returns 过滤后的用户列表
 * 
 * Requirements: 7.1, 7.3, 7.4
 */
export function filterUsers(
  users: UserListItem[],
  filters: FilterOptions
): UserListItem[] {
  const { searchQuery, role, status } = filters;
  
  return users.filter((user) => {
    // 搜索关键词过滤（用户名、邮箱模糊匹配）
    if (searchQuery && searchQuery.trim() !== '') {
      const query = searchQuery.toLowerCase().trim();
      const usernameMatch = user.username.toLowerCase().includes(query);
      const emailMatch = user.email.toLowerCase().includes(query);
      
      if (!usernameMatch && !emailMatch) {
        return false;
      }
    }
    
    // 角色筛选
    if (role !== undefined && role !== '') {
      if (user.role !== role) {
        return false;
      }
    }
    
    // 状态筛选
    if (status !== undefined && status !== '') {
      if (user.isActive !== status) {
        return false;
      }
    }
    
    return true;
  });
}

/**
 * 搜索用户
 * 
 * 支持用户名和邮箱的模糊匹配，大小写不敏感
 * 
 * @param users - 用户列表
 * @param query - 搜索关键词
 * @returns 匹配的用户列表
 * 
 * Requirements: 7.1
 */
export function searchUsers(
  users: UserListItem[],
  query: string
): UserListItem[] {
  // 空查询返回所有用户
  if (!query || query.trim() === '') {
    return users;
  }
  
  const normalizedQuery = query.toLowerCase().trim();
  
  return users.filter((user) => {
    const usernameMatch = user.username.toLowerCase().includes(normalizedQuery);
    const emailMatch = user.email.toLowerCase().includes(normalizedQuery);
    
    return usernameMatch || emailMatch;
  });
}

/**
 * 生成搜索建议
 * 
 * 根据输入前缀生成搜索建议，返回匹配的用户名和邮箱建议
 * 
 * @param users - 用户列表
 * @param query - 输入的搜索前缀
 * @param maxSuggestions - 最大建议数量，默认 10
 * @returns 搜索建议列表
 * 
 * Requirements: 7.2
 */
export function generateSearchSuggestions(
  users: UserListItem[],
  query: string,
  maxSuggestions: number = 10
): UserSearchSuggestion[] {
  // 空查询不返回建议
  if (!query || query.trim() === '') {
    return [];
  }
  
  const normalizedQuery = query.toLowerCase().trim();
  const suggestions: UserSearchSuggestion[] = [];
  const seenValues = new Set<string>();
  
  for (const user of users) {
    // 检查是否已达到最大建议数量
    if (suggestions.length >= maxSuggestions) {
      break;
    }
    
    // 用户名匹配（前缀匹配）
    const usernameLower = user.username.toLowerCase();
    if (usernameLower.startsWith(normalizedQuery) && !seenValues.has(usernameLower)) {
      seenValues.add(usernameLower);
      suggestions.push({
        type: 'user',
        value: user.username,
        label: user.username,
        userId: user.id,
      });
    }
    
    // 检查是否已达到最大建议数量
    if (suggestions.length >= maxSuggestions) {
      break;
    }
    
    // 邮箱匹配（前缀匹配）
    const emailLower = user.email.toLowerCase();
    if (emailLower.startsWith(normalizedQuery) && !seenValues.has(emailLower)) {
      seenValues.add(emailLower);
      suggestions.push({
        type: 'email',
        value: user.email,
        label: user.email,
        userId: user.id,
      });
    }
  }
  
  return suggestions;
}

/**
 * 检查用户是否匹配搜索条件
 * 
 * @param user - 用户对象
 * @param query - 搜索关键词
 * @returns 是否匹配
 */
export function matchesSearchQuery(
  user: UserListItem,
  query: string
): boolean {
  if (!query || query.trim() === '') {
    return true;
  }
  
  const normalizedQuery = query.toLowerCase().trim();
  const usernameMatch = user.username.toLowerCase().includes(normalizedQuery);
  const emailMatch = user.email.toLowerCase().includes(normalizedQuery);
  
  return usernameMatch || emailMatch;
}

/**
 * 检查用户是否匹配角色筛选
 * 
 * @param user - 用户对象
 * @param role - 角色筛选条件
 * @returns 是否匹配
 */
export function matchesRoleFilter(
  user: UserListItem,
  role: UserRole | '' | undefined
): boolean {
  if (role === undefined || role === '') {
    return true;
  }
  
  return user.role === role;
}

/**
 * 检查用户是否匹配状态筛选
 * 
 * @param user - 用户对象
 * @param status - 状态筛选条件
 * @returns 是否匹配
 */
export function matchesStatusFilter(
  user: UserListItem,
  status: boolean | '' | undefined
): boolean {
  if (status === undefined || status === '') {
    return true;
  }
  
  return user.isActive === status;
}


/**
 * 角色显示名称映射
 */
const ROLE_LABELS: Record<UserRole, string> = {
  admin: '管理员',
  power: '高级用户',
  user: '普通用户',
  guest: '访客',
};

/**
 * 状态显示名称映射
 */
const STATUS_LABELS: Record<string, string> = {
  true: '激活',
  false: '禁用',
};

/**
 * 生成筛选标签
 * 
 * 根据当前筛选条件生成标签列表，用于展示当前激活的筛选条件
 * 每个标签包含类型、值和显示标签，支持单独移除
 * 
 * @param filters - 筛选选项
 * @returns 筛选条件标签列表
 * 
 * Requirements: 7.5
 */
export function generateFilterTags(filters: FilterOptions): FilterCondition[] {
  const tags: FilterCondition[] = [];
  
  // 搜索关键词标签
  if (filters.searchQuery && filters.searchQuery.trim() !== '') {
    const trimmedQuery = filters.searchQuery.trim();
    tags.push({
      type: 'search',
      value: trimmedQuery,
      label: `搜索: ${trimmedQuery}`,
    });
  }
  
  // 角色筛选标签
  if (filters.role !== undefined && filters.role !== '') {
    const roleLabel = ROLE_LABELS[filters.role] || filters.role;
    tags.push({
      type: 'role',
      value: filters.role,
      label: `角色: ${roleLabel}`,
    });
  }
  
  // 状态筛选标签
  if (filters.status !== undefined && filters.status !== '') {
    const statusValue = String(filters.status);
    const statusLabel = STATUS_LABELS[statusValue] || statusValue;
    tags.push({
      type: 'status',
      value: statusValue,
      label: `状态: ${statusLabel}`,
    });
  }
  
  return tags;
}
