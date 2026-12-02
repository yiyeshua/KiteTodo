// ============================================================================
// QuickNoteConvertService.cs — 轻量笔记与主程序数据的转换服务
// 把纯 txt 笔记转成待办 / 事项池事项，或从清单文本批量提取待办。
// 设计原则：转换只读 txt，绝不删除或修改原文件（原文默认保留）。
// ============================================================================

using System.IO;
using System.Text.RegularExpressions;
using KiteTodo.Models;

namespace KiteTodo.Services;

/// <summary>
/// 轻量笔记 → 待办 / 事项池的转换入口。
/// 标题取文件名（若首行是 Markdown 一级标题则优先取标题文字），全文作为描述，
/// 并统一打上「轻量笔记」分类便于在主程序里筛选来源。
/// </summary>
public class QuickNoteConvertService
{
    /// <summary>转换产生的待办/事项统一使用的分类标签</summary>
    public const string SourceCategory = "轻量笔记";

    /// <summary>Markdown 清单行，例如 "- [ ] 买牛奶" 或 "* [x] 已做完"</summary>
    private static readonly Regex ChecklistLineRegex = new(
        @"^\s*[-*+]\s*\[(?<state>[ xX])\]\s*(?<text>.+?)\s*$",
        RegexOptions.Compiled);

    private readonly TodoService _todoService = new();
    private readonly BacklogService _backlogService = new();

    /// <summary>把整篇笔记转成一条待办，默认排期到今天</summary>
    public TodoItem ConvertToTodo(string filePath, string content, DateTime? scheduledDate = null)
    {
        var todo = new TodoItem
        {
            Title = BuildTitle(filePath, content),
            Description = content,
            ScheduledDate = (scheduledDate ?? DateTime.Today).Date,
            Priority = 0,
            Category = SourceCategory
        };
        return _todoService.Add(todo);
    }

    /// <summary>把整篇笔记转成一条事项池事项（不排期）</summary>
    public BacklogItem ConvertToBacklog(string filePath, string content)
    {
        var item = new BacklogItem
        {
            Title = BuildTitle(filePath, content),
            Description = content,
            Priority = 0,
            Category = SourceCategory,
            Status = BacklogItem.StatusPending
        };
        return _backlogService.Add(item);
    }

    /// <summary>
    /// 批量提取文本里未勾选的清单行（- [ ] xxx），每行生成一条待办，默认排期今天。
    /// 已勾选（- [x]）的行会被跳过，避免把已完成的事重新加进今日待办。
    /// </summary>
    public List<TodoItem> ExtractChecklistTodos(string content, DateTime? scheduledDate = null)
    {
        var result = new List<TodoItem>();
        if (string.IsNullOrWhiteSpace(content))
            return result;

        var date = (scheduledDate ?? DateTime.Today).Date;
        foreach (var rawLine in content.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            var match = ChecklistLineRegex.Match(line);
            if (!match.Success)
                continue;
            if (!string.Equals(match.Groups["state"].Value, " ", StringComparison.Ordinal))
                continue; // 已勾选，跳过

            var text = match.Groups["text"].Value.Trim();
            if (text.Length == 0)
                continue;

            var todo = new TodoItem
            {
                Title = Truncate(text, 120),
                ScheduledDate = date,
                Priority = 0,
                Category = SourceCategory
            };
            result.Add(_todoService.Add(todo));
        }
        return result;
    }

    /// <summary>预扫描清单里有多少条未勾选项，供界面先给出确认数量</summary>
    public static int CountPendingChecklistItems(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return 0;

        var count = 0;
        foreach (var rawLine in content.Split('\n'))
        {
            var match = ChecklistLineRegex.Match(rawLine.TrimEnd('\r'));
            if (match.Success && match.Groups["state"].Value == " ")
                count++;
        }
        return count;
    }

    /// <summary>
    /// 生成标题：优先取首个 Markdown 一级标题（# 标题），否则用文件名。
    /// 这样「随手写的清单」转换后不会得到一堆「新建笔记」这种无意义标题。
    /// </summary>
    private static string BuildTitle(string filePath, string content)
    {
        if (!string.IsNullOrWhiteSpace(content))
        {
            foreach (var rawLine in content.Split('\n'))
            {
                var line = rawLine.Trim().TrimEnd('\r');
                if (line.Length == 0)
                    continue;
                if (line.StartsWith("# ", StringComparison.Ordinal))
                    return Truncate(line[2..].Trim(), 120);
                break; // 只看第一个非空行
            }
        }

        var name = Path.GetFileNameWithoutExtension(filePath);
        return string.IsNullOrWhiteSpace(name) ? "轻量笔记" : Truncate(name, 120);
    }

    private static string Truncate(string text, int maxLength)
    {
        return text.Length <= maxLength ? text : text[..maxLength] + "…";
    }
}
