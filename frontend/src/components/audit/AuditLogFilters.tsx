'use client';

/**
 * 审计日志筛选组件
 * 提供时间范围、用户、操作类型等筛选功能
 */

import { useState } from 'react';
import { format } from 'date-fns';
import { zhCN } from 'date-fns/locale';
import { CalendarIcon, Search, X } from 'lucide-react';
// Filter 已移除，未使用
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import {
  Popover,
  PopoverContent,
  PopoverTrigger,
} from '@/components/ui/popover';
import { Calendar } from '@/components/ui/calendar';
import { cn } from '@/lib/utils';
import type { ActionTypeInfo, GetAuditLogsParams } from '@/types/audit';

interface AuditLogFiltersProps {
  /** 当前筛选参数 */
  filters: GetAuditLogsParams;
  /** 筛选变化回调 */
  onFiltersChange: (filters: GetAuditLogsParams) => void;
  /** 操作类型列表 */
  actionTypes?: ActionTypeInfo[];
  /** 实体类型列表 */
  entityTypes?: string[];
  /** 是否加载中 */
  isLoading?: boolean;
}

export function AuditLogFilters({
  filters,
  onFiltersChange,
  actionTypes = [],
  entityTypes = [],
  isLoading,
}: AuditLogFiltersProps) {
  const [search, setSearch] = useState(filters.search || '');
  const [startDate, setStartDate] = useState<Date | undefined>(
    filters.startTime ? new Date(filters.startTime) : undefined
  );
  const [endDate, setEndDate] = useState<Date | undefined>(
    filters.endTime ? new Date(filters.endTime) : undefined
  );

  // 按分类分组操作类型
  const groupedActionTypes = actionTypes.reduce((acc, type) => {
    if (!acc[type.category]) {
      acc[type.category] = [];
    }
    acc[type.category].push(type);
    return acc;
  }, {} as Record<string, ActionTypeInfo[]>);

  // 处理搜索
  const handleSearch = () => {
    onFiltersChange({
      ...filters,
      search: search || undefined,
      page: 1,
    });
  };

  // 处理日期变化
  const handleDateChange = (type: 'start' | 'end', date: Date | undefined) => {
    if (type === 'start') {
      setStartDate(date);
      onFiltersChange({
        ...filters,
        startTime: date ? date.toISOString() : undefined,
        page: 1,
      });
    } else {
      setEndDate(date);
      onFiltersChange({
        ...filters,
        endTime: date ? date.toISOString() : undefined,
        page: 1,
      });
    }
  };

  // 清除所有筛选
  const handleClearFilters = () => {
    setSearch('');
    setStartDate(undefined);
    setEndDate(undefined);
    onFiltersChange({
      page: 1,
      pageSize: filters.pageSize,
    });
  };

  // 检查是否有活动筛选
  const hasActiveFilters = !!(
    filters.userId ||
    filters.action ||
    filters.entityType ||
    filters.startTime ||
    filters.endTime ||
    filters.search
  );

  return (
    <div className="space-y-4">
      {/* 搜索栏 */}
      <div className="flex gap-2">
        <div className="relative flex-1">
          <Search className="absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-muted-foreground" />
          <Input
            placeholder="搜索日志详情..."
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            onKeyDown={(e) => e.key === 'Enter' && handleSearch()}
            className="pl-9"
          />
        </div>
        <Button onClick={handleSearch} disabled={isLoading}>
          搜索
        </Button>
      </div>

      {/* 筛选器 */}
      <div className="flex flex-wrap items-end gap-4">
        {/* 操作类型 */}
        <div className="space-y-1.5">
          <Label className="text-xs text-muted-foreground">操作类型</Label>
          <Select
            value={filters.action || 'all'}
            onValueChange={(value) =>
              onFiltersChange({
                ...filters,
                action: value === 'all' ? undefined : value,
                page: 1,
              })
            }
          >
            <SelectTrigger className="w-[180px]">
              <SelectValue placeholder="全部操作" />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value="all">全部操作</SelectItem>
              {Object.entries(groupedActionTypes).map(([category, types]) => (
                <div key={category}>
                  <div className="px-2 py-1.5 text-xs font-semibold text-muted-foreground">
                    {category}
                  </div>
                  {types.map((type) => (
                    <SelectItem key={type.code} value={type.code}>
                      {type.displayName}
                    </SelectItem>
                  ))}
                </div>
              ))}
            </SelectContent>
          </Select>
        </div>

        {/* 实体类型 */}
        <div className="space-y-1.5">
          <Label className="text-xs text-muted-foreground">对象类型</Label>
          <Select
            value={filters.entityType || 'all'}
            onValueChange={(value) =>
              onFiltersChange({
                ...filters,
                entityType: value === 'all' ? undefined : value,
                page: 1,
              })
            }
          >
            <SelectTrigger className="w-[140px]">
              <SelectValue placeholder="全部类型" />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value="all">全部类型</SelectItem>
              {entityTypes.map((type) => (
                <SelectItem key={type} value={type}>
                  {type}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>

        {/* 开始日期 */}
        <div className="space-y-1.5">
          <Label className="text-xs text-muted-foreground">开始日期</Label>
          <Popover>
            <PopoverTrigger asChild>
              <Button
                variant="outline"
                className={cn(
                  'w-[140px] justify-start text-left font-normal',
                  !startDate && 'text-muted-foreground'
                )}
              >
                <CalendarIcon className="mr-2 h-4 w-4" />
                {startDate ? format(startDate, 'yyyy-MM-dd') : '选择日期'}
              </Button>
            </PopoverTrigger>
            <PopoverContent className="w-auto p-0" align="start">
              <Calendar
                mode="single"
                selected={startDate}
                onSelect={(date) => handleDateChange('start', date)}
                locale={zhCN}
                initialFocus
              />
            </PopoverContent>
          </Popover>
        </div>

        {/* 结束日期 */}
        <div className="space-y-1.5">
          <Label className="text-xs text-muted-foreground">结束日期</Label>
          <Popover>
            <PopoverTrigger asChild>
              <Button
                variant="outline"
                className={cn(
                  'w-[140px] justify-start text-left font-normal',
                  !endDate && 'text-muted-foreground'
                )}
              >
                <CalendarIcon className="mr-2 h-4 w-4" />
                {endDate ? format(endDate, 'yyyy-MM-dd') : '选择日期'}
              </Button>
            </PopoverTrigger>
            <PopoverContent className="w-auto p-0" align="start">
              <Calendar
                mode="single"
                selected={endDate}
                onSelect={(date) => handleDateChange('end', date)}
                locale={zhCN}
                initialFocus
              />
            </PopoverContent>
          </Popover>
        </div>

        {/* 清除筛选 */}
        {hasActiveFilters && (
          <div className="flex items-end">
            <Button
              variant="ghost"
              size="sm"
              onClick={handleClearFilters}
              className="text-muted-foreground"
            >
              <X className="mr-1 h-4 w-4" />
              清除筛选
            </Button>
          </div>
        )}
      </div>
    </div>
  );
}

