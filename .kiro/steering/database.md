---
inclusion: fileMatch
fileMatchPattern: "**/*DbContext*,**/*Repository*,**/*Migration*,**/database/**,**/*.sql"
---

# 数据库规范

## 数据库选型

- **主数据库**: SQLite 3
- **ORM**: EF Core 10（CRUD）+ Dapper（高性能查询）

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

## EF Core 使用规范

```csharp
// ✅ 使用 AsNoTracking 进行只读查询
var files = await _context.FileItems
    .AsNoTracking()
    .Where(f => f.OwnerId == userId)
    .ToListAsync();

// ✅ 使用投影减少数据传输
var fileDtos = await _context.FileItems
    .Where(f => f.OwnerId == userId)
    .Select(f => new FileDto { Id = f.Id, Name = f.Name })
    .ToListAsync();

// ✅ 复杂查询使用 Dapper
var files = await _connection.QueryAsync<FileDto>(
    "SELECT * FROM FileItems WHERE OwnerId = @UserId AND Size > @MinSize",
    new { UserId = userId, MinSize = 1024 * 1024 });
```

## 迁移脚本

迁移脚本位于 `docs/database/` 目录：

| 脚本 | 说明 |
|------|------|
| `001_InitialSchema.sql` | 初始表结构、索引、触发器 |
| `002_AddIndexes.sql` | 性能优化索引、全文搜索 |
| `003_SeedData.sql` | 系统设置、管理员账号、默认数据 |
