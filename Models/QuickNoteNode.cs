// ============================================================================
// QuickNoteNode.cs — 轻量记事本的目录树节点模型
// 节点对应磁盘上的真实文件夹或 .txt 文件，不依赖数据库
// ============================================================================

using System.Collections.ObjectModel;

namespace KiteTodo.Models;

/// <summary>树节点类型：文件夹或文本文档</summary>
public enum QuickNoteNodeType
{
    /// <summary>文件夹（可多级嵌套）</summary>
    Folder,

    /// <summary>文本文档（.txt）</summary>
    Document
}

/// <summary>
/// 轻量记事本的目录树节点。
/// 每个节点直接映射磁盘上的一个文件夹或 .txt 文件。
/// </summary>
public class QuickNoteNode
{
    /// <summary>显示名称（文件夹名或去掉扩展名的文件名）</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>磁盘完整路径</summary>
    public string FullPath { get; set; } = string.Empty;

    /// <summary>节点类型</summary>
    public QuickNoteNodeType NodeType { get; set; }

    /// <summary>
    /// 是否为"文档的子文档容器"目录。
    /// 约定：文档 a.txt 的子文档放在同名目录 a\ 下，
    /// 该目录在树中挂在 a.txt 节点下面，不再单独显示为普通文件夹。
    /// </summary>
    public bool IsChildContainer { get; set; }

    /// <summary>子节点集合（文件夹的子项，或文档的子文档）</summary>
    public ObservableCollection<QuickNoteNode> Children { get; } = new();

    /// <summary>父节点（根节点为 null）</summary>
    public QuickNoteNode? Parent { get; set; }

    /// <summary>是否有子节点</summary>
    public bool HasChildren => Children.Count > 0;

    /// <summary>树节点显示用的图标符号（WPF-UI SymbolIcon 名称）</summary>
    public string IconSymbol => NodeType == QuickNoteNodeType.Folder
        ? "Folder24"
        : "Document24";
}
