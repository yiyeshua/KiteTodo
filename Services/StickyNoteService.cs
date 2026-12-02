// ============================================================================
// StickyNoteService.cs — 桌面便笺的数据服务
//
// 设计原则（按用户要求做了减法）：
// 1. 便笺只有一份纯文本，磁盘上是真实的 .txt（UTF-8 无 BOM），启动快、不依赖数据库；
// 2. 便笺 → 待办是单向的：点「转待办」把没做完的内容按行加入今日待办；
//    便笺不读取、不展示、不同步待办列表；
// 3. 转换时自动跳过「已勾选项」和「今日已存在的同名待办」，避免重复添加；
//    成功转走的行从便笺移除，未转的行原样保留。
// 存储路径：%LOCALAPPDATA%\KiteTodo\StickyNote\sticky.txt
// ============================================================================

using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using KiteTodo.Models;

namespace KiteTodo.Services;

public class StickyNoteService
{
    /// <summary>便笺产生的待办统一使用的分类标签</summary>
    public const string SourceCategory = "桌面便笺";

    private static readonly Encoding TextEncoding = new UTF8Encoding(false);

    /// <summary>清单行，例如 "- [ ] 买牛奶"、"[x] 已完成"、"☐ 贴进来的待办"</summary>
    private static readonly Regex ChecklistLineRegex = new(
        @"^\s*(?:[-*+]\s*)?\[(?<state>[ xX])\]\s*(?<text>.+?)\s*$",
        RegexOptions.Compiled);

    private readonly TodoService _todoService = new();
    private readonly string _directory;

    /// <summary>随手记文本文件路径</summary>
    public string FilePath { get; }

    public StickyNoteService()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _directory = Path.Combine(appData, "KiteTodo", "StickyNote");
        FilePath = Path.Combine(_directory, "sticky.txt");
    }

    // ===== 随手记文本 =====

    public string ReadText()
    {
        try
        {
            return File.Exists(FilePath)
                ? File.ReadAllText(FilePath, TextEncoding)
                : string.Empty;
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    public void WriteText(string? text)
    {
        try
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllText(FilePath, text ?? string.Empty, TextEncoding);
        }
        catch (Exception)
        {
            // 磁盘异常不阻断界面输入，下次保存或退出时会重试
        }
    }

    // ===== 随手记 → 今日待办 =====

    /// <summary>
    /// 把便笺内容转成今日待办。
    /// 有选中文字时只处理选中部分，否则处理全文；一行一条待办。
    /// 返回新增条数和需要写回文本框的新文本（成功转走的行会被移除）。
    /// </summary>
    public (int Added, string UpdatedText) ConvertToTodos(string? text, string? selectedText)
    {
        var source = text ?? string.Empty;
        var scope = string.IsNullOrWhiteSpace(selectedText) ? source : selectedText!;

        var todaysTodos = _todoService.GetTodosByDate(DateTime.Today);
        var existing = new HashSet<string>(
            todaysTodos.Select(t => t.Title.Trim()),
            StringComparer.OrdinalIgnoreCase);
        var sortOrder = todaysTodos.Count;

        var lines = scope.Replace("\r\n", "\n").Split('\n');
        var keep = new List<string>();
        var added = 0;

        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0)
            {
                keep.Add(raw);
                continue;
            }

            var checklist = ChecklistLineRegex.Match(line);
            // "[x] xxx" 表示这条已经处理过，保留原文但不再生成待办
            if (checklist.Success && checklist.Groups["state"].Value != " ")
            {
                keep.Add(raw);
                continue;
            }

            var title = checklist.Success
                ? checklist.Groups["text"].Value.Trim()
                : line.TrimStart('-', '*', '+', '☐', '·', ' ', '\t').Trim();

            // 空行、同名今日待办、本批次重复项都跳过，原文保留，绝不误删用户内容
            if (title.Length == 0 || existing.Contains(title))
            {
                keep.Add(raw);
                continue;
            }

            _todoService.Add(new TodoItem
            {
                Title = Truncate(title, 120),
                ScheduledDate = DateTime.Today,
                SortOrder = sortOrder++,
                Category = SourceCategory
            });

            existing.Add(title);
            added++;
            // 已成功转成待办的行不再留在便笺里
        }

        if (added == 0)
            return (0, source);

        var kept = string.Join("\n", keep).Trim('\n');
        var updated = scope == source ? kept : source.Replace(scope, kept);
        return (added, updated);
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength] + "…";
}
