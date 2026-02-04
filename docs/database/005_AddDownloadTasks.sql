-- 005_AddDownloadTasks.sql
-- 添加下载任务表，支持下载记录持久化

-- 创建下载任务表
CREATE TABLE IF NOT EXISTS DownloadTasks (
    Id TEXT PRIMARY KEY NOT NULL,
    Name TEXT NOT NULL,
    Url TEXT NOT NULL,
    Type INTEGER NOT NULL DEFAULT 0,
    Status INTEGER NOT NULL DEFAULT 0,
    TotalSize INTEGER NOT NULL DEFAULT 0,
    DownloadedSize INTEGER NOT NULL DEFAULT 0,
    SavePath TEXT NOT NULL,
    ErrorMessage TEXT,
    Seeds INTEGER,
    Peers INTEGER,
    Ratio REAL,
    OwnerId TEXT NOT NULL,
    CreatedAt TEXT NOT NULL,
    CompletedAt TEXT,
    UpdatedAt TEXT NOT NULL,
    FOREIGN KEY (OwnerId) REFERENCES Users(Id) ON DELETE CASCADE
);

-- 创建索引
CREATE INDEX IF NOT EXISTS IX_DownloadTasks_OwnerId ON DownloadTasks(OwnerId);
CREATE INDEX IF NOT EXISTS IX_DownloadTasks_Status ON DownloadTasks(Status);
CREATE INDEX IF NOT EXISTS IX_DownloadTasks_CreatedAt ON DownloadTasks(CreatedAt);
