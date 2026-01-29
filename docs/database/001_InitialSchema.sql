-- Nexus NAS 数据库初始迁移脚本
-- 版本: 001
-- 日期: 2025-01-29
-- 数据库: SQLite 3

-- 启用外键约束
PRAGMA foreign_keys = ON;

-- =============================================
-- 用户表 (Users)
-- =============================================
CREATE TABLE IF NOT EXISTS Users (
    Id TEXT PRIMARY KEY NOT NULL,
    Username TEXT NOT NULL UNIQUE,
    Email TEXT NOT NULL UNIQUE,
    PasswordHash TEXT NOT NULL,
    Avatar TEXT,
    Role INTEGER NOT NULL DEFAULT 1,              -- 0: Admin, 1: User, 2: Guest
    StorageQuota BIGINT NOT NULL DEFAULT 10737418240,  -- 默认 10GB
    StorageUsed BIGINT NOT NULL DEFAULT 0,
    IsActive BOOLEAN NOT NULL DEFAULT 1,
    LastLoginAt DATETIME,
    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UpdatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- 用户表注释
COMMENT ON TABLE Users IS '系统用户表';
COMMENT ON COLUMN Users.Role IS '用户角色: 0=管理员, 1=普通用户, 2=访客';
COMMENT ON COLUMN Users.StorageQuota IS '存储配额(字节)';
COMMENT ON COLUMN Users.StorageUsed IS '已使用存储(字节)';

-- =============================================
-- 文件项表 (FileItems)
-- =============================================
CREATE TABLE IF NOT EXISTS FileItems (
    Id TEXT PRIMARY KEY NOT NULL,
    Name TEXT NOT NULL,
    Path TEXT NOT NULL,                           -- 虚拟路径
    PhysicalPath TEXT NOT NULL,                   -- 物理存储路径
    Size BIGINT NOT NULL DEFAULT 0,
    MimeType TEXT,
    Extension TEXT,
    IsDirectory BOOLEAN NOT NULL DEFAULT 0,
    ParentId TEXT,
    OwnerId TEXT NOT NULL,
    ThumbnailPath TEXT,
    Metadata TEXT,                                -- JSON 格式存储额外元数据
    IsDeleted BOOLEAN NOT NULL DEFAULT 0,
    DeletedAt DATETIME,
    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UpdatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    
    -- 外键约束
    FOREIGN KEY (ParentId) REFERENCES FileItems(Id) ON DELETE CASCADE,
    FOREIGN KEY (OwnerId) REFERENCES Users(Id) ON DELETE CASCADE
);

-- 文件项表索引
CREATE INDEX IF NOT EXISTS IX_FileItems_ParentId ON FileItems(ParentId);
CREATE INDEX IF NOT EXISTS IX_FileItems_OwnerId ON FileItems(OwnerId);
CREATE INDEX IF NOT EXISTS IX_FileItems_IsDeleted ON FileItems(IsDeleted);
CREATE INDEX IF NOT EXISTS IX_FileItems_Path ON FileItems(Path);
CREATE INDEX IF NOT EXISTS IX_FileItems_MimeType ON FileItems(MimeType);
CREATE INDEX IF NOT EXISTS IX_FileItems_CreatedAt ON FileItems(CreatedAt);

-- =============================================
-- 媒体元数据表 (MediaMetadata)
-- =============================================
CREATE TABLE IF NOT EXISTS MediaMetadata (
    Id TEXT PRIMARY KEY NOT NULL,
    FileId TEXT NOT NULL UNIQUE,
    Type INTEGER NOT NULL,                        -- 0: Photo, 1: Video, 2: Audio
    Width INTEGER,
    Height INTEGER,
    Duration INTEGER,                             -- 视频/音频时长(秒)
    TakenAt DATETIME,                             -- 拍摄时间
    LocationLat REAL,                             -- 拍摄地点纬度
    LocationLng REAL,                             -- 拍摄地点经度
    LocationName TEXT,
    CameraMaker TEXT,
    CameraModel TEXT,
    Tags TEXT,                                    -- JSON 数组
    Faces TEXT,                                   -- JSON 数组，人脸信息
    Colors TEXT,                                  -- JSON 数组，主色调
    IsProcessed BOOLEAN NOT NULL DEFAULT 0,       -- AI处理状态
    ProcessedAt DATETIME,
    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    
    FOREIGN KEY (FileId) REFERENCES FileItems(Id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS IX_MediaMetadata_FileId ON MediaMetadata(FileId);
CREATE INDEX IF NOT EXISTS IX_MediaMetadata_Type ON MediaMetadata(Type);
CREATE INDEX IF NOT EXISTS IX_MediaMetadata_TakenAt ON MediaMetadata(TakenAt);
CREATE INDEX IF NOT EXISTS IX_MediaMetadata_IsProcessed ON MediaMetadata(IsProcessed);

-- =============================================
-- 人物表 (Persons) - AI人脸识别
-- =============================================
CREATE TABLE IF NOT EXISTS Persons (
    Id TEXT PRIMARY KEY NOT NULL,
    Name TEXT NOT NULL,
    AvatarFileId TEXT,
    FaceEmbedding TEXT,                           -- 人脸特征向量(JSON)
    PhotoCount INTEGER NOT NULL DEFAULT 0,
    IsConfirmed BOOLEAN NOT NULL DEFAULT 0,       -- 是否已确认身份
    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UpdatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    
    FOREIGN KEY (AvatarFileId) REFERENCES FileItems(Id) ON DELETE SET NULL
);

CREATE INDEX IF NOT EXISTS IX_Persons_Name ON Persons(Name);

-- =============================================
-- 照片人物关联表 (PhotoPersons)
-- =============================================
CREATE TABLE IF NOT EXISTS PhotoPersons (
    Id TEXT PRIMARY KEY NOT NULL,
    FileId TEXT NOT NULL,
    PersonId TEXT NOT NULL,
    BoundingBox TEXT,                             -- 人脸位置JSON: {x, y, width, height}
    Confidence REAL,                              -- 识别置信度
    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    
    FOREIGN KEY (FileId) REFERENCES FileItems(Id) ON DELETE CASCADE,
    FOREIGN KEY (PersonId) REFERENCES Persons(Id) ON DELETE CASCADE,
    UNIQUE(FileId, PersonId)
);

CREATE INDEX IF NOT EXISTS IX_PhotoPersons_FileId ON PhotoPersons(FileId);
CREATE INDEX IF NOT EXISTS IX_PhotoPersons_PersonId ON PhotoPersons(PersonId);

-- =============================================
-- 相册表 (Albums)
-- =============================================
CREATE TABLE IF NOT EXISTS Albums (
    Id TEXT PRIMARY KEY NOT NULL,
    Name TEXT NOT NULL,
    Description TEXT,
    CoverFileId TEXT,
    OwnerId TEXT NOT NULL,
    Type INTEGER NOT NULL DEFAULT 0,              -- 0: 手动相册, 1: 智能相册
    Conditions TEXT,                              -- 智能相册条件(JSON)
    IsShared BOOLEAN NOT NULL DEFAULT 0,
    PhotoCount INTEGER NOT NULL DEFAULT 0,
    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UpdatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    
    FOREIGN KEY (CoverFileId) REFERENCES FileItems(Id) ON DELETE SET NULL,
    FOREIGN KEY (OwnerId) REFERENCES Users(Id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS IX_Albums_OwnerId ON Albums(OwnerId);
CREATE INDEX IF NOT EXISTS IX_Albums_Type ON Albums(Type);

-- =============================================
-- 相册照片关联表 (AlbumPhotos)
-- =============================================
CREATE TABLE IF NOT EXISTS AlbumPhotos (
    Id TEXT PRIMARY KEY NOT NULL,
    AlbumId TEXT NOT NULL,
    FileId TEXT NOT NULL,
    AddedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    
    FOREIGN KEY (AlbumId) REFERENCES Albums(Id) ON DELETE CASCADE,
    FOREIGN KEY (FileId) REFERENCES FileItems(Id) ON DELETE CASCADE,
    UNIQUE(AlbumId, FileId)
);

CREATE INDEX IF NOT EXISTS IX_AlbumPhotos_AlbumId ON AlbumPhotos(AlbumId);
CREATE INDEX IF NOT EXISTS IX_AlbumPhotos_FileId ON AlbumPhotos(FileId);

-- =============================================
-- 分享链接表 (ShareLinks)
-- =============================================
CREATE TABLE IF NOT EXISTS ShareLinks (
    Id TEXT PRIMARY KEY NOT NULL,
    FileId TEXT NOT NULL,
    Token TEXT NOT NULL UNIQUE,
    PasswordHash TEXT,                            -- 访问密码哈希
    Permissions TEXT NOT NULL DEFAULT 'read',     -- read/download
    ExpiresAt DATETIME,
    MaxDownloads INTEGER,
    DownloadCount INTEGER NOT NULL DEFAULT 0,
    LastDownloadedAt DATETIME,
    CreatedBy TEXT NOT NULL,
    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    
    FOREIGN KEY (FileId) REFERENCES FileItems(Id) ON DELETE CASCADE,
    FOREIGN KEY (CreatedBy) REFERENCES Users(Id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS IX_ShareLinks_Token ON ShareLinks(Token);
CREATE INDEX IF NOT EXISTS IX_ShareLinks_FileId ON ShareLinks(FileId);
CREATE INDEX IF NOT EXISTS IX_ShareLinks_ExpiresAt ON ShareLinks(ExpiresAt);

-- =============================================
-- 回收站表 (RecycledItems)
-- =============================================
CREATE TABLE IF NOT EXISTS RecycledItems (
    Id TEXT PRIMARY KEY NOT NULL,
    FileId TEXT NOT NULL,
    OriginalPath TEXT NOT NULL,
    PhysicalPath TEXT NOT NULL,
    FileName TEXT NOT NULL,
    Size BIGINT NOT NULL,
    DeletedBy TEXT NOT NULL,
    DeletedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ExpiresAt DATETIME NOT NULL,                  -- 自动清理时间
    IsRestored BOOLEAN NOT NULL DEFAULT 0,
    RestoredAt DATETIME,
    
    FOREIGN KEY (FileId) REFERENCES FileItems(Id) ON DELETE CASCADE,
    FOREIGN KEY (DeletedBy) REFERENCES Users(Id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS IX_RecycledItems_FileId ON RecycledItems(FileId);
CREATE INDEX IF NOT EXISTS IX_RecycledItems_DeletedBy ON RecycledItems(DeletedBy);
CREATE INDEX IF NOT EXISTS IX_RecycledItems_ExpiresAt ON RecycledItems(ExpiresAt);

-- =============================================
-- 审计日志表 (AuditLogs)
-- =============================================
CREATE TABLE IF NOT EXISTS AuditLogs (
    Id TEXT PRIMARY KEY NOT NULL,
    UserId TEXT,
    Action TEXT NOT NULL,                         -- 操作类型
    EntityType TEXT NOT NULL,                     -- 操作对象类型
    EntityId TEXT,                                -- 操作对象ID
    Details TEXT,                                 -- 详细信息(JSON)
    IpAddress TEXT,
    UserAgent TEXT,
    Timestamp DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    
    FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE SET NULL
);

CREATE INDEX IF NOT EXISTS IX_AuditLogs_UserId ON AuditLogs(UserId);
CREATE INDEX IF NOT EXISTS IX_AuditLogs_Action ON AuditLogs(Action);
CREATE INDEX IF NOT EXISTS IX_AuditLogs_EntityType ON AuditLogs(EntityType);
CREATE INDEX IF NOT EXISTS IX_AuditLogs_Timestamp ON AuditLogs(Timestamp);

-- =============================================
-- 系统设置表 (Settings)
-- =============================================
CREATE TABLE IF NOT EXISTS Settings (
    Id TEXT PRIMARY KEY NOT NULL,
    Key TEXT NOT NULL UNIQUE,
    Value TEXT NOT NULL,
    Description TEXT,
    UpdatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UpdatedBy TEXT,
    
    FOREIGN KEY (UpdatedBy) REFERENCES Users(Id) ON DELETE SET NULL
);

CREATE INDEX IF NOT EXISTS IX_Settings_Key ON Settings(Key);

-- =============================================
-- 后台任务表 (BackgroundJobs) - Hangfire
-- =============================================
CREATE TABLE IF NOT EXISTS BackgroundJobs (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    JobType TEXT NOT NULL,
    JobData TEXT NOT NULL,                        -- JSON
    Status INTEGER NOT NULL DEFAULT 0,            -- 0: Pending, 1: Running, 2: Completed, 3: Failed
    Progress INTEGER DEFAULT 0,                   -- 0-100
    Result TEXT,
    ErrorMessage TEXT,
    RetryCount INTEGER DEFAULT 0,
    ScheduledAt DATETIME NOT NULL,
    StartedAt DATETIME,
    CompletedAt DATETIME,
    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS IX_BackgroundJobs_Status ON BackgroundJobs(Status);
CREATE INDEX IF NOT EXISTS IX_BackgroundJobs_ScheduledAt ON BackgroundJobs(ScheduledAt);

-- =============================================
-- 标签表 (Tags)
-- =============================================
CREATE TABLE IF NOT EXISTS Tags (
    Id TEXT PRIMARY KEY NOT NULL,
    Name TEXT NOT NULL UNIQUE,
    Color TEXT,                                   -- 标签颜色
    Type INTEGER DEFAULT 0,                       -- 0: 系统标签, 1: 用户标签
    UsageCount INTEGER DEFAULT 0,
    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS IX_Tags_Name ON Tags(Name);

-- =============================================
-- 文件标签关联表 (FileTags)
-- =============================================
CREATE TABLE IF NOT EXISTS FileTags (
    Id TEXT PRIMARY KEY NOT NULL,
    FileId TEXT NOT NULL,
    TagId TEXT NOT NULL,
    Confidence REAL,                              -- AI标签置信度
    CreatedBy TEXT,
    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    
    FOREIGN KEY (FileId) REFERENCES FileItems(Id) ON DELETE CASCADE,
    FOREIGN KEY (TagId) REFERENCES Tags(Id) ON DELETE CASCADE,
    FOREIGN KEY (CreatedBy) REFERENCES Users(Id) ON DELETE SET NULL,
    UNIQUE(FileId, TagId)
);

CREATE INDEX IF NOT EXISTS IX_FileTags_FileId ON FileTags(FileId);
CREATE INDEX IF NOT EXISTS IX_FileTags_TagId ON FileTags(TagId);

-- =============================================
-- 刷新令牌表 (RefreshTokens)
-- =============================================
CREATE TABLE IF NOT EXISTS RefreshTokens (
    Id TEXT PRIMARY KEY NOT NULL,
    Token TEXT NOT NULL UNIQUE,
    UserId TEXT NOT NULL,
    ExpiresAt DATETIME NOT NULL,
    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    RevokedAt DATETIME,
    ReplacedByToken TEXT,
    
    FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS IX_RefreshTokens_Token ON RefreshTokens(Token);
CREATE INDEX IF NOT EXISTS IX_RefreshTokens_UserId ON RefreshTokens(UserId);
CREATE INDEX IF NOT EXISTS IX_RefreshTokens_ExpiresAt ON RefreshTokens(ExpiresAt);

-- =============================================
-- 触发器: 自动更新 UpdatedAt
-- =============================================
CREATE TRIGGER IF NOT EXISTS TR_Users_UpdatedAt
AFTER UPDATE ON Users
BEGIN
    UPDATE Users SET UpdatedAt = CURRENT_TIMESTAMP WHERE Id = NEW.Id;
END;

CREATE TRIGGER IF NOT EXISTS TR_FileItems_UpdatedAt
AFTER UPDATE ON FileItems
BEGIN
    UPDATE FileItems SET UpdatedAt = CURRENT_TIMESTAMP WHERE Id = NEW.Id;
END;

CREATE TRIGGER IF NOT EXISTS TR_Albums_UpdatedAt
AFTER UPDATE ON Albums
BEGIN
    UPDATE Albums SET UpdatedAt = CURRENT_TIMESTAMP WHERE Id = NEW.Id;
END;

-- =============================================
-- 视图: 用户存储使用情况
-- =============================================
CREATE VIEW IF NOT EXISTS UserStorageStats AS
SELECT 
    u.Id AS UserId,
    u.Username,
    u.StorageQuota,
    u.StorageUsed,
    ROUND((u.StorageUsed * 100.0) / u.StorageQuota, 2) AS UsagePercent,
    COUNT(DISTINCT f.Id) AS FileCount,
    SUM(CASE WHEN f.IsDirectory = 0 THEN 1 ELSE 0 END) AS TotalFiles,
    SUM(CASE WHEN f.IsDirectory = 1 THEN 1 ELSE 0 END) AS TotalFolders
FROM Users u
LEFT JOIN FileItems f ON u.Id = f.OwnerId AND f.IsDeleted = 0
GROUP BY u.Id;

-- =============================================
-- 视图: 文件类型统计
-- =============================================
CREATE VIEW IF NOT EXISTS FileTypeStats AS
SELECT 
    MimeType,
    Extension,
    COUNT(*) AS Count,
    SUM(Size) AS TotalSize
FROM FileItems
WHERE IsDeleted = 0 AND IsDirectory = 0
GROUP BY MimeType, Extension;

-- 迁移记录
INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion)
VALUES ('20250129000001_InitialSchema', '10.0.0');
