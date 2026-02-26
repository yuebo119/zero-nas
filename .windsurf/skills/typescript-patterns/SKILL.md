---
name: typescript-patterns
description: TypeScript 高级类型模式与最佳实践。当用户编写复杂类型定义、使用泛型、设计类型安全 API、处理类型推导、使用 Zod 验证 schema 或讨论 TypeScript 类型体操时自动调用。
---

# TypeScript 高级模式与最佳实践

> 版本：TypeScript 5.x | 严格模式（`strict: true`）

## 1. 类型安全基础

### 严格配置（必须）

```json
// tsconfig.json 关键配置
{
  "compilerOptions": {
    "strict": true,
    "noUncheckedIndexedAccess": true,
    "exactOptionalPropertyTypes": true,
    "noImplicitReturns": true,
    "noFallthroughCasesInSwitch": true,
    "forceConsistentCasingInFileNames": true
  }
}
```

### 类型 vs 接口

```typescript
// ✅ 用 type 做联合类型、映射类型、工具类型
type Status = "active" | "inactive" | "banned";
type ApiResponse<T> = { data: T; total: number };

// ✅ 用 interface 做对象结构声明（支持 extends 和 declaration merging）
interface User {
  id: number;
  name: string;
  email: string;
}

// ✅ 对象扩展用 interface extends
interface AdminUser extends User {
  role: "admin";
  permissions: string[];
}
```

## 2. 泛型模式

### 约束泛型

```typescript
// 基本约束
function getProperty<T, K extends keyof T>(obj: T, key: K): T[K] {
  return obj[key];
}

// 条件约束
type NonNullableFields<T> = {
  [K in keyof T]-?: NonNullable<T[K]>;
};

// 默认泛型
interface PaginatedResponse<T, M = Record<string, never>> {
  items: T[];
  total: number;
  page: number;
  size: number;
  meta?: M;
}
```

### API 响应类型

```typescript
// 模式一：判别联合包装（适用于需要显式处理错误的场景，如 Server Actions）
// 模式二：直接返回 T + 抛异常（适用于 ApiClient + TanStack Query，见 frontend-nextjs Skill）
type ApiResult<T> =
  | { success: true; data: T }
  | { success: false; error: ApiError };

interface ApiError {
  code: string;
  message: string;
  details?: Record<string, string[]>;
}

// 使用时自动推断
async function fetchUser(id: number): Promise<ApiResult<User>> {
  const res = await fetch(`/api/users/${id}`);
  if (!res.ok) {
    return { success: false, error: await res.json() };
  }
  return { success: true, data: await res.json() };
}

// 消费端类型收窄
const result = await fetchUser(1);
if (result.success) {
  console.log(result.data.name); // ✅ data 自动推断为 User
} else {
  console.log(result.error.message); // ✅ error 自动推断为 ApiError
}
```

### 类型推导工具

```typescript
// 从函数返回值推导类型
type UserResponse = Awaited<ReturnType<typeof fetchUser>>;

// 从数组元素推导类型
const STATUS = ["active", "inactive", "banned"] as const;
type Status = (typeof STATUS)[number]; // "active" | "inactive" | "banned"

// 从对象键推导类型
const ROUTES = {
  home: "/",
  users: "/users",
  settings: "/settings",
} as const;
type RouteName = keyof typeof ROUTES;
type RoutePath = (typeof ROUTES)[RouteName];
```

## 3. Zod 验证 Schema

### Schema 与类型同源

```typescript
import { z } from "zod";

// ✅ Schema 是类型的唯一来源（Single Source of Truth）
const UserSchema = z.object({
  id: z.number().int().positive(),
  name: z.string().min(2, "名称至少 2 个字符").max(50),
  email: z.string().email("邮箱格式无效"),
  role: z.enum(["admin", "editor", "viewer"]),
  avatar: z.string().url().optional(),
  createdAt: z.coerce.date(),
});

// 自动推导类型，无需手写 interface
type User = z.infer<typeof UserSchema>;

// 创建请求 schema（省略自动生成字段）
const CreateUserSchema = UserSchema.omit({ id: true, createdAt: true });
type CreateUserRequest = z.infer<typeof CreateUserSchema>;

// 更新请求 schema（所有字段可选）
const UpdateUserSchema = CreateUserSchema.partial();
type UpdateUserRequest = z.infer<typeof UpdateUserSchema>;
```

### 复杂验证

```typescript
// 条件验证
const DiscountSchema = z.discriminatedUnion("type", [
  z.object({ type: z.literal("percentage"), value: z.number().min(0).max(100) }),
  z.object({ type: z.literal("fixed"), value: z.number().positive() }),
]);

// 自定义验证
const PasswordSchema = z
  .string()
  .min(8, "密码至少 8 个字符")
  .regex(/[A-Z]/, "需要至少一个大写字母")
  .regex(/[0-9]/, "需要至少一个数字")
  .regex(/[^A-Za-z0-9]/, "需要至少一个特殊字符");

// 交叉验证（确认密码）
const RegisterSchema = z
  .object({
    password: PasswordSchema,
    confirmPassword: z.string(),
  })
  .refine((data) => data.password === data.confirmPassword, {
    message: "两次密码不一致",
    path: ["confirmPassword"],
  });

// API 响应验证（安全解析外部数据）
const result = UserSchema.safeParse(externalData);
if (result.success) {
  // result.data 类型安全
} else {
  // result.error.flatten() 获取结构化错误
}
```

## 4. 实用工具类型

### 内置工具类型速查

```typescript
Partial<T>          // 所有属性变可选
Required<T>         // 所有属性变必填
Readonly<T>         // 所有属性变只读
Pick<T, K>          // 选取部分属性
Omit<T, K>          // 排除部分属性
Record<K, V>        // 键值对映射
Extract<T, U>       // 提取满足条件的联合成员
Exclude<T, U>       // 排除满足条件的联合成员
NonNullable<T>      // 移除 null | undefined
ReturnType<F>       // 函数返回类型
Parameters<F>       // 函数参数类型
Awaited<T>          // 解包 Promise
```

### 自定义工具类型

```typescript
// 深度 Partial
type DeepPartial<T> = {
  [K in keyof T]?: T[K] extends object ? DeepPartial<T[K]> : T[K];
};

// 深度 Readonly
type DeepReadonly<T> = {
  readonly [K in keyof T]: T[K] extends object ? DeepReadonly<T[K]> : T[K];
};

// 使部分字段必填
type RequireFields<T, K extends keyof T> = T & Required<Pick<T, K>>;

// 使部分字段可选
type OptionalFields<T, K extends keyof T> = Omit<T, K> & Partial<Pick<T, K>>;

// 从联合类型创建判别联合
type Action =
  | { type: "create"; payload: CreateUserRequest }
  | { type: "update"; payload: { id: number } & UpdateUserRequest }
  | { type: "delete"; payload: { id: number } };

// 根据 type 提取 payload 类型
type ActionPayload<A extends Action["type"]> = Extract<Action, { type: A }>["payload"];
// ActionPayload<"create"> → CreateUserRequest
```

## 5. React 组件类型模式

### Props 类型

```typescript
// 基本 Props
interface ButtonProps {
  children: React.ReactNode;
  variant?: "default" | "outline" | "destructive";
  size?: "sm" | "md" | "lg";
  disabled?: boolean;
  onClick?: () => void;
}

// 扩展原生 HTML 属性
interface InputProps extends React.ComponentPropsWithoutRef<"input"> {
  label?: string;
  error?: string;
}

// 多态组件（as prop）
type PolymorphicProps<E extends React.ElementType, P = object> = P &
  Omit<React.ComponentPropsWithoutRef<E>, keyof P> & {
    as?: E;
  };

// 泛型列表组件
interface ListProps<T> {
  items: T[];
  renderItem: (item: T, index: number) => React.ReactNode;
  keyExtractor: (item: T) => string | number;
  emptyMessage?: string;
}

function List<T>({ items, renderItem, keyExtractor, emptyMessage }: ListProps<T>) {
  if (items.length === 0) return <p>{emptyMessage ?? "暂无数据"}</p>;
  return <ul>{items.map((item, i) => <li key={keyExtractor(item)}>{renderItem(item, i)}</li>)}</ul>;
}
```

### Hook 类型

```typescript
// 自定义 Hook 返回值
function useToggle(initial = false): [boolean, () => void] {
  const [value, setValue] = useState(initial);
  const toggle = useCallback(() => setValue((v) => !v), []);
  return [value, toggle];
}

// 泛型 Hook
function useLocalStorage<T>(key: string, initialValue: T) {
  const [stored, setStored] = useState<T>(() => {
    try {
      const item = window.localStorage.getItem(key);
      return item ? (JSON.parse(item) as T) : initialValue;
    } catch {
      return initialValue;
    }
  });

  const setValue = useCallback(
    (value: T | ((val: T) => T)) => {
      setStored((prev) => {
        const newValue = value instanceof Function ? value(prev) : value;
        window.localStorage.setItem(key, JSON.stringify(newValue));
        return newValue;
      });
    },
    [key]
  );

  return [stored, setValue] as const;
}
```

## 6. 类型守卫

```typescript
// 自定义类型守卫
function isUser(value: unknown): value is User {
  return (
    typeof value === "object" &&
    value !== null &&
    "id" in value &&
    "name" in value &&
    "email" in value
  );
}

// 断言函数
function assertNonNull<T>(value: T | null | undefined, message?: string): asserts value is T {
  if (value == null) throw new Error(message ?? "值不能为空");
}

// 使用 satisfies 确保类型兼容但保留推导
const config = {
  apiUrl: "https://api.example.com",
  timeout: 5000,
  retries: 3,
} satisfies Record<string, string | number>;
// config.apiUrl 类型是 string（而非 string | number）
```

## 速查表

| 场景 | 推荐方式 |
|------|---------|
| 对象结构 | `interface` |
| 联合/映射/工具类型 | `type` |
| 外部数据验证 | `Zod schema` + `z.infer` |
| 常量枚举 | `as const` + `typeof` |
| 类型收窄 | 判别联合 + 自定义守卫 |
| 函数重载 | 泛型约束 > 函数重载 |
| 组件 Props | `interface` + 原生属性扩展 |
| 不可变数据 | `Readonly<T>` / `as const` |
