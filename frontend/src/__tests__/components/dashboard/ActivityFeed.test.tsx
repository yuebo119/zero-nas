/**
 * ActivityFeed 组件测试
 *
 * 锁定与后端 RecentActivity 契约（SystemDTOs.cs）：
 * 时间字段名是 timestamp（不是 createdAt）、用户名是平铺 username（不是 user 对象）。
 * 2026-10-19 缺陷：类型声明 createdAt 而后端返回 timestamp，new Date(undefined) 渲染 Invalid Date。
 *
 * Feature: dashboard-activity-feed
 */
import React from 'react';
import { render, screen } from '@testing-library/react';
import { ActivityFeed } from '@/components/dashboard/ActivityFeed';
import type { ActivityItem } from '@/types/system';

// Mock next-intl：useTranslations 返回翻译键本身
jest.mock('next-intl', () => ({
  useTranslations: () => (key: string) => key,
  useLocale: () => 'zh-CN',
}));

/** 后端形状的活动数据（timestamp + 平铺 username） */
function createActivity(overrides: Partial<ActivityItem> = {}): ActivityItem {
  return {
    id: 'activity-1',
    type: 'folder_created',
    description: '创建文件夹 batch-acl-test',
    username: 'admin',
    timestamp: new Date(Date.now() - 5 * 60 * 1000).toISOString(),
    ...overrides,
  };
}

describe('ActivityFeed', () => {
  it('应按后端契约渲染活动：用户名 + 描述 + 相对时间', () => {
    render(<ActivityFeed activities={[createActivity()]} />);

    // 用户名与描述合并展示
    expect(screen.getByText('admin · 创建文件夹 batch-acl-test')).toBeInTheDocument();
    // 5 分钟前 → time.minutesAgo（mock 翻译返回键本身）
    expect(screen.getByText('time.minutesAgo')).toBeInTheDocument();
  });

  it('时间字段用 timestamp 解析，不得出现 Invalid Date', () => {
    render(<ActivityFeed activities={[createActivity()]} />);

    const container = document.body;
    expect(container.textContent).not.toContain('Invalid Date');
    expect(container.textContent).not.toContain('NaN');
  });

  it('超过 7 天的活动显示绝对日期而非相对时间', () => {
    const old = new Date(Date.now() - 30 * 24 * 60 * 60 * 1000).toISOString();
    render(<ActivityFeed activities={[createActivity({ timestamp: old })]} />);

    // 绝对日期分支：走 locale 感知格式化（zh-CN 下形如「2026年9月21日」），
    // 只断言年份存在，不锁死具体分隔符（中英 locale 的日期格式本就不同）
    const container = document.body;
    expect(container.textContent).not.toContain('Invalid Date');
    expect(container.textContent).toMatch(/2026/);
  });

  it('时间字段缺失或畸形时显示 -- 而不是 Invalid Date', () => {
    render(
      <ActivityFeed
        activities={[createActivity({ timestamp: 'not-a-date' })]}
      />
    );

    expect(screen.getByText('--')).toBeInTheDocument();
    expect(document.body.textContent).not.toContain('Invalid Date');
  });

  it('空列表显示无活动提示', () => {
    render(<ActivityFeed activities={[]} />);

    expect(screen.getByText('noActivities')).toBeInTheDocument();
  });
});
