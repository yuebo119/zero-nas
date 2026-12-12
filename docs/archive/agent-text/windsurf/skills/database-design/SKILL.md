---
name: database-design
description: 数据库设计与 SqlSugarCore ORM 最佳实践。当用户需要设计数据库表、编写 SQL 查询、配置 ORM、处理数据迁移、优化查询性能时自动调用。覆盖 SQLite（开发）和 PostgreSQL（生产）双数据库策略。
---

# 数据库设计与 SqlSugarCore 最佳实践

> 技术栈：SQLite（开发）/ PostgreSQL（生产） + SqlSugarCore ORM
> 命名约定：数据库统一使用 `snake_case`，C# 实体使用 `PascalCase`

## 1. 实体设计规范

### 基础实体模板

```csharp
/// <summary>
/// 所有实体的基类，提供统一的主键和审计字段
/// </summary>
public abstract class BaseEntity
{
    /// <summary>主键，雪花 ID</summary>
    [SugarColumn(IsPrimaryKey = true)]
    public long Id { get; set; }

    /// <summary>创建时间（UTC）</summary>
    [SugarColumn(InsertServerTime = true)]
    public DateTime CreatedAt { get; set; }

    /// <summary>更新时间（UTC）</summary>
    [SugarColumn(UpdateServerTime = true)]
    public DateTime? UpdatedAt { get; set; }

    /// <summary>软删除标记</summary>
    [SugarColumn(ColumnDescription = "软删除")]
    public bool IsDeleted { get; set; }
}
```

### 命名规则

| 数据库对象 | 约定 | 示例 |
|-----------|------|------|
| 表名 | `snake_case` 复数 | `user_profiles` |
| 列名 | `snake_case` | `created_at` |
| 索引 | `ix_{表}_{列}` | `ix_orders_user_id` |
| 唯一约束 | `uq_{表}_{列}` | `uq_users_email` |
| 外键 | `fk_{从表}_{主表}` | `fk_orders_users` |

### SqlSugarCore 实体映射

```csharp
/// <summary>用户实体</summary>
[SugarTable("users", TableDescription = "用户表")]
public class User : BaseEntity
{
    /// <summary>用户名，唯一</summary>
    [SugarColumn(Length = 50, IsNullable = false, UniqueGroupNameList = new[] { "uq_users_username" })]
    public string Username { get; set; } = string.Empty;

    /// <summary>邮箱，唯一</summary>
    [SugarColumn(Length = 200, IsNullable = false, UniqueGroupNameList = new[] { "uq_users_email" })]
    public string Email { get; set; } = string.Empty;

    /// <summary>BCrypt 哈希密码</summary>
    [SugarColumn(Length = 200, IsNullable = false)]
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>导航属性 - 用户角色</summary>
    [Navigate(NavigateType.OneToMany, nameof(UserRole.UserId))]
    public List<UserRole>? UserRoles { get; set; }
}
```

## 2. SqlSugarCore 配置

### 服务注册（双数据库策略）

```csharp
/// <summary>注册 SqlSugarCore 服务</summary>
builder.Services.AddSingleton<ISqlSugarClient>(provider =>
{
    var config = new ConnectionConfig
    {
        // 开发用 SQLite，生产用 PostgreSQL
        DbType = builder.Environment.IsDevelopment()
            ? DbType.Sqlite
            : DbType.PostgreSql,
        ConnectionString = builder.Configuration.GetConnectionString("Default"),
        IsAutoCloseConnection = true,
        InitKeyType = InitKeyType.Attribute,
        ConfigureExternalServices = new ConfigureExternalServices
        {
            // snake_case 自动映射
            EntityService = (type, column) =>
            {
                column.DbColumnName = UtilMethods.ToUnderLine(column.DbColumnName);
            },
            EntityNameService = (type, entity) =>
            {
                entity.DbTableName = UtilMethods.ToUnderLine(entity.DbTableName);
            }
        }
    };

    var db = new SqlSugarScope(config, db =>
    {
        // 全局软删除过滤器 — 所有查询自动过滤 IsDeleted
        db.QueryFilter.AddTableFilter<BaseEntity>(x => !x.IsDeleted);

        // SQL 日志（仅开发环境）
        if (builder.Environment.IsDevelopment())
        {
            db.Aop.OnLogExecuting = (sql, pars) =>
            {
                Log.Debug("SQL: {Sql}", sql);
            };
        }

        // 慢查询预警（>1秒）
        db.Aop.OnLogExecuted = (sql, pars) =>
        {
            if (db.Ado.SqlExecutionTime.TotalSeconds > 1)
            {
                Log.Warning("慢查询 ({Time}ms): {Sql}",
                    db.Ado.SqlExecutionTime.TotalMilliseconds, sql);
            }
        };
    });

    return db;
});
```

### 自动迁移（CodeFirst）

```csharp
/// <summary>初始化数据库表结构</summary>
public static void InitDatabase(ISqlSugarClient db)
{
    // 自动建表/更新表结构（不删列）
    db.DbMaintenance.CreateDatabase();
    db.CodeFirst.SetStringDefaultLength(200)
                .BackupTable()
                .InitTables(typeof(BaseEntity).Assembly
                    .GetTypes()
                    .Where(t => t.IsSubclassOf(typeof(BaseEntity)) && !t.IsAbstract)
                    .ToArray());
}
```

## 3. 仓储模式

### 泛型仓储

```csharp
/// <summary>泛型仓储接口</summary>
public interface IRepository<T> where T : BaseEntity, new()
{
    Task<T?> GetByIdAsync(long id);
    Task<List<T>> GetListAsync(Expression<Func<T, bool>>? where = null);
    Task<(List<T> Items, int Total)> GetPageAsync(int page, int size,
        Expression<Func<T, bool>>? where = null,
        Expression<Func<T, object>>? orderBy = null,
        bool isAsc = false);
    Task<long> InsertAsync(T entity);
    Task<bool> UpdateAsync(T entity);
    Task<bool> SoftDeleteAsync(long id);
}

/// <summary>泛型仓储实现</summary>
public class Repository<T>(ISqlSugarClient db) : IRepository<T>
    where T : BaseEntity, new()
{
    private readonly ISqlSugarClient _db = db;

    public async Task<T?> GetByIdAsync(long id)
        => await _db.Queryable<T>()
            .InSingleAsync(id);  // 全局 QueryFilter 已自动过滤 IsDeleted

    public async Task<(List<T> Items, int Total)> GetPageAsync(
        int page, int size,
        Expression<Func<T, bool>>? where = null,
        Expression<Func<T, object>>? orderBy = null,
        bool isAsc = false)
    {
        RefAsync<int> total = 0;
        var query = _db.Queryable<T>();  // 全局 QueryFilter 已自动过滤 IsDeleted

        if (where is not null) query = query.Where(where);
        if (orderBy is not null)
            query = isAsc ? query.OrderBy(orderBy) : query.OrderBy(orderBy, OrderByType.Desc);

        var items = await query.ToPageListAsync(page, size, total);
        return (items, total);
    }

    public async Task<bool> SoftDeleteAsync(long id)
        => await _db.Updateable<T>()
            .SetColumns(x => x.IsDeleted == true)
            .Where(x => x.Id == id)
            .ExecuteCommandAsync() > 0;

    // ... 其他方法类似
}
```

## 4. 查询优化

### 索引策略

```csharp
/// <summary>高频查询字段必须加索引</summary>
[SugarIndex("ix_orders_user_id", nameof(UserId), OrderByType.Asc)]
[SugarIndex("ix_orders_status_created", nameof(Status), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
[SugarTable("orders")]
public class Order : BaseEntity
{
    [SugarColumn(IsNullable = false)]
    public long UserId { get; set; }

    [SugarColumn(Length = 20, IsNullable = false)]
    public string Status { get; set; } = "pending";
}
```

### 性能要点

- **禁止** `SELECT *`，用 `.Select()` 指定需要的列
- **分页必须** 加 `ORDER BY`，避免结果集漂移
- **批量操作** 用 `BulkCopy` 或 `InsertRange`，禁止循环逐条插入
- **导航查询** 用 `.Includes()` 预加载，避免 N+1 问题
- **事务** 单库用 `db.UseTran(async () => { ... })`，多租户用 `db.AsTenant().BeginTran()`，异常自动回滚
- **SQLite 开发限制** — 不支持 `ALTER COLUMN`，迁移时注意
- **PostgreSQL 生产** — 善用 `JSONB` 列存储半结构化数据，配合 GIN 索引

### 批量操作示例

```csharp
/// <summary>批量插入，自动分批（每批 1000 条）</summary>
await db.Fastest<Order>().BulkCopyAsync(orders);

/// <summary>批量更新，仅更新指定列</summary>
await db.Updateable(orders)
    .UpdateColumns(x => new { x.Status, x.UpdatedAt })
    .ExecuteCommandAsync();
```

## 5. 安全规范

- **SQL 注入防护** — 永远使用参数化查询，禁止字符串拼接 SQL
- **敏感数据** — 密码用 BCrypt 哈希存储，个人信息加密，禁止明文日志
- **连接字符串** — 通过 `IConfiguration` 获取，禁止硬编码
- **权限隔离** — 数据库账户按最小权限原则配置，应用账户禁止 `DROP/CREATE` 权限

## 6. SQLite ↔ PostgreSQL 兼容性

| 特性 | SQLite | PostgreSQL | 兼容策略 |
|------|--------|------------|----------|
| 自增主键 | `AUTOINCREMENT` | `BIGSERIAL` | 统一用雪花 ID |
| JSON 存储 | TEXT | `JSONB` | SqlSugar `IsJson = true` |
| 日期类型 | TEXT | `TIMESTAMP` | 统一 `DateTime`，UTC 存储 |
| 全文搜索 | FTS5 | `tsvector` | 按环境切换实现 |
| 并发写入 | WAL 模式 | MVCC | SQLite 配置 `journal_mode=WAL` |
