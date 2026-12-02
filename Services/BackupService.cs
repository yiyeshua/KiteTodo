using System.Text.Json;
using System.Text.Json.Serialization;
using KiteTodo.Models;

namespace KiteTodo.Services;

/// <summary>
/// 备份数据结构，包含所有集合的数据。
/// </summary>
public class BackupData
{
    public DateTime ExportedAt { get; set; }
    public List<TodoItem> Todos { get; set; } = new();
    public List<Note> Notes { get; set; } = new();
    public List<PomodoroRecord> Pomodoros { get; set; } = new();
    public List<BacklogItem> Backlogs { get; set; } = new();
    public List<FlowchartStorageItem> Flowcharts { get; set; } = new();
    public AppSettings? Settings { get; set; }

    /// <summary>
    /// 轻量笔记（纯 txt 文件）备份：键为相对 QuickNotes 根目录的路径，值为文本内容。
    /// 旧版本备份没有这个字段，恢复时按"缺失即跳过"处理。
    /// </summary>
    public Dictionary<string, string>? QuickNotes { get; set; }

    /// <summary>
    /// 桌面便签的随手记文本。旧版本备份为 null，恢复时跳过。
    /// 恢复采用追加合并，绝不覆盖本机正在写的内容。
    /// </summary>
    public string? StickyNoteText { get; set; }
}

/// <summary>
/// 数据备份与恢复服务。
/// 将全部数据导出为 JSON 文件，或从 JSON 文件恢复。
/// </summary>
public class BackupService
{
    private readonly DatabaseService _db = DatabaseService.Instance;
    private readonly QuickNoteService _quickNoteService = new();
    private readonly StickyNoteService _stickyNoteService = new();

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary>导出全部数据为 JSON 字符串</summary>
    public string ExportToJson()
    {
        var data = new BackupData
        {
            ExportedAt = DateTime.Now,
            Todos = _db.Todos.FindAll().ToList(),
            Notes = _db.Notes.FindAll().ToList(),
            Pomodoros = _db.Pomodoros.FindAll().ToList(),
            Backlogs = _db.Backlogs.FindAll().ToList(),
            Flowcharts = _db.Flowcharts.FindAll().ToList(),
            Settings = _db.GetSettings(),
            QuickNotes = _quickNoteService.ExportAllTexts(),
            StickyNoteText = _stickyNoteService.ReadText()
        };
        return JsonSerializer.Serialize(data, _jsonOptions);
    }

    /// <summary>从 JSON 字符串恢复全部数据（覆盖现有数据）</summary>
    public (bool Success, string Message) ImportFromJson(string json)
    {
        try
        {
            var data = JsonSerializer.Deserialize<BackupData>(json, _jsonOptions);
            if (data == null)
                return (false, "备份文件格式无效");

            // 清空并重新写入所有集合
            _db.Todos.DeleteAll();
            foreach (var item in data.Todos)
                _db.Todos.Insert(item);

            _db.Notes.DeleteAll();
            foreach (var item in data.Notes)
                _db.Notes.Insert(item);

            _db.Pomodoros.DeleteAll();
            foreach (var item in data.Pomodoros)
                _db.Pomodoros.Insert(item);

            _db.Backlogs.DeleteAll();
            foreach (var item in data.Backlogs)
                _db.Backlogs.Insert(item);

            _db.Flowcharts.DeleteAll();
            foreach (var item in data.Flowcharts)
                _db.Flowcharts.Insert(item);

            // 轻量笔记是独立的纯文本文件，不参与"清空重建"：
            // 只做合并导入，避免覆盖本机已有的笔记。
            var quickNoteStats = _quickNoteService.ImportTexts(data.QuickNotes);

            // 桌面便签随手记同样是独立纯文本：追加合并，保留本机原文
            var stickyRestored = false;
            if (!string.IsNullOrWhiteSpace(data.StickyNoteText))
            {
                var current = _stickyNoteService.ReadText();
                if (string.IsNullOrWhiteSpace(current))
                {
                    _stickyNoteService.WriteText(data.StickyNoteText);
                }
                else
                {
                    _stickyNoteService.WriteText(
                        current.TrimEnd() + "\n\n--- 来自备份 " +
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm") + " ---\n" +
                        data.StickyNoteText);
                }
                stickyRestored = true;
            }

            if (data.Settings != null)
            {
                data.Settings.Id = 1;
                _db.Settings.DeleteAll();
                _db.Settings.Insert(data.Settings);
            }

            var msg = $"恢复成功！待办 {data.Todos.Count} 条，笔记 {data.Notes.Count} 条，" +
                      $"番茄钟记录 {data.Pomodoros.Count} 条，事项池 {data.Backlogs.Count} 条，流程图 {data.Flowcharts.Count} 条。";

            if (data.QuickNotes == null)
            {
                msg += "\n该备份不含轻量笔记（旧版本备份），已跳过。";
            }
            else
            {
                msg += $"\n轻量笔记：新增 {quickNoteStats.Added} 篇，跳过 {quickNoteStats.Skipped} 篇，" +
                       $"冲突另存 {quickNoteStats.Conflict} 篇（本机原有文件未被删除）。";
            }

            if (stickyRestored)
                msg += "\n桌面便签随手记已追加合并（本机原文保留）。";

            msg += "\n建议重启应用以刷新所有页面。";
            return (true, msg);
        }
        catch (JsonException)
        {
            return (false, "备份文件格式无效，无法解析 JSON");
        }
        catch (Exception ex)
        {
            return (false, $"恢复失败：{ex.Message}");
        }
    }
}
