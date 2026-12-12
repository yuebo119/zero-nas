---
inclusion: fileMatch
fileMatchPattern: "**/*DbContext*,**/*Repository*,**/*Migration*,**/database/**,**/*.sql"
---

# 数据库规范

## 数据库选型

- **主数据库**: SQLite 3
- **ORM**: PalORM 6.5（`PalORM.Core` + `PalORM.Sqlite`，实体映射由 `palorm.sourcegen` 生成）

> 本文件曾写「EF Core 10 + Dapper」，与实现不符（仓库中不存在这两者）。
> 数据访问一律走 `DataSessionPool<SqliteProvider>` + 实体 API 或参数化裸 SQL。

## 核心表结构

### Users 表

```sql
CREATE TABLE Users (
    Id TEXT PRIMARY KEY,
    Username TEXT NOT NULL UNIQUE,
    Email TEXT NOT NULL UNIQUE,
    PasswordHash TEXT NOT NULL,
    Avatar TEXT,
    Role INTEGER NOT NULL DEFAULT 1,  -- 0: Admin, 1: User
    StorageQuota BIGINT DEFAULT 10737418240,  -- 10GB
    StorageUsed BIGINT DEFAULT 0,
    IsActive BOOLEAN DEFAULT 1,
    CreatedAt DATETIME DEFAULT CURRENT_TIMESTAMP,
    UpdatedAt DATETIME DEFAULT CURRENT_TIMESTAMP
);
```

### FileItems 表

```sql
CREATE TABLE FileItems (
    Id TEXT PRIMARY KEY,
    Name TEXT NOT NULL,
    Path TEXT NOT NULL,           -- 虚拟路径
    PhysicalPath TEXT NOT NULL,   -- 物理路径
    Size BIGINT NOT NULL,
    MimeType TEXT,
    Extension TEXT,
    IsDirectory BOOLEAN DEFAULT 0,
    ParentId TEXT REFERENCES FileItems(Id),
    OwnerId TEXT NOT NULL REFERENCES Users(Id),
    ThumbnailPath TEXT,
    Metadata TEXT,                -- JSON
    IsDeleted BOOLEAN DEFAULT 0,
    DeletedAt DATETIME,
    CreatedAt DATETIME DEFAULT CURRENT_TIMESTAMP,
    UpdatedAt DATETIME DEFAULT CURRENT_TIMESTAMP
);
```

### MediaMetadata 表

```sql
CREATE TABLE MediaMetadata (
    Id TEXT PRIMARY KEY,
    FileId TEXT NOT NULL REFERENCES FileItems(Id),
    Type INTEGER NOT NULL,        -- 0: Photo, 1: Video, 2: Audio
    Width INTEGER,
    Height INTEGER,
    Duration INTEGER,             -- 秒
    TakenAt DATETIME,
    Location TEXT,
    Tags TEXT,                    -- JSON array
    Faces TEXT,                   -- JSON array (人脸嵌入向量)
    IsProcessed BOOLEAN DEFAULT 0,
    CreatedAt DATETIME DEFAULT CURRENT_TIMESTAMP
);
```

## 命名规范

| 类型 | 规范 | 示例 |
|------|------|------|
| 表名 | PascalCase 复数 | `Users`, `FileItems` |
| 字段名 | PascalCase | `UserName`, `CreatedAt` |
| 索引名 | IX_表名_列名 | `IX_Users_Email` |
| 外键名 | FK_子表_父表 | `FK_FileItems_Users` |

## 索引策略

```sql
-- 常用查询索引
CREATE INDEX IX_FileItems_OwnerId ON FileItems(OwnerId);
CREATE INDEX IX_FileItems_ParentId ON FileItems(ParentId);
CREATE INDEX IX_FileItems_Path ON FileItems(Path);
CREATE INDEX IX_FileItems_MimeType ON FileItems(MimeType);
CREATE INDEX IX_AuditLogs_CreatedAt ON AuditLogs(CreatedAt);

-- 全文搜索
CREATE VIRTUAL TABLE FileItems_FTS USING fts5(Name, Path, content=FileItems);
```

## PalORM 使用规范

```csharp
// ✅ 实体 API：条件用插值字符串（PalORM 参数化，不是字符串拼接）
await using var db = await _pool.RentAsync(ct);
var files = await db.From<FileItem>()
    .Where($"OwnerId = {userId} AND IsDeleted = {false}")
    .OrderByDescending(f => f.UpdatedAt)
    .Skip((page - 1) * pageSize)
    .Take(pageSize)
    .ToListAsync(ct);

// ✅ 裸 SQL：必须用 FormattableStringFactory.Create 包插值，
//    直接传 string 会编译不过（防止把用户输入拼进 SQL）
await db.ExecuteAsync(FormattableStringFactory.Create(
    "UPDATE UserQuotas SET StorageUsed = MAX(0, StorageUsed + {0}) WHERE UserId = {1}",
    deltaBytes, userId), ct);

// ✅ 多写操作包事务
await session.WithTransaction(async _ =>
{
    await Exec(session, "DELETE FROM ...", userId);
    await Exec(session, "DELETE FROM ...", userId);
}, null, ct);
```

**列清单**：裸 SQL 一律从 `SqlFragments` 取显式列名（按实体声明序）。
`SELECT *` 会按物理列序映射，存量库 ALTER 补列后必然错位（历史事故：FileItems 列序漂移）。

## 迁移与建表

schema 由 PalORM 在启动时创建，**没有独立迁移脚本目录**：

- `DbInitializerPalorm` 自动发现程序集中所有带 `[Table]` 的实体并建表
- 已存在的表不重建，只按 `PRAGMA table_info` 差集 `ALTER TABLE ADD COLUMN` 补缺列
- 复合主键表（如 `AlbumPhotos`）PalORM 不支持，用 `ExtraTablesDdl` 显式建

新增实体只需加 `[Table]` 特性，建表与补列自动生效。
