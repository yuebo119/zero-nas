using Microsoft.EntityFrameworkCore;
using Nexus.Core.Entities;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 应用程序数据库上下文
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    /// <summary>
    /// 用户表
    /// </summary>
    public DbSet<User> Users => Set<User>();

    /// <summary>
    /// 文件表
    /// </summary>
    public DbSet<FileItem> FileItems => Set<FileItem>();

    /// <summary>
    /// 媒体元数据表
    /// </summary>
    public DbSet<MediaMetadata> MediaMetadata => Set<MediaMetadata>();

    /// <summary>
    /// 分享链接表
    /// </summary>
    public DbSet<ShareLink> ShareLinks => Set<ShareLink>();

    /// <summary>
    /// 审计日志表
    /// </summary>
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    /// <summary>
    /// 搜索历史表
    /// </summary>
    public DbSet<SearchHistory> SearchHistories => Set<SearchHistory>();

    /// <summary>
    /// 人物表（AI 识别）
    /// </summary>
    public DbSet<Person> Persons => Set<Person>();

    /// <summary>
    /// 人脸表（AI 检测）
    /// </summary>
    public DbSet<Face> Faces => Set<Face>();

    /// <summary>
    /// 图像嵌入表（语义搜索）
    /// </summary>
    public DbSet<ImageEmbedding> ImageEmbeddings => Set<ImageEmbedding>();

    /// <summary>
    /// 系统设置表
    /// </summary>
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();

    /// <summary>
    /// 用户偏好设置表
    /// </summary>
    public DbSet<UserPreference> UserPreferences => Set<UserPreference>();

    /// <summary>
    /// 备份计划表
    /// </summary>
    public DbSet<BackupPlan> BackupPlans => Set<BackupPlan>();

    /// <summary>
    /// 备份历史表
    /// </summary>
    public DbSet<BackupHistory> BackupHistories => Set<BackupHistory>();

    /// <summary>
    /// 媒体目录表
    /// </summary>
    public DbSet<MediaDirectory> MediaDirectories => Set<MediaDirectory>();

    /// <summary>
    /// 下载任务表
    /// </summary>
    public DbSet<DownloadTask> DownloadTasks => Set<DownloadTask>();

    /// <summary>
    /// 角色表
    /// </summary>
    public DbSet<Role> Roles => Set<Role>();

    /// <summary>
    /// 用户配额表
    /// </summary>
    public DbSet<UserQuota> UserQuotas => Set<UserQuota>();

    /// <summary>
    /// 文件夹权限表
    /// </summary>
    public DbSet<FolderPermission> FolderPermissions => Set<FolderPermission>();

    /// <summary>
    /// 存储使用历史表
    /// </summary>
    public DbSet<StorageUsageHistory> StorageUsageHistories => Set<StorageUsageHistory>();

    // ============================================
    // Docker Compose 相关表
    // ============================================

    /// <summary>
    /// Compose 项目表
    /// </summary>
    public DbSet<ComposeProject> ComposeProjects => Set<ComposeProject>();

    /// <summary>
    /// Compose 版本历史表
    /// </summary>
    public DbSet<ComposeVersion> ComposeVersions => Set<ComposeVersion>();

    /// <summary>
    /// Compose 环境变量表
    /// </summary>
    public DbSet<ComposeEnvironment> ComposeEnvironments => Set<ComposeEnvironment>();

    /// <summary>
    /// Compose 模板表
    /// </summary>
    public DbSet<ComposeTemplate> ComposeTemplates => Set<ComposeTemplate>();

    /// <summary>
    /// Refresh Token 表
    /// </summary>
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    // ============================================
    // 相册相关表
    // ============================================

    /// <summary>
    /// 相册表
    /// </summary>
    public DbSet<Album> Albums => Set<Album>();

    /// <summary>
    /// 相册照片关联表
    /// </summary>
    public DbSet<AlbumPhoto> AlbumPhotos => Set<AlbumPhoto>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // 配置 User 实体
        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.Username).IsRequired().HasMaxLength(50);
            entity.Property(e => e.Email).IsRequired().HasMaxLength(255);
            entity.Property(e => e.PasswordHash).IsRequired().HasMaxLength(255);
            entity.Property(e => e.Avatar).HasMaxLength(500);
            entity.Property(e => e.Role).HasConversion<int>();
            entity.Property(e => e.RefreshToken).HasMaxLength(500);
            entity.Property(e => e.PreferredLocale).IsRequired().HasMaxLength(10).HasDefaultValue("zh-CN");
            
            // 忽略计算属性
            entity.Ignore(e => e.IsLockedOut);
            entity.Ignore(e => e.LockoutRemainingMinutes);
            
            // 唯一索引
            entity.HasIndex(e => e.Username).IsUnique();
            entity.HasIndex(e => e.Email).IsUnique();
        });

        // 配置 FileItem 实体
        modelBuilder.Entity<FileItem>(entity =>
        {
            entity.ToTable("FileItems");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(255);
            entity.Property(e => e.Path).IsRequired().HasMaxLength(1000);
            entity.Property(e => e.PhysicalPath).IsRequired().HasMaxLength(1000);
            entity.Property(e => e.MimeType).HasMaxLength(100);
            entity.Property(e => e.Extension).HasMaxLength(20);
            entity.Property(e => e.ParentId).HasMaxLength(36);
            entity.Property(e => e.OwnerId).IsRequired().HasMaxLength(36);
            entity.Property(e => e.ThumbnailPath).HasMaxLength(500);
            
            // 索引
            entity.HasIndex(e => e.OwnerId);
            entity.HasIndex(e => e.ParentId);
            entity.HasIndex(e => e.Path);
            entity.HasIndex(e => e.IsDeleted);
            entity.HasIndex(e => new { e.OwnerId, e.Path }).IsUnique();
            entity.HasIndex(e => new { e.OwnerId, e.ParentId, e.IsDeleted });
            
            // 关系配置
            entity.HasOne(e => e.Owner)
                  .WithMany(u => u.Files)
                  .HasForeignKey(e => e.OwnerId)
                  .OnDelete(DeleteBehavior.Cascade);
            
            entity.HasOne(e => e.Parent)
                  .WithMany(f => f.Children)
                  .HasForeignKey(e => e.ParentId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // 配置 MediaMetadata 实体
        modelBuilder.Entity<MediaMetadata>(entity =>
        {
            entity.ToTable("MediaMetadata");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.FileId).IsRequired().HasMaxLength(36);
            entity.Property(e => e.Type).HasConversion<int>();
            entity.Property(e => e.Location).HasMaxLength(500);
            entity.Property(e => e.Tags).HasMaxLength(2000);
            entity.Property(e => e.Faces).HasMaxLength(10000);
            
            // 索引
            entity.HasIndex(e => e.FileId).IsUnique();
            entity.HasIndex(e => e.Type);
            entity.HasIndex(e => e.TakenAt);
            entity.HasIndex(e => e.IsProcessed);
            
            // 关系配置
            entity.HasOne(e => e.File)
                  .WithOne(f => f.MediaMetadata)
                  .HasForeignKey<MediaMetadata>(e => e.FileId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // 配置 ShareLink 实体
        modelBuilder.Entity<ShareLink>(entity =>
        {
            entity.ToTable("ShareLinks");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.FileId).IsRequired().HasMaxLength(2000); // 增加长度以支持批量分享
            entity.Property(e => e.Token).IsRequired().HasMaxLength(64);
            entity.Property(e => e.Password).HasMaxLength(255);
            
            // 索引
            entity.HasIndex(e => e.Token).IsUnique();
            entity.HasIndex(e => e.ExpiresAt);
            
            // 注意：不配置外键关系，因为批量分享时 FileId 存储多个 ID
            // 导航属性 File 仅用于单文件分享时的便捷访问
            entity.Ignore(e => e.File);
        });

        // 配置 AuditLog 实体
        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("AuditLogs");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.UserId).HasMaxLength(36);
            entity.Property(e => e.Action).IsRequired().HasMaxLength(50);
            entity.Property(e => e.EntityType).IsRequired().HasMaxLength(50);
            entity.Property(e => e.EntityId).HasMaxLength(36);
            entity.Property(e => e.Details).HasMaxLength(4000);
            entity.Property(e => e.IpAddress).HasMaxLength(45);
            entity.Property(e => e.UserAgent).HasMaxLength(500);
            
            // 索引
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => e.Action);
            entity.HasIndex(e => e.CreatedAt);
            entity.HasIndex(e => new { e.EntityType, e.EntityId });
            entity.HasIndex(e => new { e.UserId, e.CreatedAt });
            
            // 关系配置（UserId 可为 null，支持匿名操作审计）
            entity.HasOne(e => e.User)
                  .WithMany(u => u.AuditLogs)
                  .HasForeignKey(e => e.UserId)
                  .IsRequired(false)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        // 配置 SearchHistory 实体
        modelBuilder.Entity<SearchHistory>(entity =>
        {
            entity.ToTable("SearchHistories");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.UserId).IsRequired().HasMaxLength(36);
            entity.Property(e => e.Query).IsRequired().HasMaxLength(255);
            
            // 索引
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => e.SearchedAt);
            entity.HasIndex(e => new { e.UserId, e.Query });
            
            // 关系配置
            entity.HasOne(e => e.User)
                  .WithMany()
                  .HasForeignKey(e => e.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // 配置 Person 实体
        modelBuilder.Entity<Person>(entity =>
        {
            entity.ToTable("Persons");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.Name).HasMaxLength(100);
            entity.Property(e => e.OwnerId).IsRequired().HasMaxLength(36);
            entity.Property(e => e.CoverPhotoId).HasMaxLength(36);
            entity.Property(e => e.RepresentativeEmbedding).HasMaxLength(10000);
            
            // 索引
            entity.HasIndex(e => e.OwnerId);
            entity.HasIndex(e => e.Name);
            
            // 关系配置
            entity.HasOne(e => e.Owner)
                  .WithMany()
                  .HasForeignKey(e => e.OwnerId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // 配置 Face 实体
        modelBuilder.Entity<Face>(entity =>
        {
            entity.ToTable("Faces");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.PhotoId).IsRequired().HasMaxLength(36);
            entity.Property(e => e.PersonId).HasMaxLength(36);
            entity.Property(e => e.Embedding).HasMaxLength(10000);
            
            // 索引
            entity.HasIndex(e => e.PhotoId);
            entity.HasIndex(e => e.PersonId);
            
            // 关系配置
            entity.HasOne(e => e.Photo)
                  .WithMany()
                  .HasForeignKey(e => e.PhotoId)
                  .OnDelete(DeleteBehavior.Cascade);
            
            entity.HasOne(e => e.Person)
                  .WithMany(p => p.Faces)
                  .HasForeignKey(e => e.PersonId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        // 配置 ImageEmbedding 实体
        modelBuilder.Entity<ImageEmbedding>(entity =>
        {
            entity.ToTable("ImageEmbeddings");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.FileId).IsRequired().HasMaxLength(36);
            entity.Property(e => e.Embedding).IsRequired();
            
            // 索引
            entity.HasIndex(e => e.FileId).IsUnique();
            
            // 关系配置
            entity.HasOne(e => e.File)
                  .WithMany()
                  .HasForeignKey(e => e.FileId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // 配置 SystemSetting 实体
        modelBuilder.Entity<SystemSetting>(entity =>
        {
            entity.ToTable("SystemSettings");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.Key).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Value).IsRequired().HasMaxLength(4000);
            entity.Property(e => e.ValueType).IsRequired().HasMaxLength(50);
            entity.Property(e => e.Description).HasMaxLength(500);
            entity.Property(e => e.Category).IsRequired().HasMaxLength(50);
            
            // 唯一索引
            entity.HasIndex(e => e.Key).IsUnique();
            entity.HasIndex(e => e.Category);
        });

        // 配置 UserPreference 实体
        modelBuilder.Entity<UserPreference>(entity =>
        {
            entity.ToTable("UserPreferences");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.UserId).IsRequired().HasMaxLength(36);
            entity.Property(e => e.Theme).IsRequired().HasMaxLength(20);
            entity.Property(e => e.ColorMode).IsRequired().HasMaxLength(20);
            entity.Property(e => e.Language).IsRequired().HasMaxLength(10);
            entity.Property(e => e.DefaultFileView).IsRequired().HasMaxLength(20);
            entity.Property(e => e.DefaultSortBy).IsRequired().HasMaxLength(20);
            entity.Property(e => e.DefaultSortOrder).IsRequired().HasMaxLength(10);
            
            // 唯一索引
            entity.HasIndex(e => e.UserId).IsUnique();
            
            // 关系配置
            entity.HasOne(e => e.User)
                  .WithMany()
                  .HasForeignKey(e => e.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // 配置 BackupPlan 实体
        modelBuilder.Entity<BackupPlan>(entity =>
        {
            entity.ToTable("BackupPlans");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
            entity.Property(e => e.SourcePath).IsRequired().HasMaxLength(1000);
            entity.Property(e => e.DestinationPath).IsRequired().HasMaxLength(1000);
            entity.Property(e => e.Type).IsRequired().HasMaxLength(20);
            entity.Property(e => e.ScheduleJson).IsRequired().HasMaxLength(1000);
            entity.Property(e => e.LastStatus).IsRequired().HasMaxLength(20);
            entity.Property(e => e.LastErrorMessage).HasMaxLength(2000);
            entity.Property(e => e.CreatedBy).IsRequired().HasMaxLength(36);
            
            // 索引
            entity.HasIndex(e => e.IsEnabled);
            entity.HasIndex(e => e.NextRunTime);
            entity.HasIndex(e => e.CreatedBy);
        });

        // 配置 BackupHistory 实体
        modelBuilder.Entity<BackupHistory>(entity =>
        {
            entity.ToTable("BackupHistories");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.PlanId).IsRequired().HasMaxLength(36);
            entity.Property(e => e.Type).IsRequired().HasMaxLength(20);
            entity.Property(e => e.Status).IsRequired().HasMaxLength(20);
            entity.Property(e => e.ErrorMessage).HasMaxLength(2000);
            entity.Property(e => e.BackupPath).IsRequired().HasMaxLength(1000);
            
            // 索引
            entity.HasIndex(e => e.PlanId);
            entity.HasIndex(e => e.Status);
            entity.HasIndex(e => e.StartTime);
            
            // 关系配置
            entity.HasOne(e => e.Plan)
                  .WithMany(p => p.Histories)
                  .HasForeignKey(e => e.PlanId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // 配置 MediaDirectory 实体
        modelBuilder.Entity<MediaDirectory>(entity =>
        {
            entity.ToTable("MediaDirectories");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.Path).IsRequired().HasMaxLength(1000);
            entity.Property(e => e.Type).HasConversion<int>();
            entity.Property(e => e.Name).HasMaxLength(100);
            entity.Property(e => e.OwnerId).IsRequired().HasMaxLength(36);
            
            // 索引
            entity.HasIndex(e => e.OwnerId);
            entity.HasIndex(e => e.IsEnabled);
            entity.HasIndex(e => new { e.OwnerId, e.Path }).IsUnique();
            
            // 关系配置
            entity.HasOne(e => e.Owner)
                  .WithMany()
                  .HasForeignKey(e => e.OwnerId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // 配置 DownloadTask 实体
        modelBuilder.Entity<DownloadTask>(entity =>
        {
            entity.ToTable("DownloadTasks");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(255);
            entity.Property(e => e.Url).IsRequired().HasMaxLength(2000);
            entity.Property(e => e.Type).HasConversion<int>();
            entity.Property(e => e.Status).HasConversion<int>();
            entity.Property(e => e.SavePath).IsRequired().HasMaxLength(1000);
            entity.Property(e => e.ErrorMessage).HasMaxLength(2000);
            entity.Property(e => e.OwnerId).IsRequired().HasMaxLength(36);
            
            // 忽略计算属性
            entity.Ignore(e => e.Progress);
            
            // 索引
            entity.HasIndex(e => e.OwnerId);
            entity.HasIndex(e => e.Status);
            entity.HasIndex(e => e.CreatedAt);
            
            // 关系配置
            entity.HasOne(e => e.Owner)
                  .WithMany()
                  .HasForeignKey(e => e.OwnerId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // 配置 Role 实体
        modelBuilder.Entity<Role>(entity =>
        {
            entity.ToTable("Roles");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(50);
            entity.Property(e => e.DisplayName).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Description).HasMaxLength(500);
            entity.Property(e => e.Permissions).HasConversion<long>();
            
            // 唯一索引
            entity.HasIndex(e => e.Name).IsUnique();
        });

        // 配置 UserQuota 实体
        modelBuilder.Entity<UserQuota>(entity =>
        {
            entity.ToTable("UserQuotas");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.UserId).IsRequired().HasMaxLength(36);
            
            // 忽略计算属性
            entity.Ignore(e => e.StorageAvailable);
            entity.Ignore(e => e.UsagePercent);
            entity.Ignore(e => e.IsNearLimit);
            entity.Ignore(e => e.IsAtLimit);
            
            // 唯一索引
            entity.HasIndex(e => e.UserId).IsUnique();
            entity.HasIndex(e => e.StorageUsed);
            
            // 关系配置
            entity.HasOne(e => e.User)
                  .WithOne(u => u.Quota)
                  .HasForeignKey<UserQuota>(e => e.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // 配置 FolderPermission 实体
        modelBuilder.Entity<FolderPermission>(entity =>
        {
            entity.ToTable("FolderPermissions");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.FolderId).IsRequired().HasMaxLength(36);
            entity.Property(e => e.UserId).IsRequired().HasMaxLength(36);
            entity.Property(e => e.Permission).HasConversion<int>();
            entity.Property(e => e.GrantedBy).IsRequired().HasMaxLength(36);
            
            // 复合唯一索引
            entity.HasIndex(e => new { e.FolderId, e.UserId }).IsUnique();
            entity.HasIndex(e => e.FolderId);
            entity.HasIndex(e => e.UserId);
            
            // 关系配置 - 文件夹
            entity.HasOne(e => e.Folder)
                  .WithMany(f => f.FolderPermissions)
                  .HasForeignKey(e => e.FolderId)
                  .OnDelete(DeleteBehavior.Cascade);
            
            // 关系配置 - 被授权用户
            entity.HasOne(e => e.User)
                  .WithMany(u => u.FolderPermissions)
                  .HasForeignKey(e => e.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
            
            // 关系配置 - 授权者
            entity.HasOne(e => e.Grantor)
                  .WithMany(u => u.GrantedPermissions)
                  .HasForeignKey(e => e.GrantedBy)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // 配置 StorageUsageHistory 实体
        modelBuilder.Entity<StorageUsageHistory>(entity =>
        {
            entity.ToTable("StorageUsageHistory");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.UserId).IsRequired().HasMaxLength(36);
            
            // 复合唯一索引（每个用户每天只记录一条）
            entity.HasIndex(e => new { e.UserId, e.RecordedAt }).IsUnique();
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => e.RecordedAt);
            
            // 关系配置
            entity.HasOne(e => e.User)
                  .WithMany(u => u.StorageUsageHistories)
                  .HasForeignKey(e => e.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // ============================================
        // Docker Compose 相关实体配置
        // ============================================

        // 配置 ComposeProject 实体
        modelBuilder.Entity<ComposeProject>(entity =>
        {
            entity.ToTable("ComposeProjects");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Description).HasMaxLength(500);
            entity.Property(e => e.ComposeContent).IsRequired();
            entity.Property(e => e.Status).IsRequired().HasMaxLength(20);
            
            // 索引
            entity.HasIndex(e => e.Name).IsUnique();
            entity.HasIndex(e => e.Status);
            entity.HasIndex(e => e.CreatedAt);
        });

        // 配置 ComposeVersion 实体
        modelBuilder.Entity<ComposeVersion>(entity =>
        {
            entity.ToTable("ComposeVersions");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.ProjectId).IsRequired().HasMaxLength(36);
            entity.Property(e => e.ComposeContent).IsRequired();
            entity.Property(e => e.EnvSnapshot).HasMaxLength(10000);
            entity.Property(e => e.ChangeSummary).HasMaxLength(500);
            
            // 索引
            entity.HasIndex(e => e.ProjectId);
            entity.HasIndex(e => new { e.ProjectId, e.VersionNumber }).IsUnique();
            
            // 关系配置
            entity.HasOne(e => e.Project)
                  .WithMany(p => p.Versions)
                  .HasForeignKey(e => e.ProjectId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // 配置 ComposeEnvironment 实体
        modelBuilder.Entity<ComposeEnvironment>(entity =>
        {
            entity.ToTable("ComposeEnvironments");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.ProjectId).IsRequired().HasMaxLength(36);
            entity.Property(e => e.Key).IsRequired().HasMaxLength(255);
            entity.Property(e => e.Value).IsRequired().HasMaxLength(4000);
            
            // 复合唯一索引（同一项目下变量名唯一）
            entity.HasIndex(e => new { e.ProjectId, e.Key }).IsUnique();
            entity.HasIndex(e => e.ProjectId);
            
            // 关系配置
            entity.HasOne(e => e.Project)
                  .WithMany(p => p.Environments)
                  .HasForeignKey(e => e.ProjectId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // 配置 ComposeTemplate 实体
        modelBuilder.Entity<ComposeTemplate>(entity =>
        {
            entity.ToTable("ComposeTemplates");
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Description).IsRequired().HasMaxLength(1000);
            entity.Property(e => e.Category).IsRequired().HasMaxLength(50);
            entity.Property(e => e.Icon).IsRequired().HasMaxLength(100);
            entity.Property(e => e.ComposeContent).IsRequired();
            entity.Property(e => e.DefaultEnv).HasMaxLength(4000);
            entity.Property(e => e.Parameters).HasMaxLength(4000);
            
            // 索引
            entity.HasIndex(e => e.Name).IsUnique();
            entity.HasIndex(e => e.Category);
        });

        // 种子数据：四种系统角色的默认配置
        SeedRoles(modelBuilder);
        
        // 种子数据：Compose 模板
        SeedComposeTemplates(modelBuilder);
    }

    /// <summary>
    /// 配置系统角色种子数据
    /// </summary>
    private static void SeedRoles(ModelBuilder modelBuilder)
    {
        var now = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        modelBuilder.Entity<Role>().HasData(
            // Admin 角色 - 系统管理员，拥有所有权限
            new Role
            {
                Id = "role-admin",
                Name = "Admin",
                DisplayName = "管理员",
                Description = "系统管理员，拥有所有权限",
                Permissions = FeaturePermission.AdminAll,
                DefaultStorageLimit = -1,        // 无限存储
                DefaultSingleFileLimit = -1,     // 无限单文件大小
                IsSystem = true,
                CreatedAt = now,
                UpdatedAt = now
            },
            // Power 角色 - 高级用户，拥有大部分功能权限
            new Role
            {
                Id = "role-power",
                Name = "Power",
                DisplayName = "高级用户",
                Description = "高级用户，拥有大部分功能权限",
                Permissions = FeaturePermission.PowerUser,
                DefaultStorageLimit = 536870912000,   // 500GB
                DefaultSingleFileLimit = 10737418240, // 10GB
                IsSystem = true,
                CreatedAt = now,
                UpdatedAt = now
            },
            // User 角色 - 普通用户，基本功能权限
            new Role
            {
                Id = "role-user",
                Name = "User",
                DisplayName = "普通用户",
                Description = "普通用户，基本功能权限",
                Permissions = FeaturePermission.StandardUser,
                DefaultStorageLimit = 107374182400,  // 100GB
                DefaultSingleFileLimit = 2147483648, // 2GB
                IsSystem = true,
                CreatedAt = now,
                UpdatedAt = now
            },
            // Guest 角色 - 访客用户，只读权限
            new Role
            {
                Id = "role-guest",
                Name = "Guest",
                DisplayName = "访客",
                Description = "访客用户，只读权限",
                Permissions = FeaturePermission.GuestUser,
                DefaultStorageLimit = 1073741824,   // 1GB
                DefaultSingleFileLimit = 104857600, // 100MB
                IsSystem = true,
                CreatedAt = now,
                UpdatedAt = now
            }
        );
    }

    /// <summary>
    /// 配置 Compose 模板种子数据
    /// </summary>
    private static void SeedComposeTemplates(ModelBuilder modelBuilder)
    {
        var now = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        modelBuilder.Entity<ComposeTemplate>().HasData(
            // Nginx - Web 服务器
            new ComposeTemplate
            {
                Id = "template-nginx",
                Name = "Nginx",
                Description = "高性能 Web 服务器和反向代理",
                Category = "webserver",
                Icon = "nginx",
                ComposeContent = """
                    services:
                      nginx:
                        image: nginx:${NGINX_VERSION:-latest}
                        container_name: ${PROJECT_NAME:-nginx}
                        ports:
                          - "${HTTP_PORT:-80}:80"
                          - "${HTTPS_PORT:-443}:443"
                        volumes:
                          - ${DATA_DIR:-./html}:/usr/share/nginx/html:ro
                          - ${CONFIG_DIR:-./conf.d}:/etc/nginx/conf.d:ro
                        restart: unless-stopped
                    """,
                DefaultEnv = """{"NGINX_VERSION":"latest","HTTP_PORT":"80","HTTPS_PORT":"443"}""",
                Parameters = """[{"name":"NGINX_VERSION","label":"Nginx 版本","description":"Nginx 镜像版本","defaultValue":"latest","type":"text"},{"name":"HTTP_PORT","label":"HTTP 端口","description":"HTTP 监听端口","defaultValue":"80","type":"port"},{"name":"HTTPS_PORT","label":"HTTPS 端口","description":"HTTPS 监听端口","defaultValue":"443","type":"port"},{"name":"DATA_DIR","label":"网站目录","description":"网站文件存放目录","defaultValue":"./html","type":"text"}]""",
                CreatedAt = now,
                UpdatedAt = now
            },
            // MySQL - 数据库
            new ComposeTemplate
            {
                Id = "template-mysql",
                Name = "MySQL",
                Description = "流行的关系型数据库管理系统",
                Category = "database",
                Icon = "mysql",
                ComposeContent = """
                    services:
                      mysql:
                        image: mysql:${MYSQL_VERSION:-8.0}
                        container_name: ${PROJECT_NAME:-mysql}
                        ports:
                          - "${MYSQL_PORT:-3306}:3306"
                        environment:
                          MYSQL_ROOT_PASSWORD: ${MYSQL_ROOT_PASSWORD}
                          MYSQL_DATABASE: ${MYSQL_DATABASE:-app}
                          MYSQL_USER: ${MYSQL_USER:-user}
                          MYSQL_PASSWORD: ${MYSQL_PASSWORD}
                        volumes:
                          - ${DATA_DIR:-mysql_data}:/var/lib/mysql
                        restart: unless-stopped
                    volumes:
                      mysql_data:
                    """,
                DefaultEnv = """{"MYSQL_VERSION":"8.0","MYSQL_PORT":"3306","MYSQL_DATABASE":"app","MYSQL_USER":"user"}""",
                Parameters = """[{"name":"MYSQL_VERSION","label":"MySQL 版本","description":"MySQL 镜像版本","defaultValue":"8.0","type":"text"},{"name":"MYSQL_PORT","label":"端口","description":"MySQL 监听端口","defaultValue":"3306","type":"port"},{"name":"MYSQL_ROOT_PASSWORD","label":"Root 密码","description":"MySQL root 用户密码","defaultValue":"","type":"password"},{"name":"MYSQL_DATABASE","label":"数据库名","description":"默认创建的数据库","defaultValue":"app","type":"text"},{"name":"MYSQL_USER","label":"用户名","description":"默认创建的用户","defaultValue":"user","type":"text"},{"name":"MYSQL_PASSWORD","label":"用户密码","description":"默认用户的密码","defaultValue":"","type":"password"}]""",
                CreatedAt = now,
                UpdatedAt = now
            },
            // Redis - 缓存
            new ComposeTemplate
            {
                Id = "template-redis",
                Name = "Redis",
                Description = "高性能内存数据库和缓存",
                Category = "database",
                Icon = "redis",
                ComposeContent = """
                    services:
                      redis:
                        image: redis:${REDIS_VERSION:-7-alpine}
                        container_name: ${PROJECT_NAME:-redis}
                        ports:
                          - "${REDIS_PORT:-6379}:6379"
                        command: redis-server --requirepass ${REDIS_PASSWORD:-}
                        volumes:
                          - ${DATA_DIR:-redis_data}:/data
                        restart: unless-stopped
                    volumes:
                      redis_data:
                    """,
                DefaultEnv = """{"REDIS_VERSION":"7-alpine","REDIS_PORT":"6379"}""",
                Parameters = """[{"name":"REDIS_VERSION","label":"Redis 版本","description":"Redis 镜像版本","defaultValue":"7-alpine","type":"text"},{"name":"REDIS_PORT","label":"端口","description":"Redis 监听端口","defaultValue":"6379","type":"port"},{"name":"REDIS_PASSWORD","label":"密码","description":"Redis 访问密码（可选）","defaultValue":"","type":"password"}]""",
                CreatedAt = now,
                UpdatedAt = now
            },
            // PostgreSQL - 数据库
            new ComposeTemplate
            {
                Id = "template-postgresql",
                Name = "PostgreSQL",
                Description = "强大的开源对象关系型数据库",
                Category = "database",
                Icon = "postgresql",
                ComposeContent = """
                    services:
                      postgres:
                        image: postgres:${POSTGRES_VERSION:-16-alpine}
                        container_name: ${PROJECT_NAME:-postgres}
                        ports:
                          - "${POSTGRES_PORT:-5432}:5432"
                        environment:
                          POSTGRES_DB: ${POSTGRES_DB:-app}
                          POSTGRES_USER: ${POSTGRES_USER:-postgres}
                          POSTGRES_PASSWORD: ${POSTGRES_PASSWORD}
                        volumes:
                          - ${DATA_DIR:-postgres_data}:/var/lib/postgresql/data
                        restart: unless-stopped
                    volumes:
                      postgres_data:
                    """,
                DefaultEnv = """{"POSTGRES_VERSION":"16-alpine","POSTGRES_PORT":"5432","POSTGRES_DB":"app","POSTGRES_USER":"postgres"}""",
                Parameters = """[{"name":"POSTGRES_VERSION","label":"PostgreSQL 版本","description":"PostgreSQL 镜像版本","defaultValue":"16-alpine","type":"text"},{"name":"POSTGRES_PORT","label":"端口","description":"PostgreSQL 监听端口","defaultValue":"5432","type":"port"},{"name":"POSTGRES_DB","label":"数据库名","description":"默认创建的数据库","defaultValue":"app","type":"text"},{"name":"POSTGRES_USER","label":"用户名","description":"数据库管理员用户名","defaultValue":"postgres","type":"text"},{"name":"POSTGRES_PASSWORD","label":"密码","description":"数据库管理员密码","defaultValue":"","type":"password"}]""",
                CreatedAt = now,
                UpdatedAt = now
            },
            // WordPress - 应用平台
            new ComposeTemplate
            {
                Id = "template-wordpress",
                Name = "WordPress",
                Description = "流行的内容管理系统和博客平台",
                Category = "platform",
                Icon = "wordpress",
                ComposeContent = """
                    services:
                      wordpress:
                        image: wordpress:${WP_VERSION:-latest}
                        container_name: ${PROJECT_NAME:-wordpress}
                        ports:
                          - "${WP_PORT:-8080}:80"
                        environment:
                          WORDPRESS_DB_HOST: db
                          WORDPRESS_DB_USER: ${DB_USER:-wordpress}
                          WORDPRESS_DB_PASSWORD: ${DB_PASSWORD}
                          WORDPRESS_DB_NAME: ${DB_NAME:-wordpress}
                        volumes:
                          - ${WP_DATA:-wp_data}:/var/www/html
                        depends_on:
                          - db
                        restart: unless-stopped
                      db:
                        image: mysql:8.0
                        container_name: ${PROJECT_NAME:-wordpress}_db
                        environment:
                          MYSQL_DATABASE: ${DB_NAME:-wordpress}
                          MYSQL_USER: ${DB_USER:-wordpress}
                          MYSQL_PASSWORD: ${DB_PASSWORD}
                          MYSQL_ROOT_PASSWORD: ${DB_ROOT_PASSWORD}
                        volumes:
                          - ${DB_DATA:-db_data}:/var/lib/mysql
                        restart: unless-stopped
                    volumes:
                      wp_data:
                      db_data:
                    """,
                DefaultEnv = """{"WP_VERSION":"latest","WP_PORT":"8080","DB_USER":"wordpress","DB_NAME":"wordpress"}""",
                Parameters = """[{"name":"WP_VERSION","label":"WordPress 版本","description":"WordPress 镜像版本","defaultValue":"latest","type":"text"},{"name":"WP_PORT","label":"端口","description":"WordPress 访问端口","defaultValue":"8080","type":"port"},{"name":"DB_USER","label":"数据库用户","description":"MySQL 用户名","defaultValue":"wordpress","type":"text"},{"name":"DB_PASSWORD","label":"数据库密码","description":"MySQL 用户密码","defaultValue":"","type":"password"},{"name":"DB_ROOT_PASSWORD","label":"Root 密码","description":"MySQL root 密码","defaultValue":"","type":"password"},{"name":"DB_NAME","label":"数据库名","description":"WordPress 数据库名","defaultValue":"wordpress","type":"text"}]""",
                CreatedAt = now,
                UpdatedAt = now
            },
            // Gitea - 开发工具
            new ComposeTemplate
            {
                Id = "template-gitea",
                Name = "Gitea",
                Description = "轻量级自托管 Git 服务",
                Category = "devtools",
                Icon = "gitea",
                ComposeContent = """
                    services:
                      gitea:
                        image: gitea/gitea:${GITEA_VERSION:-latest}
                        container_name: ${PROJECT_NAME:-gitea}
                        ports:
                          - "${HTTP_PORT:-3000}:3000"
                          - "${SSH_PORT:-2222}:22"
                        environment:
                          USER_UID: 1000
                          USER_GID: 1000
                        volumes:
                          - ${DATA_DIR:-gitea_data}:/data
                          - /etc/timezone:/etc/timezone:ro
                          - /etc/localtime:/etc/localtime:ro
                        restart: unless-stopped
                    volumes:
                      gitea_data:
                    """,
                DefaultEnv = """{"GITEA_VERSION":"latest","HTTP_PORT":"3000","SSH_PORT":"2222"}""",
                Parameters = """[{"name":"GITEA_VERSION","label":"Gitea 版本","description":"Gitea 镜像版本","defaultValue":"latest","type":"text"},{"name":"HTTP_PORT","label":"HTTP 端口","description":"Web 界面端口","defaultValue":"3000","type":"port"},{"name":"SSH_PORT","label":"SSH 端口","description":"Git SSH 端口","defaultValue":"2222","type":"port"}]""",
                CreatedAt = now,
                UpdatedAt = now
            },
            // Portainer - 开发工具
            new ComposeTemplate
            {
                Id = "template-portainer",
                Name = "Portainer",
                Description = "Docker 容器管理 Web 界面",
                Category = "devtools",
                Icon = "portainer",
                ComposeContent = """
                    services:
                      portainer:
                        image: portainer/portainer-ce:${PORTAINER_VERSION:-latest}
                        container_name: ${PROJECT_NAME:-portainer}
                        ports:
                          - "${HTTP_PORT:-9000}:9000"
                          - "${HTTPS_PORT:-9443}:9443"
                        volumes:
                          - /var/run/docker.sock:/var/run/docker.sock
                          - ${DATA_DIR:-portainer_data}:/data
                        restart: unless-stopped
                    volumes:
                      portainer_data:
                    """,
                DefaultEnv = """{"PORTAINER_VERSION":"latest","HTTP_PORT":"9000","HTTPS_PORT":"9443"}""",
                Parameters = """[{"name":"PORTAINER_VERSION","label":"Portainer 版本","description":"Portainer 镜像版本","defaultValue":"latest","type":"text"},{"name":"HTTP_PORT","label":"HTTP 端口","description":"Web 界面 HTTP 端口","defaultValue":"9000","type":"port"},{"name":"HTTPS_PORT","label":"HTTPS 端口","description":"Web 界面 HTTPS 端口","defaultValue":"9443","type":"port"}]""",
                CreatedAt = now,
                UpdatedAt = now
            },
            // Nextcloud - 应用平台
            new ComposeTemplate
            {
                Id = "template-nextcloud",
                Name = "Nextcloud",
                Description = "私有云存储和协作平台",
                Category = "platform",
                Icon = "nextcloud",
                ComposeContent = """
                    services:
                      nextcloud:
                        image: nextcloud:${NC_VERSION:-latest}
                        container_name: ${PROJECT_NAME:-nextcloud}
                        ports:
                          - "${NC_PORT:-8080}:80"
                        environment:
                          MYSQL_HOST: db
                          MYSQL_DATABASE: ${DB_NAME:-nextcloud}
                          MYSQL_USER: ${DB_USER:-nextcloud}
                          MYSQL_PASSWORD: ${DB_PASSWORD}
                          NEXTCLOUD_ADMIN_USER: ${ADMIN_USER:-admin}
                          NEXTCLOUD_ADMIN_PASSWORD: ${ADMIN_PASSWORD}
                        volumes:
                          - ${NC_DATA:-nextcloud_data}:/var/www/html
                        depends_on:
                          - db
                        restart: unless-stopped
                      db:
                        image: mariadb:10
                        container_name: ${PROJECT_NAME:-nextcloud}_db
                        environment:
                          MYSQL_DATABASE: ${DB_NAME:-nextcloud}
                          MYSQL_USER: ${DB_USER:-nextcloud}
                          MYSQL_PASSWORD: ${DB_PASSWORD}
                          MYSQL_ROOT_PASSWORD: ${DB_ROOT_PASSWORD}
                        volumes:
                          - ${DB_DATA:-db_data}:/var/lib/mysql
                        restart: unless-stopped
                    volumes:
                      nextcloud_data:
                      db_data:
                    """,
                DefaultEnv = """{"NC_VERSION":"latest","NC_PORT":"8080","DB_NAME":"nextcloud","DB_USER":"nextcloud","ADMIN_USER":"admin"}""",
                Parameters = """[{"name":"NC_VERSION","label":"Nextcloud 版本","description":"Nextcloud 镜像版本","defaultValue":"latest","type":"text"},{"name":"NC_PORT","label":"端口","description":"Nextcloud 访问端口","defaultValue":"8080","type":"port"},{"name":"ADMIN_USER","label":"管理员用户","description":"Nextcloud 管理员用户名","defaultValue":"admin","type":"text"},{"name":"ADMIN_PASSWORD","label":"管理员密码","description":"Nextcloud 管理员密码","defaultValue":"","type":"password"},{"name":"DB_USER","label":"数据库用户","description":"MariaDB 用户名","defaultValue":"nextcloud","type":"text"},{"name":"DB_PASSWORD","label":"数据库密码","description":"MariaDB 用户密码","defaultValue":"","type":"password"},{"name":"DB_ROOT_PASSWORD","label":"Root 密码","description":"MariaDB root 密码","defaultValue":"","type":"password"}]""",
                CreatedAt = now,
                UpdatedAt = now
            }
        );

        // 配置 RefreshToken 实体
        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.ToTable("RefreshTokens");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.UserId).IsRequired().HasMaxLength(36);
            entity.Property(e => e.TokenHash).IsRequired().HasMaxLength(128);
            entity.Property(e => e.FamilyId).IsRequired().HasMaxLength(36);
            entity.Property(e => e.ReplacedByTokenId).HasMaxLength(36);
            entity.Property(e => e.DeviceInfo).HasMaxLength(500);
            entity.Property(e => e.IpAddress).HasMaxLength(45);

            // 索引
            entity.HasIndex(e => e.TokenHash).IsUnique();
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => e.FamilyId);
            entity.HasIndex(e => e.ExpiresAt);

            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // 配置 Album 实体
        modelBuilder.Entity<Album>(entity =>
        {
            entity.ToTable("Albums");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
            entity.Property(e => e.OwnerId).IsRequired().HasMaxLength(36);
            entity.Property(e => e.CoverPhotoId).HasMaxLength(36);

            entity.HasIndex(e => e.OwnerId);

            entity.HasOne(e => e.Owner)
                .WithMany()
                .HasForeignKey(e => e.OwnerId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.CoverPhoto)
                .WithMany()
                .HasForeignKey(e => e.CoverPhotoId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // 配置 AlbumPhoto 实体（多对多关联）
        modelBuilder.Entity<AlbumPhoto>(entity =>
        {
            entity.ToTable("AlbumPhotos");
            entity.HasKey(e => new { e.AlbumId, e.PhotoId });
            entity.Property(e => e.AlbumId).HasMaxLength(36);
            entity.Property(e => e.PhotoId).HasMaxLength(36);

            entity.HasOne(e => e.Album)
                .WithMany(a => a.Photos)
                .HasForeignKey(e => e.AlbumId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Photo)
                .WithMany()
                .HasForeignKey(e => e.PhotoId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
