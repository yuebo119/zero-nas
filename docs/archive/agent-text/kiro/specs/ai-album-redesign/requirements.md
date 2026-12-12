# 需求文档

## 简介

本文档定义了 AI 智能相册功能的重新设计需求，旨在修复 AI 处理完成后相册不显示的 bug，并重新设计整个 AI 相册页面，使其更美观、人性化、现代化。

## 术语表

- **AI_Album_System**: AI 智能相册系统，负责人脸识别、语义搜索、自动标签等功能
- **Face_Detection_Service**: 人脸检测服务，使用 YOLO 模型检测照片中的人脸
- **Face_Clustering_Service**: 人脸聚类服务，将检测到的人脸按相似度分组为不同人物
- **Person_Entity**: 人物实体，代表一个被识别的人物，包含名称、封面照片等信息
- **Face_Entity**: 人脸实体，代表照片中检测到的一个人脸，包含位置、特征向量等信息
- **Processing_Status_Component**: 处理状态组件，显示 AI 处理进度和模型状态
- **Person_Grid_Component**: 人物网格组件，以卡片形式展示识别的人物列表
- **Semantic_Search_Component**: 语义搜索组件，支持自然语言搜索照片

## 需求

### 需求 1：修复 AI 处理后人物不显示的问题

**用户故事：** 作为用户，我希望 AI 处理完照片后能自动显示识别的人物，以便我能浏览和管理这些人物。

#### 验收标准

1. WHEN AI_Album_System 完成照片处理 THEN Face_Clustering_Service SHALL 自动执行人脸聚类并创建 Person_Entity 记录
2. WHEN 新的 Face_Entity 被检测到 THEN AI_Album_System SHALL 尝试将其关联到现有的 Person_Entity 或创建新的 Person_Entity
3. WHEN 用户访问 AI 相册页面 THEN Person_Grid_Component SHALL 显示所有已识别的人物，包括刚处理完成的
4. IF AI 处理过程中发生错误 THEN AI_Album_System SHALL 记录错误日志并在 UI 上显示友好的错误提示
5. WHEN 照片处理完成但未检测到人脸 THEN AI_Album_System SHALL 正确更新处理状态而不创建空的 Person_Entity

### 需求 2：重新设计 AI 相册页面布局

**用户故事：** 作为用户，我希望 AI 相册页面具有现代化的视觉设计，以便获得更好的使用体验。

#### 验收标准

1. THE AI_Album_System SHALL 采用全新的页面布局，包含顶部导航区、主内容区和侧边状态区
2. WHEN 用户首次访问 AI 相册 THEN AI_Album_System SHALL 显示引导卡片，介绍 AI 功能并引导用户开始使用
3. THE Person_Grid_Component SHALL 使用响应式网格布局，在不同屏幕尺寸下自适应显示 2-6 列
4. WHEN 鼠标悬停在人物卡片上 THEN Person_Grid_Component SHALL 显示平滑的悬停动画效果
5. THE AI_Album_System SHALL 支持深色模式和浅色模式，并与系统主题保持一致

### 需求 3：优化 AI 处理状态展示

**用户故事：** 作为用户，我希望能清晰地了解 AI 处理进度和状态，以便知道系统正在做什么。

#### 验收标准

1. THE Processing_Status_Component SHALL 使用可视化进度条显示处理进度，包含已处理数量和总数量
2. WHEN AI 正在处理照片 THEN Processing_Status_Component SHALL 显示动态的处理动画和当前处理的照片信息
3. THE Processing_Status_Component SHALL 显示各 AI 模型的加载状态，使用图标和颜色区分已加载和未加载
4. WHEN 所有照片处理完成 THEN Processing_Status_Component SHALL 显示完成状态和处理统计摘要
5. IF AI 模型未加载 THEN Processing_Status_Component SHALL 显示明确的提示和一键下载按钮

### 需求 4：增强人物卡片设计

**用户故事：** 作为用户，我希望人物卡片能展示更丰富的信息和更美观的视觉效果。

#### 验收标准

1. THE Person_Grid_Component SHALL 为每个人物卡片显示封面照片、名称和照片数量
2. WHEN 人物未命名 THEN Person_Grid_Component SHALL 显示"未命名"占位符并提供快速命名入口
3. THE Person_Grid_Component SHALL 在人物卡片上显示最近照片的缩略图预览（最多 4 张）
4. WHEN 用户点击人物卡片 THEN AI_Album_System SHALL 平滑过渡到人物详情视图
5. THE Person_Grid_Component SHALL 支持多选模式，允许用户选择多个人物进行合并操作

### 需求 5：优化语义搜索体验

**用户故事：** 作为用户，我希望语义搜索功能更易用、更智能，以便快速找到想要的照片。

#### 验收标准

1. THE Semantic_Search_Component SHALL 提供大型搜索输入框，支持自然语言输入
2. WHEN 用户输入搜索词 THEN Semantic_Search_Component SHALL 显示搜索建议和热门标签
3. THE Semantic_Search_Component SHALL 在搜索结果中显示相似度分数，并按分数降序排列
4. WHEN 搜索无结果 THEN Semantic_Search_Component SHALL 显示友好的空状态提示和搜索建议
5. THE Semantic_Search_Component SHALL 保存最近的搜索历史，支持快速重复搜索

### 需求 6：添加空状态和引导设计

**用户故事：** 作为新用户，我希望在没有数据时能看到友好的引导，以便了解如何开始使用 AI 相册。

#### 验收标准

1. WHEN 用户首次访问且无照片 THEN AI_Album_System SHALL 显示欢迎引导卡片，介绍功能并引导上传照片
2. WHEN 无识别的人物 THEN Person_Grid_Component SHALL 显示空状态插图和操作提示
3. WHEN AI 模型未下载 THEN AI_Album_System SHALL 显示模型下载引导，解释各模型的功能
4. THE AI_Album_System SHALL 在关键操作位置提供工具提示，帮助用户理解功能
5. WHEN 用户完成首次 AI 处理 THEN AI_Album_System SHALL 显示成功提示和下一步操作建议

### 需求 7：优化人物详情视图

**用户故事：** 作为用户，我希望人物详情视图能展示该人物的所有照片，并支持便捷的浏览和管理。

#### 验收标准

1. WHEN 用户进入人物详情视图 THEN AI_Album_System SHALL 显示该人物的所有照片，按时间倒序排列
2. THE AI_Album_System SHALL 在人物详情视图顶部显示人物信息卡片，包含名称、照片数量和编辑按钮
3. WHEN 用户点击照片 THEN AI_Album_System SHALL 打开全屏照片查看器，支持左右滑动浏览
4. THE AI_Album_System SHALL 支持在人物详情视图中批量选择照片进行操作
5. WHEN 用户返回人物列表 THEN AI_Album_System SHALL 使用平滑的过渡动画

### 需求 8：添加实时处理反馈

**用户故事：** 作为用户，我希望能实时看到 AI 处理的进度和结果，以便了解处理状态。

#### 验收标准

1. WHEN AI 开始处理照片 THEN AI_Album_System SHALL 通过 SignalR 实时推送处理进度到前端
2. THE Processing_Status_Component SHALL 实时更新处理进度，无需手动刷新页面
3. WHEN 新的人物被识别 THEN Person_Grid_Component SHALL 自动添加新的人物卡片，带有入场动画
4. WHEN 处理出错 THEN AI_Album_System SHALL 实时显示错误通知，包含错误详情和重试按钮
5. THE AI_Album_System SHALL 在处理完成后自动刷新人物列表和统计数据

### 需求 9：优化移动端体验

**用户故事：** 作为移动端用户，我希望 AI 相册在手机上也能有良好的使用体验。

#### 验收标准

1. THE AI_Album_System SHALL 在移动端使用底部导航栏替代侧边栏
2. THE Person_Grid_Component SHALL 在移动端显示 2 列网格，卡片尺寸适配触摸操作
3. WHEN 用户在移动端搜索 THEN Semantic_Search_Component SHALL 显示全屏搜索界面
4. THE AI_Album_System SHALL 支持触摸手势，包括滑动浏览和捏合缩放
5. WHEN 用户在移动端查看照片 THEN AI_Album_System SHALL 支持全屏沉浸式浏览

### 需求 10：性能优化

**用户故事：** 作为用户，我希望 AI 相册页面加载快速、操作流畅，以便获得良好的使用体验。

#### 验收标准

1. THE AI_Album_System SHALL 使用虚拟滚动技术，支持大量人物和照片的流畅滚动
2. THE Person_Grid_Component SHALL 使用图片懒加载，仅加载可视区域内的图片
3. WHEN 用户滚动页面 THEN AI_Album_System SHALL 保持 60fps 的流畅帧率
4. THE AI_Album_System SHALL 缓存已加载的数据，减少重复请求
5. WHEN 网络较慢 THEN AI_Album_System SHALL 显示骨架屏占位符，提供加载反馈
