// ============================================================================
// AppSettings.cs - 应用设置数据模型
// 对应数据库中的 "settings" 集合，始终只有一条记录（Id=1），单例模式
// ============================================================================

namespace KiteTodo.Models;

/// <summary>
/// 应用全局设置实体类。数据库中只存一条（Id=1），通过 DatabaseService 读写。
/// </summary>
public class AppSettings
{
    /// <summary>固定为 1，保证数据库中只有一条设置记录</summary>
    public int Id { get; set; } = 1;

    /// <summary>主题模式："Light" 或 "Dark"</summary>
    public string ThemeMode { get; set; } = "Light";

    /// <summary>番茄钟专注时长（分钟），默认 25 分钟</summary>
    public int PomodoroDuration { get; set; } = 25;

    /// <summary>短休息时长（分钟），默认 5 分钟</summary>
    public int ShortBreakDuration { get; set; } = 5;

    /// <summary>长休息时长（分钟），默认 15 分钟</summary>
    public int LongBreakDuration { get; set; } = 15;

    /// <summary>每完成几个番茄钟后进入长休息，默认 4 轮</summary>
    public int LongBreakInterval { get; set; } = 4;

    /// <summary>是否开机自启动</summary>
    public bool LaunchAtStartup { get; set; }

    /// <summary>专注完成提醒弹窗显示时长（秒），默认 5 秒</summary>
    public int ToastDurationSeconds { get; set; } = 5;

    /// <summary>是否在开始专注时弹出对话框（记录备注/心情）</summary>
    public bool ShowFocusStartDialog { get; set; } = true;

    /// <summary>是否在专注/休息完成时播放提示音</summary>
    public bool EnableCompletionSound { get; set; } = true;

    /// <summary>提示音名称：Default / Chime / Bell / Ding</summary>
    public string CompletionSoundName { get; set; } = "Default";

    /// <summary>用户自定义的标签列表（预定义标签之外的）</summary>
    public List<string> CustomTags { get; set; } = new();

    /// <summary>Markdown 阅读页是否默认打开为源码模式</summary>
    public bool MarkdownReaderSourceMode { get; set; }

    /// <summary>Markdown 阅读页默认缩放百分比</summary>
    public int MarkdownReaderZoomPercent { get; set; } = 118;

    /// <summary>Markdown 阅读页是否默认显示目录</summary>
    public bool MarkdownReaderShowOutline { get; set; }

    // 以下字段为历史遗留（浮窗功能已移除），保留以避免数据库迁移问题
    public bool ShowMiniWindow { get; set; }
    public double MiniWindowX { get; set; } = 100;
    public double MiniWindowY { get; set; } = 100;
    public double MiniWindowWidth { get; set; } = 220;
    public double MiniWindowHeight { get; set; } = 280;
    public double MainWindowWidth { get; set; } = 1000;
    public double MainWindowHeight { get; set; } = 680;

    // ===== 桌面便签 =====
    /// <summary>是否显示桌面便签（启动时按上次状态恢复，默认开启）</summary>
    public bool ShowStickyNote { get; set; } = true;

    /// <summary>便签窗口位置，-1 表示尚未保存过（首次启动贴右下角）</summary>
    public double StickyNoteX { get; set; } = -1;
    public double StickyNoteY { get; set; } = -1;

    /// <summary>便签窗口尺寸</summary>
    public double StickyNoteWidth { get; set; } = 300;
    public double StickyNoteHeight { get; set; } = 430;

    /// <summary>便签是否始终置顶</summary>
    public bool StickyNoteTopmost { get; set; } = true;

    // 以下两个字段是「便签内嵌待办列表」旧版遗留，现已不再使用；
    // 保留字段只是为了避免旧 LiteDB 记录反序列化时出现字段差异。
    public bool StickyNoteShowOverdue { get; set; } = true;
    public bool StickyNoteShowCompleted { get; set; }
}
