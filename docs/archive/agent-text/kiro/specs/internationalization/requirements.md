# 需求文档：国际化 (i18n)

## 简介

为 Nexus NAS 系统引入国际化支持，使前端 UI 和后端 API 能够根据用户语言偏好展示对应语言的文本内容。初始支持简体中文（zh-CN）和英文（en）两种语言，并提供可扩展的架构以便未来添加更多语言。

## 术语表

- **I18n_Framework**: 基于 next-intl 的前端国际化框架，负责翻译文本加载、语言切换和格式化
- **Locale**: 语言区域标识符，如 `zh-CN`（简体中文）或 `en`（英文）
- **Message_Bundle**: 包含特定语言所有翻译文本的 JSON 文件
- **Locale_Detector**: 负责检测用户首选语言的模块，依据浏览器设置和用户偏好
- **Language_Switcher**: 允许用户手动切换界面语言的 UI 组件
- **Format_Provider**: 负责日期、数字、文件大小等数据本地化格式化的模块
- **Backend_Localizer**: 后端 API 错误消息国际化服务，基于 .NET 资源文件
- **Locale_Store**: 基于 Zustand 的语言偏好状态管理，同步 localStorage 和用户设置
- **Locale_Middleware**: Next.js 中间件，处理语言路由前缀和语言检测

## 需求

### 需求 1：前端国际化框架集成

**用户故事：** 作为开发者，我希望集成 next-intl 国际化框架，以便所有前端页面文本支持多语言切换。

#### 验收标准

1. THE I18n_Framework SHALL 支持简体中文（zh-CN）和英文（en）两种 Locale
2. THE I18n_Framework SHALL 提供 `useTranslations` Hook 供组件获取翻译文本
3. WHEN 组件调用 `useTranslations` 获取翻译键时，THE I18n_Framework SHALL 返回当前 Locale 对应的翻译文本
4. IF 翻译键在当前 Locale 的 Message_Bundle 中不存在，THEN THE I18n_Framework SHALL 回退到默认 Locale（zh-CN）的翻译文本
5. THE I18n_Framework SHALL 支持翻译文本中的变量插值（如 `{fileName}` 占位符）

### 需求 2：语言包组织与动态加载

**用户故事：** 作为开发者，我希望语言包按模块拆分并按需加载，以便减少首屏加载体积。

#### 验收标准

1. THE Message_Bundle SHALL 按功能模块拆分为独立的 JSON 文件（如 `common.json`、`files.json`、`settings.json`）
2. WHEN 页面加载时，THE I18n_Framework SHALL 仅加载当前页面所需的 Message_Bundle
3. THE Message_Bundle SHALL 使用嵌套的 JSON 结构组织翻译键（如 `files.upload.title`）
4. WHEN 新增一种 Locale 时，THE Message_Bundle SHALL 仅需添加对应语言的 JSON 文件，无需修改代码逻辑

### 需求 3：语言检测与自动选择

**用户故事：** 作为用户，我希望系统自动检测我的浏览器语言并展示对应语言界面，以便获得无缝的使用体验。

#### 验收标准

1. WHEN 用户首次访问系统时，THE Locale_Detector SHALL 读取浏览器的 `Accept-Language` 头部确定首选语言
2. WHEN 浏览器语言与支持的 Locale 匹配时，THE Locale_Detector SHALL 自动选择该 Locale
3. IF 浏览器语言与任何支持的 Locale 均不匹配，THEN THE Locale_Detector SHALL 回退到默认 Locale（zh-CN）
4. WHEN 用户已保存语言偏好时，THE Locale_Detector SHALL 优先使用已保存的偏好而非浏览器语言

### 需求 4：语言切换组件

**用户故事：** 作为用户，我希望通过界面组件手动切换语言，以便使用我偏好的语言。

#### 验收标准

1. THE Language_Switcher SHALL 在导航栏或设置页面中展示可用语言列表
2. WHEN 用户选择一种语言时，THE Language_Switcher SHALL 立即切换界面语言，无需刷新页面
3. WHEN 语言切换完成后，THE Language_Switcher SHALL 显示当前选中的语言标识
4. THE Language_Switcher SHALL 以各语言的原生名称展示语言选项（如 "中文"、"English"）

### 需求 5：语言偏好持久化

**用户故事：** 作为用户，我希望系统记住我的语言选择，以便下次访问时自动使用上次选择的语言。

#### 验收标准

1. WHEN 用户切换语言时，THE Locale_Store SHALL 将语言偏好保存到 localStorage
2. WHEN 用户已登录并切换语言时，THE Locale_Store SHALL 同时将语言偏好同步到后端用户设置
3. WHEN 用户在新设备上登录时，THE Locale_Store SHALL 从后端用户设置中恢复语言偏好
4. IF localStorage 中的语言偏好与后端用户设置不一致，THEN THE Locale_Store SHALL 以后端用户设置为准

### 需求 6：日期、数字和文件大小格式化

**用户故事：** 作为用户，我希望日期、数字和文件大小按照我选择的语言习惯格式化显示。

#### 验收标准

1. THE Format_Provider SHALL 根据当前 Locale 格式化日期（如 zh-CN: `2025年1月15日`，en: `January 15, 2025`）
2. THE Format_Provider SHALL 根据当前 Locale 格式化数字（如 zh-CN: `1,234.56`，en: `1,234.56`）
3. THE Format_Provider SHALL 根据当前 Locale 格式化文件大小（如 zh-CN: `1.5 GB`，en: `1.5 GB`）
4. THE Format_Provider SHALL 根据当前 Locale 格式化相对时间（如 zh-CN: `3 分钟前`，en: `3 minutes ago`）
5. WHEN Locale 切换时，THE Format_Provider SHALL 立即更新所有已渲染的格式化文本

### 需求 7：后端 API 错误消息国际化

**用户故事：** 作为用户，我希望 API 返回的错误消息使用我选择的语言，以便理解错误原因。

#### 验收标准

1. THE Backend_Localizer SHALL 基于 .NET 资源文件（.resx）管理多语言错误消息
2. WHEN API 请求包含 `Accept-Language` 头部时，THE Backend_Localizer SHALL 返回对应语言的错误消息
3. IF 请求的语言不受支持，THEN THE Backend_Localizer SHALL 回退到默认语言（zh-CN）的错误消息
4. THE Backend_Localizer SHALL 为所有已定义的错误码提供中文和英文两种翻译
5. WHEN 前端切换语言时，THE I18n_Framework SHALL 在后续 API 请求中自动设置 `Accept-Language` 头部

### 需求 8：URL 路由语言前缀

**用户故事：** 作为用户，我希望 URL 中包含语言标识，以便分享特定语言版本的链接。

#### 验收标准

1. THE Locale_Middleware SHALL 支持 URL 路由中的语言前缀（如 `/zh-CN/files`、`/en/files`）
2. WHEN 用户访问不带语言前缀的 URL 时，THE Locale_Middleware SHALL 根据语言检测结果重定向到带前缀的 URL
3. WHEN 用户访问带有效语言前缀的 URL 时，THE Locale_Middleware SHALL 使用该前缀指定的 Locale
4. IF URL 中的语言前缀无效，THEN THE Locale_Middleware SHALL 重定向到默认 Locale 的对应路径

### 需求 9：现有页面文本迁移

**用户故事：** 作为开发者，我希望将所有现有硬编码中文文本迁移到翻译文件中，以便实现完整的国际化覆盖。

#### 验收标准

1. THE I18n_Framework SHALL 覆盖所有现有页面组件中的硬编码中文文本
2. WHEN 迁移完成后，THE I18n_Framework SHALL 确保所有页面在中文和英文 Locale 下均正确显示
3. THE Message_Bundle SHALL 包含所有 UI 元素的翻译，包括按钮文本、表单标签、提示消息、错误提示和页面标题
4. THE Message_Bundle SHALL 包含所有 `constants.ts` 中 `ERROR_MESSAGES` 的翻译

### 需求 10：可扩展性与开发者体验

**用户故事：** 作为开发者，我希望国际化架构易于扩展和维护，以便未来添加新语言和新翻译。

#### 验收标准

1. THE I18n_Framework SHALL 提供类型安全的翻译键访问（TypeScript 类型推导）
2. THE I18n_Framework SHALL 在开发环境下对缺失的翻译键输出警告日志
3. WHEN 添加新的翻译键时，THE Message_Bundle SHALL 仅需在对应的 JSON 文件中添加键值对
4. THE I18n_Framework SHALL 提供翻译键的自动补全支持（通过 TypeScript 类型定义）
