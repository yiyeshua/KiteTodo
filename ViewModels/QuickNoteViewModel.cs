// ============================================================================
// QuickNoteViewModel.cs — 轻量记事本的视图模型
// 管理目录树、标签页、文档打开/保存/关闭，不依赖 LiteDB
// ============================================================================

using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KiteTodo.Models;
using KiteTodo.Services;

namespace KiteTodo.ViewModels;

/// <summary>
/// 轻量记事本 ViewModel：左侧目录树 + 右侧多标签编辑器。
/// 所有数据直接来自磁盘文件，自动保存由页面定时器驱动。
/// </summary>
public partial class QuickNoteViewModel : ObservableObject
{
    private readonly QuickNoteService _service = new();

    /// <summary>目录树根节点</summary>
    [ObservableProperty]
    private ObservableCollection<QuickNoteNode> _treeNodes = new();

    /// <summary>当前选中的树节点</summary>
    [ObservableProperty]
    private QuickNoteNode? _selectedNode;

    /// <summary>打开的标签页集合</summary>
    [ObservableProperty]
    private ObservableCollection<QuickNoteTab> _tabs = new();

    /// <summary>当前激活的标签页</summary>
    [ObservableProperty]
    private QuickNoteTab? _activeTab;

    /// <summary>状态栏提示文字</summary>
    [ObservableProperty]
    private string _statusText = "就绪";

    /// <summary>存储根目录（供界面显示）</summary>
    public string RootPath => _service.RootPath;

    public QuickNoteViewModel()
    {
        RefreshTree();
    }

    /// <summary>重新从磁盘加载整棵目录树</summary>
    public void RefreshTree()
    {
        var nodes = new ObservableCollection<QuickNoteNode>(_service.BuildTree());
        TreeNodes = nodes;
        StatusText = $"共 {CountDocuments(nodes)} 篇笔记";
    }

    private static int CountDocuments(IEnumerable<QuickNoteNode> nodes)
    {
        return nodes.Sum(n => n.NodeType == QuickNoteNodeType.Document ? 1 : 0) +
               nodes.Sum(n => CountDocuments(n.Children));
    }

    /// <summary>打开一个文档节点到标签页；文件夹则展开不打开</summary>
    public void OpenNode(QuickNoteNode? node)
    {
        if (node == null || node.NodeType != QuickNoteNodeType.Document)
            return;

        // 已打开则直接激活
        var existing = Tabs.FirstOrDefault(t => PathsEqual(t.FilePath, node.FullPath));
        if (existing != null)
        {
            ActiveTab = existing;
            return;
        }

        // 先读磁盘内容并作为"已保存快照"，再赋给编辑器绑定的 Content，
        // 这样加载文本时不会被误判为未保存改动。
        var content = _service.ReadText(node.FullPath);
        var tab = new QuickNoteTab
        {
            Title = node.Name,
            FilePath = node.FullPath,
            SavedContent = content,
            Content = content,
            LastWriteTime = GetLastWriteTime(node.FullPath)
        };
        Tabs.Add(tab);
        ActiveTab = tab;
        StatusText = $"已打开 {tab.Title}";
    }

    /// <summary>新建文件夹（建在当前选中节点所在目录，或根目录）</summary>
    [RelayCommand]
    private void NewFolder()
    {
        try
        {
            var parent = GetTargetParentPath();
            var path = _service.CreateFolder(parent, "新建文件夹");
            RefreshTree();
            SelectPath(path);
            StatusText = $"已创建文件夹 {Path.GetFileName(path)}";
        }
        catch (Exception ex)
        {
            // 文件系统异常（占用、权限、路径过长）统一在状态栏提示，不抛到 UI 线程
            StatusText = $"新建文件夹失败：{ex.Message}";
        }
    }

    /// <summary>新建文本文档</summary>
    [RelayCommand]
    private void NewDocument()
    {
        try
        {
            var parent = GetTargetParentPath();
            var path = _service.CreateDocument(parent, "新建笔记");
            RefreshTree();
            var node = FindNode(TreeNodes, path);
            OpenNode(node);
            StatusText = $"已创建笔记 {Path.GetFileNameWithoutExtension(path)}";
        }
        catch (Exception ex)
        {
            StatusText = $"新建笔记失败：{ex.Message}";
        }
    }

    /// <summary>为当前选中的文档新建子文档</summary>
    [RelayCommand]
    private void NewChildDocument()
    {
        if (SelectedNode == null || SelectedNode.NodeType != QuickNoteNodeType.Document)
        {
            StatusText = "请先选中一篇笔记，再新建子文档";
            return;
        }

        try
        {
            var path = _service.CreateChildDocument(SelectedNode.FullPath, "新建子文档");
            RefreshTree();
            var node = FindNode(TreeNodes, path);
            OpenNode(node);
            StatusText = $"已创建子文档 {Path.GetFileNameWithoutExtension(path)}";
        }
        catch (Exception ex)
        {
            StatusText = $"新建子文档失败：{ex.Message}";
        }
    }

    /// <summary>删除当前选中的节点（含其下所有内容）</summary>
    [RelayCommand]
    private void DeleteNode()
    {
        if (SelectedNode == null)
        {
            StatusText = "请先选中要删除的项";
            return;
        }

        // 移入回收站而不是真删，误删可恢复
        var removedPath = SelectedNode.FullPath;
        try
        {
            _service.MoveToTrash(SelectedNode);
        }
        catch (Exception ex)
        {
            StatusText = $"删除失败（文件可能被占用）：{ex.Message}";
            return;
        }

        // 关闭受影响的标签页
        var toClose = Tabs.Where(t => IsUnderPath(t.FilePath, removedPath)).ToList();
        foreach (var tab in toClose)
            Tabs.Remove(tab);
        if (ActiveTab != null && !Tabs.Contains(ActiveTab))
            ActiveTab = Tabs.LastOrDefault();

        RefreshTree();
        StatusText = $"已移入回收站：{Path.GetFileName(removedPath)}（可在工具栏回收站中恢复）";
    }

    /// <summary>在资源管理器中打开当前节点所在目录</summary>
    [RelayCommand]
    private void OpenInExplorer()
    {
        var path = SelectedNode?.FullPath ?? RootPath;
        var folder = SelectedNode != null && SelectedNode.NodeType == QuickNoteNodeType.Document
            ? _service.GetContainingFolder(path)
            : path;
        try
        {
            System.Diagnostics.Process.Start("explorer.exe", folder);
        }
        catch (Exception ex)
        {
            StatusText = $"打开文件夹失败：{ex.Message}";
        }
    }

    /// <summary>关闭标签页。若有未保存改动，先写回磁盘</summary>
    public void CloseTab(QuickNoteTab tab)
    {
        if (tab.IsDirty)
            SaveTab(tab);

        var index = Tabs.IndexOf(tab);
        Tabs.Remove(tab);

        if (ActiveTab == tab)
            ActiveTab = index > 0 && index <= Tabs.Count
                ? Tabs[index - 1]
                : Tabs.FirstOrDefault();
    }

    /// <summary>保存单个标签页内容到磁盘</summary>
    public void SaveTab(QuickNoteTab tab)
    {
        try
        {
            // 磁盘内容与我们上次写入的不同 => 被外部编辑器改过，先留一份副本
            var externalBackup = _service.BackupExternalVersion(tab.FilePath, tab.SavedContent);

            _service.WriteText(tab.FilePath, tab.Content);
            tab.SavedContent = tab.Content;
            tab.IsDirty = false;
            tab.LastWriteTime = GetLastWriteTime(tab.FilePath);
            StatusText = externalBackup
                ? $"检测到外部修改，已另存副本；已保存 {tab.Title}  {DateTime.Now:HH:mm:ss}"
                : $"已保存 {tab.Title}  {DateTime.Now:HH:mm:ss}";
        }
        catch (Exception ex)
        {
            StatusText = $"保存失败：{ex.Message}";
        }
    }

    /// <summary>保存所有有改动的标签页（自动保存 / 退出时调用）</summary>
    public void SaveAllDirtyTabs()
    {
        foreach (var tab in Tabs.Where(t => t.IsDirty).ToList())
            SaveTab(tab);
    }

    /// <summary>重命名当前选中节点，由页面传入新名称</summary>
    public void RenameSelected(string newName)
    {
        if (SelectedNode == null)
            return;

        var oldPath = SelectedNode.FullPath;
        try
        {
            _service.Rename(SelectedNode, newName);
        }
        catch (Exception ex)
        {
            StatusText = $"重命名失败：{ex.Message}";
            return;
        }

        // 更新已打开标签的路径与标题
        foreach (var tab in Tabs.Where(t => PathsEqual(t.FilePath, oldPath)).ToList())
        {
            tab.FilePath = SelectedNode.FullPath;
            tab.Title = SelectedNode.Name;
        }

        RefreshTree();
        StatusText = $"已重命名为 {SelectedNode.Name}";
    }

    /// <summary>判断当前是否有未保存的标签页</summary>
    public bool HasDirtyTabs() => Tabs.Any(t => t.IsDirty);

    /// <summary>根据磁盘路径在树中查找节点</summary>
    public QuickNoteNode? FindNode(string path)
    {
        return FindNode(TreeNodes, path);
    }

    private static QuickNoteNode? FindNode(IEnumerable<QuickNoteNode> nodes, string path)
    {
        foreach (var node in nodes)
        {
            if (PathsEqual(node.FullPath, path))
                return node;
            var found = FindNode(node.Children, path);
            if (found != null)
                return found;
        }
        return null;
    }

    /// <summary>获取新建项应放置的父目录：选中文件夹用它自身，选中文档用其所在目录</summary>
    private string? GetTargetParentPath()
    {
        if (SelectedNode == null)
            return null;

        return SelectedNode.NodeType == QuickNoteNodeType.Folder
            ? SelectedNode.FullPath
            : Path.GetDirectoryName(SelectedNode.FullPath);
    }

    /// <summary>刷新树后重新选中指定路径的节点</summary>
    private void SelectPath(string path)
    {
        SelectedNode = FindNode(TreeNodes, path);
    }

    private static DateTime GetLastWriteTime(string path)
    {
        try
        {
            return File.Exists(path) ? File.GetLastWriteTime(path) : DateTime.MinValue;
        }
        catch
        {
            return DateTime.MinValue;
        }
    }

    private static bool IsUnderPath(string filePath, string path)
    {
        var file = Path.GetFullPath(filePath);
        var root = Path.GetFullPath(path);

        if (PathsEqual(file, root))
            return true;

        // .children 子文档目录：原路径 + ".children"
        if (file.StartsWith(root + ".children" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return true;

        // 文件夹下的所有内容
        return file.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private static bool PathsEqual(string a, string b)
    {
        return string.Equals(
            Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar),
            Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase);
    }
}
