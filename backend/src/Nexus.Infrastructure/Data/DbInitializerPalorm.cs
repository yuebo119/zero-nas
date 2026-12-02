using System.Reflection;
using System.Runtime.CompilerServices;
using Nexus.Core.Entities;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// PalORM 版数据库初始化（schema 所有权在 PalORM）。
/// 流程：MigrateAsync 建缺失表与索引（幂等）→ PRAGMA table_info 差集补齐缺列
/// （MigrateAsync 保守语义：已存在表不 ALTER，探针三实证）→ 种子数据。
/// </summary>
public static class DbInitializerPalorm
{
    /// <summary>
    /// PalORM 映射的实体类型。
    /// AlbumPhoto 是复合主键，PalORM 不支持（PALORM019），不做映射也不在列；
    /// 该表由 ExtraTablesDdl 显式 DDL 创建（含索引）。
    /// 其余全部 [Table] 实体按程序集自动发现——手工清单曾漏过
    /// Notification/Snapshot/WebAuthnCredential/ShareLinkFile 四个，
    /// 漏一个实体，该表将来加列时存量库不会 ALTER 补齐（FileItems 列序漂移同款事故）。
    /// </summary>
    private static readonly Type[] PalormEntityTypes = DiscoverTableEntities();

    private static Type[] DiscoverTableEntities()
    {
        var coreAssembly = typeof(User).Assembly;
        return [.. coreAssembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && t.GetCustomAttribute<TableAttribute>() != null)
            .OrderBy(t => t.Name, StringComparer.Ordinal)];
    }

    /// <summary>
    /// 初始化数据库：建表 + 缺列补齐 + 种子数据
    /// </summary>
    public static async Task InitializeAsync(DataSession<SqliteProvider> db)
    {
        // 0. PalORM 不映射的表的显式 DDL（复合主键表；顺带修复 AlbumPhotos
        //    从未被任何初始化路径创建的问题）
        foreach (var ddl in ExtraTablesDdl)
        {
            await db.ExecuteAsync(FormattableStringFactory.Create(ddl));
        }

        // 1. 建缺失表与索引（幂等；已存在表不动）
        await db.MigrateAsync();

        // 2. 缺列补齐（必须先于任何读取，缺列时读写都抛错，探针三实证）
        await FillMissingColumnsAsync(db);
        await db.ExecuteAsync(FormattableStringFactory.Create(
            "UPDATE UserQuotas SET ReservedBytes = 0 WHERE ReservedBytes IS NULL"));

        // 3. 种子数据
        await SeedRolesAsync(db);
        await SeedComposeTemplatesAsync(db);
    }

    /// <summary>
    /// PalORM 实体映射之外的表的 DDL。
    /// AlbumPhotos：AlbumPhoto 复合主键不映射（PALORM019），历史上从未被任何初始化
    /// 路径创建，必须显式建。ShareLinkFiles：ShareLinkFile 单键可映射、MigrateAsync
    /// 会建，这里保留 IF NOT EXISTS 作兜底（列与实体一致）。
    /// </summary>
    private static readonly string[] ExtraTablesDdl =
    [
        "CREATE TABLE IF NOT EXISTS AlbumPhotos (AlbumId TEXT NOT NULL, PhotoId TEXT NOT NULL, " +
            "SortOrder INTEGER NOT NULL DEFAULT 0, AddedAt TEXT NOT NULL, PRIMARY KEY (AlbumId, PhotoId))",
        "CREATE INDEX IF NOT EXISTS IX_AlbumPhotos_PhotoId ON AlbumPhotos(PhotoId)",
        "CREATE TABLE IF NOT EXISTS ShareLinkFiles (Id TEXT NOT NULL PRIMARY KEY, ShareLinkId TEXT NOT NULL, " +
            "FileId TEXT NOT NULL, SortOrder INTEGER NOT NULL DEFAULT 0, AddedAt TEXT NOT NULL)",
        "CREATE INDEX IF NOT EXISTS IX_ShareLinkFiles_ShareLinkId ON ShareLinkFiles(ShareLinkId)",
        "CREATE INDEX IF NOT EXISTS IX_ShareLinkFiles_FileId ON ShareLinkFiles(FileId)"
    ];

    /// <summary>
    /// PRAGMA table_info 差集 + ALTER 补齐缺列。
    /// 期望列集合按 PalORM 映射约定反射推导（[Column] 名优先，否则属性名；
    /// [NotMapped] 跳过），避免 25 张表的列清单重复维护。
    /// </summary>
    private static async Task FillMissingColumnsAsync(DataSession<SqliteProvider> db)
    {
        foreach (var type in PalormEntityTypes)
        {
            var tableAttr = type.GetCustomAttribute<TableAttribute>();
            if (tableAttr == null) continue;

            var table = tableAttr.Name;
            var expected = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.GetCustomAttribute<NotMappedAttribute>() == null)
                .Select(p => (
                    Name: p.GetCustomAttribute<ColumnAttribute>()?.Name ?? p.Name,
                    Type: p.PropertyType))
                .ToList();

            var actual = await GetColumnsAsync(db, table);
            if (actual.Count == 0) continue; // 表不存在（MigrateAsync 应已建）

            var missing = expected.Where(e => !actual.Contains(e.Name, StringComparer.OrdinalIgnoreCase)).ToList();
            foreach (var column in missing)
            {
                var ddl = $"ALTER TABLE {table} ADD COLUMN {column.Name} {MapToSqliteType(column.Type)}";
                await db.ExecuteAsync(FormattableStringFactory.Create(ddl));
                Console.WriteLine($"[DbInitializer] 补列: {table}.{column.Name}");
            }
        }
    }

    private static async Task<List<string>> GetColumnsAsync(DataSession<SqliteProvider> db, string table)
    {
        // 注意：单属性 [Projection] DTO 按位置映射（探针三实证），
        // PRAGMA table_info 直接查会把 cid 当 Name；改用 pragma_table_info
        // 表值函数并只取 name 一列。表名来自实体特性（非用户输入）。
        var rows = await db.QueryAsync<ColumnNameProjection>(
            FormattableStringFactory.Create(
                "SELECT name AS Name FROM pragma_table_info('" + table + "')", []));
        return [.. rows.Select(r => r.Name)];
    }

    /// <summary>
    /// C# 类型到 SQLite 列类型（SQLite 动态类型，仅供可读性）
    /// </summary>
    private static string MapToSqliteType(Type type)
    {
        var underlying = Nullable.GetUnderlyingType(type) ?? type;
        if (underlying == typeof(string) || underlying == typeof(Guid)) return "TEXT";
        if (underlying == typeof(bool)) return "INTEGER";
        if (underlying == typeof(long) || underlying == typeof(int) || underlying == typeof(short) || underlying == typeof(byte)) return "INTEGER";
        if (underlying == typeof(double) || underlying == typeof(float) || underlying == typeof(decimal)) return "REAL";
        if (underlying == typeof(DateTime) || underlying == typeof(DateTimeOffset)) return "TEXT";
        return "TEXT";
    }

    // ============ 种子数据 ============

    private static async Task SeedRolesAsync(DataSession<SqliteProvider> db)
    {
        if (await db.CountAsync<Role>(FormattableStringFactory.Create("1 = 1", [])) > 0) return;

        var now = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var roles = new List<Role>
        {
            new() { Id = "role-admin", Name = "Admin", DisplayName = "管理员", Description = "系统管理员，拥有所有权限", Permissions = FeaturePermission.AdminAll, DefaultStorageLimit = -1, DefaultSingleFileLimit = -1, IsSystem = true, CreatedAt = now, UpdatedAt = now },
            new() { Id = "role-power", Name = "Power", DisplayName = "高级用户", Description = "高级用户，拥有大部分功能权限", Permissions = FeaturePermission.PowerUser, DefaultStorageLimit = 536870912000, DefaultSingleFileLimit = 10737418240, IsSystem = true, CreatedAt = now, UpdatedAt = now },
            new() { Id = "role-user", Name = "User", DisplayName = "普通用户", Description = "普通用户，基本功能权限", Permissions = FeaturePermission.StandardUser, DefaultStorageLimit = 107374182400, DefaultSingleFileLimit = 2147483648, IsSystem = true, CreatedAt = now, UpdatedAt = now },
            new() { Id = "role-guest", Name = "Guest", DisplayName = "访客", Description = "访客用户，只读权限", Permissions = FeaturePermission.GuestUser, DefaultStorageLimit = 1073741824, DefaultSingleFileLimit = 104857600, IsSystem = true, CreatedAt = now, UpdatedAt = now }
        };

        await db.BulkInsertAsync(roles, 100);
    }

    private static async Task SeedComposeTemplatesAsync(DataSession<SqliteProvider> db)
    {
        if (await db.CountAsync<ComposeTemplate>(FormattableStringFactory.Create("1 = 1", [])) > 0) return;

        var now = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var templates = new List<ComposeTemplate>
        {
            new() { Id = "template-nginx", Name = "Nginx", Description = "高性能 Web 服务器和反向代理", Category = "webserver", Icon = "nginx",
                ComposeContent = "services:\n  nginx:\n    image: nginx:${NGINX_VERSION:-latest}\n    container_name: ${PROJECT_NAME:-nginx}\n    ports:\n      - \"${HTTP_PORT:-80}:80\"\n      - \"${HTTPS_PORT:-443}:443\"\n    volumes:\n      - ${DATA_DIR:-./html}:/usr/share/nginx/html:ro\n      - ${CONFIG_DIR:-./conf.d}:/etc/nginx/conf.d:ro\n    restart: unless-stopped\n",
                DefaultEnv = "{\"NGINX_VERSION\":\"latest\",\"HTTP_PORT\":\"80\",\"HTTPS_PORT\":\"443\"}",
                Parameters = "[{\"name\":\"NGINX_VERSION\",\"label\":\"Nginx 版本\",\"description\":\"Nginx 镜像版本\",\"defaultValue\":\"latest\",\"type\":\"text\"},{\"name\":\"HTTP_PORT\",\"label\":\"HTTP 端口\",\"description\":\"HTTP 监听端口\",\"defaultValue\":\"80\",\"type\":\"port\"},{\"name\":\"HTTPS_PORT\",\"label\":\"HTTPS 端口\",\"description\":\"HTTPS 监听端口\",\"defaultValue\":\"443\",\"type\":\"port\"},{\"name\":\"DATA_DIR\",\"label\":\"网站目录\",\"description\":\"网站文件存放目录\",\"defaultValue\":\"./html\",\"type\":\"text\"}]",
                CreatedAt = now, UpdatedAt = now },
            new() { Id = "template-mysql", Name = "MySQL", Description = "流行的关系型数据库管理系统", Category = "database", Icon = "mysql",
                ComposeContent = "services:\n  mysql:\n    image: mysql:8.0\n    container_name: ${PROJECT_NAME:-mysql}\n    ports:\n      - \"${MYSQL_PORT:-3306}:3306\"\n    environment:\n      MYSQL_ROOT_PASSWORD: ${MYSQL_ROOT_PASSWORD}\n      MYSQL_DATABASE: ${MYSQL_DATABASE:-app}\n      MYSQL_USER: ${MYSQL_USER:-user}\n      MYSQL_PASSWORD: ${MYSQL_PASSWORD}\n    volumes:\n      - ${DATA_DIR:-mysql_data}:/var/lib/mysql\n    restart: unless-stopped\nvolumes:\n  mysql_data:\n",
                DefaultEnv = "{\"MYSQL_VERSION\":\"8.0\",\"MYSQL_PORT\":\"3306\",\"MYSQL_DATABASE\":\"app\",\"MYSQL_USER\":\"user\"}",
                Parameters = "[{\"name\":\"MYSQL_PORT\",\"label\":\"MySQL 端口\",\"description\":\"MySQL 监听端口\",\"defaultValue\":\"3306\",\"type\":\"port\"},{\"name\":\"MYSQL_ROOT_PASSWORD\",\"label\":\"Root 密码\",\"description\":\"MySQL root 用户密码\",\"defaultValue\":\"\",\"type\":\"password\"},{\"name\":\"MYSQL_DATABASE\",\"label\":\"数据库名\",\"description\":\"默认创建的数据库\",\"defaultValue\":\"app\",\"type\":\"text\"},{\"name\":\"MYSQL_USER\",\"label\":\"用户名\",\"description\":\"MySQL 用户名\",\"defaultValue\":\"user\",\"type\":\"text\"},{\"name\":\"MYSQL_PASSWORD\",\"label\":\"用户密码\",\"description\":\"MySQL 用户密码\",\"defaultValue\":\"\",\"type\":\"password\"}]",
                CreatedAt = now, UpdatedAt = now },
            new() { Id = "template-redis", Name = "Redis", Description = "高性能内存数据库和缓存", Category = "database", Icon = "redis",
                ComposeContent = "services:\n  redis:\n    image: redis:7-alpine\n    container_name: ${PROJECT_NAME:-redis}\n    ports:\n      - \"${REDIS_PORT:-6379}:6379\"\n    command: redis-server --requirepass ${REDIS_PASSWORD:-}\n    volumes:\n      - ${DATA_DIR:-redis_data}:/data\n    restart: unless-stopped\nvolumes:\n  redis_data:\n",
                DefaultEnv = "{\"REDIS_VERSION\":\"7-alpine\",\"REDIS_PORT\":\"6379\"}",
                Parameters = "[{\"name\":\"REDIS_PORT\",\"label\":\"Redis 端口\",\"description\":\"Redis 监听端口\",\"defaultValue\":\"6379\",\"type\":\"port\"},{\"name\":\"REDIS_PASSWORD\",\"label\":\"访问密码\",\"description\":\"Redis 访问密码（可选）\",\"defaultValue\":\"\",\"type\":\"password\"}]",
                CreatedAt = now, UpdatedAt = now },
            new() { Id = "template-postgresql", Name = "PostgreSQL", Description = "强大的开源对象关系型数据库", Category = "database", Icon = "postgresql",
                ComposeContent = "services:\n  postgres:\n    image: postgres:16-alpine\n    container_name: ${PROJECT_NAME:-postgres}\n    ports:\n      - \"${POSTGRES_PORT:-5432}:5432\"\n    environment:\n      POSTGRES_DB: ${POSTGRES_DB:-app}\n      POSTGRES_USER: ${POSTGRES_USER:-postgres}\n      POSTGRES_PASSWORD: ${POSTGRES_PASSWORD}\n    volumes:\n      - ${DATA_DIR:-postgres_data}:/var/lib/postgresql/data\n    restart: unless-stopped\nvolumes:\n  postgres_data:\n",
                DefaultEnv = "{\"POSTGRES_VERSION\":\"16-alpine\",\"POSTGRES_PORT\":\"5432\",\"POSTGRES_DB\":\"app\",\"POSTGRES_USER\":\"postgres\"}",
                Parameters = "[{\"name\":\"POSTGRES_PORT\",\"label\":\"PostgreSQL 端口\",\"description\":\"PostgreSQL 监听端口\",\"defaultValue\":\"5432\",\"type\":\"port\"},{\"name\":\"POSTGRES_DB\",\"label\":\"数据库名\",\"description\":\"默认创建的数据库\",\"defaultValue\":\"app\",\"type\":\"text\"},{\"name\":\"POSTGRES_USER\",\"label\":\"用户名\",\"description\":\"PostgreSQL 用户名\",\"defaultValue\":\"postgres\",\"type\":\"text\"},{\"name\":\"POSTGRES_PASSWORD\",\"label\":\"用户密码\",\"description\":\"PostgreSQL 用户密码\",\"defaultValue\":\"\",\"type\":\"password\"}]",
                CreatedAt = now, UpdatedAt = now },
            new() { Id = "template-wordpress", Name = "WordPress", Description = "流行的内容管理系统和博客平台", Category = "platform", Icon = "wordpress",
                ComposeContent = "services:\n  wordpress:\n    image: wordpress:${WP_VERSION:-latest}\n    container_name: ${PROJECT_NAME:-wordpress}\n    ports:\n      - \"${WP_PORT:-8080}:80\"\n    environment:\n      WORDPRESS_DB_HOST: db\n      WORDPRESS_DB_USER: ${DB_USER:-wordpress}\n      WORDPRESS_DB_PASSWORD: ${DB_PASSWORD}\n      WORDPRESS_DB_NAME: ${DB_NAME:-wordpress}\n    volumes:\n      - ${WP_DATA:-wp_data}:/var/www/html\n    depends_on:\n      - db\n    restart: unless-stopped\n  db:\n    image: mysql:8.0\n    container_name: ${PROJECT_NAME:-wordpress}_db\n    environment:\n      MYSQL_DATABASE: ${DB_NAME:-wordpress}\n      MYSQL_USER: ${DB_USER:-wordpress}\n      MYSQL_PASSWORD: ${DB_PASSWORD}\n      MYSQL_ROOT_PASSWORD: ${DB_ROOT_PASSWORD}\n    volumes:\n      - ${DB_DATA:-db_data}:/var/lib/mysql\n    restart: unless-stopped\nvolumes:\n  wp_data:\n  db_data:\n",
                DefaultEnv = "{\"WP_VERSION\":\"latest\",\"WP_PORT\":\"8080\",\"DB_USER\":\"wordpress\",\"DB_NAME\":\"wordpress\"}",
                Parameters = "[{\"name\":\"WP_PORT\",\"label\":\"WordPress 端口\",\"description\":\"WordPress 访问端口\",\"defaultValue\":\"8080\",\"type\":\"port\"},{\"name\":\"DB_PASSWORD\",\"label\":\"数据库密码\",\"description\":\"MySQL 用户密码\",\"defaultValue\":\"\",\"type\":\"password\"},{\"name\":\"DB_ROOT_PASSWORD\",\"label\":\"Root 密码\",\"description\":\"MySQL root 密码\",\"defaultValue\":\"\",\"type\":\"password\"},{\"name\":\"DB_NAME\",\"label\":\"数据库名\",\"description\":\"WordPress 数据库名\",\"defaultValue\":\"wordpress\",\"type\":\"text\"}]",
                CreatedAt = now, UpdatedAt = now },
            new() { Id = "template-gitea", Name = "Gitea", Description = "轻量级自托管 Git 服务", Category = "devtools", Icon = "gitea",
                ComposeContent = "services:\n  gitea:\n    image: gitea/gitea:${GITEA_VERSION:-latest}\n    container_name: ${PROJECT_NAME:-gitea}\n    ports:\n      - \"${HTTP_PORT:-3000}:3000\"\n      - \"${SSH_PORT:-2222}:22\"\n    environment:\n      USER_UID: 1000\n      USER_GID: 1000\n    volumes:\n      - ${DATA_DIR:-gitea_data}:/data\n      - /etc/timezone:/etc/timezone:ro\n      - /etc/localtime:/etc/localtime:ro\n    restart: unless-stopped\nvolumes:\n  gitea_data:\n",
                DefaultEnv = "{\"GITEA_VERSION\":\"latest\",\"HTTP_PORT\":\"3000\",\"SSH_PORT\":\"2222\"}",
                Parameters = "[{\"name\":\"HTTP_PORT\",\"label\":\"HTTP 端口\",\"description\":\"Web 界面端口\",\"defaultValue\":\"3000\",\"type\":\"port\"},{\"name\":\"SSH_PORT\",\"label\":\"SSH 端口\",\"description\":\"SSH 端口\",\"defaultValue\":\"2222\",\"type\":\"port\"}]",
                CreatedAt = now, UpdatedAt = now },
            new() { Id = "template-portainer", Name = "Portainer", Description = "Docker 容器管理 Web 界面", Category = "devtools", Icon = "portainer",
                ComposeContent = "services:\n  portainer:\n    image: portainer/portainer-ce:${PORTAINER_VERSION:-latest}\n    container_name: ${PROJECT_NAME:-portainer}\n    ports:\n      - \"${HTTP_PORT:-9000}:9000\"\n      - \"${HTTPS_PORT:-9443}:9443\"\n    volumes:\n      - /var/run/docker.sock:/var/run/docker.sock\n      - ${DATA_DIR:-portainer_data}:/data\n    restart: unless-stopped\nvolumes:\n  portainer_data:\n",
                DefaultEnv = "{\"PORTAINER_VERSION\":\"latest\",\"HTTP_PORT\":\"9000\",\"HTTPS_PORT\":\"9443\"}",
                Parameters = "[{\"name\":\"HTTP_PORT\",\"label\":\"HTTP 端口\",\"description\":\"Web 界面 HTTP 端口\",\"defaultValue\":\"9000\",\"type\":\"port\"},{\"name\":\"HTTPS_PORT\",\"label\":\"HTTPS 端口\",\"description\":\"Web 界面 HTTPS 端口\",\"defaultValue\":\"9443\",\"type\":\"port\"}]",
                CreatedAt = now, UpdatedAt = now },
            new() { Id = "template-nextcloud", Name = "Nextcloud", Description = "私有云存储和协作平台", Category = "platform", Icon = "nextcloud",
                ComposeContent = "services:\n  nextcloud:\n    image: nextcloud:${NC_VERSION:-latest}\n    container_name: ${PROJECT_NAME:-nextcloud}\n    ports:\n      - \"${NC_PORT:-8080}:80\"\n    environment:\n      MYSQL_HOST: db\n      MYSQL_DATABASE: ${DB_NAME:-nextcloud}\n      MYSQL_USER: ${DB_USER:-nextcloud}\n      MYSQL_PASSWORD: ${DB_PASSWORD}\n      NEXTCLOUD_ADMIN_USER: ${ADMIN_USER:-admin}\n      NEXTCLOUD_ADMIN_PASSWORD: ${ADMIN_PASSWORD}\n    volumes:\n      - ${NC_DATA:-nextcloud_data}:/var/www/html\n    depends_on:\n      - db\n    restart: unless-stopped\n  db:\n    image: mariadb:10\n    container_name: ${PROJECT_NAME:-nextcloud}_db\n    environment:\n      MYSQL_DATABASE: ${DB_NAME:-nextcloud}\n      MYSQL_USER: ${DB_USER:-nextcloud}\n      MYSQL_PASSWORD: ${DB_PASSWORD}\n      MYSQL_ROOT_PASSWORD: ${DB_ROOT_PASSWORD}\n    volumes:\n      - ${DB_DATA:-db_data}:/var/lib/mysql\n    restart: unless-stopped\nvolumes:\n  nextcloud_data:\n  db_data:\n",
                DefaultEnv = "{\"NC_VERSION\":\"latest\",\"NC_PORT\":\"8080\",\"DB_NAME\":\"nextcloud\",\"DB_USER\":\"nextcloud\",\"ADMIN_USER\":\"admin\"}",
                Parameters = "[{\"name\":\"NC_PORT\",\"label\":\"NextCloud 端口\",\"description\":\"NextCloud 访问端口\",\"defaultValue\":\"8080\",\"type\":\"port\"},{\"name\":\"DB_PASSWORD\",\"label\":\"数据库密码\",\"description\":\"MariaDB 用户密码\",\"defaultValue\":\"\",\"type\":\"password\"},{\"name\":\"DB_ROOT_PASSWORD\",\"label\":\"Root 密码\",\"description\":\"MariaDB root 密码\",\"defaultValue\":\"\",\"type\":\"password\"},{\"name\":\"ADMIN_USER\",\"label\":\"管理员用户\",\"description\":\"NextCloud 管理员用户名\",\"defaultValue\":\"admin\",\"type\":\"text\"}]",
                CreatedAt = now, UpdatedAt = now }
        };

        await db.BulkInsertAsync(templates, 100);
    }
}

/// <summary>
/// PRAGMA table_info 的列名投影
/// </summary>
[Projection]
public partial class ColumnNameProjection
{
    public string Name { get; set; } = "";
}
