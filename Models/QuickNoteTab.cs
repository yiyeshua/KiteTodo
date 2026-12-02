// ============================================================================
// QuickNoteTab.cs — 轻量记事本的标签页模型
// 每个标签对应一个打开的 .txt 文件，保存时直接写回磁盘
// ============================================================================

using CommunityToolkit.Mvvm.ComponentModel;

namespace KiteTodo.Models;

/// <summary>
/// 打开的文档标签页。文本内容直接双向绑定到编辑器，
/// 有改动时由页面定时自动写回磁盘。
/// </summary>
public partial class QuickNoteTab : ObservableObject
{
    /// <summary>标签显示标题（文件名，不含扩展名）</summary>
    [ObservableProperty]
    private string _title = string.Empty;

    /// <summary>对应的磁盘文件路径</summary>
    [ObservableProperty]
    private string _filePath = string.Empty;

    /// <summary>编辑器中的文本内容（双向绑定）</summary>
    [ObservableProperty]
    private string _content = string.Empty;

    /// <summary>
    /// 上一次成功写入磁盘的内容快照。
    /// 用于判断是否有真实改动——仅加载文本到编辑器不算改动。
    /// </summary>
    public string SavedContent { get; set; } = string.Empty;

    /// <summary>是否有未保存的改动</summary>
    [ObservableProperty]
    private bool _isDirty;

    /// <summary>标签标题的显示文本，有改动时加 * 号提示</summary>
    public string DisplayTitle => IsDirty ? Title + " *" : Title;

    /// <summary>文件在磁盘上的最后写入时间，用于检测外部修改</summary>
    public DateTime LastWriteTime { get; set; }

    /// <summary>内容变化时自动标记脏状态，与已保存快照对比</summary>
    partial void OnContentChanged(string value)
    {
        IsDirty = !string.Equals(value, SavedContent, StringComparison.Ordinal);
    }

    partial void OnIsDirtyChanged(bool value)
    {
        OnPropertyChanged(nameof(DisplayTitle));
    }
}
