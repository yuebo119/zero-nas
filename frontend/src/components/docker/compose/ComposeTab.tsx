'use client';

/**
 * Docker Compose 标签页组件
 *
 * 作为 Docker 管理页面中 Compose Tab 的内容区域，
 * 整合所有 Compose 相关子组件：
 * - ComposeProjectList：项目列表（搜索、展开、操作）
 * - ComposeProjectDetail：项目详情（编辑器、服务、环境变量、版本历史）
 * - ComposeDeployDialog：部署确认对话框
 * - ComposeTemplateGallery：{t('composeTab.templates')}画廊
 * - ComposeTemplateDeployDialog：模板部署对话框
 *
 * 遵循 SRP 原则，将 Compose Tab 的逻辑从 Docker 页面中分离，
 * 保持 Docker 页面的简洁性。
 *
 * Requirements: 10.1
 */

import { useState, useCallback } from 'react';
import { useTranslations } from 'next-intl';
import { useComposeStore } from '@/stores/useComposeStore';
import { useComposeProject } from '@/hooks/useCompose';
import {
  ComposeProjectList,
  ComposeProjectDetail,
  ComposeDeployDialog,
  ComposeTemplateGallery,
  ComposeTemplateDeployDialog,
} from '@/components/docker/compose';
import type { ComposeTemplate } from '@/types/compose';

// ============================================
// 类型定义
// ============================================

/** ComposeTab 组件 Props */
export interface ComposeTabProps {
  /** 自定义类名 */
  className?: string;
}

// ============================================
// 主组件：ComposeTab
// ============================================

/**
 * Compose 标签页内容组件
 *
 * 管理 Compose 页面的两种视图模式：
 * 1. 列表视图 - 显示所有 Compose 项目列表
 * 2. 详情视图 - 显示选中项目的详细信息
 *
 * 同时管理以下对话框状态：
 * - 部署确认对话框
 * - {t('composeTab.templates')}画廊
 * - 模板部署对话框
 */
export function ComposeTab({ className }: ComposeTabProps) {
  const t = useTranslations('docker');
  // ---- Store 状态 ----
  const selectedProjectId = useComposeStore((s) => s.selectedProjectId);
  const selectProject = useComposeStore((s) => s.selectProject);

  // ---- 对话框状态 ----
  /** 部署对话框状态：包含项目 ID 和名称 */
  const [deployDialog, setDeployDialog] = useState<{
    open: boolean;
    projectId: string;
    projectName: string;
  }>({
    open: false,
    projectId: '',
    projectName: '',
  });

  /** 模板部署对话框：当前选中的模板 */
  const [selectedTemplate, setSelectedTemplate] = useState<ComposeTemplate | null>(null);

  // ---- 获取选中项目数据（用于部署对话框） ----
  const { data: selectedProject } = useComposeProject(selectedProjectId ?? '');

  // ---- 回调函数 ----

  /** 返回列表视图 */
  const handleBackToList = useCallback(() => {
    selectProject(null);
  }, [selectProject]);

  /** 打开部署对话框 */
  const _handleOpenDeployDialog = useCallback(() => {
    if (selectedProject) {
      setDeployDialog({
        open: true,
        projectId: selectedProject.id,
        projectName: selectedProject.name,
      });
    }
  }, [selectedProject]);

  /** 关闭部署对话框 */
  const handleCloseDeployDialog = useCallback((open: boolean) => {
    setDeployDialog((prev) => ({ ...prev, open }));
  }, []);

  /** 选择模板进行部署 */
  const handleSelectTemplate = useCallback((template: ComposeTemplate) => {
    setSelectedTemplate(template);
  }, []);

  /** 关闭模板部署对话框 */
  const handleCloseTemplateDialog = useCallback(() => {
    setSelectedTemplate(null);
  }, []);

  // ---- 渲染 ----

  return (
    <div className={className}>
      {/* 视图切换：列表视图 / 详情视图 */}
      {selectedProjectId ? (
        // 详情视图：显示选中项目的详细信息
        <ComposeProjectDetail
          projectId={selectedProjectId}
          onBack={handleBackToList}
        />
      ) : (
        // 列表视图：显示项目列表 + {t('composeTab.templates')}
        <div className="space-y-6">
          {/* 项目列表 */}
          <ComposeProjectList />

          {/* {t('composeTab.templates')}画廊 */}
          <div>
            <h3 className="text-lg font-semibold mb-4">{t('composeTab.templates')}</h3>
            <ComposeTemplateGallery onDeploy={handleSelectTemplate} />
          </div>
        </div>
      )}

      {/* 部署确认对话框 */}
      <ComposeDeployDialog
        projectId={deployDialog.projectId}
        projectName={deployDialog.projectName}
        open={deployDialog.open}
        onOpenChange={handleCloseDeployDialog}
      />

      {/* 模板部署对话框 */}
      <ComposeTemplateDeployDialog
        template={selectedTemplate}
        onClose={handleCloseTemplateDialog}
      />
    </div>
  );
}
