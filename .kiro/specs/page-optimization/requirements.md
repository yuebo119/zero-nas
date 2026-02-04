# 需求文档

## 简介

本文档定义了 Nexus NAS 系统中三个核心页面模块的优化需求：AI 智能相册、安全中心和系统设置。目标是完善现有功能实现，提升用户体验，并确保所有功能完整可用。

## 术语表

- **AI_Album**: AI 智能相册模块，提供人脸识别、语义搜索、自动标签等 AI 功能
- **Security_Center**: 安全中心模块，提供安全评分、防火墙规则、两步验证和安全事件管理
- **System_Settings**: 系统设置模块，提供系统配置和个人偏好设置功能
- **ONNX_Runtime**: 开放神经网络交换格式运行时，用于本地 AI 模型推理
- **CLIP**: Contrastive Language-Image Pre-Training，用于图像语义搜索的 AI 模型
- **Two_Factor_Auth**: 两步验证，增强账户安全的身份验证方式
- **Firewall_Rule**: 防火墙规则，用于控制网络访问的安全策略
- **QR_Code**: 二维码，用于两步验证设置时扫描配置

## 需求

### 需求 1：AI 相册人脸识别与管理

**用户故事:** 作为用户，我希望系统能自动识别照片中的人脸并进行分类管理，以便我能快速找到特定人物的所有照片。

#### 验收标准

1. WHEN 用户上传照片 THEN AI_Album SHALL 自动检测照片中的人脸并提取特征向量
2. WHEN 检测到新人脸 THEN AI_Album SHALL 自动将其聚类到已有人物或创建新人物分组
3. WHEN 用户点击人物卡片 THEN AI_Album SHALL 显示该人物的所有照片列表
4. WHEN 用户为人物命名 THEN AI_Album SHALL 保存名称并在所有相关位置显示
5. WHEN 用户选择多个人物进行合并 THEN AI_Album SHALL 将所有照片归并到一个人物下
6. WHEN 用户点击重新聚类按钮 THEN AI_Album SHALL 重新分析所有人脸并更新分组
7. IF 人脸检测失败 THEN AI_Album SHALL 记录错误日志并继续处理其他照片

### 需求 2：AI 相册语义搜索

**用户故事:** 作为用户，我希望能用自然语言描述来搜索照片，以便快速找到特定场景或内容的照片。

#### 验收标准

1. WHEN 用户输入搜索词（如"海边日落"） THEN AI_Album SHALL 返回语义相关的照片列表
2. WHEN 显示搜索结果 THEN AI_Album SHALL 按相似度分数降序排列并显示匹配度百分比
3. WHEN 用户点击搜索结果中的照片 THEN AI_Album SHALL 打开照片查看器显示完整图片
4. WHEN 搜索完成 THEN AI_Album SHALL 将搜索词添加到搜索历史记录
5. WHEN 用户点击搜索历史项 THEN AI_Album SHALL 自动执行该搜索
6. IF 搜索无结果 THEN AI_Album SHALL 显示友好提示并建议尝试其他描述词

### 需求 3：AI 相册标签分类

**用户故事:** 作为用户，我希望能通过预定义的标签分类浏览照片，以便按场景、活动、季节等维度查看照片。

#### 验收标准

1. WHEN 用户进入标签视图 THEN AI_Album SHALL 显示按类别分组的标签列表（场景、活动、人物、物品、季节、情绪）
2. WHEN 用户点击某个标签 THEN AI_Album SHALL 执行语义搜索并显示相关照片
3. WHEN 显示标签搜索结果 THEN AI_Album SHALL 提供面包屑导航支持返回标签列表
4. IF 标签搜索无结果 THEN AI_Album SHALL 显示空状态提示

### 需求 4：AI 处理状态监控

**用户故事:** 作为用户，我希望能实时查看 AI 处理进度和模型状态，以便了解系统处理能力和进度。

#### 验收标准

1. THE AI_Album SHALL 显示总照片数、已处理数、待处理数的统计信息
2. THE AI_Album SHALL 显示检测到的人脸数和识别的人物数
3. THE AI_Album SHALL 显示处理进度百分比和进度条
4. THE AI_Album SHALL 显示各 AI 模型（人脸检测、人脸识别、图像编码、文本编码）的加载状态
5. WHEN AI 正在处理照片 THEN AI_Album SHALL 显示处理中状态指示器
6. WHEN 用户点击处理照片按钮 THEN AI_Album SHALL 触发批量处理任务

### 需求 5：安全中心概览

**用户故事:** 作为用户，我希望能一目了然地查看系统安全状态，以便及时发现和处理安全风险。

#### 验收标准

1. THE Security_Center SHALL 显示安全评分（0-100）和对应的安全等级（安全/良好/一般/危险）
2. THE Security_Center SHALL 显示两步验证启用状态
3. THE Security_Center SHALL 显示防火墙启用状态
4. THE Security_Center SHALL 显示活跃会话数和已阻止 IP 数
5. WHEN 存在安全建议 THEN Security_Center SHALL 按严重程度显示建议列表
6. THE Security_Center SHALL 显示最近的安全事件摘要

### 需求 6：防火墙规则管理

**用户故事:** 作为管理员，我希望能管理防火墙规则，以便控制系统的网络访问权限。

#### 验收标准

1. THE Security_Center SHALL 显示所有防火墙规则列表，包含名称、类型、IP 地址、命中次数
2. WHEN 管理员点击添加规则按钮 THEN Security_Center SHALL 显示规则创建对话框
3. WHEN 管理员提交新规则 THEN Security_Center SHALL 验证输入并创建规则
4. WHEN 管理员切换规则启用状态 THEN Security_Center SHALL 立即更新规则状态
5. WHEN 管理员点击编辑规则 THEN Security_Center SHALL 显示预填充的编辑对话框
6. WHEN 管理员确认删除规则 THEN Security_Center SHALL 删除规则并刷新列表
7. IF 规则创建失败 THEN Security_Center SHALL 显示错误提示

### 需求 7：两步验证设置

**用户故事:** 作为用户，我希望能设置两步验证，以便增强账户安全性。

#### 验收标准

1. WHEN 两步验证未启用 THEN Security_Center SHALL 显示启用按钮和功能说明
2. WHEN 用户点击启用两步验证 THEN Security_Center SHALL 生成密钥和二维码
3. THE Security_Center SHALL 显示可扫描的 QR_Code 图像用于验证器应用配置
4. THE Security_Center SHALL 显示手动输入的密钥字符串
5. THE Security_Center SHALL 生成并显示备份码列表
6. WHEN 用户输入验证码并验证成功 THEN Security_Center SHALL 启用两步验证
7. WHEN 两步验证已启用 THEN Security_Center SHALL 显示启用时间和禁用按钮
8. WHEN 用户确认禁用两步验证 THEN Security_Center SHALL 禁用并更新状态

### 需求 8：安全事件监控

**用户故事:** 作为管理员，我希望能查看所有安全相关事件，以便监控系统安全状况。

#### 验收标准

1. THE Security_Center SHALL 显示安全事件列表，包含事件类型、描述、IP 地址、级别、时间
2. THE Security_Center SHALL 为不同级别事件显示对应的图标和颜色标识
3. THE Security_Center SHALL 支持事件类型的中文显示（登录失败、登录成功、密码修改等）
4. IF 无安全事件 THEN Security_Center SHALL 显示空状态提示

### 需求 9：系统配置管理

**用户故事:** 作为管理员，我希望能配置系统基本设置，以便自定义系统行为。

#### 验收标准

1. WHEN 管理员修改站点名称和描述 THEN System_Settings SHALL 保存并应用更改
2. WHEN 管理员切换用户注册开关 THEN System_Settings SHALL 更新注册策略
3. WHEN 管理员设置默认存储配额 THEN System_Settings SHALL 验证输入并保存（单位：GB）
4. WHEN 管理员设置最大文件大小 THEN System_Settings SHALL 验证输入并保存（单位：GB）
5. WHEN 管理员启用维护模式 THEN System_Settings SHALL 显示维护消息输入框
6. IF 输入值无效 THEN System_Settings SHALL 显示验证错误提示

### 需求 10：安全设置管理

**用户故事:** 作为管理员，我希望能配置登录保护和会话管理策略，以便增强系统安全性。

#### 验收标准

1. WHEN 管理员设置最大登录尝试次数 THEN System_Settings SHALL 验证范围（1-20）并保存
2. WHEN 管理员设置账户锁定时长 THEN System_Settings SHALL 验证范围（1-1440分钟）并保存
3. WHEN 管理员设置会话超时时间 THEN System_Settings SHALL 验证范围（5-10080分钟）并保存
4. IF 输入值超出范围 THEN System_Settings SHALL 显示具体的范围限制提示

### 需求 11：通知设置管理

**用户故事:** 作为管理员，我希望能配置邮件服务器，以便系统能发送通知邮件。

#### 验收标准

1. WHEN 管理员启用 SMTP THEN System_Settings SHALL 显示服务器配置表单
2. WHEN 管理员配置 SMTP 服务器 THEN System_Settings SHALL 验证主机地址和端口（1-65535）
3. WHEN 管理员配置发件人信息 THEN System_Settings SHALL 验证邮箱格式
4. WHEN 管理员保存通知设置 THEN System_Settings SHALL 清空密码字段以保护安全
5. IF SMTP 配置不完整 THEN System_Settings SHALL 显示必填字段提示

### 需求 12：个人偏好设置

**用户故事:** 作为用户，我希望能自定义界面主题和通知偏好，以便获得个性化的使用体验。

#### 验收标准

1. WHEN 用户选择主题风格 THEN System_Settings SHALL 提供 SpaceOS、Apple、Minimal 三种选项
2. WHEN 用户选择颜色模式 THEN System_Settings SHALL 提供浅色、深色、跟随系统三种选项
3. WHEN 用户选择界面语言 THEN System_Settings SHALL 提供简体中文、繁体中文、英语、日语选项
4. WHEN 用户配置通知偏好 THEN System_Settings SHALL 支持启用/禁用桌面通知和邮件通知
5. WHEN 用户选择默认文件视图 THEN System_Settings SHALL 提供列表视图和网格视图选项
6. WHEN 用户保存偏好设置 THEN System_Settings SHALL 立即应用主题和颜色模式更改

### 需求 13：会话管理

**用户故事:** 作为用户，我希望能查看和管理我的登录会话，以便确保账户安全。

#### 验收标准

1. THE Security_Center SHALL 显示所有活跃会话列表，包含 IP 地址、设备信息、登录时间
2. THE Security_Center SHALL 标识当前会话
3. WHEN 用户终止某个会话 THEN Security_Center SHALL 使该会话失效
4. WHEN 用户终止所有其他会话 THEN Security_Center SHALL 保留当前会话并终止其他所有会话

### 需求 14：照片查看器集成

**用户故事:** 作为用户，我希望能在 AI 相册中直接查看照片详情，以便获得流畅的浏览体验。

#### 验收标准

1. WHEN 用户点击照片缩略图 THEN AI_Album SHALL 打开全屏照片查看器
2. THE 照片查看器 SHALL 支持左右切换浏览同组照片
3. THE 照片查看器 SHALL 显示照片名称和拍摄时间
4. WHEN 用户关闭查看器 THEN AI_Album SHALL 返回之前的浏览位置

### 需求 15：响应式布局优化

**用户故事:** 作为用户，我希望在不同设备上都能获得良好的使用体验。

#### 验收标准

1. THE AI_Album SHALL 在移动端显示 2 列网格，在桌面端显示 4-6 列网格
2. THE Security_Center SHALL 在移动端将卡片垂直堆叠，在桌面端并排显示
3. THE System_Settings SHALL 在移动端简化标签页显示，在桌面端显示完整标签名称
4. WHERE 屏幕宽度小于 768px THEN 所有模块 SHALL 隐藏次要信息以优化空间利用
