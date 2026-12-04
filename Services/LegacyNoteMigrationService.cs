// ============================================================================
// LegacyNoteMigrationService.cs — 旧「记事本」数据一次性迁移到「轻量笔记」
//
// 背景：旧记事本的数据在 LiteDB 的 notes 集合里，轻量笔记是 QuickNotes 下的
// 纯 .txt 文件树。合并后只保留轻量笔记，需要把旧数据无损迁过去。
//
// 迁移策略：
//   * 每条 Note 生成一个 .txt，标题写进正文首行（"# 标题"），保住按标题搜索；
//   * ParentId 层级映射为轻量笔记的 .children 子文档（父笔记自身正文不丢）；
//   * 文件名冲突时由 QuickNoteService 自动加 (2)(3)，绝不覆盖已有文件；
//   * 保留创建/修改时间；原 LiteDB 数据不删除，方便回滚；
//   * 幂等标记放在 QuickNotes 目录之外，用户清空笔记目录也不会误触发重迁。
// ============================================================================

using System.IO;
using KiteTodo.Models;

namespace KiteTodo.Services;

/// <summary>迁移统计</summary>
public record LegacyMigrationStats(int Migrated = 0, int Skipped = 0);

/// <summary>
/// 把 LiteDB notes 集合迁成轻量笔记的纯文本文件树。
/// </summary>
public class LegacyNoteMigrationService
{
    private readonly QuickNoteService _quick = new();

    /// <summary>
    /// 幂等标记路径。放在 QuickNotes 之外，避免用户清空轻量笔记目录后重复迁移。
    /// </summary>
    private static readonly string MarkerPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "KiteTodo", ".legacy-notes-migrated.json");

    /// <summary>
    /// 启动时调用：未迁移过才执行。标记存在直接跳过。
    /// </summary>
    public LegacyMigrationStats MigrateIfNeeded()
    {
        try
        {
            if (File.Exists(MarkerPath))
                return new LegacyMigrationStats();

            var notes = DatabaseService.Instance.Notes.FindAll().ToList();
            if (notes.Count == 0)
            {
                WriteMarker();
                return new LegacyMigrationStats();
            }

            var stats = MigrateNotes(notes);
            WriteMarker();
            return stats;
        }
        catch
        {
            // 迁移失败不能影响应用启动；下次启动会重试（标记未写入）
            return new LegacyMigrationStats();
        }
    }

    /// <summary>
    /// 显式迁移给定的旧笔记集合。备份恢复旧 JSON 时调用，
    /// 把备份里的 Notes 字段一并转成轻量笔记，避免恢复后旧笔记"消失"。
    /// </summary>
    public LegacyMigrationStats MigrateNotes(IEnumerable<Note> notes)
    {
        var all = notes.Where(n => n != null).ToList();
        if (all.Count == 0)
            return new LegacyMigrationStats();

        var byParent = all.ToLookup(n => n.ParentId);
        var ids = new HashSet<int>(all.Select(n => n.Id));

        // 根节点：ParentId 为空，或指向已不存在的父节点（孤儿节点提升为根）
        var roots = all
            .Where(n => n.ParentId == null || !ids.Contains(n.ParentId.Value))
            .OrderBy(n => n.SortOrder)
            .ToList();

        var migrated = 0;
        var skipped = 0;
        var visited = new HashSet<int>();

        foreach (var root in roots)
            MigrateNode(root, null, byParent, visited, 0, ref migrated, ref skipped);

        return new LegacyMigrationStats(migrated, skipped);
    }

    private void MigrateNode(Note note, string? parentFilePath, ILookup<int?, Note> byParent,
        HashSet<int> visited, int depth, ref int migrated, ref int skipped)
    {
        // 防御异常数据：ID 重复或 ParentId 成环
        if (depth > 32 || !visited.Add(note.Id))
        {
            skipped++;
            return;
        }

        try
        {
            var title = string.IsNullOrWhiteSpace(note.Title)
                ? $"笔记_{note.Id}"
                : note.Title.Trim();

            // 父笔记自身有正文时，映射为"文档 + .children 子文档"，正文不会丢
            var path = parentFilePath == null
                ? _quick.CreateDocument(null, title)
                : _quick.CreateChildDocument(parentFilePath, title);

            var body = note.Content ?? string.Empty;
            var text = $"# {title}\n\n{body}";
            _quick.WriteText(path, text);

            if (note.CreatedAt != default)
                File.SetCreationTime(path, note.CreatedAt);
            if (note.UpdatedAt != default)
                File.SetLastWriteTime(path, note.UpdatedAt);

            migrated++;

            foreach (var child in byParent[note.Id].OrderBy(n => n.SortOrder))
                MigrateNode(child, path, byParent, visited, depth + 1, ref migrated, ref skipped);
        }
        catch
        {
            skipped++;
        }
    }

    private static void WriteMarker()
    {
        try
        {
            var dir = Path.GetDirectoryName(MarkerPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllText(MarkerPath,
                $"{{\"migratedAt\":\"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\"}}");
        }
        catch
        {
            // 标记写失败最多导致下次重复迁移，QuickNoteService 会自动加序号不覆盖
        }
    }

    /// <summary>清除迁移标记（供设置页"重新迁移"用，一般不需要）</summary>
    public static void ResetMarker()
    {
        try
        {
            if (File.Exists(MarkerPath))
                File.Delete(MarkerPath);
        }
        catch { /* 忽略 */ }
    }
}
