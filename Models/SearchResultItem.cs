namespace KiteTodo.Models;

public enum SearchTargetType
{
    Todo,
    Backlog,
    /// <summary>笔记（磁盘上的纯 txt 文件，旧 LiteDB 记事本已迁移至此）</summary>
    QuickNote
}

public class SearchResultItem
{
    public SearchTargetType TargetType { get; set; }

    public int Id { get; set; }

    public string Section { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public DateTime? ScheduledDate { get; set; }

    public string MetaText { get; set; } = string.Empty;

    /// <summary>轻量笔记对应的磁盘文件路径（仅 QuickNote 结果有值）</summary>
    public string? FilePath { get; set; }
}