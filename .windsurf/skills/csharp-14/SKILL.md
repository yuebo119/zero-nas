---
name: csharp-14
description: C# 14 语言新特性与最佳实践指南。当用户编写 C# 代码、使用新语法特性、重构代码、设计 API 或讨论 C# 语言特性时自动调用。涵盖 extension members、field 关键字、null-conditional assignment、implicit span conversions 等 C# 14 核心新特性。
---

# C# 14 新特性与最佳实践

> 运行环境：.NET 10 LTS | 语言版本：C# 14
> 参考：https://learn.microsoft.com/en-us/dotnet/csharp/whats-new/csharp-14

## 1. Extension Members（扩展成员）— 最重要的新特性

C# 14 彻底重构了扩展机制，不再局限于扩展方法，新增**扩展属性、静态扩展方法、静态扩展属性、用户自定义运算符**。

### 语法结构

```csharp
public static class EnumerableExtensions
{
    /// <summary>实例扩展块 — 像实例成员一样调用</summary>
    extension<TSource>(IEnumerable<TSource> source)
    {
        /// <summary>扩展属性：判断集合是否为空</summary>
        public bool IsEmpty => !source.Any();

        /// <summary>扩展方法：安全获取第一个元素</summary>
        public TSource? SafeFirst()
            => source.Any() ? source.First() : default;
    }

    /// <summary>静态扩展块 — 像静态成员一样调用</summary>
    extension<TSource>(IEnumerable<TSource>)
    {
        /// <summary>静态扩展方法</summary>
        public static IEnumerable<TSource> Combine(
            IEnumerable<TSource> first,
            IEnumerable<TSource> second)
            => first.Concat(second);

        /// <summary>静态扩展属性</summary>
        public static IEnumerable<TSource> Empty
            => Enumerable.Empty<TSource>();

        /// <summary>用户自定义运算符</summary>
        public static IEnumerable<TSource> operator +(
            IEnumerable<TSource> left,
            IEnumerable<TSource> right)
            => left.Concat(right);
    }
}

// 使用示例
var list = new List<int> { 1, 2, 3 };
bool empty = list.IsEmpty;                           // 扩展属性
int? first = list.SafeFirst();                       // 扩展方法
var combined = IEnumerable<int>.Combine(list, list);  // 静态扩展
var merged = list + new[] { 4, 5 };                  // 运算符扩展
```

### 最佳实践

- **优先用扩展属性**替代无参扩展方法（如 `.Count()` → `.Count` 属性）
- **运算符扩展**用于领域对象的自然语义（如集合合并、数学运算）
- 同一 `extension` 块内的成员共享类型参数，减少重复声明
- 静态扩展适合工厂方法和常量定义

## 2. `field` 关键字（字段支持属性）

自动属性现在可以通过 `field` 关键字访问编译器生成的后备字段，无需手动声明。

```csharp
public class Product
{
    /// <summary>名称 — 不允许 null 或空字符串</summary>
    public string Name
    {
        get;
        set => field = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("名称不能为空", nameof(value))
            : value.Trim();
    }

    /// <summary>价格 — 必须大于 0</summary>
    public decimal Price
    {
        get;
        set => field = value > 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), "价格必须大于 0");
    }

    /// <summary>库存 — 带变更通知</summary>
    public int Stock
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                OnStockChanged(value);
            }
        }
    }

    private void OnStockChanged(int newStock) { /* 通知逻辑 */ }
}
```

### 最佳实践

- 需要**验证逻辑**但不需要完整后备字段时使用 `field`
- 如果类中已有名为 `field` 的标识符，用 `@field` 或 `this.field` 消歧
- 适合 ViewModel、DTO 的属性验证场景

## 3. Null-Conditional Assignment（空条件赋值）

`?.` 和 `?[]` 现在可以用在赋值左侧。

```csharp
// ❌ 旧写法
if (customer is not null)
{
    customer.Order = GetCurrentOrder();
}

// ✅ C# 14 新写法
customer?.Order = GetCurrentOrder();

// 复合赋值也支持
customer?.TotalSpent += order.Amount;
customer?.Tags?[0] = "VIP";

// 注意：右侧仅在左侧非 null 时求值（短路求值）
customer?.Order = ExpensiveComputation(); // customer 为 null 时不会调用
```

### 最佳实践

- 简化 null 检查后的赋值操作，减少嵌套
- **不支持** `++` 和 `--` 运算符
- 链式调用时注意每个 `?.` 都是独立的 null 检查

## 4. Implicit Span Conversions（隐式 Span 转换）

C# 14 为 `Span<T>` 和 `ReadOnlySpan<T>` 提供了一等公民支持。

```csharp
// 数组 → Span 隐式转换
int[] array = [1, 2, 3, 4, 5];
Span<int> span = array;                    // 隐式
ReadOnlySpan<int> roSpan = array;          // 隐式
ReadOnlySpan<int> fromSpan = span;         // Span → ReadOnlySpan 隐式

// 方法参数现在可以接受更灵活的类型
void ProcessData(ReadOnlySpan<byte> data) { /* ... */ }

byte[] bytes = [0x01, 0x02];
Span<byte> byteSpan = bytes;
ProcessData(bytes);      // 数组直接传入
ProcessData(byteSpan);   // Span 直接传入
```

### 最佳实践

- 公共 API 参数优先使用 `ReadOnlySpan<T>`，调用者可传入数组或 Span
- 高性能路径用 Span 避免堆分配
- 与泛型类型推导配合使用

## 5. Simple Lambda Parameters with Modifiers

Lambda 参数现在可以添加修饰符而无需指定类型。

```csharp
// ❌ 旧写法 — 必须同时指定类型
TryParse<int> parse = (string text, out int result)
    => int.TryParse(text, out result);

// ✅ C# 14 — 仅需修饰符
TryParse<int> parse = (text, out result)
    => int.TryParse(text, out result);

// scoped 修饰符也支持
ReadOnlySpan<int> Transform(ReadOnlySpan<int> input)
    => input;
Func<ReadOnlySpan<int>, ReadOnlySpan<int>> fn = (scoped input) => Transform(input);
```

## 6. More Partial Members（更多 partial 成员）

C# 14 扩展了 `partial` 关键字，现在支持**构造函数**和**事件**。

```csharp
/// <summary>源生成器生成的 partial 类</summary>
public partial class ViewModel
{
    // 定义声明（通常由源生成器生成）
    public partial ViewModel(string name);
    public partial event EventHandler? NameChanged;
}

/// <summary>开发者实现的 partial 类</summary>
public partial class ViewModel
{
    private string _name = string.Empty;

    // 实现声明
    public partial ViewModel(string name)
    {
        _name = name ?? throw new ArgumentNullException(nameof(name));
    }

    public partial event EventHandler? NameChanged
    {
        add => _nameChanged += value;
        remove => _nameChanged -= value;
    }
    private EventHandler? _nameChanged;
}
```

### 最佳实践

- 配合源生成器（Source Generator）使用
- 构造函数初始化器 `this()` / `base()` 仅写在实现声明中
- 事件的实现声明必须包含 `add` 和 `remove` 访问器

## 7. User-Defined Compound Assignment（自定义复合赋值）

```csharp
public readonly struct Vector2(float x, float y)
{
    public float X { get; } = x;
    public float Y { get; } = y;

    public static Vector2 operator +(Vector2 a, Vector2 b)
        => new(a.X + b.X, a.Y + b.Y);

    /// <summary>C# 14：自定义 += 运算符（可以有不同于 + 的优化实现）</summary>
    public static Vector2 operator +=(Vector2 a, Vector2 b)
        => new(a.X + b.X, a.Y + b.Y);
}
```

## 8. Unbound Generic Types in `nameof`

```csharp
// C# 14 — 无需指定类型参数
string name1 = nameof(List<>);         // "List"
string name2 = nameof(Dictionary<,>);  // "Dictionary"

// 适用于日志、诊断、元编程
Log.Information("处理类型: {Type}", nameof(IRepository<>));
```

## 代码风格速查

| 场景 | 推荐写法 | 避免写法 |
|------|---------|---------|
| 属性验证 | `field` 关键字 | 手动声明 `_backing` 字段 |
| 扩展功能 | `extension` 块 | 传统 `static` 扩展方法（仍可用） |
| Null 赋值 | `obj?.Prop = value` | `if (obj != null) obj.Prop = value` |
| 集合参数 | `ReadOnlySpan<T>` | `T[]` 或 `IEnumerable<T>`（性能敏感路径） |
| Lambda 修饰符 | `(out result)` | `(out int result)` |
| 泛型名称 | `nameof(List<>)` | `nameof(List<int>)` |
