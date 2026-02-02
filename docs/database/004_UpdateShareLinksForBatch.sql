-- Nexus NAS 数据库迁移脚本
-- 版本: 004
-- 日期: 2026-02-01
-- 描述: 更新 ShareLinks 表以支持批量分享

-- 1. 添加 IsBatch 列（如果不存在）
-- SQLite 不支持 IF NOT EXISTS 语法，需要先检查
-- 如果列已存在，此语句会失败，可以忽略错误
ALTER TABLE ShareLinks ADD COLUMN IsBatch INTEGER NOT NULL DEFAULT 0;

-- 2. 更新 FileId 列长度（SQLite 不需要，TEXT 类型没有长度限制）

-- 3. 移除外键约束（SQLite 不支持直接删除外键，需要重建表）
-- 由于 SQLite 的限制，建议删除数据库重新创建
-- 或者使用以下步骤重建表：

-- 步骤 1: 创建新表（无外键约束）
CREATE TABLE IF NOT EXISTS ShareLinks_New (
    Id TEXT PRIMARY KEY NOT NULL,
    FileId TEXT NOT NULL,
    Token TEXT NOT NULL UNIQUE,
    Password TEXT,
    ExpiresAt DATETIME,
    MaxDownloads INTEGER,
    AccessCount INTEGER NOT NULL DEFAULT 0,
    IsBatch INTEGER NOT NULL DEFAULT 0,
    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- 步骤 2: 复制数据
INSERT INTO ShareLinks_New (Id, FileId, Token, Password, ExpiresAt, MaxDownloads, AccessCount, IsBatch, CreatedAt)
SELECT Id, FileId, Token, PasswordHash, ExpiresAt, MaxDownloads, DownloadCount, 0, CreatedAt
FROM ShareLinks;

-- 步骤 3: 删除旧表
DROP TABLE ShareLinks;

-- 步骤 4: 重命名新表
ALTER TABLE ShareLinks_New RENAME TO ShareLinks;

-- 步骤 5: 重建索引
CREATE INDEX IF NOT EXISTS IX_ShareLinks_Token ON ShareLinks(Token);
CREATE INDEX IF NOT EXISTS IX_ShareLinks_ExpiresAt ON ShareLinks(ExpiresAt);

-- 注意：如果上述步骤失败，建议删除 nexus_dev.db 文件，让应用程序重新创建数据库
