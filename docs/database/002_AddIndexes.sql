-- Nexus NAS 数据库性能优化索引
-- 版本: 002
-- 日期: 2025-01-29
-- 说明: 添加性能优化索引和全文搜索支持

-- =============================================
-- 全文搜索虚拟表
-- =============================================
-- SQLite FTS5 扩展用于全文搜索
CREATE VIRTUAL TABLE IF NOT EXISTS FileItems_FTS USING fts5(
    Name,
    content='FileItems',
    content_rowid='rowid'
);

-- 触发器: 自动同步全文搜索索引
CREATE TRIGGER IF NOT EXISTS TR_FileItems_FTS_Insert
AFTER INSERT ON FileItems
BEGIN
    INSERT INTO FileItems_FTS(rowid, Name)
    VALUES (NEW.rowid, NEW.Name);
END;

CREATE TRIGGER IF NOT EXISTS TR_FileItems_FTS_Update
AFTER UPDATE ON FileItems
BEGIN
    UPDATE FileItems_FTS 
    SET Name = NEW.Name 
    WHERE rowid = NEW.rowid;
END;

CREATE TRIGGER IF NOT EXISTS TR_FileItems_FTS_Delete
AFTER DELETE ON FileItems
BEGIN
    DELETE FROM FileItems_FTS WHERE rowid = OLD.rowid;
END;

-- =============================================
-- 复合索引 - 文件列表查询优化
-- =============================================
-- 用户文件列表查询
CREATE INDEX IF NOT EXISTS IX_FileItems_Owner_Parent_NotDeleted 
ON FileItems(OwnerId, ParentId, IsDeleted) 
WHERE IsDeleted = 0;

-- 按类型筛选文件
CREATE INDEX IF NOT EXISTS IX_FileItems_Owner_MimeType 
ON FileItems(OwnerId, MimeType) 
WHERE IsDeleted = 0 AND IsDirectory = 0;

-- 最近文件查询
CREATE INDEX IF NOT EXISTS IX_FileItems_Owner_UpdatedAt 
ON FileItems(OwnerId, UpdatedAt DESC) 
WHERE IsDeleted = 0;

-- 大文件查询
CREATE INDEX IF NOT EXISTS IX_FileItems_Owner_Size 
ON FileItems(OwnerId, Size DESC) 
WHERE IsDeleted = 0 AND IsDirectory = 0;

-- =============================================
-- 媒体相关索引
-- =============================================
-- 按拍摄时间查询照片
CREATE INDEX IF NOT EXISTS IX_MediaMetadata_TakenAt_Desc 
ON MediaMetadata(TakenAt DESC);

-- 地理位置查询
CREATE INDEX IF NOT EXISTS IX_MediaMetadata_Location 
ON MediaMetadata(LocationLat, LocationLng) 
WHERE LocationLat IS NOT NULL;

-- 未处理的媒体文件
CREATE INDEX IF NOT EXISTS IX_MediaMetadata_NotProcessed 
ON MediaMetadata(FileId) 
WHERE IsProcessed = 0;

-- =============================================
-- 相册相关索引
-- =============================================
-- 用户的相册列表
CREATE INDEX IF NOT EXISTS IX_Albums_Owner_Type 
ON Albums(OwnerId, Type, CreatedAt DESC);

-- 相册照片查询
CREATE INDEX IF NOT EXISTS IX_AlbumPhotos_Album_AddedAt 
ON AlbumPhotos(AlbumId, AddedAt DESC);

-- =============================================
-- 分享链接索引
-- =============================================
-- 有效的分享链接查询
CREATE INDEX IF NOT EXISTS IX_ShareLinks_Valid 
ON ShareLinks(Token, ExpiresAt) 
WHERE ExpiresAt > datetime('now') OR ExpiresAt IS NULL;

-- 用户的分享链接
CREATE INDEX IF NOT EXISTS IX_ShareLinks_Creator 
ON ShareLinks(CreatedBy, CreatedAt DESC);

-- =============================================
-- 回收站索引
-- =============================================
-- 待清理的回收站项目
CREATE INDEX IF NOT EXISTS IX_RecycledItems_ToClean 
ON RecycledItems(ExpiresAt) 
WHERE IsRestored = 0 AND ExpiresAt < datetime('now');

-- 用户的回收站项目
CREATE INDEX IF NOT EXISTS IX_RecycledItems_User_DeletedAt 
ON RecycledItems(DeletedBy, DeletedAt DESC);

-- =============================================
-- 审计日志索引
-- =============================================
-- 按时间范围查询
CREATE INDEX IF NOT EXISTS IX_AuditLogs_Timestamp_Desc 
ON AuditLogs(Timestamp DESC);

-- 用户操作历史
CREATE INDEX IF NOT EXISTS IX_AuditLogs_User_Timestamp 
ON AuditLogs(UserId, Timestamp DESC);

-- 特定实体的操作历史
CREATE INDEX IF NOT EXISTS IX_AuditLogs_Entity 
ON AuditLogs(EntityType, EntityId, Timestamp DESC);

-- =============================================
-- 标签相关索引
-- =============================================
-- 热门标签
CREATE INDEX IF NOT EXISTS IX_Tags_UsageCount 
ON Tags(UsageCount DESC);

-- 文件的标签查询
CREATE INDEX IF NOT EXISTS IX_FileTags_File_Tag 
ON FileTags(FileId, TagId);

-- 标签的文件列表
CREATE INDEX IF NOT EXISTS IX_FileTags_Tag_File 
ON FileTags(TagId, FileId);

-- =============================================
-- 后台任务索引
-- =============================================
-- 待执行的任务
CREATE INDEX IF NOT EXISTS IX_BackgroundJobs_Pending 
ON BackgroundJobs(ScheduledAt) 
WHERE Status = 0 AND ScheduledAt <= datetime('now');

-- 失败需要重试的任务
CREATE INDEX IF NOT EXISTS IX_BackgroundJobs_Failed_Retry 
ON BackgroundJobs(RetryCount) 
WHERE Status = 3 AND RetryCount < 3;

-- =============================================
-- 统计分析索引
-- =============================================
-- 用户每日存储使用统计表
CREATE TABLE IF NOT EXISTS UserStorageDailyStats (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    UserId TEXT NOT NULL,
    Date DATE NOT NULL,
    StorageUsed BIGINT NOT NULL,
    FileCount INTEGER NOT NULL,
    UploadCount INTEGER DEFAULT 0,
    UploadSize BIGINT DEFAULT 0,
    CreatedAt DATETIME DEFAULT CURRENT_TIMESTAMP,
    
    UNIQUE(UserId, Date),
    FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS IX_UserStorageDailyStats_User_Date 
ON UserStorageDailyStats(UserId, Date DESC);

-- 系统每日统计表
CREATE TABLE IF NOT EXISTS SystemDailyStats (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Date DATE NOT NULL UNIQUE,
    TotalUsers INTEGER DEFAULT 0,
    ActiveUsers INTEGER DEFAULT 0,
    NewUsers INTEGER DEFAULT 0,
    TotalFiles INTEGER DEFAULT 0,
    TotalStorage BIGINT DEFAULT 0,
    UploadCount INTEGER DEFAULT 0,
    DownloadCount INTEGER DEFAULT 0,
    ShareCount INTEGER DEFAULT 0,
    CreatedAt DATETIME DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS IX_SystemDailyStats_Date 
ON SystemDailyStats(Date DESC);

-- =============================================
-- 缓存表
-- =============================================
-- 文件缩略图缓存
CREATE TABLE IF NOT EXISTS ThumbnailCache (
    Id TEXT PRIMARY KEY NOT NULL,
    FileId TEXT NOT NULL UNIQUE,
    Size INTEGER NOT NULL,                        -- 缩略图尺寸: 64/128/256/512
    CachePath TEXT NOT NULL,
    FileHash TEXT NOT NULL,                       -- 源文件哈希，用于失效检测
    CreatedAt DATETIME DEFAULT CURRENT_TIMESTAMP,
    AccessedAt DATETIME DEFAULT CURRENT_TIMESTAMP,
    AccessCount INTEGER DEFAULT 1,
    
    FOREIGN KEY (FileId) REFERENCES FileItems(Id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS IX_ThumbnailCache_File_Size 
ON ThumbnailCache(FileId, Size);

CREATE INDEX IF NOT EXISTS IX_ThumbnailCache_AccessedAt 
ON ThumbnailCache(AccessedAt);

-- =============================================
-- 性能监控表
-- =============================================
CREATE TABLE IF NOT EXISTS PerformanceLogs (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Endpoint TEXT NOT NULL,
    Method TEXT NOT NULL,
    DurationMs INTEGER NOT NULL,
    StatusCode INTEGER,
    UserId TEXT,
    IpAddress TEXT,
    Timestamp DATETIME DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS IX_PerformanceLogs_Endpoint_Timestamp 
ON PerformanceLogs(Endpoint, Timestamp DESC);

CREATE INDEX IF NOT EXISTS IX_PerformanceLogs_Timestamp 
ON PerformanceLogs(Timestamp DESC);

-- 迁移记录
INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion)
VALUES ('20250129000002_AddIndexes', '10.0.0');

-- =============================================
-- 统计信息更新
-- =============================================
ANALYZE;
