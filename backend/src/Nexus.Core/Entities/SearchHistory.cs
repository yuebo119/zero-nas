using PalORM;
using SqlSugar;

namespace Nexus.Core.Entities;

/// <summary>
/// 搜索历史记录实体
/// </summary>
[SugarTable("SearchHistories")]
[Table("SearchHistories")]
[SugarIndex("IX_SearchHistories_UserId_SearchedAt", nameof(UserId), OrderByType.Asc, nameof(SearchedAt), OrderByType.Desc)]
[Index("IX_SearchHistories_UserId_SearchedAt", nameof(UserId), nameof(SearchedAt))]
public partial class SearchHistory
{
    /// <summary>
    /// 记录 ID
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, Length = 36)]
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();
    
    /// <summary>
    /// 用户 ID
    /// </summary>
    public string UserId { get; set; } = string.Empty;
    
    /// <summary>
    /// 搜索关键词
    /// </summary>
    public string Query { get; set; } = string.Empty;
    
    /// <summary>
    /// 搜索结果数量
    /// </summary>
    public int ResultCount { get; set; }
    
    /// <summary>
    /// 搜索时间
    /// </summary>
    public DateTime SearchedAt { get; set; } = DateTime.UtcNow;
    
    /// <summary>
    /// 导航属性 - 用户
    /// </summary>
    [SugarColumn(IsIgnore = true)]
    [NotMapped]
    public User User { get; set; } = null!;
}
