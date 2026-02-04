-- 执行日志表
-- 用于记录备份/恢复操作的详细步骤和事件
-- 需求: 4.1, 4.2

CREATE TABLE IF NOT EXISTS ExecutionLogs (
    Id TEXT PRIMARY KEY,
    TaskId TEXT NOT NULL,
    TaskType TEXT NOT NULL CHECK (TaskType IN ('backup', 'restore')),
    Timestamp TEXT NOT NULL,
    Level TEXT NOT NULL CHECK (Level IN ('info', 'warning', 'error')),
    Message TEXT NOT NULL,
    Details TEXT,
    CreatedAt TEXT NOT NULL DEFAULT (datetime('now'))
);

-- 创建索引以优化查询性能
CREATE INDEX IF NOT EXISTS IX_ExecutionLogs_TaskId ON ExecutionLogs(TaskId);
CREATE INDEX IF NOT EXISTS IX_ExecutionLogs_TaskId_Level ON ExecutionLogs(TaskId, Level);
CREATE INDEX IF NOT EXISTS IX_ExecutionLogs_Timestamp ON ExecutionLogs(Timestamp DESC);

-- 添加外键约束（SQLite 需要启用外键支持）
-- PRAGMA foreign_keys = ON;
-- 注意：由于 TaskId 可能关联到 BackupHistory 或 RestoreHistory，
-- 这里不添加外键约束，而是在应用层进行验证
