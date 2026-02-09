/**
 * RoleSelector 组件测试
 * 
 * Requirements: 8.5
 */

import React from 'react';
import { render, screen, fireEvent } from '@testing-library/react';
import { RoleSelector, RoleBadge, RoleLabel } from '@/components/users/RoleSelector';
import { UserRole, UserRoleDisplayName, DefaultRoleQuotas } from '@/types/user';

// Mock formatStorageSize
jest.mock('@/hooks/useQuota', () => ({
  formatStorageSize: (bytes: number) => {
    if (bytes < 0) return '无限';
    if (bytes >= 1024 * 1024 * 1024) {
      return `${(bytes / (1024 * 1024 * 1024)).toFixed(0)} GB`;
    }
    return `${(bytes / (1024 * 1024)).toFixed(0)} MB`;
  },
}));

describe('RoleSelector', () => {
  const mockOnChange = jest.fn();

  beforeEach(() => {
    mockOnChange.mockClear();
  });

  describe('渲染测试', () => {
    it('应该正确渲染当前选中的角色', () => {
      render(
        <RoleSelector value="admin" onChange={mockOnChange} />
      );

      expect(screen.getByText('管理员')).toBeInTheDocument();
    });

    it('应该渲染所有四种角色选项', () => {
      render(
        <RoleSelector value="user" onChange={mockOnChange} />
      );

      // 点击触发器打开下拉菜单
      const trigger = screen.getByRole('combobox');
      fireEvent.click(trigger);

      // 验证所有角色选项都存在（使用 getAllByText 因为当前选中的角色会显示两次）
      expect(screen.getAllByText('管理员').length).toBeGreaterThanOrEqual(1);
      expect(screen.getAllByText('高级用户').length).toBeGreaterThanOrEqual(1);
      expect(screen.getAllByText('普通用户').length).toBeGreaterThanOrEqual(1);
      expect(screen.getAllByText('访客').length).toBeGreaterThanOrEqual(1);
    });

    it('应该显示配额信息当 showQuotaInfo 为 true', () => {
      render(
        <RoleSelector value="user" onChange={mockOnChange} showQuotaInfo />
      );

      expect(screen.getByText('默认存储配额:')).toBeInTheDocument();
      expect(screen.getByText('单文件大小限制:')).toBeInTheDocument();
    });

    it('不应该显示配额信息当 showQuotaInfo 为 false', () => {
      render(
        <RoleSelector value="user" onChange={mockOnChange} showQuotaInfo={false} />
      );

      expect(screen.queryByText('默认存储配额:')).not.toBeInTheDocument();
    });
  });

  describe('交互测试', () => {
    it('应该在选择角色时调用 onChange', () => {
      render(
        <RoleSelector value="user" onChange={mockOnChange} />
      );

      // 点击触发器打开下拉菜单
      const trigger = screen.getByRole('combobox');
      fireEvent.click(trigger);

      // 选择管理员角色
      const adminOption = screen.getAllByText('管理员')[0];
      fireEvent.click(adminOption);

      expect(mockOnChange).toHaveBeenCalledWith('admin');
    });

    it('禁用状态下不应该允许选择', () => {
      render(
        <RoleSelector value="user" onChange={mockOnChange} disabled />
      );

      const trigger = screen.getByRole('combobox');
      expect(trigger).toBeDisabled();
    });
  });

  describe('排除角色测试', () => {
    it('应该排除指定的角色', () => {
      render(
        <RoleSelector
          value="user"
          onChange={mockOnChange}
          excludeRoles={['admin', 'guest']}
        />
      );

      // 点击触发器打开下拉菜单
      const trigger = screen.getByRole('combobox');
      fireEvent.click(trigger);

      // 验证排除的角色不存在
      const options = screen.getAllByRole('option');
      const optionTexts = options.map((opt) => opt.textContent);
      
      expect(optionTexts.some((text) => text?.includes('管理员'))).toBe(false);
      expect(optionTexts.some((text) => text?.includes('访客'))).toBe(false);
      expect(optionTexts.some((text) => text?.includes('高级用户'))).toBe(true);
      expect(optionTexts.some((text) => text?.includes('普通用户'))).toBe(true);
    });
  });
});

describe('RoleBadge', () => {
  it('应该正确渲染角色徽章', () => {
    render(<RoleBadge role="admin" />);
    expect(screen.getByText('管理员')).toBeInTheDocument();
  });

  it('应该显示图标当 showIcon 为 true', () => {
    const { container } = render(<RoleBadge role="admin" showIcon />);
    expect(container.querySelector('svg')).toBeInTheDocument();
  });

  it('不应该显示图标当 showIcon 为 false', () => {
    const { container } = render(<RoleBadge role="admin" showIcon={false} />);
    expect(container.querySelector('svg')).not.toBeInTheDocument();
  });

  it.each([
    ['admin', '管理员'],
    ['power', '高级用户'],
    ['user', '普通用户'],
    ['guest', '访客'],
  ] as const)('应该正确显示 %s 角色为 %s', (role, displayName) => {
    render(<RoleBadge role={role} />);
    expect(screen.getByText(displayName)).toBeInTheDocument();
  });
});

describe('RoleLabel', () => {
  it('应该正确渲染角色标签', () => {
    render(<RoleLabel role="power" />);
    expect(screen.getByText('高级用户')).toBeInTheDocument();
  });

  it('应该显示图标当 showIcon 为 true', () => {
    const { container } = render(<RoleLabel role="power" showIcon />);
    expect(container.querySelector('svg')).toBeInTheDocument();
  });

  it('不应该显示图标当 showIcon 为 false', () => {
    const { container } = render(<RoleLabel role="power" showIcon={false} />);
    expect(container.querySelector('svg')).not.toBeInTheDocument();
  });
});
