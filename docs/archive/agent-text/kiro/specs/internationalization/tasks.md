# 实现计划：国际化 (i18n)

## 概述

将 Nexus NAS 前端和后端全面国际化，前端基于 next-intl + Next.js App Router，后端基于 .NET IStringLocalizer + .resx 资源文件。所有任务均为必需，包含完整的属性测试和单元测试。

## 任务

- [x] 1. 前端 next-intl 框架集成与基础配置
  - [x] 1.1 安装 next-intl 依赖并创建 i18n 配置文件
    - 安装 `next-intl` 包
    - 创建 `frontend/src/i18n/routing.ts`，定义支持的 locales（zh-CN、en）、defaultLocale（zh-CN）、localePrefix（as-needed）
    - 创建 `frontend/src/i18n/request.ts`，配置 `getRequestConfig` 加载对应 locale 的消息
    - 创建 `frontend/src/i18n/navigation.ts`，导出本地化的 `Link`、`useRouter`、`usePathname`、`redirect`
    - _Requirements: 1.1, 1.2_

  - [x] 1.2 创建 Next.js middleware 处理语言路由
    - 创建 `frontend/src/middleware.ts`，使用 `createMiddleware(routing)` 处理语言检测和路由重定向
    - 配置 matcher 排除 `api`、`_next`、静态资源路径
    - _Requirements: 8.1, 8.2, 8.3, 8.4, 3.1, 3.2, 3.3_

  - [x] 1.3 重构 App Router 路由结构，引入 `[locale]` 动态段
    - 将 `frontend/src/app/` 下的 `(auth)/`、`(dashboard)/`、`page.tsx`、`globals.css` 移动到 `frontend/src/app/[locale]/` 下
    - 创建 `frontend/src/app/[locale]/layout.tsx`，包裹 `NextIntlClientProvider`，传入 locale 和 messages
    - 更新根 `frontend/src/app/layout.tsx` 为最小化壳（仅 html/body 标签）
    - 保留 `frontend/src/app/api/` 不受 locale 影响
    - 更新 `next.config.ts` 添加 next-intl 插件配置
    - _Requirements: 8.1, 8.3, 1.1_

  - [x] 1.4 编写 i18n 路由配置和中间件的单元测试
    - 测试 routing 配置包含正确的 locales 和 defaultLocale
    - 测试 middleware matcher 排除规则
    - _Requirements: 1.1, 8.1_

  - [x] 1.5 编写属性测试：语言检测匹配（Property 4）
    - **Property 4: 语言检测匹配**
    - *For any* 支持的 Locale 值作为浏览器 Accept-Language，Locale_Detector 应返回该 Locale
    - **Validates: Requirements 3.1, 3.2**

  - [x] 1.6 编写属性测试：不支持语言的回退（Property 5）
    - **Property 5: 不支持语言的回退**
    - *For any* 不在支持列表中的语言标识符，Locale_Detector 应回退到默认 Locale（zh-CN）
    - **Validates: Requirements 3.3**

  - [x] 1.7 编写属性测试：中间件路由重定向（Property 17）
    - **Property 17: 中间件路由重定向**
    - *For any* 无效或缺失的 Locale 前缀和任意路径，Locale_Middleware 应重定向到包含正确 Locale 前缀的路径
    - **Validates: Requirements 8.2, 8.4**

  - [x] 1.8 编写属性测试：有效 Locale 前缀路由（Property 18）
    - **Property 18: 有效 Locale 前缀路由**
    - *For any* 支持的 Locale 和任意有效路径，带该 Locale 前缀的 URL 应正确路由且使用该 Locale
    - **Validates: Requirements 8.1, 8.3**

- [x] 2. 语言包创建与翻译文本管理
  - [x] 2.1 创建中文（zh-CN）语言包文件
    - 创建 `frontend/messages/zh-CN/` 目录
    - 创建 `common.json`（通用文本：导航、按钮、状态、应用名称）
    - 创建 `auth.json`（登录、注册页面文本）
    - 创建 `files.json`（文件管理页面文本）
    - 创建 `settings.json`（系统设置页面文本）
    - 创建 `media.json`（媒体管理页面文本）
    - 创建 `ai.json`（AI 相册页面文本）
    - 创建 `dashboard.json`（仪表盘页面文本）
    - 创建 `errors.json`（错误消息，对应 constants.ts 中的 ERROR_MESSAGES）
    - 创建 `docker.json`、`users.json`、`share.json`
    - 从现有组件中提取所有硬编码中文文本到对应的 JSON 文件
    - _Requirements: 2.1, 2.3, 9.1, 9.3, 9.4_

  - [x] 2.2 创建英文（en）语言包文件
    - 创建 `frontend/messages/en/` 目录，结构与 zh-CN 完全一致
    - 翻译所有 zh-CN 语言包中的文本为英文
    - _Requirements: 2.1, 9.2_

  - [x] 2.3 编写属性测试：翻译完整性（Property 15）
    - **Property 15: 翻译完整性**
    - *For any* 已定义的错误码，每种支持的 Locale 的翻译资源中都应存在对应的翻译文本
    - 遍历 zh-CN 和 en 的 errors.json，验证所有 ERROR_MESSAGES 键都有对应翻译
    - **Validates: Requirements 7.4, 9.4**

- [x] 3. Checkpoint - 确保基础框架和语言包就绪
  - 确保所有测试通过，ask the user if questions arise.

- [x] 4. 翻译函数核心逻辑与格式化工具
  - [x] 4.1 创建 i18n 工具函数库
    - 创建 `frontend/src/lib/i18n-utils.ts`
    - 实现 `formatFileSize(bytes: number, locale: string): string` 文件大小格式化函数
    - 实现 `resolveLocale(requested: string, supported: string[], defaultLocale: string): string` 语言解析函数
    - 实现 `interpolate(template: string, variables: Record<string, string>): string` 变量插值函数
    - _Requirements: 6.3, 1.5, 3.1, 3.3_

  - [x] 4.2 编写属性测试：翻译键查找一致性（Property 1）
    - **Property 1: 翻译键查找一致性**
    - *For any* 翻译键和任意支持的 Locale，调用翻译函数应返回该 Locale 对应 Message_Bundle 中的翻译文本
    - **Validates: Requirements 1.3**

  - [x] 4.3 编写属性测试：翻译键回退到默认 Locale（Property 2）
    - **Property 2: 翻译键回退到默认 Locale**
    - *For any* 仅存在于默认 Locale（zh-CN）但不存在于当前 Locale 的翻译键，翻译函数应返回默认 Locale 的翻译文本
    - **Validates: Requirements 1.4**

  - [x] 4.4 编写属性测试：变量插值正确性（Property 3）
    - **Property 3: 变量插值正确性**
    - *For any* 包含占位符的翻译模板和任意变量值，插值后的结果应包含所有提供的变量值，且不包含未替换的占位符标记
    - **Validates: Requirements 1.5**

  - [x] 4.5 编写属性测试：文件大小格式化正确性（Property 10）
    - **Property 10: 文件大小格式化正确性**
    - *For any* 非负字节数，formatFileSize 函数应返回包含正确单位（B/KB/MB/GB/TB）的字符串，且数值部分应等于原始字节数除以对应单位的换算值
    - **Validates: Requirements 6.3**

  - [x] 4.6 编写属性测试：日期格式化 Locale 一致性（Property 11）
    - **Property 11: 日期格式化 Locale 一致性**
    - *For any* 有效日期和任意支持的 Locale，Format_Provider 的日期格式化结果应与 Intl.DateTimeFormat 使用相同 Locale 和选项的结果一致
    - **Validates: Requirements 6.1**

  - [x] 4.7 编写属性测试：数字格式化 Locale 一致性（Property 12）
    - **Property 12: 数字格式化 Locale 一致性**
    - *For any* 数字和任意支持的 Locale，Format_Provider 的数字格式化结果应与 Intl.NumberFormat 使用相同 Locale 的结果一致
    - **Validates: Requirements 6.2**

- [x] 5. Locale Store 与语言偏好持久化
  - [x] 5.1 实现 Locale Store（Zustand 状态管理）
    - 创建 `frontend/src/stores/localeStore.ts`
    - 定义 `SupportedLocale` 类型、`SUPPORTED_LOCALES` 常量、`DEFAULT_LOCALE` 常量、`LOCALE_NAMES` 映射
    - 实现 `setLocale` action，同时更新 Zustand 状态和 localStorage
    - 实现 `syncLocaleFromBackend` action，从后端用户设置恢复语言偏好
    - 使用 `zustand/persist` 中间件自动持久化到 localStorage
    - 更新 `frontend/src/stores/index.ts` 导出
    - _Requirements: 5.1, 5.2, 5.3, 5.4_

  - [x] 5.2 编写属性测试：localStorage 持久化（Property 8）
    - **Property 8: localStorage 持久化**
    - *For any* 支持的 Locale，调用 setLocale 后，localStorage 中应存储该 Locale 值
    - **Validates: Requirements 5.1**

  - [x] 5.3 编写属性测试：后端偏好优先于 localStorage（Property 9）
    - **Property 9: 后端偏好优先于 localStorage**
    - *For any* 两个不同的 Locale 值（一个在 localStorage，一个在后端用户设置），解析后应使用后端的值
    - **Validates: Requirements 5.4**

  - [x] 5.4 编写属性测试：语言原生名称显示（Property 7）
    - **Property 7: 语言原生名称显示**
    - *For any* 支持的 Locale，LOCALE_NAMES 映射应返回该语言的原生名称
    - **Validates: Requirements 4.4**

- [x] 6. Language Switcher 组件与 API 集成
  - [x] 6.1 实现 Language Switcher 组件
    - 创建 `frontend/src/components/common/LanguageSwitcher.tsx`
    - 使用 shadcn/ui 的 DropdownMenu 组件
    - 展示所有支持语言的原生名称（中文、English）
    - 切换时调用 next-intl 的 `useRouter` 进行路由切换，同时更新 Locale Store
    - 支持 `compact`（仅图标+语言代码）和 `full`（完整下拉）两种变体
    - _Requirements: 4.1, 4.2, 4.3, 4.4_

  - [x] 6.2 更新 API 客户端添加 Accept-Language 头部
    - 修改 `frontend/src/lib/api.ts` 的请求拦截器
    - 从 Locale Store 读取当前 locale，设置到 `Accept-Language` 请求头
    - _Requirements: 7.5_

  - [x] 6.3 编写 Language Switcher 组件单元测试
    - 测试组件渲染所有支持的语言选项
    - 测试当前语言高亮显示
    - 测试 compact 和 full 变体渲染
    - _Requirements: 4.1, 4.3_

  - [x] 6.4 编写属性测试：API 请求 Accept-Language 头部（Property 16）
    - **Property 16: API 请求 Accept-Language 头部**
    - *For any* 支持的 Locale，切换语言后发起的 API 请求应包含值为该 Locale 的 Accept-Language 头部
    - **Validates: Requirements 7.5**

  - [x] 6.5 编写属性测试：已保存偏好优先级（Property 6）
    - **Property 6: 已保存偏好优先级**
    - *For any* 已保存的语言偏好和任意浏览器语言，当两者不同时，Locale_Detector 应使用已保存的偏好
    - **Validates: Requirements 3.4**

- [x] 7. Checkpoint - 确保前端国际化核心功能完整
  - 确保所有测试通过，ask the user if questions arise.

- [x] 8. 现有页面组件文本迁移
  - [x] 8.1 迁移首页和认证页面
    - 迁移 `app/[locale]/page.tsx`（首页欢迎文本、功能特性卡片）
    - 迁移 `app/[locale]/(auth)/login/page.tsx`（登录表单文本）
    - 迁移 `app/[locale]/(auth)/register/page.tsx`（注册表单文本）
    - 将硬编码中文替换为 `useTranslations` 调用
    - _Requirements: 9.1, 9.2, 9.3_

  - [x] 8.2 迁移 Dashboard 布局和导航组件
    - 迁移 `app/[locale]/(dashboard)/layout.tsx`
    - 迁移 `components/layout/DashboardSidebar.tsx`（侧边栏导航文本）
    - 迁移 `components/layout/DashboardHeader.tsx`（顶部栏文本）
    - 在导航栏中集成 Language Switcher 组件
    - _Requirements: 9.1, 4.1_

  - [x] 8.3 迁移文件管理相关组件
    - 迁移 `components/files/` 目录下所有组件的硬编码文本
    - 迁移 `app/[locale]/(dashboard)/files/page.tsx`
    - _Requirements: 9.1, 9.3_

  - [x] 8.4 迁移设置、用户管理和其他页面组件
    - 迁移 `components/settings/` 目录下所有组件
    - 迁移 `components/users/` 目录下所有组件
    - 迁移 `components/media/`、`components/ai/`、`components/docker/`、`components/backup/`、`components/storage/`、`components/security/`、`components/audit/`、`components/download/`、`components/share/` 等目录
    - 迁移 `components/common/` 和 `components/dashboard/` 目录
    - _Requirements: 9.1, 9.3_

  - [x] 8.5 迁移错误处理和常量文本
    - 更新 `frontend/src/lib/errorHandler.ts`，使用翻译函数替代硬编码错误消息
    - 更新 `frontend/src/lib/constants.ts` 中的 `ERROR_MESSAGES`，改为从翻译文件获取
    - 更新所有 toast 提示消息使用翻译函数
    - _Requirements: 9.4, 9.1_

  - [x] 8.6 更新路由导航引用
    - 将所有 `next/link` 替换为 next-intl 的本地化 `Link`
    - 将所有 `next/navigation` 的 `useRouter`、`usePathname`、`redirect` 替换为 next-intl 的本地化版本
    - 更新 `constants.ts` 中的 `ROUTES` 常量（如需要）
    - _Requirements: 8.1, 8.3_

- [x] 9. 后端 API 错误消息国际化
  - [x] 9.1 配置 .NET 本地化服务
    - 在 `Nexus.Shared` 项目中添加 `Microsoft.Extensions.Localization` 包
    - 创建 `backend/src/Nexus.Shared/Resources/ErrorMessages.resx`（默认 zh-CN）
    - 创建 `backend/src/Nexus.Shared/Resources/ErrorMessages.en.resx`（英文）
    - 将所有 ErrorCodes 对应的中文错误消息填入 .resx 文件
    - 翻译所有错误消息为英文
    - 在 `Program.cs` 中注册 `AddLocalization` 和 `RequestLocalizationOptions`
    - _Requirements: 7.1, 7.4_

  - [x] 9.2 更新 ErrorMiddleware 集成本地化
    - 修改 `ErrorMiddleware.cs`，注入 `IStringLocalizer<ErrorMessages>`
    - 在 `MapException` 方法中使用 localizer 获取本地化错误消息
    - 根据请求的 `Accept-Language` 头部返回对应语言的错误消息
    - _Requirements: 7.2, 7.3_

  - [x] 9.3 添加用户语言偏好 API
    - 在 User 实体中添加 `PreferredLocale` 字段
    - 创建 EF Core 数据库迁移
    - 在用户设置 API 中添加语言偏好的读取和更新端点
    - _Requirements: 5.2, 5.3_

  - [x] 9.4 编写后端本地化单元测试
    - 测试 IStringLocalizer 对所有错误码返回正确的中文消息
    - 测试 IStringLocalizer 对所有错误码返回正确的英文消息
    - 测试 Accept-Language 头部解析
    - _Requirements: 7.2, 7.4_

  - [x] 9.5 编写属性测试：后端错误消息本地化（Property 13）
    - **Property 13: 后端错误消息本地化**
    - *For any* 已定义的错误码和任意支持的 Locale，Backend_Localizer 应返回该 Locale 资源文件中对应的错误消息
    - **Validates: Requirements 7.2**

  - [x] 9.6 编写属性测试：后端不支持语言的回退（Property 14）
    - **Property 14: 后端不支持语言的回退**
    - *For any* 不支持的语言标识符和任意错误码，Backend_Localizer 应返回默认语言（zh-CN）的错误消息
    - **Validates: Requirements 7.3**

- [x] 10. Checkpoint - 确保前后端国际化完整集成
  - 确保所有测试通过，ask the user if questions arise.

- [x] 11. 集成验证与最终测试
  - [x] 11.1 编写前端集成测试
    - 测试完整的语言切换流程（切换语言 → UI 更新 → localStorage 持久化 → API 头部更新）
    - 测试语言偏好恢复流程（localStorage → 后端同步 → 页面显示）
    - 测试中间件路由重定向（无前缀 → 带前缀、无效前缀 → 默认前缀）
    - _Requirements: 4.2, 5.1, 5.4, 8.2_

  - [x] 11.2 编写后端集成测试
    - 测试 API 端点在不同 Accept-Language 下返回正确语言的错误消息
    - 测试用户语言偏好 CRUD 操作
    - _Requirements: 7.2, 5.2, 5.3_

  - [x] 11.3 验证所有页面在双语下的渲染正确性
    - 检查所有页面在 zh-CN 和 en 下是否正确渲染
    - 检查日期、数字、文件大小格式化是否符合 locale 规范
    - 检查是否还有遗漏的硬编码中文文本
    - _Requirements: 9.2, 6.1, 6.2, 6.3, 6.4_

- [x] 12. Final Checkpoint - 确保所有测试通过
  - 确保所有测试通过，ask the user if questions arise.

## 备注

- 所有任务均为必需，确保完整的测试覆盖
- 每个属性测试引用设计文档中的属性编号，最少运行 100 次迭代
- 前端属性测试使用 fast-check，后端属性测试使用 FsCheck
- Checkpoints 确保增量验证，避免问题累积
