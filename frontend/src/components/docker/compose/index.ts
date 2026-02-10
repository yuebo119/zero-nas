/**
 * Docker Compose 组件统一导出
 *
 * 集中导出所有 Compose 相关组件、Props 接口和辅助函数，
 * 方便外部模块通过单一入口引用。
 *
 * 组件列表：
 * - ComposeProjectList      项目列表（搜索过滤、展开服务详情、生命周期操作）
 * - ComposeProjectDetail    项目详情（编辑器、服务状态、环境变量、版本历史 Tabs）
 * - ComposeEditor           YAML 编辑器（CodeMirror 6，语法高亮，实时验证）
 * - ComposeDeployDialog     部署确认对话框（服务预览、实时进度、结果反馈）
 * - ComposeEnvEditor        环境变量编辑器（CRUD、敏感掩码、.env 导入导出）
 * - ComposeVersionHistory   版本历史列表（回滚确认）
 * - ComposeScaleDialog      扩缩容对话框（副本数量调整，范围 0-10）
 * - ComposeTemplateGallery  模板库画廊（分类筛选、卡片网格）
 * - ComposeTemplateDeployDialog 模板部署对话框（参数配置、文件预览、一键部署）
 * - ComposeServiceLogs      实时日志查看器（SignalR、ANSI 渲染、自动滚动）
 */

// ============================================
// Compose 标签页组件（Docker 管理页面集成入口）
// ============================================
export { ComposeTab } from './ComposeTab';
export type { ComposeTabProps } from './ComposeTab';

// ============================================
// 项目列表组件
// ============================================
export { ComposeProjectList } from './ComposeProjectList';

// ============================================
// 项目详情组件
// ============================================
export { ComposeProjectDetail } from './ComposeProjectDetail';
export type { ComposeProjectDetailProps } from './ComposeProjectDetail';

// ============================================
// YAML 编辑器组件
// ============================================
export { ComposeEditor } from './ComposeEditor';
export type { ComposeEditorProps } from './ComposeEditor';

// ============================================
// 部署确认对话框组件
// ============================================
export { ComposeDeployDialog } from './ComposeDeployDialog';
export type { ComposeDeployDialogProps } from './ComposeDeployDialog';

// ============================================
// 环境变量编辑器组件
// ============================================
export { ComposeEnvEditor } from './ComposeEnvEditor';
export type { ComposeEnvEditorProps } from './ComposeEnvEditor';

// ============================================
// 版本历史组件
// ============================================
export { ComposeVersionHistory } from './ComposeVersionHistory';
export type { ComposeVersionHistoryProps } from './ComposeVersionHistory';

// ============================================
// 扩缩容对话框组件
// ============================================
export { ComposeScaleDialog } from './ComposeScaleDialog';
export type { ComposeScaleDialogProps } from './ComposeScaleDialog';

// ============================================
// 模板库画廊组件
// ============================================
export { ComposeTemplateGallery } from './ComposeTemplateGallery';
export type { ComposeTemplateGalleryProps } from './ComposeTemplateGallery';

// ============================================
// 模板部署对话框组件
// ============================================
export {
  ComposeTemplateDeployDialog,
  replaceTemplatePlaceholders,
} from './ComposeTemplateDeployDialog';
export type { ComposeTemplateDeployDialogProps } from './ComposeTemplateDeployDialog';

// ============================================
// 实时日志查看器组件
// ============================================
export {
  ComposeServiceLogs,
  parseAnsiToHtml,
  stripAnsiCodes,
} from './ComposeServiceLogs';
export type { ComposeServiceLogsProps } from './ComposeServiceLogs';
