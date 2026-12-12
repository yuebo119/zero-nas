# 设计文档

## 概述

本设计文档描述了 Nexus NAS 用户管理中心的重新设计方案。新设计采用现代化的 UI/UX 理念，提供卡片/表格双视图、侧边详情面板、分步表单、可视化权限管理等功能，同时完美适配三种主题风格（SpaceOS/Apple/Minimal）和响应式布局。

### 设计目标

1. **现代化视觉** - 采用卡片布局、玻璃拟态、流畅动画
2. **人性化交互** - 分步引导、实时反馈、智能提示
3. **高效操作** - 批量处理、快捷键支持、智能搜索
4. **主题一致性** - 完美适配三种主题风格
5. **响应式设计** - 桌面端和移动端无缝切换

## 架构

### 整体架构

```
┌─────────────────────────────────────────────────────────────────┐
│                        用户管理页面                               │
├─────────────────────────────────────────────────────────────────┤
│  ┌─────────────────────────────────────────────────────────┐   │
│  │                    页面头部                               │   │
│  │  [标题] [统计卡片] [创建用户按钮]                          │   │
│  └─────────────────────────────────────────────────────────┘   │
│  ┌─────────────────────────────────────────────────────────┐   │
│  │                  搜索筛选栏                               │   │
│  │  [搜索框] [角色筛选] [状态筛选] [视图切换]                  │   │
│  └─────────────────────────────────────────────────────────┘   │
│  ┌─────────────────────────────────────────────────────────┐   │
│  │                   用户列表区域                            │   │
│  │  ┌─────────┐ ┌─────────┐ ┌─────────┐ ┌─────────┐       │   │
│  │  │ 用户卡片 │ │ 用户卡片 │ │ 用户卡片 │ │ 用户卡片 │       │   │
│  │  └─────────┘ └─────────┘ └─────────┘ └─────────┘       │   │
│  │  ┌─────────┐ ┌─────────┐ ┌─────────┐ ┌─────────┐       │   │
│  │  │ 用户卡片 │ │ 用户卡片 │ │ 用户卡片 │ │ 用户卡片 │       │   │
│  │  └─────────┘ └─────────┘ └─────────┘ └─────────┘       │   │
│  └─────────────────────────────────────────────────────────┘   │
│  ┌─────────────────────────────────────────────────────────┐   │
│  │              批量操作浮动工具栏（选中时显示）               │   │
│  └─────────────────────────────────────────────────────────┘   │
└─────────────────────────────────────────────────────────────────┘
                              │
                              ▼
┌─────────────────────────────────────────────────────────────────┐
│                      侧边详情面板                                │
│  ┌─────────────────────────────────────────────────────────┐   │
│  │  [用户头像] [用户名] [角色标签]                            │   │
│  │  [基本信息卡片]                                           │   │
│  │  [存储使用图表]                                           │   │
│  │  [活动记录时间线]                                         │   │
│  │  [操作按钮组]                                             │   │
│  └─────────────────────────────────────────────────────────┘   │
└─────────────────────────────────────────────────────────────────┘
```

### 组件层次结构

```
UserManagementPage
├── PageHeader
│   ├── Title
│   ├── StatsCards (用户总数、活跃用户、管理员数量)
│   └── CreateUserButton
├── SearchFilterBar
│   ├── SearchInput (带自动补全)
│   ├── RoleFilter (下拉选择)
│   ├── StatusFilter (下拉选择)
│   ├── FilterTags (已选筛选条件标签)
│   └── ViewModeToggle (卡片/表格切换)
├── UserListView
│   ├── UserCardGrid (卡片视图)
│   │   └── UserCard[]
│   └── UserTable (表格视图)
│       └── UserTableRow[]
├── UserDetailPanel (侧边抽屉)
│   ├── UserProfileHeader
│   ├── UserInfoCard
│   ├── StorageUsageChart
│   ├── ActivityTimeline
│   └── ActionButtons
├── BatchOperationToolbar (浮动工具栏)
│   ├── SelectionInfo
│   ├── EnableButton
│   ├── DisableButton
│   ├── RoleChangeDropdown
│   └── DeleteButton
├── CreateUserModal (分步表单)
│   ├── Step1: BasicInfo
│   ├── Step2: RoleAndQuota
│   └── Step3: Confirmation
├── EditUserModal
└── ResetPasswordModal
```

## 组件和接口

### 核心组件接口

```typescript
// 视图模式类型
type ViewMode = 'card' | 'table';

// 用户卡片组件 Props
interface UserCardProps {
  user: UserListItem;
  isSelected: boolean;
  isCurrentUser: boolean;
  onSelect: (selected: boolean) => void;
  onClick: () => void;
  onQuickAction: (action: UserQuickAction) => void;
}

// 用户快捷操作类型
type UserQuickAction = 'edit' | 'resetPassword' | 'toggleStatus' | 'delete';

// 用户详情面板 Props
interface UserDetailPanelProps {
  user: UserListItem | null;
  isOpen: boolean;
  onClose: () => void;
  onEdit: () => void;
  onResetPassword: () => void;
  onToggleStatus: () => void;
  onDelete: () => void;
}

// 搜索筛选栏 Props
interface SearchFilterBarProps {
  searchQuery: string;
  onSearchChange: (query: string) => void;
  roleFilter: UserRole | '';
  onRoleFilterChange: (role: UserRole | '') => void;
  statusFilter: boolean | '';
  onStatusFilterChange: (status: boolean | '') => void;
  viewMode: ViewMode;
  onViewModeChange: (mode: ViewMode) => void;
  onClearFilters: () => void;
}

// 批量操作工具栏 Props
interface BatchOperationToolbarProps {
  selectedCount: number;
  selectedUserIds: string[];
  currentUserId: string;
  onBatchEnable: () => Promise<BatchOperationResult>;
  onBatchDisable: () => Promise<BatchOperationResult>;
  onBatchDelete: () => Promise<BatchOperationResult>;
  onBatchChangeRole: (role: UserRole) => Promise<BatchOperationResult>;
  onClearSelection: () => void;
}

// 批量操作结果
interface BatchOperationResult {
  success: number;
  failed: number;
  errors: Array<{ userId: string; error: string }>;
}

// 创建用户表单 Props
interface CreateUserModalProps {
  isOpen: boolean;
  onClose: () => void;
  onSuccess: () => void;
}

// 表单步骤状态
interface FormStepState {
  currentStep: number;
  totalSteps: number;
  isValid: boolean;
  data: Partial<CreateUserData>;
}

// 创建用户数据
interface CreateUserData {
  username: string;
  email: string;
  password: string;
  role: UserRole;
  storageQuota: number;
}

// 活动记录项
interface ActivityLogItem {
  id: string;
  action: string;
  entityType: string;
  entityId?: string;
  details?: string;
  ipAddress?: string;
  userAgent?: string;
  createdAt: string;
}

// 活动时间线 Props
interface ActivityTimelineProps {
  userId: string;
  activities: ActivityLogItem[];
  isLoading: boolean;
  hasMore: boolean;
  onLoadMore: () => void;
}
```

### 状态管理接口

```typescript
// 用户管理页面状态
interface UserManagementState {
  // 视图状态
  viewMode: ViewMode;
  setViewMode: (mode: ViewMode) => void;
  
  // 选择状态
  selectedUserIds: Set<string>;
  selectUser: (userId: string) => void;
  deselectUser: (userId: string) => void;
  selectAll: (userIds: string[]) => void;
  clearSelection: () => void;
  
  // 详情面板状态
  detailPanelUserId: string | null;
  openDetailPanel: (userId: string) => void;
  closeDetailPanel: () => void;
  
  // 模态框状态
  createModalOpen: boolean;
  editModalUserId: string | null;
  resetPasswordModalUserId: string | null;
  openCreateModal: () => void;
  closeCreateModal: () => void;
  openEditModal: (userId: string) => void;
  closeEditModal: () => void;
  openResetPasswordModal: (userId: string) => void;
  closeResetPasswordModal: () => void;
}
```

### 动画配置接口

```typescript
// Framer Motion 动画变体
const cardVariants = {
  hidden: { opacity: 0, y: 20, scale: 0.95 },
  visible: { 
    opacity: 1, 
    y: 0, 
    scale: 1,
    transition: { duration: 0.3, ease: 'easeOut' }
  },
  exit: { 
    opacity: 0, 
    scale: 0.95,
    transition: { duration: 0.2 }
  },
  hover: {
    y: -4,
    boxShadow: '0 12px 24px rgba(0, 0, 0, 0.15)',
    transition: { duration: 0.2 }
  }
};

const listContainerVariants = {
  hidden: { opacity: 0 },
  visible: {
    opacity: 1,
    transition: {
      staggerChildren: 0.05,
      delayChildren: 0.1
    }
  }
};

const slideInVariants = {
  hidden: { x: '100%', opacity: 0 },
  visible: { 
    x: 0, 
    opacity: 1,
    transition: { type: 'spring', damping: 25, stiffness: 300 }
  },
  exit: { 
    x: '100%', 
    opacity: 0,
    transition: { duration: 0.2 }
  }
};

const floatingToolbarVariants = {
  hidden: { y: 100, opacity: 0 },
  visible: { 
    y: 0, 
    opacity: 1,
    transition: { type: 'spring', damping: 20, stiffness: 300 }
  },
  exit: { 
    y: 100, 
    opacity: 0,
    transition: { duration: 0.2 }
  }
};
```

## 数据模型

### 前端类型定义

```typescript
// 扩展的用户列表项（包含活动信息）
interface UserListItemExtended extends UserListItem {
  recentActivities?: ActivityLogItem[];
  loginHistory?: LoginHistoryItem[];
}

// 登录历史项
interface LoginHistoryItem {
  id: string;
  loginAt: string;
  ipAddress: string;
  userAgent: string;
  success: boolean;
  failureReason?: string;
}

// 用户统计数据
interface UserStats {
  totalUsers: number;
  activeUsers: number;
  adminCount: number;
  disabledCount: number;
  lockedCount: number;
  totalStorageUsed: number;
  totalStorageQuota: number;
}

// 搜索建议项
interface SearchSuggestion {
  type: 'user' | 'email' | 'recent';
  value: string;
  label: string;
  userId?: string;
}

// 筛选条件
interface FilterCondition {
  type: 'role' | 'status' | 'search';
  value: string;
  label: string;
}
```

### API 响应类型

```typescript
// 用户活动记录响应
interface GetUserActivitiesResponse {
  items: ActivityLogItem[];
  total: number;
  page: number;
  pageSize: number;
  hasMore: boolean;
}

// 用户统计响应
interface GetUserStatsResponse {
  stats: UserStats;
}

// 批量操作请求
interface BatchOperationRequest {
  userIds: string[];
  operation: 'enable' | 'disable' | 'delete' | 'change-role';
  newRole?: UserRole;
}

// 批量操作响应
interface BatchOperationResponse {
  success: number;
  failed: number;
  errors: Array<{
    userId: string;
    username: string;
    error: string;
  }>;
}
```

## 正确性属性

*正确性属性是指在系统所有有效执行中都应保持为真的特征或行为——本质上是关于系统应该做什么的形式化陈述。属性作为人类可读规范和机器可验证正确性保证之间的桥梁。*



基于需求分析，以下是可通过属性测试验证的正确性属性：

### Property 1: 视图模式切换正确性

*对于任意* 视图模式切换序列，每次切换后当前视图模式状态应与预期目标模式一致。

**Validates: Requirements 1.2**

### Property 2: 用户视图渲染完整性

*对于任意* 用户数据，无论是卡片视图还是表格视图，渲染结果应包含所有必需字段：用户头像、用户名、邮箱、角色标签、状态指示器和存储使用信息。

**Validates: Requirements 1.4, 1.5**

### Property 3: 详情面板内容完整性

*对于任意* 用户（包括正常用户和被锁定用户），详情面板应展示完整的用户信息，被锁定用户应额外显示锁定状态和剩余时间。

**Validates: Requirements 2.2, 2.5**

### Property 4: 表单预填充正确性

*对于任意* 现有用户，编辑表单打开时应预填充该用户的所有字段值，且预填充值与原始用户数据完全一致。

**Validates: Requirements 3.2**

### Property 5: 表单验证正确性

*对于任意* 表单输入，验证函数应返回正确的验证结果：有效输入返回通过，无效输入返回具体错误信息。

**Validates: Requirements 3.3**

### Property 6: 密码强度计算正确性

*对于任意* 密码字符串，密码强度计算函数应根据长度、字符类型多样性返回正确的强度等级（弱/中/强）。

**Validates: Requirements 3.4**

### Property 7: 存储大小格式化正确性

*对于任意* 字节数值，存储大小格式化函数应正确换算为人类可读格式（B/KB/MB/GB/TB），且格式化后再解析应得到原始值（允许精度损失）。

**Validates: Requirements 3.5**

### Property 8: 表单错误状态保持

*对于任意* 表单数据和错误响应，提交失败后表单数据应保持不变，用户无需重新输入。

**Validates: Requirements 3.7**

### Property 9: 角色权限映射正确性

*对于任意* 用户角色，权限管理器应返回该角色对应的完整权限列表，且权限列表与预定义的角色权限映射一致。

**Validates: Requirements 4.2**

### Property 10: 权限变更审计记录

*对于任意* 权限变更操作，系统应生成对应的审计日志记录，记录包含操作者、目标用户、变更前后的角色信息。

**Validates: Requirements 4.4**

### Property 11: 活动记录渲染完整性

*对于任意* 活动记录项，渲染结果应包含时间、IP 地址、设备信息等必需字段，失败的登录记录应被标记为异常。

**Validates: Requirements 5.1, 5.5**

### Property 12: 活动记录分页加载

*对于任意* 活动记录列表，加载更多操作后新记录应正确追加到现有列表，不丢失已加载数据，且无重复记录。

**Validates: Requirements 5.3**

### Property 13: 活动记录筛选正确性

*对于任意* 时间范围和操作类型筛选条件，返回的活动记录应全部满足筛选条件。

**Validates: Requirements 5.4**

### Property 14: 批量选择计数正确性

*对于任意* 用户选择操作序列，批量操作工具栏显示的选中数量应与实际选中的用户数量一致。

**Validates: Requirements 6.1**

### Property 15: 批量状态变更正确性

*对于任意* 选中的用户集合，批量启用/禁用操作后，所有非当前用户的状态应变为目标状态，当前用户状态保持不变。

**Validates: Requirements 6.3, 6.4**

### Property 16: 批量角色变更正确性

*对于任意* 选中的用户集合和目标角色，批量角色变更后，所有选中用户的角色应更新为目标角色。

**Validates: Requirements 6.6**

### Property 17: 批量操作结果统计

*对于任意* 批量操作结果，显示的成功数量和失败数量之和应等于操作的用户总数。

**Validates: Requirements 6.8**

### Property 18: 批量操作排除当前用户

*对于任意* 包含当前登录用户的选择集合，实际执行的批量操作应自动排除当前用户，操作数量应为选中数量减一。

**Validates: Requirements 6.9**

### Property 19: 搜索过滤正确性

*对于任意* 搜索关键词和用户列表，过滤结果应只包含用户名或邮箱匹配该关键词的用户，不匹配的用户不应出现在结果中。

**Validates: Requirements 7.1**

### Property 20: 搜索建议匹配

*对于任意* 输入前缀和用户列表，搜索建议应只包含以该前缀开头的用户名或邮箱。

**Validates: Requirements 7.2**

### Property 21: 筛选条件过滤正确性

*对于任意* 角色或状态筛选条件，过滤结果应只包含满足该条件的用户，组合筛选时应满足所有条件。

**Validates: Requirements 7.3, 7.4**

### Property 22: 筛选标签生成正确性

*对于任意* 筛选条件组合，生成的筛选标签列表应与当前激活的筛选条件一一对应。

**Validates: Requirements 7.5**

### Property 23: 筛选清除恢复完整列表

*对于任意* 筛选状态，清除所有筛选后返回的用户列表应与无筛选条件时的完整列表一致。

**Validates: Requirements 7.6**

### Property 24: 响应式布局切换

*对于任意* 视口宽度，系统应根据断点正确切换布局模式：移动端（<768px）使用紧凑布局，桌面端（>=768px）使用标准布局。

**Validates: Requirements 8.1**

## 错误处理

### 网络错误处理

```typescript
// 错误类型定义
type UserManagementError = 
  | { type: 'NETWORK_ERROR'; message: string }
  | { type: 'VALIDATION_ERROR'; field: string; message: string }
  | { type: 'PERMISSION_DENIED'; action: string }
  | { type: 'USER_NOT_FOUND'; userId: string }
  | { type: 'DUPLICATE_USERNAME'; username: string }
  | { type: 'DUPLICATE_EMAIL'; email: string }
  | { type: 'SELF_OPERATION_DENIED'; action: string }
  | { type: 'BATCH_PARTIAL_FAILURE'; results: BatchOperationResult };

// 错误处理策略
const errorHandlers: Record<UserManagementError['type'], ErrorHandler> = {
  NETWORK_ERROR: {
    toast: '网络连接失败，请检查网络后重试',
    retry: true,
    retryDelay: 3000
  },
  VALIDATION_ERROR: {
    highlight: true,  // 高亮错误字段
    inline: true      // 在字段下方显示错误
  },
  PERMISSION_DENIED: {
    toast: '权限不足，无法执行此操作',
    redirect: false
  },
  USER_NOT_FOUND: {
    toast: '用户不存在或已被删除',
    refresh: true     // 刷新列表
  },
  DUPLICATE_USERNAME: {
    field: 'username',
    message: '用户名已存在'
  },
  DUPLICATE_EMAIL: {
    field: 'email',
    message: '邮箱已被使用'
  },
  SELF_OPERATION_DENIED: {
    toast: '不能对自己执行此操作',
    preventAction: true
  },
  BATCH_PARTIAL_FAILURE: {
    dialog: true,     // 显示详细结果对话框
    showDetails: true // 显示失败详情
  }
};
```

### 表单验证错误

```typescript
// 验证规则
const validationRules = {
  username: [
    { rule: 'required', message: '请输入用户名' },
    { rule: 'minLength', value: 3, message: '用户名至少 3 个字符' },
    { rule: 'maxLength', value: 32, message: '用户名最多 32 个字符' },
    { rule: 'pattern', value: /^[a-zA-Z0-9_]+$/, message: '用户名只能包含字母、数字和下划线' },
    { rule: 'unique', async: true, message: '用户名已存在' }
  ],
  email: [
    { rule: 'required', message: '请输入邮箱' },
    { rule: 'email', message: '请输入有效的邮箱地址' },
    { rule: 'unique', async: true, message: '邮箱已被使用' }
  ],
  password: [
    { rule: 'required', message: '请输入密码' },
    { rule: 'minLength', value: 6, message: '密码至少 6 个字符' },
    { rule: 'maxLength', value: 128, message: '密码最多 128 个字符' }
  ],
  storageQuota: [
    { rule: 'required', message: '请设置存储配额' },
    { rule: 'min', value: 1, message: '存储配额至少 1 GB' },
    { rule: 'max', value: 10240, message: '存储配额最多 10 TB' }
  ]
};
```

### 加载状态处理

```typescript
// 加载状态类型
type LoadingState = 
  | { status: 'idle' }
  | { status: 'loading' }
  | { status: 'success'; data: unknown }
  | { status: 'error'; error: UserManagementError };

// 骨架屏配置
const skeletonConfig = {
  card: {
    avatar: { width: 48, height: 48, borderRadius: '50%' },
    title: { width: '60%', height: 20 },
    subtitle: { width: '80%', height: 16 },
    badge: { width: 60, height: 24, borderRadius: 12 }
  },
  table: {
    row: { height: 56 },
    columns: [40, '20%', '15%', '20%', '10%', '15%', 80]
  }
};
```

## 测试策略

### 单元测试

单元测试用于验证具体示例、边界情况和错误条件：

1. **工具函数测试**
   - `formatStorageSize()` - 存储大小格式化
   - `calculatePasswordStrength()` - 密码强度计算
   - `validateUsername()` - 用户名验证
   - `validateEmail()` - 邮箱验证
   - `filterUsers()` - 用户过滤逻辑

2. **组件渲染测试**
   - 用户卡片渲染正确性
   - 表格行渲染正确性
   - 空状态展示
   - 加载状态展示
   - 错误状态展示

3. **交互测试**
   - 视图模式切换
   - 用户选择/取消选择
   - 表单提交流程
   - 批量操作确认流程

### 属性测试

属性测试用于验证跨所有输入的通用属性，使用 `fast-check` 库：

**测试配置**：
- 每个属性测试最少运行 100 次迭代
- 使用 `fc.assert()` 进行断言
- 每个测试标注对应的设计文档属性编号

**测试标签格式**：
```typescript
// Feature: user-management-redesign, Property 7: 存储大小格式化正确性
test.prop([fc.nat()], { numRuns: 100 })('存储大小格式化往返一致性', (bytes) => {
  const formatted = formatStorageSize(bytes);
  const parsed = parseStorageSize(formatted);
  // 允许精度损失在 1% 以内
  return Math.abs(parsed - bytes) / Math.max(bytes, 1) < 0.01;
});
```

**属性测试覆盖**：
- Property 1-24 的所有可测试属性
- 重点覆盖数据转换、过滤、验证等纯函数逻辑

### 集成测试

1. **API 集成测试**
   - 用户 CRUD 操作
   - 批量操作 API
   - 活动记录查询 API

2. **状态管理集成测试**
   - Zustand store 状态变更
   - TanStack Query 缓存更新

### 端到端测试

使用 Playwright 进行关键用户流程测试：

1. 创建用户完整流程
2. 编辑用户信息流程
3. 批量操作流程
4. 搜索筛选流程
5. 响应式布局切换
