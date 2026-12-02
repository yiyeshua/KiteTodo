namespace KiteTodo.Helpers;

public static class SearchNavigationRequest
{
    public static DateTime? PendingTodoDate { get; set; }

    public static int? PendingNoteId { get; set; }

    /// <summary>搜索结果指向的轻量笔记文件路径</summary>
    public static string? PendingQuickNotePath { get; set; }

    /// <summary>搜索关键词，用于打开笔记后高亮定位</summary>
    public static string? PendingQuickNoteKeyword { get; set; }

    public static void ClearTodo()
    {
        PendingTodoDate = null;
    }

    public static void ClearNote()
    {
        PendingNoteId = null;
    }

    public static void ClearQuickNote()
    {
        PendingQuickNotePath = null;
        PendingQuickNoteKeyword = null;
    }
}