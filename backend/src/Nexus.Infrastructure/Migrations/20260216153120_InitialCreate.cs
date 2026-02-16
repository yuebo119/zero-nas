using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Nexus.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BackupPlans",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    SourcePath = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    DestinationPath = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    Type = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    ScheduleJson = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    RetentionDays = table.Column<int>(type: "INTEGER", nullable: false),
                    MaxVersions = table.Column<int>(type: "INTEGER", nullable: false),
                    LastRunTime = table.Column<DateTime>(type: "TEXT", nullable: true),
                    NextRunTime = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LastStatus = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    LastErrorMessage = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedBy = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BackupPlans", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ComposeProjects",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    ComposeContent = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    CurrentVersion = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    LastDeployedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ComposeProjects", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ComposeTemplates",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    Category = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Icon = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    ComposeContent = table.Column<string>(type: "TEXT", nullable: false),
                    DefaultEnv = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                    Parameters = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ComposeTemplates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Roles",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    DisplayName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    Permissions = table.Column<long>(type: "INTEGER", nullable: false),
                    DefaultStorageLimit = table.Column<long>(type: "INTEGER", nullable: false),
                    DefaultSingleFileLimit = table.Column<long>(type: "INTEGER", nullable: false),
                    IsSystem = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ShareLinks",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    FileId = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    Token = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Password = table.Column<string>(type: "TEXT", maxLength: 255, nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    MaxDownloads = table.Column<int>(type: "INTEGER", nullable: true),
                    AccessCount = table.Column<int>(type: "INTEGER", nullable: false),
                    IsBatch = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShareLinks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SystemSettings",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    Key = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Value = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                    ValueType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    Category = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    IsSensitive = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SystemSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    Username = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Email = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                    PasswordHash = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                    Avatar = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    Role = table.Column<int>(type: "INTEGER", nullable: false),
                    StorageQuota = table.Column<long>(type: "INTEGER", nullable: false),
                    StorageUsed = table.Column<long>(type: "INTEGER", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    FailedLoginAttempts = table.Column<int>(type: "INTEGER", nullable: false),
                    LockoutEnd = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LastLoginAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    RefreshToken = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    RefreshTokenExpiresAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    PreferredLocale = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false, defaultValue: "zh-CN")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BackupHistories",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    PlanId = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    Type = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    StartTime = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EndTime = table.Column<DateTime>(type: "TEXT", nullable: true),
                    TotalSize = table.Column<long>(type: "INTEGER", nullable: false),
                    FileCount = table.Column<int>(type: "INTEGER", nullable: false),
                    ErrorMessage = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    BackupPath = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    VersionNumber = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BackupHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BackupHistories_BackupPlans_PlanId",
                        column: x => x.PlanId,
                        principalTable: "BackupPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ComposeEnvironments",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    ProjectId = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    Key = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                    Value = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                    IsSensitive = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ComposeEnvironments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ComposeEnvironments_ComposeProjects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "ComposeProjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ComposeVersions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    ProjectId = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    VersionNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    ComposeContent = table.Column<string>(type: "TEXT", nullable: false),
                    EnvSnapshot = table.Column<string>(type: "TEXT", maxLength: 10000, nullable: true),
                    ChangeSummary = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ComposeVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ComposeVersions_ComposeProjects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "ComposeProjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    UserId = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    Action = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    EntityType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    EntityId = table.Column<string>(type: "TEXT", maxLength: 36, nullable: true),
                    Details = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                    IpAddress = table.Column<string>(type: "TEXT", maxLength: 45, nullable: true),
                    UserAgent = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AuditLogs_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DownloadTasks",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                    Url = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    Type = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    TotalSize = table.Column<long>(type: "INTEGER", nullable: false),
                    DownloadedSize = table.Column<long>(type: "INTEGER", nullable: false),
                    SavePath = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    ErrorMessage = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    Seeds = table.Column<int>(type: "INTEGER", nullable: true),
                    Peers = table.Column<int>(type: "INTEGER", nullable: true),
                    Ratio = table.Column<double>(type: "REAL", nullable: true),
                    OwnerId = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DownloadTasks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DownloadTasks_Users_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FileItems",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                    Path = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    PhysicalPath = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    Size = table.Column<long>(type: "INTEGER", nullable: false),
                    MimeType = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Extension = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    IsDirectory = table.Column<bool>(type: "INTEGER", nullable: false),
                    ParentId = table.Column<string>(type: "TEXT", maxLength: 36, nullable: true),
                    OwnerId = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    ThumbnailPath = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FileItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FileItems_FileItems_ParentId",
                        column: x => x.ParentId,
                        principalTable: "FileItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FileItems_Users_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MediaDirectories",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    OwnerId = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Path = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    Type = table.Column<int>(type: "INTEGER", nullable: false),
                    IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    LastScannedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaDirectories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MediaDirectories_Users_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Persons",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    OwnerId = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    CoverPhotoId = table.Column<string>(type: "TEXT", maxLength: 36, nullable: true),
                    RepresentativeEmbedding = table.Column<string>(type: "TEXT", maxLength: 10000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Persons", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Persons_Users_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SearchHistories",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    UserId = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    Query = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                    ResultCount = table.Column<int>(type: "INTEGER", nullable: false),
                    SearchedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SearchHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SearchHistories_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StorageUsageHistory",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    UserId = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    StorageUsed = table.Column<long>(type: "INTEGER", nullable: false),
                    RecordedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StorageUsageHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StorageUsageHistory_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserPreferences",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    UserId = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    Theme = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    ColorMode = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Language = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    NotificationsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    EmailNotificationsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    DesktopNotificationsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    DefaultFileView = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    DefaultSortBy = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    DefaultSortOrder = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserPreferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserPreferences_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserQuotas",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    UserId = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    StorageLimit = table.Column<long>(type: "INTEGER", nullable: false),
                    StorageUsed = table.Column<long>(type: "INTEGER", nullable: false),
                    SingleFileLimit = table.Column<long>(type: "INTEGER", nullable: false),
                    FileCountLimit = table.Column<int>(type: "INTEGER", nullable: true),
                    UnlimitedStorage = table.Column<bool>(type: "INTEGER", nullable: false),
                    LastCalculatedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserQuotas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserQuotas_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FolderPermissions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    FolderId = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    UserId = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    Permission = table.Column<int>(type: "INTEGER", nullable: false),
                    GrantedBy = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FolderPermissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FolderPermissions_FileItems_FolderId",
                        column: x => x.FolderId,
                        principalTable: "FileItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FolderPermissions_Users_GrantedBy",
                        column: x => x.GrantedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FolderPermissions_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ImageEmbeddings",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    FileId = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    Embedding = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImageEmbeddings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ImageEmbeddings_FileItems_FileId",
                        column: x => x.FileId,
                        principalTable: "FileItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MediaMetadata",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    FileId = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    Type = table.Column<int>(type: "INTEGER", nullable: false),
                    Width = table.Column<int>(type: "INTEGER", nullable: true),
                    Height = table.Column<int>(type: "INTEGER", nullable: true),
                    Duration = table.Column<int>(type: "INTEGER", nullable: true),
                    TakenAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Location = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    Tags = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    Faces = table.Column<string>(type: "TEXT", maxLength: 10000, nullable: true),
                    IsProcessed = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaMetadata", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MediaMetadata_FileItems_FileId",
                        column: x => x.FileId,
                        principalTable: "FileItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Faces",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    PhotoId = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    PersonId = table.Column<string>(type: "TEXT", maxLength: 36, nullable: true),
                    X = table.Column<int>(type: "INTEGER", nullable: false),
                    Y = table.Column<int>(type: "INTEGER", nullable: false),
                    Width = table.Column<int>(type: "INTEGER", nullable: false),
                    Height = table.Column<int>(type: "INTEGER", nullable: false),
                    Confidence = table.Column<float>(type: "REAL", nullable: false),
                    Embedding = table.Column<string>(type: "TEXT", maxLength: 10000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Faces", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Faces_FileItems_PhotoId",
                        column: x => x.PhotoId,
                        principalTable: "FileItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Faces_Persons_PersonId",
                        column: x => x.PersonId,
                        principalTable: "Persons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.InsertData(
                table: "ComposeTemplates",
                columns: new[] { "Id", "Category", "ComposeContent", "CreatedAt", "DefaultEnv", "Description", "Icon", "Name", "Parameters", "UpdatedAt" },
                values: new object[,]
                {
                    { "template-gitea", "devtools", "services:\r\n  gitea:\r\n    image: gitea/gitea:${GITEA_VERSION:-latest}\r\n    container_name: ${PROJECT_NAME:-gitea}\r\n    ports:\r\n      - \"${HTTP_PORT:-3000}:3000\"\r\n      - \"${SSH_PORT:-2222}:22\"\r\n    environment:\r\n      USER_UID: 1000\r\n      USER_GID: 1000\r\n    volumes:\r\n      - ${DATA_DIR:-gitea_data}:/data\r\n      - /etc/timezone:/etc/timezone:ro\r\n      - /etc/localtime:/etc/localtime:ro\r\n    restart: unless-stopped\r\nvolumes:\r\n  gitea_data:", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "{\"GITEA_VERSION\":\"latest\",\"HTTP_PORT\":\"3000\",\"SSH_PORT\":\"2222\"}", "轻量级自托管 Git 服务", "gitea", "Gitea", "[{\"name\":\"GITEA_VERSION\",\"label\":\"Gitea 版本\",\"description\":\"Gitea 镜像版本\",\"defaultValue\":\"latest\",\"type\":\"text\"},{\"name\":\"HTTP_PORT\",\"label\":\"HTTP 端口\",\"description\":\"Web 界面端口\",\"defaultValue\":\"3000\",\"type\":\"port\"},{\"name\":\"SSH_PORT\",\"label\":\"SSH 端口\",\"description\":\"Git SSH 端口\",\"defaultValue\":\"2222\",\"type\":\"port\"}]", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "template-mysql", "database", "services:\r\n  mysql:\r\n    image: mysql:${MYSQL_VERSION:-8.0}\r\n    container_name: ${PROJECT_NAME:-mysql}\r\n    ports:\r\n      - \"${MYSQL_PORT:-3306}:3306\"\r\n    environment:\r\n      MYSQL_ROOT_PASSWORD: ${MYSQL_ROOT_PASSWORD}\r\n      MYSQL_DATABASE: ${MYSQL_DATABASE:-app}\r\n      MYSQL_USER: ${MYSQL_USER:-user}\r\n      MYSQL_PASSWORD: ${MYSQL_PASSWORD}\r\n    volumes:\r\n      - ${DATA_DIR:-mysql_data}:/var/lib/mysql\r\n    restart: unless-stopped\r\nvolumes:\r\n  mysql_data:", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "{\"MYSQL_VERSION\":\"8.0\",\"MYSQL_PORT\":\"3306\",\"MYSQL_DATABASE\":\"app\",\"MYSQL_USER\":\"user\"}", "流行的关系型数据库管理系统", "mysql", "MySQL", "[{\"name\":\"MYSQL_VERSION\",\"label\":\"MySQL 版本\",\"description\":\"MySQL 镜像版本\",\"defaultValue\":\"8.0\",\"type\":\"text\"},{\"name\":\"MYSQL_PORT\",\"label\":\"端口\",\"description\":\"MySQL 监听端口\",\"defaultValue\":\"3306\",\"type\":\"port\"},{\"name\":\"MYSQL_ROOT_PASSWORD\",\"label\":\"Root 密码\",\"description\":\"MySQL root 用户密码\",\"defaultValue\":\"\",\"type\":\"password\"},{\"name\":\"MYSQL_DATABASE\",\"label\":\"数据库名\",\"description\":\"默认创建的数据库\",\"defaultValue\":\"app\",\"type\":\"text\"},{\"name\":\"MYSQL_USER\",\"label\":\"用户名\",\"description\":\"默认创建的用户\",\"defaultValue\":\"user\",\"type\":\"text\"},{\"name\":\"MYSQL_PASSWORD\",\"label\":\"用户密码\",\"description\":\"默认用户的密码\",\"defaultValue\":\"\",\"type\":\"password\"}]", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "template-nextcloud", "platform", "services:\r\n  nextcloud:\r\n    image: nextcloud:${NC_VERSION:-latest}\r\n    container_name: ${PROJECT_NAME:-nextcloud}\r\n    ports:\r\n      - \"${NC_PORT:-8080}:80\"\r\n    environment:\r\n      MYSQL_HOST: db\r\n      MYSQL_DATABASE: ${DB_NAME:-nextcloud}\r\n      MYSQL_USER: ${DB_USER:-nextcloud}\r\n      MYSQL_PASSWORD: ${DB_PASSWORD}\r\n      NEXTCLOUD_ADMIN_USER: ${ADMIN_USER:-admin}\r\n      NEXTCLOUD_ADMIN_PASSWORD: ${ADMIN_PASSWORD}\r\n    volumes:\r\n      - ${NC_DATA:-nextcloud_data}:/var/www/html\r\n    depends_on:\r\n      - db\r\n    restart: unless-stopped\r\n  db:\r\n    image: mariadb:10\r\n    container_name: ${PROJECT_NAME:-nextcloud}_db\r\n    environment:\r\n      MYSQL_DATABASE: ${DB_NAME:-nextcloud}\r\n      MYSQL_USER: ${DB_USER:-nextcloud}\r\n      MYSQL_PASSWORD: ${DB_PASSWORD}\r\n      MYSQL_ROOT_PASSWORD: ${DB_ROOT_PASSWORD}\r\n    volumes:\r\n      - ${DB_DATA:-db_data}:/var/lib/mysql\r\n    restart: unless-stopped\r\nvolumes:\r\n  nextcloud_data:\r\n  db_data:", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "{\"NC_VERSION\":\"latest\",\"NC_PORT\":\"8080\",\"DB_NAME\":\"nextcloud\",\"DB_USER\":\"nextcloud\",\"ADMIN_USER\":\"admin\"}", "私有云存储和协作平台", "nextcloud", "Nextcloud", "[{\"name\":\"NC_VERSION\",\"label\":\"Nextcloud 版本\",\"description\":\"Nextcloud 镜像版本\",\"defaultValue\":\"latest\",\"type\":\"text\"},{\"name\":\"NC_PORT\",\"label\":\"端口\",\"description\":\"Nextcloud 访问端口\",\"defaultValue\":\"8080\",\"type\":\"port\"},{\"name\":\"ADMIN_USER\",\"label\":\"管理员用户\",\"description\":\"Nextcloud 管理员用户名\",\"defaultValue\":\"admin\",\"type\":\"text\"},{\"name\":\"ADMIN_PASSWORD\",\"label\":\"管理员密码\",\"description\":\"Nextcloud 管理员密码\",\"defaultValue\":\"\",\"type\":\"password\"},{\"name\":\"DB_USER\",\"label\":\"数据库用户\",\"description\":\"MariaDB 用户名\",\"defaultValue\":\"nextcloud\",\"type\":\"text\"},{\"name\":\"DB_PASSWORD\",\"label\":\"数据库密码\",\"description\":\"MariaDB 用户密码\",\"defaultValue\":\"\",\"type\":\"password\"},{\"name\":\"DB_ROOT_PASSWORD\",\"label\":\"Root 密码\",\"description\":\"MariaDB root 密码\",\"defaultValue\":\"\",\"type\":\"password\"}]", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "template-nginx", "webserver", "services:\r\n  nginx:\r\n    image: nginx:${NGINX_VERSION:-latest}\r\n    container_name: ${PROJECT_NAME:-nginx}\r\n    ports:\r\n      - \"${HTTP_PORT:-80}:80\"\r\n      - \"${HTTPS_PORT:-443}:443\"\r\n    volumes:\r\n      - ${DATA_DIR:-./html}:/usr/share/nginx/html:ro\r\n      - ${CONFIG_DIR:-./conf.d}:/etc/nginx/conf.d:ro\r\n    restart: unless-stopped", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "{\"NGINX_VERSION\":\"latest\",\"HTTP_PORT\":\"80\",\"HTTPS_PORT\":\"443\"}", "高性能 Web 服务器和反向代理", "nginx", "Nginx", "[{\"name\":\"NGINX_VERSION\",\"label\":\"Nginx 版本\",\"description\":\"Nginx 镜像版本\",\"defaultValue\":\"latest\",\"type\":\"text\"},{\"name\":\"HTTP_PORT\",\"label\":\"HTTP 端口\",\"description\":\"HTTP 监听端口\",\"defaultValue\":\"80\",\"type\":\"port\"},{\"name\":\"HTTPS_PORT\",\"label\":\"HTTPS 端口\",\"description\":\"HTTPS 监听端口\",\"defaultValue\":\"443\",\"type\":\"port\"},{\"name\":\"DATA_DIR\",\"label\":\"网站目录\",\"description\":\"网站文件存放目录\",\"defaultValue\":\"./html\",\"type\":\"text\"}]", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "template-portainer", "devtools", "services:\r\n  portainer:\r\n    image: portainer/portainer-ce:${PORTAINER_VERSION:-latest}\r\n    container_name: ${PROJECT_NAME:-portainer}\r\n    ports:\r\n      - \"${HTTP_PORT:-9000}:9000\"\r\n      - \"${HTTPS_PORT:-9443}:9443\"\r\n    volumes:\r\n      - /var/run/docker.sock:/var/run/docker.sock\r\n      - ${DATA_DIR:-portainer_data}:/data\r\n    restart: unless-stopped\r\nvolumes:\r\n  portainer_data:", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "{\"PORTAINER_VERSION\":\"latest\",\"HTTP_PORT\":\"9000\",\"HTTPS_PORT\":\"9443\"}", "Docker 容器管理 Web 界面", "portainer", "Portainer", "[{\"name\":\"PORTAINER_VERSION\",\"label\":\"Portainer 版本\",\"description\":\"Portainer 镜像版本\",\"defaultValue\":\"latest\",\"type\":\"text\"},{\"name\":\"HTTP_PORT\",\"label\":\"HTTP 端口\",\"description\":\"Web 界面 HTTP 端口\",\"defaultValue\":\"9000\",\"type\":\"port\"},{\"name\":\"HTTPS_PORT\",\"label\":\"HTTPS 端口\",\"description\":\"Web 界面 HTTPS 端口\",\"defaultValue\":\"9443\",\"type\":\"port\"}]", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "template-postgresql", "database", "services:\r\n  postgres:\r\n    image: postgres:${POSTGRES_VERSION:-16-alpine}\r\n    container_name: ${PROJECT_NAME:-postgres}\r\n    ports:\r\n      - \"${POSTGRES_PORT:-5432}:5432\"\r\n    environment:\r\n      POSTGRES_DB: ${POSTGRES_DB:-app}\r\n      POSTGRES_USER: ${POSTGRES_USER:-postgres}\r\n      POSTGRES_PASSWORD: ${POSTGRES_PASSWORD}\r\n    volumes:\r\n      - ${DATA_DIR:-postgres_data}:/var/lib/postgresql/data\r\n    restart: unless-stopped\r\nvolumes:\r\n  postgres_data:", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "{\"POSTGRES_VERSION\":\"16-alpine\",\"POSTGRES_PORT\":\"5432\",\"POSTGRES_DB\":\"app\",\"POSTGRES_USER\":\"postgres\"}", "强大的开源对象关系型数据库", "postgresql", "PostgreSQL", "[{\"name\":\"POSTGRES_VERSION\",\"label\":\"PostgreSQL 版本\",\"description\":\"PostgreSQL 镜像版本\",\"defaultValue\":\"16-alpine\",\"type\":\"text\"},{\"name\":\"POSTGRES_PORT\",\"label\":\"端口\",\"description\":\"PostgreSQL 监听端口\",\"defaultValue\":\"5432\",\"type\":\"port\"},{\"name\":\"POSTGRES_DB\",\"label\":\"数据库名\",\"description\":\"默认创建的数据库\",\"defaultValue\":\"app\",\"type\":\"text\"},{\"name\":\"POSTGRES_USER\",\"label\":\"用户名\",\"description\":\"数据库管理员用户名\",\"defaultValue\":\"postgres\",\"type\":\"text\"},{\"name\":\"POSTGRES_PASSWORD\",\"label\":\"密码\",\"description\":\"数据库管理员密码\",\"defaultValue\":\"\",\"type\":\"password\"}]", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "template-redis", "database", "services:\r\n  redis:\r\n    image: redis:${REDIS_VERSION:-7-alpine}\r\n    container_name: ${PROJECT_NAME:-redis}\r\n    ports:\r\n      - \"${REDIS_PORT:-6379}:6379\"\r\n    command: redis-server --requirepass ${REDIS_PASSWORD:-}\r\n    volumes:\r\n      - ${DATA_DIR:-redis_data}:/data\r\n    restart: unless-stopped\r\nvolumes:\r\n  redis_data:", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "{\"REDIS_VERSION\":\"7-alpine\",\"REDIS_PORT\":\"6379\"}", "高性能内存数据库和缓存", "redis", "Redis", "[{\"name\":\"REDIS_VERSION\",\"label\":\"Redis 版本\",\"description\":\"Redis 镜像版本\",\"defaultValue\":\"7-alpine\",\"type\":\"text\"},{\"name\":\"REDIS_PORT\",\"label\":\"端口\",\"description\":\"Redis 监听端口\",\"defaultValue\":\"6379\",\"type\":\"port\"},{\"name\":\"REDIS_PASSWORD\",\"label\":\"密码\",\"description\":\"Redis 访问密码（可选）\",\"defaultValue\":\"\",\"type\":\"password\"}]", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "template-wordpress", "platform", "services:\r\n  wordpress:\r\n    image: wordpress:${WP_VERSION:-latest}\r\n    container_name: ${PROJECT_NAME:-wordpress}\r\n    ports:\r\n      - \"${WP_PORT:-8080}:80\"\r\n    environment:\r\n      WORDPRESS_DB_HOST: db\r\n      WORDPRESS_DB_USER: ${DB_USER:-wordpress}\r\n      WORDPRESS_DB_PASSWORD: ${DB_PASSWORD}\r\n      WORDPRESS_DB_NAME: ${DB_NAME:-wordpress}\r\n    volumes:\r\n      - ${WP_DATA:-wp_data}:/var/www/html\r\n    depends_on:\r\n      - db\r\n    restart: unless-stopped\r\n  db:\r\n    image: mysql:8.0\r\n    container_name: ${PROJECT_NAME:-wordpress}_db\r\n    environment:\r\n      MYSQL_DATABASE: ${DB_NAME:-wordpress}\r\n      MYSQL_USER: ${DB_USER:-wordpress}\r\n      MYSQL_PASSWORD: ${DB_PASSWORD}\r\n      MYSQL_ROOT_PASSWORD: ${DB_ROOT_PASSWORD}\r\n    volumes:\r\n      - ${DB_DATA:-db_data}:/var/lib/mysql\r\n    restart: unless-stopped\r\nvolumes:\r\n  wp_data:\r\n  db_data:", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "{\"WP_VERSION\":\"latest\",\"WP_PORT\":\"8080\",\"DB_USER\":\"wordpress\",\"DB_NAME\":\"wordpress\"}", "流行的内容管理系统和博客平台", "wordpress", "WordPress", "[{\"name\":\"WP_VERSION\",\"label\":\"WordPress 版本\",\"description\":\"WordPress 镜像版本\",\"defaultValue\":\"latest\",\"type\":\"text\"},{\"name\":\"WP_PORT\",\"label\":\"端口\",\"description\":\"WordPress 访问端口\",\"defaultValue\":\"8080\",\"type\":\"port\"},{\"name\":\"DB_USER\",\"label\":\"数据库用户\",\"description\":\"MySQL 用户名\",\"defaultValue\":\"wordpress\",\"type\":\"text\"},{\"name\":\"DB_PASSWORD\",\"label\":\"数据库密码\",\"description\":\"MySQL 用户密码\",\"defaultValue\":\"\",\"type\":\"password\"},{\"name\":\"DB_ROOT_PASSWORD\",\"label\":\"Root 密码\",\"description\":\"MySQL root 密码\",\"defaultValue\":\"\",\"type\":\"password\"},{\"name\":\"DB_NAME\",\"label\":\"数据库名\",\"description\":\"WordPress 数据库名\",\"defaultValue\":\"wordpress\",\"type\":\"text\"}]", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) }
                });

            migrationBuilder.InsertData(
                table: "Roles",
                columns: new[] { "Id", "CreatedAt", "DefaultSingleFileLimit", "DefaultStorageLimit", "Description", "DisplayName", "IsSystem", "Name", "Permissions", "UpdatedAt" },
                values: new object[,]
                {
                    { "role-admin", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), -1L, -1L, "系统管理员，拥有所有权限", "管理员", true, "Admin", -1L, new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "role-guest", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 104857600L, 1073741824L, "访客用户，只读权限", "访客", true, "Guest", 17L, new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "role-power", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 10737418240L, 536870912000L, "高级用户，拥有大部分功能权限", "高级用户", true, "Power", 2047L, new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { "role-user", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 2147483648L, 107374182400L, "普通用户，基本功能权限", "普通用户", true, "User", 543L, new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_Action",
                table: "AuditLogs",
                column: "Action");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_CreatedAt",
                table: "AuditLogs",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_EntityType_EntityId",
                table: "AuditLogs",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_UserId",
                table: "AuditLogs",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_UserId_CreatedAt",
                table: "AuditLogs",
                columns: new[] { "UserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_BackupHistories_PlanId",
                table: "BackupHistories",
                column: "PlanId");

            migrationBuilder.CreateIndex(
                name: "IX_BackupHistories_StartTime",
                table: "BackupHistories",
                column: "StartTime");

            migrationBuilder.CreateIndex(
                name: "IX_BackupHistories_Status",
                table: "BackupHistories",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_BackupPlans_CreatedBy",
                table: "BackupPlans",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_BackupPlans_IsEnabled",
                table: "BackupPlans",
                column: "IsEnabled");

            migrationBuilder.CreateIndex(
                name: "IX_BackupPlans_NextRunTime",
                table: "BackupPlans",
                column: "NextRunTime");

            migrationBuilder.CreateIndex(
                name: "IX_ComposeEnvironments_ProjectId",
                table: "ComposeEnvironments",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_ComposeEnvironments_ProjectId_Key",
                table: "ComposeEnvironments",
                columns: new[] { "ProjectId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ComposeProjects_CreatedAt",
                table: "ComposeProjects",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ComposeProjects_Name",
                table: "ComposeProjects",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ComposeProjects_Status",
                table: "ComposeProjects",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ComposeTemplates_Category",
                table: "ComposeTemplates",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_ComposeTemplates_Name",
                table: "ComposeTemplates",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ComposeVersions_ProjectId",
                table: "ComposeVersions",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_ComposeVersions_ProjectId_VersionNumber",
                table: "ComposeVersions",
                columns: new[] { "ProjectId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DownloadTasks_CreatedAt",
                table: "DownloadTasks",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_DownloadTasks_OwnerId",
                table: "DownloadTasks",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_DownloadTasks_Status",
                table: "DownloadTasks",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_Faces_PersonId",
                table: "Faces",
                column: "PersonId");

            migrationBuilder.CreateIndex(
                name: "IX_Faces_PhotoId",
                table: "Faces",
                column: "PhotoId");

            migrationBuilder.CreateIndex(
                name: "IX_FileItems_IsDeleted",
                table: "FileItems",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_FileItems_OwnerId",
                table: "FileItems",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_FileItems_OwnerId_ParentId_IsDeleted",
                table: "FileItems",
                columns: new[] { "OwnerId", "ParentId", "IsDeleted" });

            migrationBuilder.CreateIndex(
                name: "IX_FileItems_OwnerId_Path",
                table: "FileItems",
                columns: new[] { "OwnerId", "Path" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FileItems_ParentId",
                table: "FileItems",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_FileItems_Path",
                table: "FileItems",
                column: "Path");

            migrationBuilder.CreateIndex(
                name: "IX_FolderPermissions_FolderId",
                table: "FolderPermissions",
                column: "FolderId");

            migrationBuilder.CreateIndex(
                name: "IX_FolderPermissions_FolderId_UserId",
                table: "FolderPermissions",
                columns: new[] { "FolderId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FolderPermissions_GrantedBy",
                table: "FolderPermissions",
                column: "GrantedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FolderPermissions_UserId",
                table: "FolderPermissions",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ImageEmbeddings_FileId",
                table: "ImageEmbeddings",
                column: "FileId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MediaDirectories_IsEnabled",
                table: "MediaDirectories",
                column: "IsEnabled");

            migrationBuilder.CreateIndex(
                name: "IX_MediaDirectories_OwnerId",
                table: "MediaDirectories",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaDirectories_OwnerId_Path",
                table: "MediaDirectories",
                columns: new[] { "OwnerId", "Path" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MediaMetadata_FileId",
                table: "MediaMetadata",
                column: "FileId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MediaMetadata_IsProcessed",
                table: "MediaMetadata",
                column: "IsProcessed");

            migrationBuilder.CreateIndex(
                name: "IX_MediaMetadata_TakenAt",
                table: "MediaMetadata",
                column: "TakenAt");

            migrationBuilder.CreateIndex(
                name: "IX_MediaMetadata_Type",
                table: "MediaMetadata",
                column: "Type");

            migrationBuilder.CreateIndex(
                name: "IX_Persons_Name",
                table: "Persons",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_Persons_OwnerId",
                table: "Persons",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_Name",
                table: "Roles",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SearchHistories_SearchedAt",
                table: "SearchHistories",
                column: "SearchedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SearchHistories_UserId",
                table: "SearchHistories",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_SearchHistories_UserId_Query",
                table: "SearchHistories",
                columns: new[] { "UserId", "Query" });

            migrationBuilder.CreateIndex(
                name: "IX_ShareLinks_ExpiresAt",
                table: "ShareLinks",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_ShareLinks_Token",
                table: "ShareLinks",
                column: "Token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StorageUsageHistory_RecordedAt",
                table: "StorageUsageHistory",
                column: "RecordedAt");

            migrationBuilder.CreateIndex(
                name: "IX_StorageUsageHistory_UserId",
                table: "StorageUsageHistory",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_StorageUsageHistory_UserId_RecordedAt",
                table: "StorageUsageHistory",
                columns: new[] { "UserId", "RecordedAt" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SystemSettings_Category",
                table: "SystemSettings",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_SystemSettings_Key",
                table: "SystemSettings",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserPreferences_UserId",
                table: "UserPreferences",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserQuotas_StorageUsed",
                table: "UserQuotas",
                column: "StorageUsed");

            migrationBuilder.CreateIndex(
                name: "IX_UserQuotas_UserId",
                table: "UserQuotas",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_Username",
                table: "Users",
                column: "Username",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuditLogs");

            migrationBuilder.DropTable(
                name: "BackupHistories");

            migrationBuilder.DropTable(
                name: "ComposeEnvironments");

            migrationBuilder.DropTable(
                name: "ComposeTemplates");

            migrationBuilder.DropTable(
                name: "ComposeVersions");

            migrationBuilder.DropTable(
                name: "DownloadTasks");

            migrationBuilder.DropTable(
                name: "Faces");

            migrationBuilder.DropTable(
                name: "FolderPermissions");

            migrationBuilder.DropTable(
                name: "ImageEmbeddings");

            migrationBuilder.DropTable(
                name: "MediaDirectories");

            migrationBuilder.DropTable(
                name: "MediaMetadata");

            migrationBuilder.DropTable(
                name: "Roles");

            migrationBuilder.DropTable(
                name: "SearchHistories");

            migrationBuilder.DropTable(
                name: "ShareLinks");

            migrationBuilder.DropTable(
                name: "StorageUsageHistory");

            migrationBuilder.DropTable(
                name: "SystemSettings");

            migrationBuilder.DropTable(
                name: "UserPreferences");

            migrationBuilder.DropTable(
                name: "UserQuotas");

            migrationBuilder.DropTable(
                name: "BackupPlans");

            migrationBuilder.DropTable(
                name: "ComposeProjects");

            migrationBuilder.DropTable(
                name: "Persons");

            migrationBuilder.DropTable(
                name: "FileItems");

            migrationBuilder.DropTable(
                name: "Users");
        }
    }
}
