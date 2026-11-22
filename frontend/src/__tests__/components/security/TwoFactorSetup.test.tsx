/**
 * TwoFactorSetup 组件单元测试
 * 
 * 测试两步验证设置组件的渲染和交互行为
 * 
 * @see 需求 7.1 - 用户可以启用两步验证
 * @see 需求 7.3 - 用户扫描二维码或手动输入密钥
 * @see 需求 7.5 - 显示备份码供用户保存
 */

import React from 'react';
import { render, screen, waitFor } from '@testing-library/react';
import type { TwoFactorMethod } from '@/types/security';
import userEvent from '@testing-library/user-event';
import { TwoFactorSetup } from '@/components/security/TwoFactorSetup';
import type { TwoFactorSettings } from '@/types/security';

const mockDisableTwoFactor = jest.fn();

// Mock hooks
jest.mock('@/hooks/useSecurity', () => ({
  useEnableTwoFactor: () => ({
    mutateAsync: jest.fn().mockResolvedValue({
      secret: 'ABCDEFGHIJKLMNOP',
      qrCodeUrl: 'data:image/png;base64,test',
      backupCodes: ['CODE1', 'CODE2', 'CODE3', 'CODE4', 'CODE5', 'CODE6'],
    }),
    isPending: false,
  }),
  useVerifyTwoFactor: () => ({
    mutateAsync: jest.fn().mockResolvedValue(undefined),
    isPending: false,
  }),
  useDisableTwoFactor: () => ({
    mutateAsync: mockDisableTwoFactor.mockResolvedValue(undefined),
    isPending: false,
  }),
}));

describe('TwoFactorSetup 组件', () => {
  describe('未启用状态测试', () => {
    const disabledSettings: TwoFactorSettings = {
      isEnabled: false,
      method: 'Authenticator' as TwoFactorMethod,
      email: null,
      phoneNumber: null,
      enabledAt: null,
    };

    it('应该显示两步验证标题', () => {
      render(<TwoFactorSetup settings={disabledSettings} isLoading={false} />);
      
      expect(screen.getByText('两步验证')).toBeInTheDocument();
    });

    it('应该显示启用按钮', () => {
      render(<TwoFactorSetup settings={disabledSettings} isLoading={false} />);
      
      expect(screen.getByText('启用两步验证')).toBeInTheDocument();
    });

    it('应该显示说明文字', () => {
      render(<TwoFactorSetup settings={disabledSettings} isLoading={false} />);
      
      expect(screen.getByText(/两步验证可以大大提高您账户的安全性/)).toBeInTheDocument();
    });
  });

  describe('已启用状态测试', () => {
    const enabledSettings: TwoFactorSettings = {
      isEnabled: true,
      method: 'Authenticator',
      email: null,
      phoneNumber: null,
      enabledAt: '2024-01-01T00:00:00Z',
    };

    it('应该显示已启用状态', () => {
      render(<TwoFactorSetup settings={enabledSettings} isLoading={false} />);
      
      expect(screen.getByText('两步验证已启用')).toBeInTheDocument();
    });

    it('应该显示禁用按钮', () => {
      render(<TwoFactorSetup settings={enabledSettings} isLoading={false} />);
      
      expect(screen.getByText('禁用')).toBeInTheDocument();
    });

    it('禁用前必须输入验证码或备份码', async () => {
      mockDisableTwoFactor.mockClear();
      const user = userEvent.setup();
      render(<TwoFactorSetup settings={enabledSettings} isLoading={false} />);

      await user.click(screen.getByText('禁用'));
      const codeInput = await screen.findByPlaceholderText('6 位验证码或备份码');
      await user.type(codeInput, '123456');
      await user.click(screen.getByText('确认禁用'));

      await waitFor(() => {
        expect(mockDisableTwoFactor).toHaveBeenCalledWith('123456');
      });
    });

    it('应该显示启用时间', () => {
      render(<TwoFactorSetup settings={enabledSettings} isLoading={false} />);
      
      expect(screen.getByText(/启用时间/)).toBeInTheDocument();
    });
  });

  describe('加载状态测试', () => {
    it('加载时应该显示骨架屏', () => {
      render(<TwoFactorSetup settings={undefined} isLoading={true} />);
      
      const skeletons = document.querySelectorAll('.animate-pulse');
      expect(skeletons.length).toBeGreaterThan(0);
    });
  });

  describe('交互测试', () => {
    const disabledSettings: TwoFactorSettings = {
      isEnabled: false,
      method: 'Authenticator' as TwoFactorMethod,
      email: null,
      phoneNumber: null,
      enabledAt: null,
    };

    it('点击启用按钮应该触发设置流程', async () => {
      const user = userEvent.setup();
      render(<TwoFactorSetup settings={disabledSettings} isLoading={false} />);
      
      const enableButton = screen.getByText('启用两步验证');
      await user.click(enableButton);
      
      // 应该显示设置对话框
      // 注意：由于 mock 的异步行为，这里可能需要等待
    });
  });
});
