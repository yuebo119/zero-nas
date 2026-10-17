namespace Nexus.Core.Data;

/// <summary>
/// SQLite 连接串路径提取。sqlite-net-pcl 的 SQLiteConnection(string) 把整条连接串
/// 当作文件名（Hangfire.Storage.SQLite 曾因此生成名为
/// "Data Source=hangfire.db;Cache=Shared;Pooling=True" 的文件），
/// 把连接串交给 sqlite-net-pcl 之前必须先提取 Data Source 后的真实路径。
/// </summary>
public static class SqliteConnectionPaths
{
    /// <summary>
    /// 从 ADO.NET 风格连接串提取数据库文件路径；
    /// 无 Data Source 段时把入参视为裸路径原样返回，空值回退 nexus.db。
    /// </summary>
    public static string ExtractDatabasePath(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString)) return "nexus.db";

        foreach (var part in connectionString.Split(';'))
        {
            var trimmed = part.Trim();
            if (trimmed.StartsWith("Data Source=", StringComparison.OrdinalIgnoreCase))
            {
                var path = trimmed["Data Source=".Length..].Trim();
                if (path.Length > 0) return path;
            }
        }

        return connectionString;
    }
}
