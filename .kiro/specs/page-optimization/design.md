# 设计文档

## 概述

本设计文档描述了 Nexus NAS 系统中 AI 智能相册、安全中心和系统设置三个页面模块的优化设计方案。设计目标是完善现有功能实现，提升用户体验，确保代码质量和可测试性。

### 设计目标

1. **功能完整性**：实现所有需求中定义的功能
2. **用户体验**：提供流畅、直观的交互体验
3. **代码质量**：遵循 React 19 和 TypeScript 5 最佳实践
4. **可测试性**：确保核心逻辑可通过属性测试验证
5. **响应式设计**：适配移动端和桌面端

### 技术栈

- **前端框架**: Next.js 15 + React 19
- **类型系统**: TypeScript 5
- **UI 组件**: shadcn/ui
- **样式**: Tailwind CSS 3
- **状态管理**: Zustand 4
- **数据获取**: TanStack Query 5
- **动画**: Framer Motion 11

## 架构

### 整体架构

```
┌─────────────────────────────────────────────────────────────┐
│                        页面层 (Pages)                        │
│  ┌─────────────┐  ┌─────────────┐  ┌─────────────────────┐  │
│  │  AI Album   │  │  Security   │  │  System Settings    │  │
│  │    Page     │  │   Center    │  │       Page          │  │
│  └─────────────┘  └─────────────┘  └─────────────────────┘  │
└─────────────────────────────────────────────────────────────┘
                              │
┌─────────────────────────────────────────────────────────────┐
│                       组件层 (Components)                    │
│  ┌─────────────────────────────────────────────────────────┐│
│  │ AI Components: PersonGrid, SemanticSearch, TagsView,    ││
│  │                AIStatusCard, PersonCard, PhotoViewer    ││
│  ├─────────────────────────────────────────────────────────┤│
│  │ Security Components: SecurityScoreCard, FirewallRuleList││
│  │                      TwoFactorSetup, SecurityEventList  ││
│  │                      SessionManager                     ││
│  ├─────────────────────────────────────────────────────────┤│
│  │ Settings Components: SystemConfigPanel, SecuritySettings││
│  │                      NotificationSettings, UserPrefs    ││
│  └─────────────────────────────────────────────────────────┘│
└─────────────────────────────────────────────────────────────┘
                              │
┌─────────────────────────────────────────────────────────────┐
│                       Hooks 层 (Custom Hooks)                │
│  ┌───────────┐  ┌─────────────┐  ┌─────────────────────┐    │
│  │  useAI    │  │ useSecurity │  │    useSettings      │    │
│  └───────────┘  └─────────────┘  └─────────────────────┘    │
└─────────────────────────────────────────────────────────────┘
                              │
┌─────────────────────────────────────────────────────────────┐
│                       API 层 (Backend API)                   │
│  ┌───────────┐  ┌─────────────┐  ┌─────────────────────┐    │
│  │ /api/ai/* │  │/api/security│  │  /api/settings/*    │    │
│  └───────────┘  └─────────────┘  └─────────────────────┘    │
└─────────────────────────────────────────────────────────────┘
```

### 数据流架构

```
用户交互 → React 组件 → Custom Hook → TanStack Query → API 请求
                                           ↓
                                      缓存管理
                                           ↓
                                      状态更新 → UI 重渲染
```

## 组件和接口

### AI 智能相册模块

#### AIAlbumPage 组件

```typescript
// 页面状态类型
type ViewMode = 'persons' | 'person-detail' | 'search' | 'tags';

interface AIAlbumPageState {
  viewMode: ViewMode;
  selectedPersonId: string | null;
  page: number;
  viewerOpen: boolean;
  viewerIndex: number;
  viewerPhotos: PhotoViewerItem[];
}

// 照片查看器项目类型
interface PhotoViewerItem {
  id: string;
  name: string;
  thumbnailUrl: string;
  fullUrl: string;
  width: number;
  height: number;
  takenAt?: string;
  tags: string[];
}
```

#### PersonGrid 组件优化

```typescript
interface PersonGridProps {
  persons: Person[];
  onPersonClick: (id: string) => void;
  onNameChange: (id: string, name: string) => void;
  onMerge: (personIds: string[], name?: string) => void;
  isLoading?: boolean;
}

// 内部状态
interface PersonGridState {
  selectedIds: Set<string>;
  isMergeDialogOpen: boolean;
  mergeName: string;
}
```

#### SemanticSearch 组件优化

```typescript
interface SemanticSearchProps {
  onSearch: (query: string) => Promise<SemanticSearchResult[]>;
  onResultClick?: (id: string) => void;
}

interface SemanticSearchState {
  query: string;
  results: SemanticSearchResult[];
  isSearching: boolean;
  hasSearched: boolean;
  searchHistory: string[];
  loadedImages: Set<string>;
}
```

#### TagsView 组件优化

```typescript
interface TagCategory {
  name: string;
  icon: string;
  tags: string[];
}

interface TagsViewProps {
  onTagClick: (tag: string) => Promise<SemanticSearchResult[]>;
  onResultClick?: (id: string) => void;
}

interface TagsViewState {
  selectedTag: string | null;
  results: SemanticSearchResult[];
  isLoading: boolean;
  loadedImages: Set<string>;
}
```

### 安全中心模块

#### SecurityPage 组件优化

```typescript
type SecurityTab = 'overview' | 'firewall' | '2fa' | 'events' | 'sessions';

interface SecurityPageState {
  activeTab: SecurityTab;
  newRuleOpen: boolean;
  editRule: FirewallRule | null;
}
```

#### SessionManager 组件（新增）

```typescript
interface SessionManagerProps {
  sessions: ActiveSession[];
  isLoading: boolean;
  onTerminate: (sessionId: string) => void;
  onTerminateAll: () => void;
}

interface ActiveSession {
  id: string;
  userId: string;
  username: string;
  ipAddress: string;
  userAgent: string;
  location: string | null;
  loginTime: string;
  lastActivityTime: string;
  isCurrent: boolean;
}
```

#### TwoFactorSetup 组件优化

```typescript
interface TwoFactorSetupProps {
  settings: TwoFactorSettings | undefined;
  isLoading: boolean;
}

interface TwoFactorSetupState {
  setupOpen: boolean;
  setupData: TwoFactorSetupResponse | null;
  verifyCode: string;
  copiedSecret: boolean;
}

// 需要添加 QR 码显示功能
interface TwoFactorSetupResponse {
  secret: string;
  qrCodeUrl: string;  // Base64 编码的 QR 码图像
  backupCodes: string[];
}
```

### 系统设置模块

#### SettingsPage 组件优化

```typescript
type SettingsTab = 'system' | 'security' | 'notification' | 'preferences';

interface SettingsPageState {
  activeTab: SettingsTab;
}
```

#### SystemConfigPanel 组件优化

```typescript
interface SystemConfigState {
  siteName: string;
  siteDescription: string;
  allowRegistration: boolean;
  defaultQuotaGB: string;
  maxFileSizeGB: string;
  maintenanceMode: boolean;
  maintenanceMessage: string;
}

// 验证函数
function validateQuota(value: string): ValidationResult {
  const num = parseFloat(value);
  if (isNaN(num) || num <= 0) {
    return { valid: false, error: '请输入有效的存储配额' };
  }
  return { valid: true };
}

function validateFileSize(value: string): ValidationResult {
  const num = parseFloat(value);
  if (isNaN(num) || num <= 0) {
    return { valid: false, error: '请输入有效的文件大小' };
  }
  return { valid: true };
}
```

#### SecuritySettingsPanel 组件优化

```typescript
interface SecuritySettingsState {
  maxLoginAttempts: string;
  lockoutDuration: string;
  sessionTimeout: string;
}

// 验证规则
const VALIDATION_RULES = {
  maxLoginAttempts: { min: 1, max: 20 },
  lockoutDuration: { min: 1, max: 1440 },
  sessionTimeout: { min: 5, max: 10080 },
};

function validateSecuritySetting(
  field: keyof typeof VALIDATION_RULES,
  value: string
): ValidationResult {
  const num = parseInt(value);
  const rule = VALIDATION_RULES[field];
  if (isNaN(num) || num < rule.min || num > rule.max) {
    return { 
      valid: false, 
      error: `值必须在 ${rule.min} 到 ${rule.max} 之间` 
    };
  }
  return { valid: true };
}
```

## 数据模型

### AI 相册数据模型

```typescript
// 人物模型
interface Person {
  id: string;
  name: string | null;
  coverPhotoUrl: string | null;
  photoCount: number;
  createdAt: string;
}

// 照片模型
interface Photo {
  id: string;
  name: string;
  thumbnailUrl: string;
  width: number | null;
  height: number | null;
  takenAt: string | null;
}

// AI 处理状态
interface AIProcessingStatus {
  totalPhotos: number;
  processedPhotos: number;
  pendingPhotos: number;
  detectedFaces: number;
  identifiedPersons: number;
  isProcessing: boolean;
}

// 模型状态
interface ModelStatus {
  isInitialized: boolean;
  models: {
    FaceDetection: boolean;
    FaceRecognition: boolean;
    ClipImage: boolean;
    ClipText: boolean;
    SemanticSearch: boolean;
  };
  modelsPath: string;
}

// 语义搜索结果
interface SemanticSearchResult {
  id: string;
  name: string;
  thumbnailUrl: string;
  score: number;
  takenAt: string;
}
```

### 安全中心数据模型

```typescript
// 安全状态
interface SecurityStatus {
  securityScore: number;
  twoFactorEnabled: boolean;
  firewallEnabled: boolean;
  activeSessions: number;
  blockedIPs: number;
  failedLoginAttempts: number;
  lastSecurityScan: string | null;
  recommendations: SecurityRecommendation[];
}

// 安全建议
interface SecurityRecommendation {
  id: string;
  title: string;
  description: string;
  level: SecurityLevel;
  isResolved: boolean;
}

// 防火墙规则
interface FirewallRule {
  id: string;
  name: string;
  type: 'Allow' | 'Block';
  ipAddress: string;
  ipRange: string | null;
  isEnabled: boolean;
  description: string | null;
  createdAt: string;
  hitCount: number;
}

// 安全事件
interface SecurityEvent {
  id: string;
  type: SecurityEventType;
  description: string;
  ipAddress: string | null;
  userId: string | null;
  username: string | null;
  level: SecurityLevel;
  occurredAt: string;
  isResolved: boolean;
}

type SecurityLevel = 'Low' | 'Medium' | 'High' | 'Critical';
type SecurityEventType = 
  | 'FailedLogin' | 'SuccessfulLogin' | 'PasswordChanged'
  | 'TwoFactorEnabled' | 'TwoFactorDisabled' | 'AccountLocked'
  | 'AccountUnlocked' | 'SuspiciousActivity' | 'IpBlocked'
  | 'SessionTerminated';
```

### 系统设置数据模型

```typescript
// 系统设置响应
interface SystemSettingsResponse {
  site: SiteSettings;
  registration: RegistrationSettings;
  storage: StorageSettingsConfig;
  security: SecuritySettings;
  maintenance: MaintenanceSettings;
  notification: NotificationSettingsConfig;
}

// 用户偏好响应
interface UserPreferencesResponse {
  theme: 'spaceos' | 'apple' | 'minimal';
  colorMode: 'light' | 'dark' | 'system';
  language: string;
  notifications: UserNotificationPreferences;
  fileView: FileViewPreferences;
}

// 验证结果
interface ValidationResult {
  valid: boolean;
  error?: string;
}
```

## 正确性属性

*属性是一种应该在系统所有有效执行中保持为真的特征或行为——本质上是关于系统应该做什么的形式化陈述。属性作为人类可读规范和机器可验证正确性保证之间的桥梁。*



### 属性 1：搜索结果按分数降序排列

*对于任意* 语义搜索结果数组，结果应按相似度分数从高到低排列，即对于数组中任意相邻的两个元素，前一个元素的分数应大于或等于后一个元素的分数。

**验证: 需求 2.2**

### 属性 2：搜索历史记录管理

*对于任意* 搜索词和现有搜索历史，添加新搜索词后：
1. 新搜索词应出现在历史记录的第一位
2. 如果搜索词已存在于历史中，应移动到第一位而非重复添加
3. 历史记录长度不应超过最大限制（10条）

**验证: 需求 2.4**

### 属性 3：AI 处理进度计算

*对于任意* AI 处理状态数据，进度百分比应等于 (已处理照片数 / 总照片数) * 100，且结果应在 0-100 范围内。当总照片数为 0 时，进度应为 0。

**验证: 需求 4.1, 4.3**

### 属性 4：安全评分到等级映射

*对于任意* 安全评分（0-100），应正确映射到对应的安全等级：
- 80-100: 安全 (Safe)
- 60-79: 良好 (Good)
- 40-59: 一般 (Fair)
- 0-39: 危险 (Danger)

**验证: 需求 5.1**

### 属性 5：防火墙规则验证

*对于任意* 防火墙规则创建请求：
1. 规则名称不能为空
2. IP 地址必须是有效的 IPv4 地址或通配符 "*"
3. 如果提供 IP 范围，必须是有效的 CIDR 格式
4. 规则类型必须是 "Allow" 或 "Block"

**验证: 需求 6.3**

### 属性 6：安全事件类型翻译完整性

*对于任意* 安全事件类型枚举值，都应存在对应的中文翻译字符串，且翻译不应为空。

**验证: 需求 8.3**

### 属性 7：数值输入验证

*对于任意* 存储配额或文件大小输入值：
1. 必须是有效的正数
2. 解析后的数值必须大于 0
3. 无效输入应返回验证失败结果

**验证: 需求 9.3, 9.4**

### 属性 8：范围输入验证

*对于任意* 安全设置输入值（最大登录尝试次数、锁定时长、会话超时）：
1. 必须是有效的整数
2. 必须在指定的范围内（登录尝试: 1-20, 锁定时长: 1-1440, 会话超时: 5-10080）
3. 超出范围的输入应返回包含范围信息的验证失败结果

**验证: 需求 10.1, 10.2, 10.3**

### 属性 9：SMTP 端口验证

*对于任意* SMTP 端口输入值，必须是 1-65535 范围内的有效整数。

**验证: 需求 11.2**

### 属性 10：邮箱格式验证

*对于任意* 邮箱地址输入，应符合基本的邮箱格式规则（包含 @ 符号，@ 前后都有字符，域名部分包含点号）。

**验证: 需求 11.3**

### 属性 11：人物合并请求验证

*对于任意* 人物合并请求，personIds 数组必须包含至少 2 个不同的 ID。

**验证: 需求 1.5**

### 属性 12：响应式网格列数

*对于任意* 屏幕宽度，照片网格的列数应符合以下规则：
- < 640px (sm): 2 列
- 640-768px (md): 3 列
- 768-1024px (lg): 4 列
- 1024-1280px (xl): 5 列
- >= 1280px (2xl): 6 列

**验证: 需求 15.1**

## 错误处理

### 错误类型定义

```typescript
// 通用错误类型
interface ApiError {
  code: string;
  message: string;
  details?: Record<string, string>;
}

// 验证错误
interface ValidationError {
  field: string;
  message: string;
}

// 错误码常量
const ERROR_CODES = {
  // AI 相册错误
  AI_MODEL_NOT_LOADED: 'AI_001',
  AI_PROCESSING_FAILED: 'AI_002',
  AI_SEARCH_FAILED: 'AI_003',
  
  // 安全中心错误
  SECURITY_RULE_INVALID: 'SEC_001',
  SECURITY_2FA_FAILED: 'SEC_002',
  SECURITY_SESSION_EXPIRED: 'SEC_003',
  
  // 系统设置错误
  SETTINGS_VALIDATION_FAILED: 'SET_001',
  SETTINGS_SAVE_FAILED: 'SET_002',
  SETTINGS_PERMISSION_DENIED: 'SET_003',
};
```

### 错误处理策略

1. **网络错误**: 显示重试按钮，支持自动重试
2. **验证错误**: 在表单字段旁显示具体错误信息
3. **权限错误**: 显示权限不足提示，引导用户联系管理员
4. **服务器错误**: 显示通用错误提示，记录错误日志

### 错误边界组件

```typescript
interface ErrorBoundaryProps {
  children: React.ReactNode;
  fallback?: React.ReactNode;
  onError?: (error: Error, errorInfo: React.ErrorInfo) => void;
}

// 使用 React 19 的错误边界
function ErrorBoundary({ children, fallback, onError }: ErrorBoundaryProps) {
  // 实现错误捕获和恢复逻辑
}
```

## 测试策略

### 测试类型

1. **单元测试**: 测试独立的工具函数和验证逻辑
2. **属性测试**: 使用 fast-check 验证核心业务逻辑的正确性属性
3. **组件测试**: 使用 React Testing Library 测试组件行为
4. **集成测试**: 使用 Playwright 测试端到端流程

### 属性测试配置

- **测试框架**: Jest + fast-check
- **最小迭代次数**: 100 次
- **测试标签格式**: `Feature: page-optimization, Property {number}: {property_text}`

### 测试文件结构

```
frontend/src/__tests__/
├── lib/
│   ├── ai-utils.property.test.ts      # AI 相册工具函数属性测试
│   ├── security-utils.property.test.ts # 安全中心工具函数属性测试
│   └── settings-validation.property.test.ts # 设置验证属性测试
├── components/
│   ├── ai/
│   │   ├── PersonGrid.test.tsx
│   │   └── SemanticSearch.test.tsx
│   ├── security/
│   │   ├── SecurityScoreCard.test.tsx
│   │   └── TwoFactorSetup.test.tsx
│   └── settings/
│       ├── SystemConfigPanel.test.tsx
│       └── UserPreferencesPanel.test.tsx
└── hooks/
    ├── useAI.test.ts
    ├── useSecurity.test.ts
    └── useSettings.test.ts
```

### 单元测试与属性测试的平衡

- **单元测试**: 用于测试特定示例、边界情况和错误条件
- **属性测试**: 用于验证通用属性，覆盖大量随机输入
- 两者互补，共同确保代码质量

### 测试覆盖率目标

- 工具函数: >= 90%
- 组件: >= 80%
- Hooks: >= 85%
