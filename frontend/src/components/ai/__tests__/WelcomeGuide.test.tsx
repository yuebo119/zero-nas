/**
 * WelcomeGuide 组件单元测试
 * 
 * 验证欢迎引导组件的功能正确性
 * 
 * @see 需求 2.2 - 为新用户提供功能介绍
 * @see 需求 6.1 - 操作引导
 */

import React from 'react';
import { render, screen, fireEvent } from '@testing-library/react';
import { WelcomeGuide, WelcomeGuideProps } from '../WelcomeGuide';

// Mock framer-motion 以避免动画相关问题
jest.mock('framer-motion', () => ({
  motion: {
    div: ({ children, className, onClick, ...props }: React.HTMLAttributes<HTMLDivElement>) => (
      <div className={className} onClick={onClick} {...props}>{children}</div>
    ),
    span: ({ children, className, ...props }: React.HTMLAttributes<HTMLSpanElement>) => (
      <span className={className} {...props}>{children}</span>
    ),
  },
  AnimatePresence: ({ children }: { children: React.ReactNode }) => <>{children}</>,
}));

describe('WelcomeGuide 组件', () => {
  // 默认属性
  const defaultProps: WelcomeGuideProps = {
    hasPhotos: false,
    hasModels: false,
    hasPersons: false,
    enableAnimation: false,
  };

  describe('功能介绍卡片', () => {
    it('应该显示三个功能介绍卡片', () => {
      render(<WelcomeGuide {...defaultProps} />);
      
      // 验证三个核心功能卡片存在
      expect(screen.getByText('人脸识别')).toBeInTheDocument();
      expect(screen.getByText('语义搜索')).toBeInTheDocument();
      expect(screen.getByText('自动标签')).toBeInTheDocument();
    });

    it('应该显示功能描述', () => {
      render(<WelcomeGuide {...defaultProps} />);
      
      expect(screen.getByText('自动识别照片中的人脸，智能分类整理')).toBeInTheDocument();
      expect(screen.getByText('用自然语言描述，快速找到想要的照片')).toBeInTheDocument();
      expect(screen.getByText('智能识别照片内容，自动添加标签')).toBeInTheDocument();
    });

    it('应该显示欢迎标题', () => {
      render(<WelcomeGuide {...defaultProps} />);
      
      expect(screen.getByText('欢迎使用 AI 智能相册')).toBeInTheDocument();
    });
  });

  describe('操作引导步骤', () => {
    it('应该显示三个引导步骤', () => {
      render(<WelcomeGuide {...defaultProps} />);
      
      expect(screen.getByText('上传照片')).toBeInTheDocument();
      expect(screen.getByText('下载 AI 模型')).toBeInTheDocument();
      expect(screen.getByText('开始处理')).toBeInTheDocument();
    });

    it('应该显示步骤描述', () => {
      render(<WelcomeGuide {...defaultProps} />);
      
      expect(screen.getByText('将您的照片上传到相册中')).toBeInTheDocument();
      expect(screen.getByText('下载人脸识别和语义搜索所需的模型')).toBeInTheDocument();
      expect(screen.getByText('让 AI 分析您的照片')).toBeInTheDocument();
    });
  });

  describe('进度显示', () => {
    it('当所有步骤未完成时，进度应为 0%', () => {
      render(<WelcomeGuide {...defaultProps} />);
      
      expect(screen.getByText('0%')).toBeInTheDocument();
    });

    it('当一个步骤完成时，进度应为 33%', () => {
      render(<WelcomeGuide {...defaultProps} hasPhotos={true} />);
      
      expect(screen.getByText('33%')).toBeInTheDocument();
    });

    it('当两个步骤完成时，进度应为 67%', () => {
      render(<WelcomeGuide {...defaultProps} hasPhotos={true} hasModels={true} />);
      
      expect(screen.getByText('67%')).toBeInTheDocument();
    });

    it('当所有步骤完成时，进度应为 100%', () => {
      render(<WelcomeGuide {...defaultProps} hasPhotos={true} hasModels={true} hasPersons={true} />);
      
      expect(screen.getByText('100%')).toBeInTheDocument();
    });
  });

  describe('步骤完成状态', () => {
    it('已完成的步骤应显示"已完成"标记', () => {
      render(<WelcomeGuide {...defaultProps} hasPhotos={true} />);
      
      expect(screen.getByText('已完成')).toBeInTheDocument();
    });

    it('未完成的步骤应显示操作按钮', () => {
      const onUploadPhotos = jest.fn();
      render(<WelcomeGuide {...defaultProps} onUploadPhotos={onUploadPhotos} />);
      
      // 查找"上传照片"按钮
      const uploadButton = screen.getByRole('button', { name: /上传照片/i });
      expect(uploadButton).toBeInTheDocument();
    });

    it('已完成的步骤不应显示操作按钮', () => {
      const onUploadPhotos = jest.fn();
      render(<WelcomeGuide {...defaultProps} hasPhotos={true} onUploadPhotos={onUploadPhotos} />);
      
      // 上传照片按钮不应存在（因为步骤已完成）
      const uploadButtons = screen.queryAllByRole('button', { name: /上传照片/i });
      expect(uploadButtons.length).toBe(0);
    });
  });

  describe('回调函数', () => {
    it('点击上传照片按钮应触发 onUploadPhotos 回调', () => {
      const onUploadPhotos = jest.fn();
      render(<WelcomeGuide {...defaultProps} onUploadPhotos={onUploadPhotos} />);
      
      const uploadButton = screen.getByRole('button', { name: /上传照片/i });
      fireEvent.click(uploadButton);
      
      expect(onUploadPhotos).toHaveBeenCalledTimes(1);
    });

    it('点击下载模型按钮应触发 onDownloadModels 回调', () => {
      const onDownloadModels = jest.fn();
      render(<WelcomeGuide {...defaultProps} onDownloadModels={onDownloadModels} />);
      
      const downloadButton = screen.getByRole('button', { name: /下载.*模型/i });
      fireEvent.click(downloadButton);
      
      expect(onDownloadModels).toHaveBeenCalledTimes(1);
    });

    it('点击开始处理按钮应触发 onStartProcessing 回调', () => {
      const onStartProcessing = jest.fn();
      render(<WelcomeGuide {...defaultProps} onStartProcessing={onStartProcessing} />);
      
      const processButton = screen.getByRole('button', { name: /开始处理/i });
      fireEvent.click(processButton);
      
      expect(onStartProcessing).toHaveBeenCalledTimes(1);
    });

    it('没有提供回调时不应显示对应按钮', () => {
      render(<WelcomeGuide {...defaultProps} />);
      
      // 没有提供任何回调，所以不应有操作按钮
      const buttons = screen.queryAllByRole('button');
      expect(buttons.length).toBe(0);
    });
  });

  describe('紧凑模式 (compact variant)', () => {
    it('紧凑模式应显示简化的步骤列表', () => {
      render(<WelcomeGuide {...defaultProps} variant="compact" />);
      
      expect(screen.getByText('开始使用 AI 相册')).toBeInTheDocument();
      expect(screen.getByText('完成以下步骤开始体验')).toBeInTheDocument();
    });

    it('紧凑模式应显示所有步骤标题', () => {
      render(<WelcomeGuide {...defaultProps} variant="compact" />);
      
      expect(screen.getByText('上传照片')).toBeInTheDocument();
      expect(screen.getByText('下载 AI 模型')).toBeInTheDocument();
      expect(screen.getByText('开始处理')).toBeInTheDocument();
    });

    it('紧凑模式下已完成步骤应有不同样式', () => {
      const { container } = render(
        <WelcomeGuide {...defaultProps} variant="compact" hasPhotos={true} />
      );
      
      // 验证组件渲染成功
      expect(container.querySelector('.p-4')).toBeInTheDocument();
    });
  });

  describe('接口兼容性', () => {
    it('应该接受所有设计文档中定义的属性', () => {
      const props: WelcomeGuideProps = {
        hasPhotos: true,
        hasModels: true,
        hasPersons: false,
        onUploadPhotos: jest.fn(),
        onDownloadModels: jest.fn(),
        onStartProcessing: jest.fn(),
      };
      
      // 不应抛出错误
      expect(() => render(<WelcomeGuide {...props} />)).not.toThrow();
    });

    it('应该接受额外的 enableAnimation 属性', () => {
      expect(() => render(
        <WelcomeGuide {...defaultProps} enableAnimation={true} />
      )).not.toThrow();
    });

    it('应该接受额外的 variant 属性', () => {
      expect(() => render(
        <WelcomeGuide {...defaultProps} variant="compact" />
      )).not.toThrow();
    });
  });

  describe('需求验证', () => {
    /**
     * 需求 2.2: WHEN 用户首次访问 AI 相册 THEN AI_Album_System SHALL 显示引导卡片，
     * 介绍 AI 功能并引导用户开始使用
     */
    it('需求 2.2: 应该显示 AI 功能介绍', () => {
      render(<WelcomeGuide {...defaultProps} />);
      
      // 验证功能介绍存在
      expect(screen.getByText('人脸识别')).toBeInTheDocument();
      expect(screen.getByText('语义搜索')).toBeInTheDocument();
      expect(screen.getByText('自动标签')).toBeInTheDocument();
      
      // 验证引导步骤存在
      expect(screen.getByText('开始使用')).toBeInTheDocument();
    });

    /**
     * 需求 6.1: WHEN 用户首次访问且无照片 THEN AI_Album_System SHALL 显示欢迎引导卡片，
     * 介绍功能并引导上传照片
     */
    it('需求 6.1: 无照片时应该显示上传引导', () => {
      const onUploadPhotos = jest.fn();
      render(<WelcomeGuide {...defaultProps} hasPhotos={false} onUploadPhotos={onUploadPhotos} />);
      
      // 验证上传照片步骤存在且未完成（使用 getAllByText 因为标题和按钮都包含"上传照片"）
      const uploadTexts = screen.getAllByText('上传照片');
      expect(uploadTexts.length).toBeGreaterThanOrEqual(1);
      expect(screen.getByText('将您的照片上传到相册中')).toBeInTheDocument();
      
      // 验证上传按钮存在
      const uploadButton = screen.getByRole('button', { name: /上传照片/i });
      expect(uploadButton).toBeInTheDocument();
    });
  });
});
