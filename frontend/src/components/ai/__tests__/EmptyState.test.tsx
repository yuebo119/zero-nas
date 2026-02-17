/**
 * EmptyState 组件单元测试
 * 
 * 验证空状态组件的功能正确性
 * 
 * @see 需求 6.2 - 无识别的人物时显示空状态插图和操作提示
 * @see 需求 6.3 - AI 模型未下载时显示模型下载引导
 * @see 需求 6.4 - 在关键操作位置提供工具提示
 */

import React from 'react';
import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { EmptyState, EmptyStateProps, EmptyStateType } from '../EmptyState';

// Mock framer-motion 以避免动画相关问题
jest.mock('framer-motion', () => ({
  motion: {
    div: ({ children, className, onClick, ...props }: React.HTMLAttributes<HTMLDivElement> & Record<string, unknown>) => (
      <div className={className} onClick={onClick} data-testid={props['data-testid'] as string} {...props}>{children}</div>
    ),
    p: ({ children, className, ...props }: React.HTMLAttributes<HTMLParagraphElement>) => (
      <p className={className} {...props}>{children}</p>
    ),
  },
  AnimatePresence: ({ children }: { children: React.ReactNode }) => <>{children}</>,
}));

describe('EmptyState 组件', () => {
  // 默认属性
  const defaultProps: EmptyStateProps = {
    type: 'no-photos',
    enableAnimation: false,
  };

  describe('空状态类型渲染', () => {
    const testCases: { type: EmptyStateType; expectedTitle: string; expectedDescription: string }[] = [
      {
        type: 'no-photos',
        expectedTitle: '还没有照片',
        expectedDescription: '上传一些照片，让 AI 帮您智能整理',
      },
      {
        type: 'no-persons',
        expectedTitle: '还没有识别到人物',
        expectedDescription: '上传包含人脸的照片，AI 将自动识别并分类',
      },
      {
        type: 'no-models',
        expectedTitle: 'AI 模型未下载',
        expectedDescription: '下载 AI 模型以启用人脸识别和语义搜索功能',
      },
      {
        type: 'no-results',
        expectedTitle: '没有找到匹配的结果',
        expectedDescription: '尝试使用不同的关键词或调整搜索条件',
      },
    ];

    testCases.forEach(({ type, expectedTitle, expectedDescription }) => {
      it(`应该正确渲染 ${type} 类型的空状态`, () => {
        render(<EmptyState {...defaultProps} type={type} />);
        
        expect(screen.getByText(expectedTitle)).toBeInTheDocument();
        expect(screen.getByText(expectedDescription)).toBeInTheDocument();
        expect(screen.getByTestId(`empty-state-${type}`)).toBeInTheDocument();
      });
    });
  });

  describe('自定义标题和描述', () => {
    it('应该使用自定义标题覆盖默认标题', () => {
      const customTitle = '自定义标题';
      render(<EmptyState {...defaultProps} title={customTitle} />);
      
      expect(screen.getByText(customTitle)).toBeInTheDocument();
      expect(screen.queryByText('还没有照片')).not.toBeInTheDocument();
    });

    it('应该使用自定义描述覆盖默认描述', () => {
      const customDescription = '自定义描述内容';
      render(<EmptyState {...defaultProps} description={customDescription} />);
      
      expect(screen.getByText(customDescription)).toBeInTheDocument();
      expect(screen.queryByText('上传一些照片，让 AI 帮您智能整理')).not.toBeInTheDocument();
    });

    it('应该同时支持自定义标题和描述', () => {
      const customTitle = '自定义标题';
      const customDescription = '自定义描述';
      render(
        <EmptyState 
          {...defaultProps} 
          title={customTitle} 
          description={customDescription} 
        />
      );
      
      expect(screen.getByText(customTitle)).toBeInTheDocument();
      expect(screen.getByText(customDescription)).toBeInTheDocument();
    });
  });

  describe('操作按钮', () => {
    it('没有提供 action 时不应显示按钮', () => {
      render(<EmptyState {...defaultProps} />);
      
      const buttons = screen.queryAllByRole('button');
      // 只有帮助图标按钮，没有操作按钮
      expect(buttons.length).toBe(1); // 帮助图标
    });

    it('提供 action 时应显示操作按钮', () => {
      const action = {
        label: '上传照片',
        onClick: jest.fn(),
      };
      render(<EmptyState {...defaultProps} action={action} />);
      
      const button = screen.getByRole('button', { name: /上传照片/i });
      expect(button).toBeInTheDocument();
    });

    it('点击操作按钮应触发 onClick 回调', () => {
      const action = {
        label: '开始上传',
        onClick: jest.fn(),
      };
      render(<EmptyState {...defaultProps} action={action} />);
      
      const button = screen.getByRole('button', { name: /开始上传/i });
      fireEvent.click(button);
      
      expect(action.onClick).toHaveBeenCalledTimes(1);
    });

    it('不同类型应显示不同的操作按钮标签', () => {
      const types: EmptyStateType[] = ['no-photos', 'no-persons', 'no-models', 'no-results'];
      const labels = ['上传', '处理', '下载', '重试'];
      
      types.forEach((type, index) => {
        const { unmount } = render(
          <EmptyState 
            type={type} 
            action={{ label: labels[index], onClick: jest.fn() }}
            enableAnimation={false}
          />
        );
        
        expect(screen.getByRole('button', { name: new RegExp(labels[index], 'i') })).toBeInTheDocument();
        unmount();
      });
    });
  });

  describe('工具提示', () => {
    it('应该显示帮助图标', () => {
      render(<EmptyState {...defaultProps} />);
      
      const helpButton = screen.getByLabelText('帮助信息');
      expect(helpButton).toBeInTheDocument();
    });

    it('悬停帮助图标时应显示工具提示', async () => {
      const user = userEvent.setup();
      render(<EmptyState {...defaultProps} type="no-photos" />);
      
      const helpButton = screen.getByLabelText('帮助信息');
      await user.hover(helpButton);
      
      // 等待工具提示显示
      await waitFor(() => {
        expect(screen.getByRole('tooltip')).toBeInTheDocument();
      });
    });
  });

  describe('模型下载引导（no-models 类型）', () => {
    it('no-models 类型应显示模型功能说明', () => {
      render(<EmptyState {...defaultProps} type="no-models" />);
      
      expect(screen.getByText('AI 模型功能说明')).toBeInTheDocument();
      expect(screen.getByText(/人脸检测模型/)).toBeInTheDocument();
      expect(screen.getByText(/人脸识别模型/)).toBeInTheDocument();
      expect(screen.getByText(/图像理解模型/)).toBeInTheDocument();
    });

    it('其他类型不应显示模型功能说明', () => {
      const otherTypes: EmptyStateType[] = ['no-photos', 'no-persons', 'no-results'];
      
      otherTypes.forEach((type) => {
        const { unmount } = render(<EmptyState {...defaultProps} type={type} />);
        
        expect(screen.queryByText('AI 模型功能说明')).not.toBeInTheDocument();
        unmount();
      });
    });

    it('模型说明应包含 YOLO、FaceNet 和 CLIP', () => {
      render(<EmptyState {...defaultProps} type="no-models" />);
      
      expect(screen.getByText(/YOLO/)).toBeInTheDocument();
      expect(screen.getByText(/FaceNet/)).toBeInTheDocument();
      expect(screen.getByText(/CLIP/)).toBeInTheDocument();
    });
  });

  describe('样式和类名', () => {
    it('应该应用自定义类名', () => {
      const customClass = 'custom-empty-state';
      render(<EmptyState {...defaultProps} className={customClass} />);
      
      const container = screen.getByTestId('empty-state-no-photos');
      expect(container).toHaveClass(customClass);
    });

    it('不同类型应有不同的背景色类', () => {
      const types: EmptyStateType[] = ['no-photos', 'no-persons', 'no-models', 'no-results'];
      const expectedBgClasses = ['bg-blue-500/5', 'bg-purple-500/5', 'bg-amber-500/5', 'bg-slate-500/5'];
      
      types.forEach((type, index) => {
        const { unmount } = render(<EmptyState type={type} enableAnimation={false} />);
        
        const container = screen.getByTestId(`empty-state-${type}`);
        expect(container).toHaveClass(expectedBgClasses[index]);
        unmount();
      });
    });
  });

  describe('接口兼容性', () => {
    it('应该接受所有设计文档中定义的属性', () => {
      const props: EmptyStateProps = {
        type: 'no-photos',
        title: '自定义标题',
        description: '自定义描述',
        action: {
          label: '操作按钮',
          onClick: jest.fn(),
        },
      };
      
      expect(() => render(<EmptyState {...props} />)).not.toThrow();
    });

    it('应该接受 enableAnimation 属性', () => {
      expect(() => render(
        <EmptyState {...defaultProps} enableAnimation={true} />
      )).not.toThrow();
      
      expect(() => render(
        <EmptyState {...defaultProps} enableAnimation={false} />
      )).not.toThrow();
    });

    it('应该接受 className 属性', () => {
      expect(() => render(
        <EmptyState {...defaultProps} className="test-class" />
      )).not.toThrow();
    });
  });

  describe('需求验证', () => {
    /**
     * 需求 6.2: WHEN 无识别的人物 THEN Person_Grid_Component SHALL 显示空状态插图和操作提示
     */
    it('需求 6.2: no-persons 类型应显示空状态插图和操作提示', () => {
      const onAction = jest.fn();
      render(
        <EmptyState 
          type="no-persons" 
          action={{ label: '开始处理', onClick: onAction }}
          enableAnimation={false}
        />
      );
      
      // 验证空状态标题和描述
      expect(screen.getByText('还没有识别到人物')).toBeInTheDocument();
      expect(screen.getByText('上传包含人脸的照片，AI 将自动识别并分类')).toBeInTheDocument();
      
      // 验证操作按钮
      const actionButton = screen.getByRole('button', { name: /开始处理/i });
      expect(actionButton).toBeInTheDocument();
    });

    /**
     * 需求 6.3: WHEN AI 模型未下载 THEN AI_Album_System SHALL 显示模型下载引导，解释各模型的功能
     */
    it('需求 6.3: no-models 类型应显示模型下载引导和功能说明', () => {
      const onDownload = jest.fn();
      render(
        <EmptyState 
          type="no-models" 
          action={{ label: '下载模型', onClick: onDownload }}
          enableAnimation={false}
        />
      );
      
      // 验证模型下载引导
      expect(screen.getByText('AI 模型未下载')).toBeInTheDocument();
      expect(screen.getByText('下载 AI 模型以启用人脸识别和语义搜索功能')).toBeInTheDocument();
      
      // 验证模型功能说明
      expect(screen.getByText('AI 模型功能说明')).toBeInTheDocument();
      expect(screen.getByText(/人脸检测模型.*YOLO/)).toBeInTheDocument();
      expect(screen.getByText(/人脸识别模型.*FaceNet/)).toBeInTheDocument();
      expect(screen.getByText(/图像理解模型.*CLIP/)).toBeInTheDocument();
      
      // 验证下载按钮
      const downloadButton = screen.getByRole('button', { name: /下载模型/i });
      expect(downloadButton).toBeInTheDocument();
    });

    /**
     * 需求 6.4: THE AI_Album_System SHALL 在关键操作位置提供工具提示，帮助用户理解功能
     */
    it('需求 6.4: 应该提供工具提示帮助用户理解功能', async () => {
      const user = userEvent.setup();
      render(<EmptyState {...defaultProps} type="no-photos" />);
      
      // 验证帮助图标存在
      const helpButton = screen.getByLabelText('帮助信息');
      expect(helpButton).toBeInTheDocument();
      
      // 悬停显示工具提示
      await user.hover(helpButton);
      
      await waitFor(() => {
        const tooltip = screen.getByRole('tooltip');
        expect(tooltip).toBeInTheDocument();
        // 验证工具提示内容
        expect(tooltip).toHaveTextContent(/AI/);
      });
    });
  });

  describe('边界情况', () => {
    it('空的 action label 应该正常渲染', () => {
      render(
        <EmptyState 
          {...defaultProps} 
          action={{ label: '', onClick: jest.fn() }}
        />
      );
      
      // 按钮应该存在，即使 label 为空
      const buttons = screen.getAllByRole('button');
      expect(buttons.length).toBeGreaterThan(1);
    });

    it('长标题和描述应该正常渲染', () => {
      const longTitle = '这是一个非常非常非常非常非常非常非常非常非常非常长的标题';
      const longDescription = '这是一个非常非常非常非常非常非常非常非常非常非常非常非常非常非常非常非常非常非常非常非常非常非常非常非常非常非常非常非常非常非常长的描述文本，用于测试组件对长文本的处理能力。';
      
      render(
        <EmptyState 
          {...defaultProps} 
          title={longTitle}
          description={longDescription}
        />
      );
      
      expect(screen.getByText(longTitle)).toBeInTheDocument();
      expect(screen.getByText(longDescription)).toBeInTheDocument();
    });
  });
});
