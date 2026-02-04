'use client';

import { useState, useCallback, useRef, useEffect } from 'react';
import { Search, X, ChevronDown } from 'lucide-react';
import { Input } from '@/components/ui/input';
import { Button } from '@/components/ui/button';
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu';
import {
  Popover,
  PopoverContent,
  PopoverTrigger,
} from '@/components/ui/popover';
import { cn } from '@/lib/utils';
import { ViewModeToggle } from './ViewModeToggle';
import { FilterTagList } from './FilterTag';
import { generateFilterTags, generateSearchSuggestions } from '@/lib/userFilters';
import type { UserRole, UserViewMode, UserListItem, FilterCondition, UserSearchSuggestion } from '@/types/user';

/**
 * 搜索筛选栏组件 Props
 */
interface SearchFilterBarProps {
  /** 搜索关键词 */
  searchQuery: string;
  /** 搜索关键词变更回调 */
  onSearchChange: (query: string) => void;
  /** 角色筛选 */
  roleFilter: UserRole | '';
  /** 角色筛选变更回调 */
  onRoleFilterChange: (role: UserRole | '') => void;
  /** 状态筛选 */
  statusFilter: boolean | '';
  /** 状态筛选变更回调 */
  onStatusFilterChange: (status: boolean | '') => void;
  /** 视图模式 */
  viewMode: UserViewMode;
  /** 视图模式变更回调 */
  onViewModeChange: (mode: UserViewMode) => void;
  /** 清除所有筛选条件回调 */
  onClearFilters: () => void;
  /** 用户列表（用于搜索建议） */
  users?: UserListItem[];
  /** 自定义类名 */
  className?: string;
}

/**
 * 角色选项
 */
const ROLE_OPTIONS: Array<{ value: UserRole | ''; label: string }> = [
  { value: '', label: '全部角色' },
  { value: 'admin', label: '管理员' },
  { value: 'user', label: '普通用户' },
];

/**
 * 状态选项
 */
const STATUS_OPTIONS: Array<{ value: boolean | ''; label: string }> = [
  { value: '', label: '全部状态' },
  { value: true, label: '激活' },
  { value: false, label: '禁用' },
];

/**
 * 搜索筛选栏组件
 * 
 * 包含搜索输入框（带自动补全）、角色筛选、状态筛选、视图切换按钮
 * 支持筛选标签展示和单独移除
 * 
 * Requirements: 7.1, 7.2, 7.3, 7.4, 7.5, 7.6
 */
export function SearchFilterBar({
  searchQuery,
  onSearchChange,
  roleFilter,
  onRoleFilterChange,
  statusFilter,
  onStatusFilterChange,
  viewMode,
  onViewModeChange,
  onClearFilters,
  users = [],
  className,
}: SearchFilterBarProps) {
  // 搜索建议弹出框状态
  const [searchOpen, setSearchOpen] = useState(false);
  const [suggestions, setSuggestions] = useState<UserSearchSuggestion[]>([]);
  const inputRef = useRef<HTMLInputElement>(null);

  // 生成筛选标签
  const filterTags = generateFilterTags({
    searchQuery,
    role: roleFilter,
    status: statusFilter,
  });

  // 处理搜索输入变化
  const handleSearchInputChange = useCallback(
    (value: string) => {
      onSearchChange(value);
      // 生成搜索建议
      if (value.trim()) {
        const newSuggestions = generateSearchSuggestions(users, value, 5);
        setSuggestions(newSuggestions);
        setSearchOpen(newSuggestions.length > 0);
      } else {
        setSuggestions([]);
        setSearchOpen(false);
      }
    },
    [onSearchChange, users]
  );

  // 处理选择搜索建议
  const handleSelectSuggestion = useCallback(
    (suggestion: UserSearchSuggestion) => {
      onSearchChange(suggestion.value);
      setSearchOpen(false);
      setSuggestions([]);
    },
    [onSearchChange]
  );

  // 清除搜索
  const handleClearSearch = useCallback(() => {
    onSearchChange('');
    setSuggestions([]);
    setSearchOpen(false);
    inputRef.current?.focus();
  }, [onSearchChange]);

  // 处理移除单个筛选标签
  const handleRemoveFilter = useCallback(
    (filter: FilterCondition) => {
      switch (filter.type) {
        case 'search':
          onSearchChange('');
          break;
        case 'role':
          onRoleFilterChange('');
          break;
        case 'status':
          onStatusFilterChange('');
          break;
      }
    },
    [onSearchChange, onRoleFilterChange, onStatusFilterChange]
  );

  // 获取角色筛选显示文本
  const getRoleLabel = () => {
    const option = ROLE_OPTIONS.find((opt) => opt.value === roleFilter);
    return option?.label || '全部角色';
  };

  // 获取状态筛选显示文本
  const getStatusLabel = () => {
    const option = STATUS_OPTIONS.find((opt) => opt.value === statusFilter);
    return option?.label || '全部状态';
  };

  // 点击外部关闭搜索建议
  useEffect(() => {
    const handleClickOutside = (event: MouseEvent) => {
      if (inputRef.current && !inputRef.current.contains(event.target as Node)) {
        setSearchOpen(false);
      }
    };
    document.addEventListener('mousedown', handleClickOutside);
    return () => document.removeEventListener('mousedown', handleClickOutside);
  }, []);

  return (
    <div className={cn('space-y-3', className)}>
      {/* 搜索和筛选行 */}
      <div className="flex flex-col sm:flex-row items-start sm:items-center gap-3">
        {/* 搜索框 */}
        <div className="relative flex-1 w-full sm:max-w-sm">
          <Popover open={searchOpen} onOpenChange={setSearchOpen}>
            <PopoverTrigger asChild>
              <div className="relative">
                <Search className="absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
                <Input
                  ref={inputRef}
                  type="text"
                  placeholder="搜索用户名或邮箱..."
                  value={searchQuery}
                  onChange={(e) => handleSearchInputChange(e.target.value)}
                  className="pl-9 pr-8"
                />
                {searchQuery && (
                  <button
                    type="button"
                    onClick={handleClearSearch}
                    className="absolute right-3 top-1/2 -translate-y-1/2 text-muted-foreground hover:text-foreground transition-colors"
                    aria-label="清除搜索"
                  >
                    <X className="h-4 w-4" />
                  </button>
                )}
              </div>
            </PopoverTrigger>
            {suggestions.length > 0 && (
              <PopoverContent
                className="w-[var(--radix-popover-trigger-width)] p-0"
                align="start"
                onOpenAutoFocus={(e) => e.preventDefault()}
              >
                <div className="py-1">
                  <div className="px-2 py-1.5 text-xs font-medium text-muted-foreground">
                    搜索建议
                  </div>
                  {suggestions.map((suggestion) => (
                    <button
                      key={`${suggestion.type}-${suggestion.value}`}
                      type="button"
                      onClick={() => handleSelectSuggestion(suggestion)}
                      className="w-full flex items-center px-2 py-1.5 text-sm hover:bg-accent cursor-pointer"
                    >
                      <span className="text-xs text-muted-foreground mr-2">
                        {suggestion.type === 'user' ? '用户' : '邮箱'}
                      </span>
                      {suggestion.label}
                    </button>
                  ))}
                </div>
              </PopoverContent>
            )}
          </Popover>
        </div>

        {/* 筛选下拉菜单 */}
        <div className="flex items-center gap-2">
          {/* 角色筛选 */}
          <DropdownMenu>
            <DropdownMenuTrigger asChild>
              <Button variant="outline" size="sm" className="h-9">
                {getRoleLabel()}
                <ChevronDown className="ml-2 h-4 w-4" />
              </Button>
            </DropdownMenuTrigger>
            <DropdownMenuContent align="start">
              {ROLE_OPTIONS.map((option) => (
                <DropdownMenuItem
                  key={String(option.value)}
                  onClick={() => onRoleFilterChange(option.value)}
                  className={cn(
                    'cursor-pointer',
                    roleFilter === option.value && 'bg-accent'
                  )}
                >
                  {option.label}
                </DropdownMenuItem>
              ))}
            </DropdownMenuContent>
          </DropdownMenu>

          {/* 状态筛选 */}
          <DropdownMenu>
            <DropdownMenuTrigger asChild>
              <Button variant="outline" size="sm" className="h-9">
                {getStatusLabel()}
                <ChevronDown className="ml-2 h-4 w-4" />
              </Button>
            </DropdownMenuTrigger>
            <DropdownMenuContent align="start">
              {STATUS_OPTIONS.map((option) => (
                <DropdownMenuItem
                  key={String(option.value)}
                  onClick={() => onStatusFilterChange(option.value)}
                  className={cn(
                    'cursor-pointer',
                    statusFilter === option.value && 'bg-accent'
                  )}
                >
                  {option.label}
                </DropdownMenuItem>
              ))}
            </DropdownMenuContent>
          </DropdownMenu>
        </div>

        {/* 视图切换 */}
        <ViewModeToggle
          viewMode={viewMode}
          onViewModeChange={onViewModeChange}
          className="ml-auto"
        />
      </div>

      {/* 筛选标签行 */}
      <FilterTagList
        filters={filterTags}
        onRemove={handleRemoveFilter}
        onClearAll={onClearFilters}
      />
    </div>
  );
}
