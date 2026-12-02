using KiteTodo.Models;

namespace KiteTodo.Services;

public class SearchService
{
    private readonly TodoService _todoService = new();
    private readonly BacklogService _backlogService = new();
    private readonly NoteService _noteService = new();
    private readonly QuickNoteService _quickNoteService = new();

    public List<SearchResultItem> Search(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return [];

        var results = new List<SearchResultItem>();

        results.AddRange(_todoService.Search(keyword).Select(item => new SearchResultItem
        {
            TargetType = SearchTargetType.Todo,
            Id = item.Id,
            Section = "待办",
            Title = item.Title,
            Description = item.Description,
            ScheduledDate = item.ScheduledDate,
            MetaText = $"{item.ScheduledDate:yyyy-MM-dd} · {(item.IsCompleted ? "已完成" : "未完成")}"
        }));

        results.AddRange(_backlogService.Search(keyword).Select(item => new SearchResultItem
        {
            TargetType = SearchTargetType.Backlog,
            Id = item.Id,
            Section = "事项池",
            Title = item.Title,
            Description = item.Description,
            MetaText = item.StatusText
        }));

        results.AddRange(_noteService.Search(keyword).Select(item => new SearchResultItem
        {
            TargetType = SearchTargetType.Note,
            Id = item.Id,
            Section = "记事本",
            Title = item.Title,
            Description = item.Content,
            MetaText = $"更新于 {item.UpdatedAt:yyyy-MM-dd HH:mm}"
        }));

        // 轻量笔记是磁盘上的纯 txt，不在 LiteDB 里，单独扫描
        foreach (var hit in _quickNoteService.Search(keyword))
        {
            results.Add(new SearchResultItem
            {
                TargetType = SearchTargetType.QuickNote,
                Section = "轻量笔记",
                Title = hit.Title,
                Description = hit.Excerpt,
                FilePath = hit.FilePath,
                MetaText = _quickNoteService.GetDisplayPath(hit.FilePath)
            });
        }

        return results
            .OrderBy(result => result.Section)
            .ThenByDescending(result => result.ScheduledDate ?? DateTime.MinValue)
            .ThenBy(result => result.Title)
            .ToList();
    }
}