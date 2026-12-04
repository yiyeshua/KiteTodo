// ============================================================================
// QuickNotePage.xaml.cs — 轻量记事本页面代码后台
// 纯文件存储 + 多标签 + 2 秒防抖自动保存。
// 关键点：切换标签、离开页面、退出程序前都会立即写回磁盘，避免内容丢失。
// ============================================================================

using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Navigation;
using System.Windows.Threading;
using KiteTodo.Helpers;
using KiteTodo.Models;
using KiteTodo.Services;
using KiteTodo.Views;
using KiteTodo.ViewModels;
using KiteTodo.Controls;

namespace KiteTodo.Views.Pages;

/// <summary>
/// 轻量记事本页面：左侧真实磁盘目录树，右侧多标签 .txt 编辑器。
/// </summary>
public partial class QuickNotePage : Page
{
    /// <summary>当前活跃的页面实例，供程序退出前强制保存</summary>
    private static QuickNotePage? _activeInstance;

    /// <summary>自动保存间隔：输入停止 2 秒后写盘</summary>
    private static readonly TimeSpan AutoSaveDelay = TimeSpan.FromSeconds(2);

    private readonly QuickNoteViewModel _vm = new();
    private readonly QuickNoteService _noteService = new();
    private readonly QuickNoteConvertService _convertService = new();
    private readonly DispatcherTimer _autoSaveTimer;
    private bool _syncingTreeSelection;

    // ===== 编辑器显示设置（页面级，作用于所有标签）=====
    private const double MinEditorFontSize = 12;
    private const double MaxEditorFontSize = 24;
    private const double EditorFontStep = 1;
    private const double CurrentLineMinHeight = 18;
    private double _editorFontSize = 14;
    private bool _editorVisualRefreshQueued;
    private bool _lineNumberRefreshPending;

    private enum ConvertAction { Todo, Backlog, Checklist }

    public QuickNotePage()
    {
        InitializeComponent();
        DataContext = _vm;

        _autoSaveTimer = new DispatcherTimer { Interval = AutoSaveDelay };
        _autoSaveTimer.Tick += OnAutoSaveTimerTick;
        _vm.PropertyChanged += OnViewModelPropertyChanged;

        Loaded += (_, _) =>
        {
            _activeInstance = this;
            if (NavigationService != null)
            {
                NavigationService.Navigating -= OnNavigationServiceNavigating;
                NavigationService.Navigating += OnNavigationServiceNavigating;
            }
            // XAML 解析阶段 IsChecked=True 触发的 Checked 事件会被忽略（此时 NoteTabs 尚未赋值），
            // 这里在页面真正加载后补一次，保证初始自动换行状态应用到编辑器。
            ApplyAutoWrap();
            ExpandAllTreeItems();
            ApplySearchNavigationRequest();
        };

        Unloaded += (_, _) =>
        {
            FlushPendingAutoSave();
            if (NavigationService != null)
                NavigationService.Navigating -= OnNavigationServiceNavigating;
            if (ReferenceEquals(_activeInstance, this))
                _activeInstance = null;
        };
    }

    /// <summary>供 App 退出时调用：把尚未写盘的改动立即保存</summary>
    public static void FlushPendingChangesForActivePage()
    {
        var page = _activeInstance;
        if (page == null)
            return;

        page._autoSaveTimer.Stop();
        page._vm.SaveAllDirtyTabs();
    }

    /// <summary>
    /// 处理从全局搜索跳转过来的请求：打开对应 txt，并选中关键词所在位置。
    /// 请求放在 Loaded 阶段消费，与其他页面的搜索跳转保持一致。
    /// </summary>
    private void ApplySearchNavigationRequest()
    {
        var path = SearchNavigationRequest.PendingQuickNotePath;
        if (string.IsNullOrWhiteSpace(path))
            return;

        var keyword = SearchNavigationRequest.PendingQuickNoteKeyword;
        SearchNavigationRequest.ClearQuickNote();

        if (!File.Exists(path))
        {
            _vm.StatusText = "搜索结果对应的笔记已不存在";
            return;
        }

        // 页面可能被缓存过，先同步一次磁盘，确保能找到节点
        _vm.RefreshTree();
        var node = _vm.FindNode(path);
        if (node == null)
        {
            _vm.StatusText = "未能在目录树中找到该笔记";
            return;
        }

        _vm.SelectedNode = node;
        _vm.OpenNode(node);
        ExpandAllTreeItems();

        if (!string.IsNullOrWhiteSpace(keyword))
            Dispatcher.BeginInvoke(() => HighlightKeyword(keyword!), DispatcherPriority.ApplicationIdle);
    }

    /// <summary>在编辑器中选中关键词并滚动到对应行</summary>
    private void HighlightKeyword(string keyword)
    {
        var tab = _vm.ActiveTab;
        if (tab == null)
            return;

        var index = tab.Content.IndexOf(keyword, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
            return;

        var editor = FindDescendant<TextBox>(NoteTabs);
        if (editor == null)
            return;

        editor.Focus();
        editor.Select(index, keyword.Length);
        var line = tab.Content.Take(index).Count(c => c == '\n');
        editor.ScrollToLine(line);
    }

    /// <summary>在可视树中查找指定类型的第一个后代控件</summary>
    private static T? FindDescendant<T>(DependencyObject? root) where T : DependencyObject
    {
        if (root == null)
            return null;
        if (root is T match)
            return match;

        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var found = FindDescendant<T>(VisualTreeHelper.GetChild(root, i));
            if (found != null)
                return found;
        }
        return null;
    }

    // ===== 自动保存 =====

    private void OnAutoSaveTimerTick(object? sender, EventArgs e)
    {
        _autoSaveTimer.Stop();
        _vm.SaveAllDirtyTabs();

        // 保存失败（如文件被占用）时保持脏状态，下一轮继续重试
        if (_vm.HasDirtyTabs())
            _autoSaveTimer.Start();
    }

    private void ScheduleAutoSave()
    {
        _autoSaveTimer.Stop();
        _autoSaveTimer.Start();
    }

    private void FlushPendingAutoSave()
    {
        if (_autoSaveTimer.IsEnabled)
            _autoSaveTimer.Stop();
        _vm.SaveAllDirtyTabs();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // 切换标签前先落盘，防止用户输入后立刻切走导致丢失
        if (e.PropertyName == nameof(QuickNoteViewModel.ActiveTab))
        {
            FlushPendingAutoSave();
            return;
        }

        // ViewModel 选中节点变化（如新建后自动选中）时同步到 TreeView
        if (e.PropertyName == nameof(QuickNoteViewModel.SelectedNode))
            SyncTreeSelection(_vm.SelectedNode);
    }

    private void OnTreeSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (_syncingTreeSelection)
            return;

        _vm.SelectedNode = e.NewValue as QuickNoteNode;
    }

    /// <summary>把 ViewModel 的选中节点反映到 TreeView 界面上</summary>
    private void SyncTreeSelection(QuickNoteNode? node)
    {
        if (node == null || NoteTree == null)
            return;

        var item = FindTreeViewItem(NoteTree, node);
        if (item == null)
            return;

        _syncingTreeSelection = true;
        try
        {
            item.IsSelected = true;
            item.BringIntoView();
        }
        finally
        {
            _syncingTreeSelection = false;
        }
    }

    /// <summary>在数据项对应的树容器已生成时找到它</summary>
    private static TreeViewItem? FindTreeViewItem(ItemsControl parent, object dataItem)
    {
        if (parent.ItemContainerGenerator.ContainerFromItem(dataItem) is TreeViewItem direct)
            return direct;

        for (var i = 0; i < parent.Items.Count; i++)
        {
            if (parent.ItemContainerGenerator.ContainerFromIndex(i) is not TreeViewItem child)
                continue;

            var found = FindTreeViewItem(child, dataItem);
            if (found != null)
                return found;
        }
        return null;
    }

    private void OnNavigationServiceNavigating(object? sender, NavigatingCancelEventArgs e)
    {
        FlushPendingAutoSave();
    }

    private void OnPagePreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Ctrl+S 立即保存全部标签
        if (e.Key == Key.S && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            e.Handled = true;
            FlushPendingAutoSave();
        }
    }

    private void OnEditorTextChanged(object sender, TextChangedEventArgs e)
    {
        // 文本内容已通过双向绑定实时同步到 QuickNoteTab.Content，
        // 脏状态由 OnContentChanged 与已保存快照比较后自动维护。
        ScheduleAutoSave();
        QueueEditorVisualRefresh(true);
    }

    // ===== 编辑器：行号 / 当前行高亮 / 字号 / 自动换行 =====
    // 每个标签页由 DataTemplate 生成一套独立控件，事件里通过 sender(TextBox)
    // 找到同一个 Grid 中的 LineNumberGutter 与 CurrentLineHighlightLayer。

    private void OnDecreaseFontSize(object sender, RoutedEventArgs e) => SetEditorFontSize(_editorFontSize - EditorFontStep);

    private void OnIncreaseFontSize(object sender, RoutedEventArgs e) => SetEditorFontSize(_editorFontSize + EditorFontStep);

    private void SetEditorFontSize(double size)
    {
        _editorFontSize = Math.Max(MinEditorFontSize, Math.Min(MaxEditorFontSize, size));

        // 字号是页面级设置，遍历所有已生成的编辑器同步应用
        foreach (var editor in FindDescendants<TextBox>(NoteTabs))
        {
            ApplyEditorFontSize(editor);
        }
        QueueEditorVisualRefresh(true);
    }

    private void ApplyEditorFontSize(TextBox editor)
    {
        editor.FontSize = _editorFontSize;
        var gutter = FindSibling<LineNumberGutter>(editor);
        if (gutter != null)
        {
            gutter.FontSize = _editorFontSize;
            gutter.LineHeight = GetEditorLineHeight();
            gutter.EditorPaddingTop = editor.Padding.Top;
        }
    }

    private double GetEditorLineHeight() => Math.Max(CurrentLineMinHeight, _editorFontSize * 1.45);

    private void OnAutoWrapChanged(object sender, RoutedEventArgs e)
    {
        // CheckBox 的 IsChecked 在 XAML 解析阶段就会被设置，从而触发 Checked 事件；
        // 那时 InitializeComponent 尚未完成，NoteTabs 仍是 null。忽略这次回调，
        // 真正的初始状态在页面 Loaded 后由 ApplyAutoWrap() 统一应用。
        if (NoteTabs == null)
            return;

        ApplyAutoWrap();
    }

    private void ApplyAutoWrap()
    {
        if (NoteTabs == null || AutoWrapToggle == null)
            return;

        var wrapped = AutoWrapToggle.IsChecked != false;
        foreach (var editor in FindDescendants<TextBox>(NoteTabs))
        {
            editor.TextWrapping = wrapped ? TextWrapping.Wrap : TextWrapping.NoWrap;
            editor.HorizontalScrollBarVisibility = wrapped ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
        }
        QueueEditorVisualRefresh(true);
    }

    private void OnNoteEditorLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox editor)
            return;

        var scroll = FindDescendant<ScrollViewer>(editor);
        if (scroll != null)
        {
            scroll.ScrollChanged -= OnEditorScrollChanged;
            scroll.ScrollChanged += OnEditorScrollChanged;
        }

        ApplyEditorFontSize(editor);
        // 新建标签时同步当前自动换行状态
        editor.TextWrapping = AutoWrapToggle.IsChecked != false ? TextWrapping.Wrap : TextWrapping.NoWrap;
        QueueEditorVisualRefresh(true);
    }

    private void OnNoteEditorSizeChanged(object sender, SizeChangedEventArgs e) => QueueEditorVisualRefresh(true);

    private void OnNoteEditorSelectionChanged(object sender, RoutedEventArgs e) => QueueEditorVisualRefresh(false);

    private void OnNoteEditorPointerChanged(object sender, MouseButtonEventArgs e) => QueueEditorVisualRefresh(false);

    private void OnNoteEditorKeyUp(object sender, KeyEventArgs e) => QueueEditorVisualRefresh(false);

    private void OnNoteEditorGotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => QueueEditorVisualRefresh(false);

    private void OnNoteEditorPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        // Ctrl + 滚轮改字号，和旧记事本一致
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0)
            return;

        SetEditorFontSize(_editorFontSize + (e.Delta > 0 ? EditorFontStep : -EditorFontStep));
        e.Handled = true;
    }

    private void OnEditorScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        // sender 是编辑器内部的 ScrollViewer，向上找到它所属的 TextBox
        var editor = FindAncestor<TextBox>(sender as DependencyObject);
        if (editor == null)
            return;

        var gutter = FindSibling<LineNumberGutter>(editor);
        if (gutter != null)
            gutter.VerticalOffset = e.VerticalOffset;

        QueueEditorVisualRefresh(false);
    }

    private void QueueEditorVisualRefresh(bool refreshLineNumbers)
    {
        _lineNumberRefreshPending |= refreshLineNumbers;
        if (_editorVisualRefreshQueued)
            return;

        _editorVisualRefreshQueued = true;
        Dispatcher.BeginInvoke(() =>
        {
            _editorVisualRefreshQueued = false;

            if (_lineNumberRefreshPending)
            {
                _lineNumberRefreshPending = false;
                RefreshLineNumbers();
            }

            UpdateCurrentLineHighlight();
        }, DispatcherPriority.Background);
    }

    private void RefreshLineNumbers()
    {
        foreach (var editor in FindDescendants<TextBox>(NoteTabs))
        {
            var gutter = FindSibling<LineNumberGutter>(editor);
            if (gutter == null)
                continue;

            gutter.LineCount = Math.Max(1, editor.LineCount);
            gutter.LineHeight = GetEditorLineHeight();
            gutter.EditorPaddingTop = editor.Padding.Top;
            var scroll = FindDescendant<ScrollViewer>(editor);
            gutter.VerticalOffset = scroll?.VerticalOffset ?? 0;
        }
    }

    private void UpdateCurrentLineHighlight()
    {
        // 只更新当前活跃标签的编辑器，避免多个标签同时高亮
        var editor = FindDescendant<TextBox>(NoteTabs);
        if (editor == null || !editor.IsLoaded)
            return;

        var highlight = FindSibling<CurrentLineHighlightLayer>(editor);
        if (highlight == null)
            return;

        var lineIndex = editor.GetLineIndexFromCharacterIndex(editor.CaretIndex);
        if (lineIndex < 0)
        {
            highlight.IsHighlightVisible = false;
            return;
        }

        var caretIndex = editor.CaretIndex;
        var rect = editor.GetRectFromCharacterIndex(caretIndex, true);
        if (rect.IsEmpty)
            rect = editor.GetRectFromCharacterIndex(caretIndex, false);
        if (rect.IsEmpty)
            rect = editor.GetRectFromCharacterIndex(editor.GetCharacterIndexFromLineIndex(lineIndex), false);
        if (rect.IsEmpty && caretIndex > 0)
            rect = editor.GetRectFromCharacterIndex(caretIndex - 1, true);
        if (rect.IsEmpty)
        {
            var fallbackTop = editor.Padding.Top + lineIndex * GetEditorLineHeight();
            rect = new Rect(0, fallbackTop, Math.Max(0, editor.ActualWidth), GetEditorLineHeight());
        }

        highlight.HighlightTop = Math.Max(0, rect.Top);
        highlight.HighlightHeight = Math.Max(CurrentLineMinHeight, rect.Height);
        highlight.IsHighlightVisible = true;
    }

    /// <summary>从控件向上找同一 DataTemplate 容器里的兄弟控件</summary>
    private static T? FindSibling<T>(DependencyObject control) where T : DependencyObject
    {
        var parent = VisualTreeHelper.GetParent(control);
        if (parent == null)
            return null;
        return FindDescendant<T>(parent);
    }

    private static T? FindAncestor<T>(DependencyObject? control) where T : DependencyObject
    {
        while (control != null)
        {
            if (control is T match)
                return match;
            control = VisualTreeHelper.GetParent(control);
        }
        return null;
    }

    private static IEnumerable<T> FindDescendants<T>(DependencyObject? root) where T : DependencyObject
    {
        var result = new List<T>();
        CollectDescendants(root, result);
        return result;
    }

    private static void CollectDescendants<T>(DependencyObject? root, ICollection<T> output) where T : DependencyObject
    {
        // 页面尚未完成 InitializeComponent 时根控件可能为 null（例如 XAML 解析阶段
        // 触发的 Checked 事件），此时直接返回，避免 VisualTreeHelper 抛 ArgumentNullException。
        if (root == null)
            return;

        if (root is T match)
            output.Add(match);

        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
            CollectDescendants(VisualTreeHelper.GetChild(root, i), output);
    }

    // ===== 树操作 =====

    private void OnTreeMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_vm.SelectedNode is { NodeType: QuickNoteNodeType.Document } node)
            _vm.OpenNode(node);
    }

    private void OnRefreshClick(object sender, RoutedEventArgs e)
    {
        FlushPendingAutoSave();
        _vm.RefreshTree();
        ExpandAllTreeItems();
    }

    private void OnCloseTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.DataContext is not QuickNoteTab tab)
            return;

        _vm.ActiveTab = tab;
        _vm.CloseTab(tab);
        e.Handled = true;
    }

    // ===== 标签栏右键：关闭当前 / 其他 / 左侧 / 右侧 / 全部 =====

    private static QuickNoteTab? GetTabFromMenuItem(object sender)
        => (sender as MenuItem)?.DataContext as QuickNoteTab;

    /// <summary>
    /// 批量关闭标签。先 Flush 所有未落盘内容，再逐个走 CloseTab（保证脏标签写盘、
    /// ActiveTab 自动落到相邻标签），避免右键批量关闭时丢内容。
    /// </summary>
    private void CloseTabs(IEnumerable<QuickNoteTab> tabs)
    {
        FlushPendingAutoSave();
        foreach (var tab in tabs.ToList())
            _vm.CloseTab(tab);
    }

    private void OnTabCloseCurrent(object sender, RoutedEventArgs e)
    {
        var tab = GetTabFromMenuItem(sender);
        if (tab != null)
            CloseTabs(new[] { tab });
    }

    private void OnTabCloseOthers(object sender, RoutedEventArgs e)
    {
        var tab = GetTabFromMenuItem(sender);
        if (tab != null)
            CloseTabs(_vm.Tabs.Where(t => !ReferenceEquals(t, tab)));
    }

    private void OnTabCloseLeft(object sender, RoutedEventArgs e)
    {
        var tab = GetTabFromMenuItem(sender);
        if (tab == null)
            return;
        var index = _vm.Tabs.IndexOf(tab);
        if (index > 0)
            CloseTabs(_vm.Tabs.Take(index));
    }

    private void OnTabCloseRight(object sender, RoutedEventArgs e)
    {
        var tab = GetTabFromMenuItem(sender);
        if (tab == null)
            return;
        var index = _vm.Tabs.IndexOf(tab);
        if (index >= 0 && index < _vm.Tabs.Count - 1)
            CloseTabs(_vm.Tabs.Skip(index + 1));
    }

    private void OnTabCloseAll(object sender, RoutedEventArgs e) => CloseTabs(_vm.Tabs);

    private void OnRenameClick(object sender, RoutedEventArgs e)
    {
        if (_vm.SelectedNode == null)
        {
            _vm.StatusText = "请先选中要重命名的项";
            return;
        }

        ShowRenameDialog(_vm.SelectedNode);
    }

    private static QuickNoteNode? GetNodeFromSender(object sender)
    {
        return (sender as MenuItem)?.DataContext as QuickNoteNode;
    }

    /// <summary>右键菜单操作前，先把右键的节点设为当前选中项</summary>
    private void SelectNode(QuickNoteNode? node)
    {
        if (node != null)
            _vm.SelectedNode = node;
    }

    private void ShowRenameDialog(QuickNoteNode node)
    {
        var dialog = new QuickNoteInputDialog("重命名", node.Name)
        {
            Owner = Window.GetWindow(this)
        };
        if (dialog.ShowDialog() != true)
            return;

        FlushPendingAutoSave();
        _vm.SelectedNode = node;
        _vm.RenameSelected(dialog.InputText);
        ExpandAllTreeItems();
    }

    private void OnCtxOpen(object sender, RoutedEventArgs e)
    {
        var node = GetNodeFromSender(sender);
        SelectNode(node);
        if (node != null)
            _vm.OpenNode(node);
    }

    private void OnCtxNewDocument(object sender, RoutedEventArgs e)
    {
        SelectNode(GetNodeFromSender(sender));
        _vm.NewDocumentCommand.Execute(null);
        ExpandAllTreeItems();
    }

    private void OnCtxNewFolder(object sender, RoutedEventArgs e)
    {
        SelectNode(GetNodeFromSender(sender));
        _vm.NewFolderCommand.Execute(null);
        ExpandAllTreeItems();
    }

    private void OnCtxNewChild(object sender, RoutedEventArgs e)
    {
        SelectNode(GetNodeFromSender(sender));
        _vm.NewChildDocumentCommand.Execute(null);
        ExpandAllTreeItems();
    }

    private void OnCtxRename(object sender, RoutedEventArgs e)
    {
        var node = GetNodeFromSender(sender);
        if (node != null)
            ShowRenameDialog(node);
    }

    /// <summary>工具栏「删除」按钮：与右键菜单共用同一套确认逻辑，避免一点即删</summary>
    private void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if (_vm.SelectedNode == null)
        {
            _vm.StatusText = "请先选中要删除的项";
            return;
        }

        ConfirmDelete(_vm.SelectedNode);
    }

    private void OnCtxDelete(object sender, RoutedEventArgs e)
    {
        var node = GetNodeFromSender(sender);
        if (node != null)
            ConfirmDelete(node);
    }

    /// <summary>
    /// 统一删除入口：先确认，再 flush 未落盘内容，最后移入回收站。
    /// 工具栏和右键菜单都走这里，行为保持一致。
    /// </summary>
    private void ConfirmDelete(QuickNoteNode node)
    {
        var result = MessageBox.Show(
            $"确定删除「{node.Name}」吗？\n该操作会连同其中的所有笔记一起移入回收站，可在工具栏「回收站」中恢复。",
            "轻量笔记",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (result != MessageBoxResult.Yes)
            return;

        SelectNode(node);
        FlushPendingAutoSave();
        _vm.DeleteNodeCommand.Execute(null);
    }

    private void OnCtxExplorer(object sender, RoutedEventArgs e)
    {
        SelectNode(GetNodeFromSender(sender));
        _vm.OpenInExplorerCommand.Execute(null);
    }

    // ===== 与主程序数据打通：转待办 / 事项池 / 清单提取 / 回收站 =====

    private void OnConvertToTodoClick(object sender, RoutedEventArgs e) => RunConversion(ConvertAction.Todo);
    private void OnConvertToBacklogClick(object sender, RoutedEventArgs e) => RunConversion(ConvertAction.Backlog);
    private void OnExtractChecklistClick(object sender, RoutedEventArgs e) => RunConversion(ConvertAction.Checklist);

    private void OnCtxConvertToTodo(object sender, RoutedEventArgs e)
    {
        PrepareContextTarget(sender);
        RunConversion(ConvertAction.Todo);
    }

    private void OnCtxConvertToBacklog(object sender, RoutedEventArgs e)
    {
        PrepareContextTarget(sender);
        RunConversion(ConvertAction.Backlog);
    }

    private void OnCtxExtractChecklist(object sender, RoutedEventArgs e)
    {
        PrepareContextTarget(sender);
        RunConversion(ConvertAction.Checklist);
    }

    /// <summary>
    /// 右键菜单转换时，先把右键节点设为选中并激活对应标签页，
    /// 否则会误把当前正在编辑的另一篇笔记转过去。
    /// </summary>
    private void PrepareContextTarget(object sender)
    {
        var node = GetNodeFromSender(sender);
        if (node == null)
            return;

        SelectNode(node);
        if (node.NodeType == QuickNoteNodeType.Document)
            _vm.OpenNode(node);
    }

    /// <summary>
    /// 统一转换入口。关键点：先 Flush，把 2 秒防抖窗口里尚未写盘的内容落盘，
    /// 保证转换用的是最新文本，同时原 txt 文件始终保留。
    /// </summary>
    private void RunConversion(ConvertAction action)
    {
        FlushPendingAutoSave();

        string path;
        string content;
        if (_vm.ActiveTab != null)
        {
            path = _vm.ActiveTab.FilePath;
            content = _vm.ActiveTab.Content;
        }
        else if (_vm.SelectedNode is { NodeType: QuickNoteNodeType.Document } node)
        {
            path = node.FullPath;
            content = _noteService.ReadText(path);
        }
        else
        {
            _vm.StatusText = "请先打开或选中一篇笔记，再进行转换";
            return;
        }

        var name = Path.GetFileNameWithoutExtension(path);
        try
        {
            switch (action)
            {
                case ConvertAction.Todo:
                    _convertService.ConvertToTodo(path, content);
                    _vm.StatusText = $"已转为今日待办（原文保留）：{name}";
                    AlertService.ShowCornerToast("已转为今日待办，原文保留");
                    break;

                case ConvertAction.Backlog:
                    _convertService.ConvertToBacklog(path, content);
                    _vm.StatusText = $"已转入事项池（原文保留）：{name}";
                    AlertService.ShowCornerToast("已转入事项池，原文保留");
                    break;

                case ConvertAction.Checklist:
                    var count = QuickNoteConvertService.CountPendingChecklistItems(content);
                    if (count == 0)
                    {
                        _vm.StatusText = "没有找到未勾选的 - [ ] 清单行";
                        return;
                    }

                    var confirm = MessageBox.Show(
                        $"将从「{name}」提取 {count} 条未勾选的清单，生成到今日待办。\n原文保持不变，是否继续？",
                        "提取清单待办", MessageBoxButton.YesNo, MessageBoxImage.Question);
                    if (confirm != MessageBoxResult.Yes)
                        return;

                    var todos = _convertService.ExtractChecklistTodos(content);
                    _vm.StatusText = $"已提取 {todos.Count} 条清单待办（原文保留）";
                    AlertService.ShowCornerToast($"已提取 {todos.Count} 条待办");
                    break;
            }
        }
        catch (Exception ex)
        {
            _vm.StatusText = $"转换失败：{ex.Message}";
        }
    }

    /// <summary>打开回收站对话框，若有恢复则刷新目录树</summary>
    private void OnTrashClick(object sender, RoutedEventArgs e)
    {
        FlushPendingAutoSave();
        var dialog = new QuickNoteTrashDialog { Owner = Window.GetWindow(this) };
        dialog.ShowDialog();

        if (dialog.HasRestored)
        {
            _vm.RefreshTree();
            ExpandAllTreeItems();
            _vm.StatusText = "已从回收站恢复，目录已刷新";
        }
    }

    /// <summary>刷新目录后重新展开所有层级（TreeView 默认折叠）</summary>
    private void ExpandAllTreeItems()
    {
        Dispatcher.BeginInvoke(() =>
        {
            SetExpanded(NoteTree, true);
            // 刷新后容器重新生成，再同步一次选中状态
            SyncTreeSelection(_vm.SelectedNode);
        }, DispatcherPriority.Loaded);
    }

    private static void SetExpanded(ItemsControl parent, bool expanded)
    {
        for (var i = 0; i < parent.Items.Count; i++)
        {
            if (parent.ItemContainerGenerator.ContainerFromIndex(i) is not TreeViewItem item)
                continue;

            item.IsExpanded = expanded;
            SetExpanded(item, expanded);
        }
    }
}
