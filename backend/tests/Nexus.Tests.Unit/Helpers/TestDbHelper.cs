using Nexus.Infrastructure.Data;
using SqlSugar;

namespace Nexus.Tests.Unit.Helpers;

/// <summary>
/// SqlSugar 测试数据库辅助类
/// 使用内存 SQLite 创建临时测试数据库
/// </summary>
public static class TestDbHelper
{
    /// <summary>
    /// 创建内存 SQLite 的 SqlSugarClient 实例（用于测试）
    /// </summary>
    public static ISqlSugarClient CreateMemoryDb()
    {
        var db = new SqlSugarScope(new ConnectionConfig
        {
            DbType = DbType.Sqlite,
            ConnectionString = "DataSource=:memory:",
            IsAutoCloseConnection = false, // 内存数据库需要保持连接
            InitKeyType = InitKeyType.Attribute,
        });

        // CodeFirst 建表
        DbInitializer.Initialize(db);

        return db;
    }
}
