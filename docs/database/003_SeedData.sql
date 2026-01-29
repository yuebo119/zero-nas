-- Nexus NAS 数据库种子数据
-- 版本: 003
-- 日期: 2025-01-29
-- 说明: 初始化系统数据、默认设置、示例数据

-- =============================================
-- 系统设置
-- =============================================
INSERT OR IGNORE INTO Settings (Id, Key, Value, Description) VALUES
('set_001', 'SiteName', 'Nexus NAS', '站点名称'),
('set_002', 'SiteDescription', '您的个人云存储', '站点描述'),
('set_003', 'AllowRegistration', 'true', '是否允许用户注册'),
('set_004', 'DefaultStorageQuota', '10737418240', '默认用户存储配额(10GB)'),
('set_005', 'MaxFileSize', '1073741824', '单文件最大大小(1GB)'),
('set_006', 'AllowedFileTypes', '["*"]', '允许上传的文件类型，["*"]表示允许所有'),
('set_007', 'ThumbnailSizeSmall', '64', '小缩略图尺寸'),
('set_008', 'ThumbnailSizeMedium', '128', '中缩略图尺寸'),
('set_009', 'ThumbnailSizeLarge', '256', '大缩略图尺寸'),
('set_010', 'DefaultTheme', 'spaceos', '默认主题'),
('set_011', 'SessionTimeout', '3600', '会话超时时间(秒)'),
('set_012', 'PasswordMinLength', '8', '密码最小长度'),
('set_013', 'MaxLoginAttempts', '5', '最大登录尝试次数'),
('set_014', 'LockoutDuration', '900', '账户锁定时间(秒)'),
('set_015', 'RecycleBinRetentionDays', '30', '回收站保留天数'),
('set_016', 'EnableAI', 'true', '是否启用AI功能'),
('set_017', 'MaintenanceMode', 'false', '维护模式'),
('set_018', 'Version', '1.0.0', '系统版本');

-- =============================================
-- 管理员账号
-- 默认密码: admin123 (生产环境必须修改)
-- 密码哈希: BCrypt Hash
-- =============================================
INSERT OR IGNORE INTO Users (Id, Username, Email, PasswordHash, Role, StorageQuota, IsActive) VALUES
('usr_admin_001', 'admin', 'admin@nexus.local', '$2a$12$LQv3c1yqBWVHxkd0LHAkCOYz6TtxMQJqhN8/LewKyNiAYMyzJ/I1K', 0, 1099511627776, 1);
-- 密码: admin123 (请立即修改!)

-- =============================================
-- 系统标签
-- =============================================
INSERT OR IGNORE INTO Tags (Id, Name, Color, Type, UsageCount) VALUES
('tag_person', '人物', '#FF6B6B', 0, 0),
('tag_scenery', '风景', '#4ECDC4', 0, 0),
('tag_document', '文档', '#45B7D1', 0, 0),
('tag_food', '美食', '#F9CA24', 0, 0),
('tag_pet', '宠物', '#6C5CE7', 0, 0),
('tag_work', '工作', '#74B9FF', 0, 0),
('tag_travel', '旅行', '#FD79A8', 0, 0),
('tag_family', '家庭', '#FDCB6E', 0, 0);

-- =============================================
-- 示例用户 (可选，测试环境使用)
-- =============================================
-- 密码: user123
INSERT OR IGNORE INTO Users (Id, Username, Email, PasswordHash, Role, StorageQuota, IsActive) VALUES
('usr_demo_001', 'alice', 'alice@example.com', '$2a$12$9H0ZyMJM1/1F8B2Fz8jO/OY2hYJ7mFGc9C9cK0F5uK9H0ZyMJM1/1', 1, 10737418240, 1),
('usr_demo_002', 'bob', 'bob@example.com', '$2a$12$9H0ZyMJM1/1F8B2Fz8jO/OY2hYJ7mFGc9C9cK0F5uK9H0ZyMJM1/1', 1, 10737418240, 1);

-- =============================================
-- 示例文件夹结构 (可选，测试环境使用)
-- =============================================
-- 注意: 这些记录需要在实际物理目录创建后使用
-- 这里仅作为示例SQL

-- 根目录文件夹
-- INSERT OR IGNORE INTO FileItems (Id, Name, Path, PhysicalPath, Size, IsDirectory, OwnerId) VALUES
-- ('folder_docs', '文档', '/文档', '/storage/users/usr_demo_001/文档', 0, 1, 'usr_demo_001'),
-- ('folder_photos', '照片', '/照片', '/storage/users/usr_demo_001/照片', 0, 1, 'usr_demo_001'),
-- ('folder_videos', '视频', '/视频', '/storage/users/usr_demo_001/视频', 0, 1, 'usr_demo_001'),
-- ('folder_music', '音乐', '/音乐', '/storage/users/usr_demo_001/音乐', 0, 1, 'usr_demo_001'),
-- ('folder_downloads', '下载', '/下载', '/storage/users/usr_demo_001/下载', 0, 1, 'usr_demo_001');

-- =============================================
-- 后台任务类型定义 (用于Hangfire)
-- =============================================
-- 这些记录表示系统支持的后台任务类型

-- 缩略图生成任务
-- INSERT INTO BackgroundJobs (JobType, JobData, Status, ScheduledAt) VALUES
-- ('ThumbnailGenerator', '{"fileId":"xxx"}', 0, datetime('now'));

-- AI图片分析任务
-- INSERT INTO BackgroundJobs (JobType, JobData, Status, ScheduledAt) VALUES
-- ('AIImageAnalysis', '{"fileId":"xxx"}', 0, datetime('now'));

-- 文件清理任务
-- INSERT INTO BackgroundJobs (JobType, JobData, Status, ScheduledAt) VALUES
-- ('FileCleanup', '{"retentionDays":30}', 0, datetime('now', '+1 day'));

-- 存储统计任务
-- INSERT INTO BackgroundJobs (JobType, JobData, Status, ScheduledAt) VALUES
-- ('StorageStats', '{}', 0, datetime('now', '+1 hour'));

-- =============================================
-- 迁移记录
-- =============================================
INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion)
VALUES ('20250129000003_SeedData', '10.0.0');

-- =============================================
-- 初始化完成提示
-- =============================================
-- SELECT '初始化完成！默认管理员账号: admin / admin123 (请立即修改密码)' AS Message;
