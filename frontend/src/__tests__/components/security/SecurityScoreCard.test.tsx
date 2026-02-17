/**
 * SecurityScoreCard 组件单元测试
 * 
 * 测试安全评分卡片组件的渲染和交互行为
 * 
 * @see 需求 5.1 - 显示安全评分和对应的安全等级
 * @see 需求 5.3 - 安全等级使用不同颜色标识
 * @see 需求 5.4 - 显示各项安全设置的状态
 */

import React from 'react';
import { render, screen } from '@testing-library/react';
import { SecurityScoreCard } from '@/components/security/SecurityScoreCard';
import type { SecurityStatus } from '@/types/security';

// Mock 工具函数
jest.mock('@/lib/security-utils', () => ({
  getSecurityLevel: jest.fn((score: number) => {
    if (score >= 80) return { label: '安全', level: 'safe', color: 'text-green-600', bgColor: 'bg-green-100', borderColor: 'border-green-500' };
    if (score >= 60) return { label: '良好', level: 'good', color: 'text-blue-600', bgColor: 'bg-blue-100', borderColor: 'border-blue-500' };
    if (score >= 40) return { label: '一般', level: 'fair', color: 'text-yellow-600', bgColor: 'bg-yellow-100', borderColor: 'border-yellow-500' };
    return { label: '危险', level: 'danger', color: 'text-red-600', bgColor: 'bg-red-100', borderColor: 'border-red-500' };
  }),
  formatSecurityScore: jest.fn((score: number) => Math.round(score).toString()),
  getScoreProgressColorClass: jest.fn((score: number) => {
    if (score >= 80) return 'bg-green-500';
    if (score >= 60) return 'bg-blue-500';
    if (score >= 40) return 'bg-yellow-500';
    return 'bg-red-500';
  }),
}));

// 测试数据
const mockStatus: SecurityStatus = {
  securityScore: 85,
  twoFactorEnabled: true,
  firewallEnabled: true,
  activeSessions: 3,
  blockedIPs: 5,
  failedLoginAttempts: 0,
  lastSecurityScan: null,
  recommendations: [],
};

describe('SecurityScoreCard 组件', () => {
  describe('渲染测试', () => {
    it('应该正确渲染安全评分', () => {
      render(<SecurityScoreCard status={mockStatus} isLoading={false} />);
      
      expect(screen.getByText('85')).toBeInTheDocument();
    });

    it('应该显示安全等级标签', () => {
      render(<SecurityScoreCard status={mockStatus} isLoading={false} />);
      
      expect(screen.getByText('安全')).toBeInTheDocument();
    });

    it('应该显示两步验证状态', () => {
      render(<SecurityScoreCard status={mockStatus} isLoading={false} />);
      
      expect(screen.getByText('两步验证')).toBeInTheDocument();
      // 使用 getAllByText 因为有多个 "已启用" 元素
      const enabledElements = screen.getAllByText('已启用');
      expect(enabledElements.length).toBeGreaterThan(0);
    });

    it('应该显示防火墙状态', () => {
      render(<SecurityScoreCard status={mockStatus} isLoading={false} />);
      
      expect(screen.getByText('防火墙')).toBeInTheDocument();
    });

    it('应该显示活跃会话数量', () => {
      render(<SecurityScoreCard status={mockStatus} isLoading={false} />);
      
      expect(screen.getByText('活跃会话')).toBeInTheDocument();
      expect(screen.getByText('3')).toBeInTheDocument();
    });

    it('应该显示阻止 IP 数量', () => {
      render(<SecurityScoreCard status={mockStatus} isLoading={false} />);
      
      expect(screen.getByText('阻止 IP')).toBeInTheDocument();
      expect(screen.getByText('5')).toBeInTheDocument();
    });
  });

  describe('加载状态测试', () => {
    it('加载时应该显示骨架屏', () => {
      render(<SecurityScoreCard status={undefined} isLoading={true} />);
      
      const skeletons = document.querySelectorAll('.animate-pulse');
      expect(skeletons.length).toBeGreaterThan(0);
    });
  });

  describe('不同评分等级测试', () => {
    it('低分时应该显示危险等级', () => {
      const lowScoreStatus: SecurityStatus = {
        ...mockStatus,
        securityScore: 30,
      };
      
      render(<SecurityScoreCard status={lowScoreStatus} isLoading={false} />);
      
      expect(screen.getByText('危险')).toBeInTheDocument();
    });

    it('中等分数时应该显示一般等级', () => {
      const mediumScoreStatus: SecurityStatus = {
        ...mockStatus,
        securityScore: 50,
      };
      
      render(<SecurityScoreCard status={mediumScoreStatus} isLoading={false} />);
      
      expect(screen.getByText('一般')).toBeInTheDocument();
    });
  });

  describe('安全设置状态测试', () => {
    it('两步验证未启用时应该显示未启用', () => {
      const disabledStatus: SecurityStatus = {
        ...mockStatus,
        twoFactorEnabled: false,
      };
      
      render(<SecurityScoreCard status={disabledStatus} isLoading={false} />);
      
      expect(screen.getByText('未启用')).toBeInTheDocument();
    });
  });
});
