// ============================================================================
// QuickNoteTrashItem.cs — 轻量笔记回收站条目
// 删除的笔记/文件夹会整体移到独立的回收站目录，并保存这份元数据用于恢复。
// ============================================================================

using System.Text.Json.Serialization;

namespace KiteTodo.Models;

/// <summary>
/// 回收站条目。既是落盘的元数据（JSON），也是回收站对话框里显示的数据项。
/// </summary>
public class QuickNoteTrashItem
{
    /// <summary>回收站中的容器目录名（唯一标识）</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>被删除项的显示名称</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>删除前相对 QuickNotes 根目录的路径，用于恢复原位</summary>
    public string RelativePath { get; set; } = string.Empty;

    /// <summary>在回收站容器里保存的实际名称（文件或文件夹名）</summary>
    public string StoredName { get; set; } = string.Empty;

    /// <summary>被删除的是文件夹还是文档</summary>
    public bool IsFolder { get; set; }

    /// <summary>删除时间</summary>
    public DateTime DeletedAt { get; set; }

    [JsonIgnore]
    public string TypeText => IsFolder ? "文件夹" : "笔记";

    [JsonIgnore]
    public string DeletedAtText => DeletedAt.ToString("yyyy-MM-dd HH:mm:ss");

    [JsonIgnore]
    public string DisplayText => $"{Name}  ·  {TypeText}  ·  {RelativePath}";
}
