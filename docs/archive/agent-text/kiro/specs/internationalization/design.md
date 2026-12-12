# 设计文档：国际化 (i18n)

## 概述

本设计为 Nexus NAS 系统引入完整的国际化支持。前端基于 `next-intl` 框架，利用 Next.js App Router 的原生国际化路由能力，实现语言包按模块拆分、动态加载、URL 语言前缀路由。后端基于 .NET 内置的 `IStringLocalizer` 和 `.resx` 资源文件实现 API 错误消息国际化。

核心设计决策：
- 使用 `next-intl` 而非 `react-i18next`，因为 next-intl 与 Next.js App Router 深度集成，支持 Server Components 和中间件路由
- 语言包按功能模块拆分为独立 JSON 文件，通过 next-intl 的 namespace 机制按需加载
- URL 采用 `/[locale]/...` 前缀路由模式，由 Next.js middleware 处理重定向
- 后端使用 .NET 原生的 `Microsoft.Extensions.Localization` 而非自定义方案

## 架构

```mermaid
graph TB
    subgraph 前端 ["前端 (Next.js + next-intl)"]
        MW[Locale Middleware<br/>语言检测 & 路由重定向]
        LP[LocaleProvider<br/>next-intl Provider]
        LS[Locale Store<br/>Zustand 状态管理]
        MB[Message Bundles<br/>JSON 语言包]
        FP[Format Provider<br/>日期/数字/文件大小格式化]
        SW[Language Switcher<br/>语言切换组件]
        
        MW --> LP
        LP --> MB
        LP --> FP
        LS --> MW
        SW --> LS
    end
    
    subgraph 后端 ["后端 (.NET + IStringLocalizer)"]
        BL[Backend Localizer<br/>IStringLocalizer 服务]
        RF[Resource Files<br/>.resx 资源文件]
        EM[Error Middleware<br/>错误消息本地化]
        
        BL --> RF
        EM --> BL
    end
    
    subgraph 存储 ["持久化"]
        LC[localStorage<br/>语言偏好缓存]
        DB[(SQLite<br/>用户语言设置)]
    end
    
    LS --> LC
    LS --> DB
    LP -.->|Accept-Language| EM
```

## 组件与接口

### 1. Locale Middleware（前端中间件）

负责拦截所有请求，处理语言检测和路由重定向。

```typescript
// frontend/src/middleware.ts
import createMiddleware from 'next-intl/middleware';
import { routing } from './i18n/routing';

export default createMiddleware(routing);

export const config = {
  // 匹配所有路径，排除静态资源和 API
  matcher: ['/((?!api|_next|.*\\..*).*)']
};
```

```typescript
// frontend/src/i18n/routing.ts
import { defineRouting } from 'next-intl/routing';

export const routing = defineRouting({
  locales: ['zh-CN', 'en'],
  defaultLocale: 'zh-CN',
  localePrefix: 'as-needed' // 默认语言不显示前缀，其他语言显示
});
```

### 2. I18n 配置与请求处理

```typescript
// frontend/src/i18n/request.ts
import { getRequestConfig } from 'next-intl/server';
import { routing } from './routing';
import { hasLocale } from 'next-intl';

export default getRequestConfig(async ({ requestLocale }) => {
  const requested = await requestLocale;
  const locale = hasLocale(routing.locales, requested)
    ? requested
    : routing.defaultLocale;

  return {
    locale,
    messages: (await import(`../../messages/${locale}/common.json`)).default
  };
});
```

### 3. Message Bundle 结构

语言包按功能模块拆分，存放在 `frontend/messages/` 目录：

```
frontend/messages/
├── zh-CN/
│   ├── common.json        # 通用文本（导航、按钮、状态等）
│   ├── auth.json           # 认证相关（登录、注册）
│   ├── files.json          # 文件管理
│   ├── settings.json       # 系统设置
│   ├── media.json          # 媒体管理
│   ├── ai.json             # AI 相册
│   ├── dashboard.json      # 仪表盘
│   ├── errors.json         # 错误消息
│   ├── docker.json         # Docker 管理
│   ├── users.json          # 用户管理
│   └── share.json          # 分享功能
└── en/
    ├── common.json
    ├── auth.json
    ├── files.json
    ├── settings.json
    ├── media.json
    ├── ai.json
    ├── dashboard.json
    ├── errors.json
    ├── docker.json
    ├── users.json
    └── share.json
```

JSON 结构示例：

```json
// messages/zh-CN/common.json
{
  "app": {
    "name": "Nexus NAS",
    "description": "现代化个人云存储系统"
  },
  "nav": {
    "dashboard": "仪表盘",
    "files": "文件管理",
    "media": "媒体库",
    "settings": "系统设置"
  },
  "actions": {
    "save": "保存",
    "cancel": "取消",
    "delete": "删除",
    "confirm": "确认"
  },
  "status": {
    "loading": "加载中...",
    "success": "操作成功",
    "error": "操作失败"
  }
}
```

```json
// messages/en/common.json
{
  "app": {
    "name": "Nexus NAS",
    "description": "Modern Personal Cloud Storage"
  },
  "nav": {
    "dashboard": "Dashboard",
    "files": "Files",
    "media": "Media",
    "settings": "Settings"
  },
  "actions": {
    "save": "Save",
    "cancel": "Cancel",
    "delete": "Delete",
    "confirm": "Confirm"
  },
  "status": {
    "loading": "Loading...",
    "success": "Success",
    "error": "Failed"
  }
}
```

### 4. Locale Store（Zustand 状态管理）

```typescript
// frontend/src/stores/localeStore.ts
import { create } from 'zustand';
import { persist } from 'zustand/middleware';

export type SupportedLocale = 'zh-CN' | 'en';

export const SUPPORTED_LOCALES: readonly SupportedLocale[] = ['zh-CN', 'en'] as const;
export const DEFAULT_LOCALE: SupportedLocale = 'zh-CN';

// 语言显示名称（原生名称）
export const LOCALE_NAMES: Record<SupportedLocale, string> = {
  'zh-CN': '中文',
  'en': 'English',
};

interface LocaleState {
  locale: SupportedLocale;
}

interface LocaleActions {
  setLocale: (locale: SupportedLocale) => void;
}

type LocaleStore = LocaleState & LocaleActions;

export const useLocaleStore = create<LocaleStore>()(
  persist(
    (set) => ({
      locale: DEFAULT_LOCALE,
      setLocale: (locale) => set({ locale }),
    }),
    {
      name: 'nexus_locale',
    }
  )
);
```

### 5. Language Switcher 组件

```typescript
// frontend/src/components/common/LanguageSwitcher.tsx
// 下拉选择器，展示语言原生名称
// 切换时调用 useRouter 和 usePathname 进行路由切换
// 同时更新 Locale Store 持久化偏好
```

接口定义：

```typescript
interface LanguageSwitcherProps {
  /** 组件尺寸变体 */
  variant?: 'compact' | 'full';
  /** 自定义 className */
  className?: string;
}
```

### 6. Format Provider（格式化工具）

基于 next-intl 内置的格式化能力：

```typescript
// 组件中使用 next-intl 的格式化 Hook
import { useFormatter } from 'next-intl';

function FileInfo({ file }) {
  const format = useFormatter();
  
  return (
    <div>
      {/* 日期格式化 */}
      <span>{format.dateTime(file.createdAt, { dateStyle: 'long' })}</span>
      {/* 相对时间 */}
      <span>{format.relativeTime(file.modifiedAt)}</span>
      {/* 数字格式化 */}
      <span>{format.number(file.downloadCount)}</span>
    </div>
  );
}
```

文件大小格式化工具函数：

```typescript
// frontend/src/lib/i18n-utils.ts
export function formatFileSize(bytes: number, locale: string): string {
  const units = locale.startsWith('zh')
    ? ['B', 'KB', 'MB', 'GB', 'TB']
    : ['B', 'KB', 'MB', 'GB', 'TB'];
  
  let size = bytes;
  let unitIndex = 0;
  while (size >= 1024 && unitIndex < units.length - 1) {
    size /= 1024;
    unitIndex++;
  }
  
  return new Intl.NumberFormat(locale, {
    maximumFractionDigits: 2,
  }).format(size) + ' ' + units[unitIndex];
}
```

### 7. 后端 Backend Localizer

基于 .NET `Microsoft.Extensions.Localization`：

```csharp
// backend/src/Nexus.Shared/Resources/ErrorMessages.resx        (默认 zh-CN)
// backend/src/Nexus.Shared/Resources/ErrorMessages.en.resx     (英文)

// 资源文件内容示例：
// ErrorMessages.resx:
//   AUTH_INVALID_CREDENTIALS = "用户名或密码错误"
//   FILE_NOT_FOUND = "文件不存在或已被删除"

// ErrorMessages.en.resx:
//   AUTH_INVALID_CREDENTIALS = "Invalid username or password"
//   FILE_NOT_FOUND = "File not found or has been deleted"
```

服务注册：

```csharp
// Program.cs
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    var supportedCultures = new[] { "zh-CN", "en" };
    options.SetDefaultCulture("zh-CN");
    options.AddSupportedCultures(supportedCultures);
    options.AddSupportedUICultures(supportedCultures);
});
```

错误中间件集成：

```csharp
// ErrorMiddleware 中注入 IStringLocalizer<ErrorMessages>
// 根据请求的 Accept-Language 头部返回对应语言的错误消息
```

### 8. API 客户端 Accept-Language 头部

```typescript
// frontend/src/lib/api.ts 请求拦截器中添加
api.interceptors.request.use((config) => {
  const locale = useLocaleStore.getState().locale;
  config.headers['Accept-Language'] = locale;
  return config;
});
```

### 9. App Router 路由结构调整

引入 `[locale]` 动态路由段：

```
frontend/src/app/
├── [locale]/
│   ├── (auth)/
│   │   ├── login/page.tsx
│   │   ├── register/page.tsx
│   │   └── layout.tsx
│   ├── (dashboard)/
│   │   ├── files/page.tsx
│   │   ├── settings/page.tsx
│   │   └── layout.tsx
│   ├── layout.tsx          # 根 locale layout，包裹 NextIntlClientProvider
│   ├── page.tsx
│   └── globals.css
├── api/                    # API 路由不受 locale 影响
└── middleware.ts
```

`[locale]/layout.tsx` 核心实现：

```typescript
import { NextIntlClientProvider, hasLocale } from 'next-intl';
import { getMessages } from 'next-intl/server';
import { notFound } from 'next/navigation';
import { routing } from '@/i18n/routing';

export default async function LocaleLayout({
  children,
  params,
}: {
  children: React.ReactNode;
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  if (!hasLocale(routing.locales, locale)) {
    notFound();
  }

  const messages = await getMessages();

  return (
    <html lang={locale} suppressHydrationWarning>
      <body>
        <NextIntlClientProvider locale={locale} messages={messages}>
          {children}
        </NextIntlClientProvider>
      </body>
    </html>
  );
}
```

## 数据模型

### 前端数据模型

```typescript
// 支持的语言类型
type SupportedLocale = 'zh-CN' | 'en';

// 语言配置
interface LocaleConfig {
  locales: readonly SupportedLocale[];
  defaultLocale: SupportedLocale;
  localePrefix: 'as-needed' | 'always' | 'never';
}

// 语言包命名空间
type MessageNamespace = 
  | 'common' 
  | 'auth' 
  | 'files' 
  | 'settings' 
  | 'media' 
  | 'ai' 
  | 'dashboard' 
  | 'errors'
  | 'docker'
  | 'users'
  | 'share';

// 用户语言偏好（后端同步）
interface UserLocalePreference {
  userId: string;
  locale: SupportedLocale;
  updatedAt: string;
}
```

### 后端数据模型

```csharp
// 用户实体扩展 - 添加语言偏好字段
public class User
{
    // ... 现有字段
    
    /// <summary>
    /// 用户语言偏好，默认 zh-CN
    /// </summary>
    public string PreferredLocale { get; set; } = "zh-CN";
}
```

数据库迁移：

```sql
ALTER TABLE Users ADD COLUMN PreferredLocale TEXT NOT NULL DEFAULT 'zh-CN';
```



## 正确性属性

*正确性属性是一种在系统所有有效执行中都应成立的特征或行为——本质上是关于系统应该做什么的形式化陈述。属性是人类可读规范与机器可验证正确性保证之间的桥梁。*

基于需求验收标准的分析，以下是可通过属性测试验证的正确性属性：

### Property 1: 翻译键查找一致性

*For any* 翻译键和任意支持的 Locale，调用翻译函数应返回该 Locale 对应 Message_Bundle 中的翻译文本。

**Validates: Requirements 1.3**

### Property 2: 翻译键回退到默认 Locale

*For any* 仅存在于默认 Locale（zh-CN）但不存在于当前 Locale 的翻译键，翻译函数应返回默认 Locale 的翻译文本。

**Validates: Requirements 1.4**

### Property 3: 变量插值正确性

*For any* 包含占位符的翻译模板和任意变量值，插值后的结果应包含所有提供的变量值，且不包含未替换的占位符标记。

**Validates: Requirements 1.5**

### Property 4: 语言检测匹配

*For any* 支持的 Locale 值作为浏览器 Accept-Language，Locale_Detector 应返回该 Locale。

**Validates: Requirements 3.1, 3.2**

### Property 5: 不支持语言的回退

*For any* 不在支持列表中的语言标识符，Locale_Detector 应回退到默认 Locale（zh-CN）。

**Validates: Requirements 3.3**

### Property 6: 已保存偏好优先级

*For any* 已保存的语言偏好和任意浏览器语言，当两者不同时，Locale_Detector 应使用已保存的偏好。

**Validates: Requirements 3.4**

### Property 7: 语言原生名称显示

*For any* 支持的 Locale，LOCALE_NAMES 映射应返回该语言的原生名称（非翻译名称）。

**Validates: Requirements 4.4**

### Property 8: localStorage 持久化

*For any* 支持的 Locale，调用 setLocale 后，localStorage 中应存储该 Locale 值。

**Validates: Requirements 5.1**

### Property 9: 后端偏好优先于 localStorage

*For any* 两个不同的 Locale 值（一个在 localStorage，一个在后端用户设置），解析后应使用后端的值。

**Validates: Requirements 5.4**

### Property 10: 文件大小格式化正确性

*For any* 非负字节数，formatFileSize 函数应返回包含正确单位（B/KB/MB/GB/TB）的字符串，且数值部分应等于原始字节数除以对应单位的换算值。

**Validates: Requirements 6.3**

### Property 11: 日期格式化 Locale 一致性

*For any* 有效日期和任意支持的 Locale，Format_Provider 的日期格式化结果应与 Intl.DateTimeFormat 使用相同 Locale 和选项的结果一致。

**Validates: Requirements 6.1**

### Property 12: 数字格式化 Locale 一致性

*For any* 数字和任意支持的 Locale，Format_Provider 的数字格式化结果应与 Intl.NumberFormat 使用相同 Locale 的结果一致。

**Validates: Requirements 6.2**

### Property 13: 后端错误消息本地化

*For any* 已定义的错误码和任意支持的 Locale，Backend_Localizer 应返回该 Locale 资源文件中对应的错误消息。

**Validates: Requirements 7.2**

### Property 14: 后端不支持语言的回退

*For any* 不支持的语言标识符和任意错误码，Backend_Localizer 应返回默认语言（zh-CN）的错误消息。

**Validates: Requirements 7.3**

### Property 15: 翻译完整性

*For any* 已定义的错误码，每种支持的 Locale 的翻译资源中都应存在对应的翻译文本。

**Validates: Requirements 7.4, 9.4**

### Property 16: API 请求 Accept-Language 头部

*For any* 支持的 Locale，切换语言后发起的 API 请求应包含值为该 Locale 的 Accept-Language 头部。

**Validates: Requirements 7.5**

### Property 17: 中间件路由重定向

*For any* 无效或缺失的 Locale 前缀和任意路径，Locale_Middleware 应重定向到包含正确 Locale 前缀的路径。

**Validates: Requirements 8.2, 8.4**

### Property 18: 有效 Locale 前缀路由

*For any* 支持的 Locale 和任意有效路径，带该 Locale 前缀的 URL 应正确路由且使用该 Locale。

**Validates: Requirements 8.1, 8.3**

## 错误处理

### 前端错误处理

| 场景 | 处理方式 |
|------|----------|
| 翻译键不存在 | 回退到默认 Locale（zh-CN），开发环境输出 console.warn |
| 语言包加载失败 | 使用已缓存的语言包，显示 toast 提示用户 |
| localStorage 不可用 | 降级为内存存储，不影响功能 |
| 后端语言偏好同步失败 | 仅使用 localStorage 偏好，静默重试 |
| 无效的 Locale 参数 | 回退到默认 Locale，记录警告日志 |

### 后端错误处理

| 场景 | 处理方式 |
|------|----------|
| 资源文件缺失翻译键 | 回退到默认语言（zh-CN）的翻译 |
| Accept-Language 头部缺失 | 使用默认语言（zh-CN） |
| Accept-Language 格式无效 | 忽略无效值，使用默认语言 |
| 资源文件加载失败 | 返回错误码作为消息，记录错误日志 |

## 测试策略

### 测试框架

- **前端单元测试**: Jest + React Testing Library
- **前端属性测试**: fast-check（项目已安装）
- **后端单元测试**: xUnit + Moq
- **后端属性测试**: FsCheck（.NET 属性测试库）
- **端到端测试**: Playwright（项目已配置）

### 属性测试配置

- 每个属性测试最少运行 100 次迭代
- 每个属性测试必须通过注释引用设计文档中的属性编号
- 注释格式: `Feature: internationalization, Property {number}: {property_text}`

### 测试分层

**单元测试**（具体示例和边界情况）：
- Locale 配置包含 zh-CN 和 en
- Message Bundle JSON 文件结构验证
- Language Switcher 组件渲染测试
- 特定日期/数字的格式化输出验证

**属性测试**（通用属性，覆盖所有输入）：
- 翻译键查找一致性（Property 1）
- 翻译键回退行为（Property 2）
- 变量插值正确性（Property 3）
- 语言检测与回退（Property 4, 5, 6）
- 格式化函数正确性（Property 10, 11, 12）
- 翻译完整性检查（Property 15）
- 中间件路由行为（Property 17, 18）
- localStorage 持久化（Property 8）
- API Accept-Language 头部（Property 16）

**集成测试**：
- 前后端语言偏好同步流程
- 完整的语言切换端到端流程
- 中间件路由重定向验证
