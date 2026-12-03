// ============================================================================
// StickyNoteWindow.xaml.cs — 桌面便笺窗口
//
// 定位：像 Windows 便笺一样，就是一张贴在桌面上的可编辑纸条。
//   · 窗口里只有纯文本随手记，磁盘上是真实 .txt，防抖自动保存；
//   · 「转待办」是单向的：把没做完的内容按行加入今日待办，原文已转行会移除；
//   · 主窗口右键单条待办「显示为便笺」时，把那一条连同详细内容、子任务清单
//     一起贴进这张纸（AppendTodoToNote）；转待办时整块还原成同一条待办；
//   · 不读取、不展示、不同步待办列表，两个模块互不映射。
// ============================================================================

using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using KiteTodo.Models;
using KiteTodo.Services;

namespace KiteTodo.Views;

public partial class StickyNoteWindow : Window
{
    /// <summary>当前活动的便签窗口，供应用退出前强制 flush 使用</summary>
    private static StickyNoteWindow? _activeWindow;

    private readonly Action _openMainWindow;
    private readonly Action _hideStickyNote;
    private readonly Action<double, double, double, double> _saveBounds;
    private readonly StickyNoteService _service = new();

    private readonly DispatcherTimer _textSaveTimer;
    private readonly DispatcherTimer _boundsSaveTimer;

    private bool _suppressTextChanged;
    private bool _isHiding;

    public StickyNoteWindow(
        Action openMainWindow,
        Action hideStickyNote,
        Action<double, double, double, double> saveBounds,
        AppSettings settings)
    {
        InitializeComponent();

        _openMainWindow = openMainWindow;
        _hideStickyNote = hideStickyNote;
        _saveBounds = saveBounds;

        // ===== 恢复位置和尺寸；首次启动默认贴右下角工作区 =====
        var workArea = SystemParameters.WorkArea;
        if (settings.StickyNoteX >= 0 && settings.StickyNoteY >= 0)
        {
            Left = settings.StickyNoteX;
            Top = settings.StickyNoteY;
        }
        else
        {
            Left = workArea.Right - 340;
            Top = workArea.Bottom - 400;
        }

        Width = Math.Max(MinWidth, settings.StickyNoteWidth);
        Height = Math.Max(MinHeight, settings.StickyNoteHeight);

        // 防止上次关机时窗口被拖到屏幕外（例如换了显示器）
        Left = Math.Max(workArea.Left, Math.Min(Left, workArea.Right - Math.Min(Width, workArea.Width)));
        Top = Math.Max(workArea.Top, Math.Min(Top, workArea.Bottom - Math.Min(Height, workArea.Height)));

        Topmost = settings.StickyNoteTopmost;
        TopmostButton.Opacity = Topmost ? 1.0 : 0.45;

        // ===== 防抖定时器 =====
        _textSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        _textSaveTimer.Tick += (_, _) =>
        {
            _textSaveTimer.Stop();
            SaveTextNow();
        };

        _boundsSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1000) };
        _boundsSaveTimer.Tick += (_, _) =>
        {
            _boundsSaveTimer.Stop();
            SaveBoundsNow();
        };

        LocationChanged += (_, _) => ScheduleBoundsSave();
        SizeChanged += (_, _) => ScheduleBoundsSave();
        Closing += OnWindowClosing;

        LoadNoteText();
        _activeWindow = this;
    }

    // ===== 文本读写 =====

    private void LoadNoteText()
    {
        _suppressTextChanged = true;
        NoteTextBox.Text = _service.ReadText();
        _suppressTextChanged = false;
        SaveHint.Text = "自动保存";
    }

    private void OnNoteTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressTextChanged)
            return;

        SaveHint.Text = "编辑中…";
        _textSaveTimer.Stop();
        _textSaveTimer.Start();
    }

    private void OnNoteKeyDown(object sender, KeyEventArgs e)
    {
        // Ctrl+S 立即落盘（平时靠 800ms 防抖自动保存）
        if (e.Key == Key.S && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            _textSaveTimer.Stop();
            SaveTextNow();
            e.Handled = true;
        }
    }

    private void SaveTextNow()
    {
        _service.WriteText(NoteTextBox.Text);
        SaveHint.Text = "已保存 " + DateTime.Now.ToString("HH:mm");
    }

    /// <summary>
    /// 把主窗口里选中的单条待办贴进便笺（手动、单条、单向）。
    /// 标题用「☐ 」开头便于一眼看出这是一条待办；详细内容和子任务清单
    /// 以两个空格缩进续行跟在后面，转待办时会还原成同一条待办的内容，
    /// 不会被拆成多条待办。
    /// </summary>
    public void AppendTodoToNote(TodoItem item)
    {
        var title = (item.Title ?? string.Empty).Trim();
        if (title.Length == 0)
            return;

        // 文本格式由服务层统一生成，保证「贴入」与「转待办」用的是同一套约定
        var snippet = StickyNoteService.BuildTodoSnippet(item);
        var pastedTitle = StickyNoteService.PastedTitlePrefix + title;
        var current = NoteTextBox.Text ?? string.Empty;
        var alreadyPasted = current
            .Replace("\r\n", "\n")
            .Split('\n')
            .Any(l => l.Trim() == pastedTitle);

        if (!alreadyPasted)
        {
            var updated = current.Length == 0
                ? snippet
                : current.TrimEnd('\r', '\n') + "\n" + snippet;

            _suppressTextChanged = true;
            NoteTextBox.Text = updated;
            _suppressTextChanged = false;
            SaveTextNow();
            SaveHint.Text = "已贴入 1 条待办（含详细内容）";
        }

        NoteTextBox.CaretIndex = (NoteTextBox.Text ?? string.Empty).Length;
        NoteTextBox.ScrollToEnd();
        Show();
        Activate();
    }

    // ===== 位置尺寸记忆 =====

    private void ScheduleBoundsSave()
    {
        if (!IsLoaded || _isHiding)
            return;

        _boundsSaveTimer.Stop();
        _boundsSaveTimer.Start();
    }

    private void SaveBoundsNow() => _saveBounds(Left, Top, Width, Height);

    /// <summary>设置页保存后调用：同步置顶状态</summary>
    public void ApplySettings()
    {
        var settings = DatabaseService.Instance.GetSettings();
        Topmost = settings.StickyNoteTopmost;
        TopmostButton.Opacity = Topmost ? 1.0 : 0.45;
    }

    /// <summary>应用退出前的兜底：把未到期的随手记和窗口位置写回磁盘</summary>
    public static void FlushPendingChanges()
    {
        var win = _activeWindow;
        if (win == null)
            return;

        win._textSaveTimer.Stop();
        win.SaveTextNow();
        win._boundsSaveTimer.Stop();
        win.SaveBoundsNow();
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        _textSaveTimer.Stop();
        SaveTextNow();
        _boundsSaveTimer.Stop();
        SaveBoundsNow();

        // 用户主动收起便笺 → 记住「下次启动不自动显示」；
        // 应用退出导致的窗口关闭不能改这个设置，否则下次启动便笺会消失。
        if (!_isHiding && !App.IsAppShuttingDown)
        {
            var settings = DatabaseService.Instance.GetSettings();
            settings.ShowStickyNote = false;
            DatabaseService.Instance.SaveSettings(settings);
        }

        if (ReferenceEquals(_activeWindow, this))
            _activeWindow = null;
    }

    // ===== 标题栏拖动（避开标题栏上的按钮） =====

    private void OnTitleBarMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled)
            return;
        if (e.OriginalSource is DependencyObject dep && FindAncestor<Button>(dep) != null)
            return;
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current != null)
        {
            if (current is T match)
                return match;
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }

    // ===== 随手记 → 待办（单向） =====

    private void OnConvertText(object sender, RoutedEventArgs e)
    {
        var (added, updated) = _service.ConvertToTodos(NoteTextBox.Text, NoteTextBox.SelectedText);

        if (added == 0)
        {
            MessageBox.Show(this,
                "没有需要转的内容。\n\n" +
                "便笺里一行写一件事，点「转待办」就会按行加入今日待办；\n" +
                "也可以先选中几行，只转选中的部分。\n" +
                "「显示为便笺」贴进来的待办是「☐ 标题 + 缩进的详细内容」，\n" +
                "会整体还原成一条待办（含详细内容和子任务清单），不会拆成多条。\n" +
                "已转成待办的行会从便笺移除，已存在同名今日待办会自动跳过，不会重复添加。",
                "桌面便笺", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _suppressTextChanged = true;
        NoteTextBox.Text = updated;
        _suppressTextChanged = false;
        SaveTextNow();
        SaveHint.Text = $"已生成 {added} 条待办";
    }

    private void OnClearText(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NoteTextBox.Text))
            return;

        if (MessageBox.Show(this, "确定清空便笺内容吗？", "桌面便笺",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        _suppressTextChanged = true;
        NoteTextBox.Text = string.Empty;
        _suppressTextChanged = false;
        SaveTextNow();
    }

    // ===== 标题栏按钮 =====

    private void OnToggleTopmost(object sender, RoutedEventArgs e)
    {
        Topmost = !Topmost;
        TopmostButton.Opacity = Topmost ? 1.0 : 0.45;

        var settings = DatabaseService.Instance.GetSettings();
        settings.StickyNoteTopmost = Topmost;
        DatabaseService.Instance.SaveSettings(settings);
    }

    private void OnOpenMainWindow(object sender, RoutedEventArgs e) => _openMainWindow();

    private void OnHide(object sender, RoutedEventArgs e)
    {
        _isHiding = true;
        _hideStickyNote();
    }
}
