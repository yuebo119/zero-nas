# 实现计划: 页面优化

## 概述

本实现计划将 AI 智能相册、安全中心和系统设置三个页面模块的设计转化为可执行的编码任务。任务按模块组织，每个任务都包含具体的实现目标和需求引用。

## 任务

- [x] 1. 创建工具函数和验证逻辑
  - [x] 1.1 创建 AI 相册工具函数模块
    - 创建 `frontend/src/lib/ai-utils.ts` 文件
    - 实现搜索结果排序函数 `sortByScore`
    - 实现搜索历史管理函数 `addToSearchHistory`
    - 实现进度计算函数 `calculateProgress`
    - 实现认证 URL 生成函数 `getAuthenticatedThumbnailUrl`
    - _需求: 2.2, 2.4, 4.1, 4.3_

  - [x] 1.2 编写 AI 相册工具函数属性测试
    - 创建 `frontend/src/__tests__/lib/ai-utils.property.test.ts` 文件
    - **属性 1: 搜索结果按分数降序排列**
    - **属性 2: 搜索历史记录管理**
    - **属性 3: AI 处理进度计算**
    - _需求: 2.2, 2.4, 4.1, 4.3_

  - [x] 1.3 创建安全中心工具函数模块
    - 创建 `frontend/src/lib/security-utils.ts` 文件
    - 实现安全评分到等级映射函数 `getSecurityLevel`
    - 实现安全事件类型翻译函数 `translateEventType`
    - 实现安全级别样式获取函数 `getLevelStyle`
    - 实现防火墙规则验证函数 `validateFirewallRule`
    - 实现 IP 地址验证函数 `isValidIPAddress`
    - 实现 CIDR 格式验证函数 `isValidCIDR`
    - _需求: 5.1, 6.3, 8.2, 8.3_

  - [x] 1.4 编写安全中心工具函数属性测试
    - 创建 `frontend/src/__tests__/lib/security-utils.property.test.ts` 文件
    - **属性 4: 安全评分到等级映射**
    - **属性 5: 防火墙规则验证**
    - **属性 6: 安全事件类型翻译完整性**
    - _需求: 5.1, 6.3, 8.3_

  - [x] 1.5 创建设置验证工具函数模块
    - 创建 `frontend/src/lib/settings-validation.ts` 文件
    - 实现数值验证函数 `validatePositiveNumber`
    - 实现范围验证函数 `validateRange`
    - 实现 SMTP 端口验证函数 `validateSMTPPort`
    - 实现邮箱格式验证函数 `validateEmail`
    - 实现人物合并请求验证函数 `validateMergeRequest`
    - _需求: 9.3, 9.4, 10.1, 10.2, 10.3, 11.2, 11.3, 1.5_

  - [x] 1.6 编写设置验证工具函数属性测试
    - 创建 `frontend/src/__tests__/lib/settings-validation.property.test.ts` 文件
    - **属性 7: 数值输入验证**
    - **属性 8: 范围输入验证**
    - **属性 9: SMTP 端口验证**
    - **属性 10: 邮箱格式验证**
    - **属性 11: 人物合并请求验证**
    - _需求: 9.3, 9.4, 10.1, 10.2, 10.3, 11.2, 11.3, 1.5_

- [x] 2. 检查点 - 确保所有工具函数测试通过
  - 运行 `npm test` 确保所有属性测试通过
  - 如有问题请询问用户

- [x] 3. 优化 AI 智能相册模块
  - [x] 3.1 重构 AI 相册页面组件
    - 更新 `frontend/src/app/(dashboard)/ai-album/page.tsx`
    - 使用新的工具函数替换内联逻辑
    - 优化状态管理和事件处理
    - 添加错误边界处理
    - _需求: 1.3, 1.4, 1.5, 1.6, 2.1, 2.3, 2.5, 2.6_

  - [x] 3.2 优化 PersonGrid 组件
    - 更新 `frontend/src/components/ai/PersonGrid.tsx`
    - 添加合并请求验证
    - 优化选择状态管理
    - 改进空状态显示
    - _需求: 1.3, 1.4, 1.5_

  - [x] 3.3 优化 SemanticSearch 组件
    - 更新 `frontend/src/components/ai/SemanticSearch.tsx`
    - 使用工具函数处理搜索历史
    - 优化搜索结果排序显示
    - 改进加载状态和错误处理
    - _需求: 2.1, 2.2, 2.4, 2.5, 2.6_

  - [x] 3.4 优化 TagsView 组件
    - 更新 `frontend/src/components/ai/TagsView.tsx`
    - 优化标签分类显示
    - 改进面包屑导航
    - 优化空状态处理
    - _需求: 3.1, 3.2, 3.3, 3.4_

  - [x] 3.5 优化 AIStatusCard 组件
    - 更新 `frontend/src/components/ai/AIStatusCard.tsx`
    - 使用工具函数计算进度
    - 优化模型状态显示
    - 改进统计数据展示
    - _需求: 4.1, 4.2, 4.3, 4.4, 4.5, 4.6_

  - [x] 3.6 编写 AI 相册组件单元测试
    - 创建 `frontend/src/__tests__/components/ai/PersonGrid.test.tsx`
    - 创建 `frontend/src/__tests__/components/ai/SemanticSearch.test.tsx`
    - 测试组件渲染和交互行为
    - _需求: 1.3, 2.3, 2.5_

- [x] 4. 检查点 - 确保 AI 相册模块测试通过
  - 运行测试确保所有 AI 相册相关测试通过
  - 如有问题请询问用户

- [x] 5. 优化安全中心模块
  - [x] 5.1 重构安全中心页面组件
    - 更新 `frontend/src/app/(dashboard)/security/page.tsx`
    - 添加会话管理标签页
    - 优化标签页切换逻辑
    - 使用新的工具函数
    - _需求: 5.1, 5.2, 5.3, 5.4, 5.5, 5.6, 13.1_

  - [x] 5.2 优化 SecurityScoreCard 组件
    - 更新 `frontend/src/components/security/SecurityScoreCard.tsx`
    - 使用工具函数获取安全等级
    - 优化评分显示动画
    - 改进状态指示器
    - _需求: 5.1, 5.2, 5.3, 5.4_

  - [x] 5.3 优化 FirewallRuleList 组件
    - 更新 `frontend/src/components/security/FirewallRuleList.tsx`
    - 添加规则验证逻辑
    - 优化表格显示
    - 改进删除确认交互
    - _需求: 6.1, 6.4, 6.5, 6.6_

  - [x] 5.4 优化 NewFirewallRuleDialog 组件
    - 更新 `frontend/src/components/security/NewFirewallRuleDialog.tsx`
    - 使用验证工具函数
    - 添加实时验证反馈
    - 优化表单交互
    - _需求: 6.2, 6.3, 6.7_

  - [x] 5.5 优化 TwoFactorSetup 组件
    - 更新 `frontend/src/components/security/TwoFactorSetup.tsx`
    - 添加 QR 码图像显示功能
    - 优化备份码显示
    - 改进验证流程
    - _需求: 7.1, 7.2, 7.3, 7.4, 7.5, 7.6, 7.7, 7.8_

  - [x] 5.6 优化 SecurityEventList 组件
    - 更新 `frontend/src/components/security/SecurityEventList.tsx`
    - 使用工具函数翻译事件类型
    - 优化级别样式显示
    - 改进空状态处理
    - _需求: 8.1, 8.2, 8.3, 8.4_

  - [x] 5.7 创建 SessionManager 组件
    - 创建 `frontend/src/components/security/SessionManager.tsx`
    - 实现会话列表显示
    - 实现当前会话标识
    - 实现单个会话终止功能
    - 实现终止所有其他会话功能
    - _需求: 13.1, 13.2, 13.3, 13.4_

  - [x] 5.8 更新安全组件导出
    - 更新 `frontend/src/components/security/index.ts`
    - 导出 SessionManager 组件
    - _需求: 13.1_

  - [x] 5.9 编写安全中心组件单元测试
    - 创建 `frontend/src/__tests__/components/security/SecurityScoreCard.test.tsx`
    - 创建 `frontend/src/__tests__/components/security/TwoFactorSetup.test.tsx`
    - 创建 `frontend/src/__tests__/components/security/SessionManager.test.tsx`
    - 测试组件渲染和交互行为
    - _需求: 5.1, 7.3, 13.2_

- [x] 6. 检查点 - 确保安全中心模块测试通过
  - 运行测试确保所有安全中心相关测试通过
  - 如有问题请询问用户

- [x] 7. 优化系统设置模块
  - [x] 7.1 重构系统设置页面组件
    - 更新 `frontend/src/app/(dashboard)/settings/page.tsx`
    - 优化标签页响应式显示
    - 改进权限检查逻辑
    - _需求: 12.1, 12.2, 12.3, 15.3_

  - [x] 7.2 优化 SystemConfigPanel 组件
    - 更新 `frontend/src/components/settings/SystemConfigPanel.tsx`
    - 使用验证工具函数
    - 添加实时验证反馈
    - 修复表单初始化问题
    - 优化保存按钮状态
    - _需求: 9.1, 9.2, 9.3, 9.4, 9.5, 9.6_

  - [x] 7.3 优化 SecuritySettingsPanel 组件
    - 更新 `frontend/src/components/settings/SecuritySettingsPanel.tsx`
    - 使用范围验证工具函数
    - 添加验证错误提示
    - 优化表单布局
    - _需求: 10.1, 10.2, 10.3, 10.4_

  - [x] 7.4 优化 NotificationSettingsPanel 组件
    - 更新 `frontend/src/components/settings/NotificationSettingsPanel.tsx`
    - 使用端口和邮箱验证工具函数
    - 添加必填字段提示
    - 优化 SMTP 配置表单
    - _需求: 11.1, 11.2, 11.3, 11.4, 11.5_

  - [x] 7.5 优化 UserPreferencesPanel 组件
    - 更新 `frontend/src/components/settings/UserPreferencesPanel.tsx`
    - 优化主题选择交互
    - 改进颜色模式切换
    - 优化通知设置布局
    - _需求: 12.1, 12.2, 12.3, 12.4, 12.5, 12.6_

  - [x] 7.6 编写系统设置组件单元测试
    - 创建 `frontend/src/__tests__/components/settings/SystemConfigPanel.test.tsx`
    - 创建 `frontend/src/__tests__/components/settings/UserPreferencesPanel.test.tsx`
    - 测试组件渲染和验证行为
    - _需求: 9.3, 12.1_

- [x] 8. 检查点 - 确保系统设置模块测试通过
  - 运行测试确保所有系统设置相关测试通过
  - 如有问题请询问用户

- [x] 9. 响应式布局优化
  - [x] 9.1 优化 AI 相册响应式布局
    - 更新照片网格的响应式列数配置
    - 优化移动端人物卡片显示
    - 调整搜索框在移动端的布局
    - _需求: 15.1_

  - [x] 9.2 优化安全中心响应式布局
    - 调整卡片在移动端的堆叠方式
    - 优化表格在移动端的显示
    - 改进标签页在移动端的交互
    - _需求: 15.2_

  - [x] 9.3 优化系统设置响应式布局
    - 简化移动端标签页显示
    - 优化表单在移动端的布局
    - 调整按钮在移动端的位置
    - _需求: 15.3, 15.4_

  - [x] 9.4 编写响应式布局属性测试
    - 创建 `frontend/src/__tests__/lib/responsive-utils.property.test.ts`
    - **属性 12: 响应式网格列数**
    - _需求: 15.1_

- [x] 10. 最终检查点 - 确保所有测试通过
  - 运行 `npm test` 确保所有测试通过
  - 运行 `npm run lint` 确保代码风格一致
  - 运行 `npm run build` 确保构建成功
  - 如有问题请询问用户

## 备注

- 所有任务都是必需的，确保从一开始就全面测试
- 每个属性测试必须运行至少 100 次迭代
- 测试标签格式: **Feature: page-optimization, Property {number}: {property_text}**
- 检查点用于确保增量验证，及时发现问题
