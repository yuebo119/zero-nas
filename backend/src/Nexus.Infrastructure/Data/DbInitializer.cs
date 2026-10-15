using Nexus.Core.Entities;
using SqlSugar;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// SqlSugar 数据库初始化辅助类
/// 提供 CodeFirst 建表、种子数据等功能
/// </summary>
public static class DbInitializer
{
    /// <summary>
    /// 所有需要 CodeFirst 建表的实体类型
    /// </summary>
    private static readonly Type[] EntityTypes =
    [
        typeof(User),
        typeof(FileItem),
        typeof(MediaMetadata),
        typeof(ShareLink),
        typeof(ShareLinkFile),
        typeof(AuditLog),
        typeof(SearchHistory),
        typeof(Person),
        typeof(Face),
        typeof(ImageEmbedding),
        typeof(SystemSetting),
        typeof(UserPreference),
        typeof(BackupPlan),
        typeof(BackupHistory),
        typeof(MediaDirectory),
        typeof(DownloadTask),
        typeof(Role),
        typeof(UserQuota),
        typeof(FolderPermission),
        typeof(StorageUsageHistory),
        typeof(ComposeProject),
        typeof(ComposeVersion),
        typeof(ComposeEnvironment),
        typeof(ComposeTemplate),
        typeof(RefreshToken),
        typeof(Album),
        typeof(AlbumPhoto),
    ];

    /// <summary>
    /// 初始化数据库：CodeFirst 建表 + 种子数据
    /// </summary>
    public static void Initialize(ISqlSugarClient db)
    {
        // CodeFirst 自动建表（已有表不会重建，只会差异同步新增列/表）
        db.CodeFirst.InitTables(EntityTypes);

        // 种子数据
        SeedRoles(db);
        SeedComposeTemplates(db);
    }

    /// <summary>
    /// 配置系统角色种子数据
    /// </summary>
    private static void SeedRoles(ISqlSugarClient db)
    {
        // 如果已有角色数据则跳过
        if (db.Queryable<Role>().Any()) return;

        var now = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        var roles = new List<Role>
        {
            new()
            {
                Id = "role-admin",
                Name = "Admin",
                DisplayName = "管理员",
                Description = "系统管理员，拥有所有权限",
                Permissions = FeaturePermission.AdminAll,
                DefaultStorageLimit = -1,
                DefaultSingleFileLimit = -1,
                IsSystem = true,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Id = "role-power",
                Name = "Power",
                DisplayName = "高级用户",
                Description = "高级用户，拥有大部分功能权限",
                Permissions = FeaturePermission.PowerUser,
                DefaultStorageLimit = 536870912000,
                DefaultSingleFileLimit = 10737418240,
                IsSystem = true,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Id = "role-user",
                Name = "User",
                DisplayName = "普通用户",
                Description = "普通用户，基本功能权限",
                Permissions = FeaturePermission.StandardUser,
                DefaultStorageLimit = 107374182400,
                DefaultSingleFileLimit = 2147483648,
                IsSystem = true,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Id = "role-guest",
                Name = "Guest",
                DisplayName = "访客",
                Description = "访客用户，只读权限",
                Permissions = FeaturePermission.GuestUser,
                DefaultStorageLimit = 1073741824,
                DefaultSingleFileLimit = 104857600,
                IsSystem = true,
                CreatedAt = now,
                UpdatedAt = now
            }
        };

        db.Insertable(roles).ExecuteCommand();
    }

    /// <summary>
    /// 配置 Compose 模板种子数据
    /// </summary>
    private static void SeedComposeTemplates(ISqlSugarClient db)
    {
        // 如果已有模板数据则跳过
        if (db.Queryable<ComposeTemplate>().Any()) return;

        var now = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        var templates = new List<ComposeTemplate>
        {
            new()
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
            new()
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
            new()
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
            new()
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
            new()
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
            new()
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
            new()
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
            new()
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
        };

        db.Insertable(templates).ExecuteCommand();
    }
}
