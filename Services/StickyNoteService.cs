// ============================================================================
// StickyNoteService.cs — 桌面便笺的数据服务
//
// 设计原则（按用户要求做了减法）：
// 1. 便笺只有一份纯文本，磁盘上是真实的 .txt（UTF-8 无 BOM），启动快、不依赖数据库；
// 2. 便笺 → 待办是单向的：点「转待办」把没做完的内容按行加入今日待办；
//    便笺不读取、不展示、不同步待办列表；
// 3. 转换时自动跳过「已勾选项」和「今日已存在的同名待办」，避免重复添加；
//    成功转走的行从便笺移除，未转的行原样保留；
// 4. 「显示为便笺」贴入的是一整块：「☐ 标题」+ 两个空格缩进的详细内容/子任务续行，
//    转待办时整块还原成同一条待办（详细内容 + 子任务清单），不会被拆成多条。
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

    /// <summary>「显示为便笺」贴入的待办标题行前缀</summary>
    public const string PastedTitlePrefix = "☐ ";

    /// <summary>「显示为便笺」贴入的详细内容 / 子任务续行缩进（两个空格）</summary>
    public const string DetailIndent = "  ";

    private static readonly Encoding TextEncoding = new UTF8Encoding(false);

    /// <summary>清单行，例如 "- [ ] 买牛奶"、"[x] 已完成"、"☐ 贴进来的待办"</summary>
    private static readonly Regex ChecklistLineRegex = new(
        @"^\s*(?:[-*+]\s*)?\[(?<state>[ xX])\]\s*(?<text>.+?)\s*$",
        RegexOptions.Compiled);

    /// <summary>贴入的子任务清单行，例如 "  · [ ] 收集数据"、"  · [x] 发给组长"</summary>
    private static readonly Regex PastedSubtaskRegex = new(
        @"^\s*·\s*\[(?<state>[ xX])\]\s*(?<text>.+?)\s*$",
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

    // ===== 单条待办 → 便笺文本块 =====

    /// <summary>
    /// 把一条待办（标题 + 详细内容 + 子任务清单）格式化成便笺里的一段文本。
    /// 格式：「☐ 标题」首行 + 两个空格缩进的续行；子任务用「· [ ] / · [x]」表示。
    /// ConvertToTodos 能把这一段无损还原成同一条待办，不会拆成多条。
    /// </summary>
    public static string BuildTodoSnippet(TodoItem item)
    {
        var title = (item.Title ?? string.Empty).Trim();
        if (title.Length == 0)
            return string.Empty;

        var block = new List<string> { PastedTitlePrefix + title };

        // 详细内容逐行贴入，保留原有分段
        var description = (item.Description ?? string.Empty)
            .Replace("\r\n", "\n")
            .Replace('\r', '\n');
        foreach (var raw in description.Split('\n'))
            block.Add(raw.Length == 0
                ? string.Empty
                : DetailIndent + raw);

        foreach (var sub in item.Subtasks ?? [])
        {
            var subTitle = (sub.Title ?? string.Empty)
                .Replace("\r\n", " ")
                .Replace('\n', ' ')
                .Replace('\r', ' ')
                .Trim();
            if (subTitle.Length == 0)
                continue;

            block.Add(DetailIndent
                      + (sub.IsCompleted ? "· [x] " : "· [ ] ")
                      + subTitle);
        }

        // 末尾空行不贴，避免纸条上出现无意义空行
        while (block.Count > 1 && block[^1].Length == 0)
            block.RemoveAt(block.Count - 1);

        return string.Join("\n", block);
    }

    // ===== 随手记 → 今日待办 =====

    /// <summary>
    /// 把便笺内容转成今日待办。
    /// 有选中文字时只处理选中部分，否则处理全文；普通文本仍是一行一条待办。
    /// 「显示为便笺」贴入的条目是「☐ 标题 + 两个空格缩进的续行」：续行会合并成
    /// 同一条待办的详细内容（其中「· [ ] / · [x]」还原成子任务清单），不会拆成多条；
    /// 成功转走的整块（标题 + 续行）从便笺移除，未转的原样保留。
    /// 返回新增条数和需要写回文本框的新文本。
    /// </summary>
    public (int Added, string UpdatedText) ConvertToTodos(string? text, string? selectedText)
    {
        var source = text ?? string.Empty;
        var scope = string.IsNullOrWhiteSpace(selectedText) ? source : selectedText!;

        // 只选中「☐ 标题」一行时，把它后面缩进的详细内容续行一起纳入转换范围，
        // 否则续行会孤立留在便笺里，下次可能被当成一条新待办。
        if (scope != source)
        {
            var trimmed = scope.TrimEnd('\r', '\n');
            var match = Regex.Match(source,
                Regex.Escape(trimmed) + @"(?<extra>(?:\r?\n[ \t]{2}[^\r\n]*)+)",
                RegexOptions.CultureInvariant);
            if (match.Success)
                scope = trimmed + match.Groups["extra"].Value;
        }

        var todaysTodos = _todoService.GetTodosByDate(DateTime.Today);
        var existing = new HashSet<string>(
            todaysTodos.Select(t => t.Title.Trim()),
            StringComparer.OrdinalIgnoreCase);
        var sortOrder = todaysTodos.Count;

        var lines = scope.Replace("\r\n", "\n").Split('\n');
        var keep = new List<string>();      // 未转走的原文行
        var added = 0;

        // 当前正在累积的一条待办：首行 + 若干详细内容续行
        List<string>? rawBlock = null;
        string title = string.Empty;
        List<string> detailLines = [];
        List<TodoSubtask> subtasks = [];
        bool skip = false;

        void Flush()
        {
            if (rawBlock == null)
                return;

            // 空标题、今日同名待办、本批次重复项：整块原样保留，绝不误删用户内容
            if (skip || title.Length == 0 || existing.Contains(title))
            {
                keep.AddRange(rawBlock);
            }
            else
            {
                _todoService.Add(new TodoItem
                {
                    Title = Truncate(title, 120),
                    Description = detailLines.Count > 0
                        ? string.Join("\n", detailLines).Trim()
                        : null,
                    Subtasks = subtasks,
                    ScheduledDate = DateTime.Today,
                    SortOrder = sortOrder++,
                    Category = SourceCategory
                });

                existing.Add(title);
                added++;
                // 成功转走的整块（含详细内容续行）不再留在便笺里
            }

            // 每次都换新集合，避免复用引用影响刚写入数据库的 TodoItem
            rawBlock = null;
            title = string.Empty;
            detailLines = [];
            subtasks = [];
            skip = false;
        }

        foreach (var raw in lines)
        {
            var line = raw.Trim();

            // 只有「显示为便笺」贴入的条目（首行是 ☐ 标题）后面的缩进行才算详细内容，
            // 普通随手记里的缩进行仍按一行一条待办处理，保持原有行为。
            if (rawBlock != null
                && rawBlock[0].StartsWith(PastedTitlePrefix, StringComparison.Ordinal)
                && raw.StartsWith(DetailIndent, StringComparison.Ordinal))
            {
                rawBlock.Add(raw);
                if (line.Length == 0)
                {
                    detailLines.Add(string.Empty);
                    continue;
                }

                var subtask = PastedSubtaskRegex.Match(line);
                if (subtask.Success)
                {
                    subtasks.Add(new TodoSubtask
                    {
                        Title = subtask.Groups["text"].Value.Trim(),
                        IsCompleted = subtask.Groups["state"].Value != " "
                    });
                }
                else
                {
                    detailLines.Add(raw[DetailIndent.Length..]);
                }
                continue;
            }

            // 新的一行开始前，先结算上一条待办
            Flush();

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

            title = checklist.Success
                ? checklist.Groups["text"].Value.Trim()
                : line.TrimStart('-', '*', '+', '☐', '·', ' ', '\t').Trim();

            rawBlock = new List<string> { raw };
            skip = title.Length == 0;
        }

        Flush();

        if (added == 0)
            return (0, source);

        var kept = string.Join("\n", keep).Trim('\n');
        var updated = scope == source ? kept : source.Replace(scope, kept);
        return (added, updated);
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength] + "…";
}
