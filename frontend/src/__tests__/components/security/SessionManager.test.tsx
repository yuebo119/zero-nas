/**
 * SessionManager 组件单元测试
 * 
 * 测试会话管理组件的渲染和交互行为
 * 
 * @see 需求 13.1 - 用户可以查看当前所有活跃会话
 * @see 需求 13.2 - 当前会话应有明显标识
 * @see 需求 13.3 - 用户可以终止单个会话
 * @see 需求 13.4 - 用户可以一键终止所有其他会话
 */

import React from 'react';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { SessionManager } from '@/components/security/SessionManager';

describe('SessionManager 组件', () => {
  describe('渲染测试', () => {
    it('应该渲染会话管理标题', () => {
      render(<SessionManager />);
      
      expect(screen.getByText('会话管理')).toBeInTheDocument();
    });

    it('应该显示会话列表', () => {
      render(<SessionManager />);
      
      // 检查是否有会话信息显示
      expect(screen.getByText(/Chrome/)).toBeInTheDocument();
    });

    it('当前会话应该有明显标识', () => {
      render(<SessionManager />);
      
      // 需求 13.2 - 当前会话应有明显标识
      expect(screen.getByText('当前会话')).toBeInTheDocument();
    });

    it('应该显示终止所有其他会话按钮', () => {
      render(<SessionManager />);
      
      expect(screen.getByText('终止所有其他会话')).toBeInTheDocument();
    });
  });

  describe('会话信息显示测试', () => {
    it('应该显示设备信息', () => {
      render(<SessionManager />);
      
      // 检查设备信息
      expect(screen.getByText(/Windows/)).toBeInTheDocument();
    });

    it('应该显示 IP 地址', () => {
      render(<SessionManager />);
      
      // 使用 getAllByText 因为有多个 IP 地址
      const ipElements = screen.getAllByText(/192\.168\.1\./);
      expect(ipElements.length).toBeGreaterThan(0);
    });

    it('应该显示位置信息', () => {
      render(<SessionManager />);
      
      expect(screen.getByText('北京')).toBeInTheDocument();
    });
  });

  describe('交互测试', () => {
    it('点击终止按钮应该显示确认对话框', async () => {
      const user = userEvent.setup();
      render(<SessionManager />);
      
      // 找到非当前会话的终止按钮
      const terminateButtons = screen.getAllByLabelText('终止会话');
      expect(terminateButtons.length).toBeGreaterThan(0);
      
      await user.click(terminateButtons[0]);
      
      // 应该显示确认对话框 - 使用 getAllByText 因为有多个匹配元素
      await waitFor(() => {
        const elements = screen.getAllByText('终止会话');
        expect(elements.length).toBeGreaterThan(0);
      });
    });

    it('点击终止所有其他会话应该显示确认对话框', async () => {
      const user = userEvent.setup();
      render(<SessionManager />);
      
      const terminateAllButton = screen.getByText('终止所有其他会话');
      await user.click(terminateAllButton);
      
      // 应该显示确认对话框
      await waitFor(() => {
        expect(screen.getByText(/确定要终止除当前会话外的所有/)).toBeInTheDocument();
      });
    });
  });

  describe('安全提示测试', () => {
    it('应该显示安全提示信息', () => {
      render(<SessionManager />);
      
      expect(screen.getByText(/如果您发现不认识的会话/)).toBeInTheDocument();
    });
  });
});
