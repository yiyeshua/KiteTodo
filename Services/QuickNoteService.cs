// ============================================================================
// QuickNoteService.cs — 轻量记事本的文件系统服务
// 所有笔记都是磁盘上真实的 .txt 文件，目录即文件夹，不经过 LiteDB。
// 存储根目录：%LOCALAPPDATA%\KiteTodo\QuickNotes
// 子文档约定：文档 a.txt 的子文档放在同级的 a.txt.children\ 目录中，
//            该目录在界面上挂到 a.txt 节点下，不显示为普通文件夹。
// ============================================================================

using System.Collections.Generic;
using System.IO;
using System.Text;
using KiteTodo.Models;

namespace KiteTodo.Services;

/// <summary>
/// 轻量记事本的纯文件系统服务。
/// 负责目录树构建、文件夹/文档的增删改查、文本读写。
/// </summary>
public class QuickNoteService
{
    /// <summary>子文档容器的目录后缀（保留名，不在树中单独显示）</summary>
    private const string ChildContainerSuffix = ".children";

    /// <summary>文本编码：UTF-8 无 BOM，兼容 Windows 记事本与主流编辑器</summary>
    private static readonly Encoding TextEncoding = new UTF8Encoding(false);

    /// <summary>轻量记事本的根目录</summary>
    public string RootPath { get; }

    public QuickNoteService()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        RootPath = Path.Combine(appData, "KiteTodo", "QuickNotes");
        EnsureRoot();
    }

    /// <summary>确保根目录存在</summary>
    public void EnsureRoot()
    {
        Directory.CreateDirectory(RootPath);
    }

    /// <summary>构建整棵目录树（文件夹 + txt 文档 + 文档的子文档）</summary>
    public List<QuickNoteNode> BuildTree()
    {
        EnsureRoot();
        var roots = new List<QuickNoteNode>();
        try
        {
            BuildNodes(RootPath, null, roots);
        }
        catch (Exception)
        {
            // 磁盘读取异常时返回已构建的部分，不让整个页面崩溃
        }
        return roots;
    }

    /// <summary>递归构建某一目录下的节点</summary>
    private void BuildNodes(string directoryPath, QuickNoteNode? parent, ICollection<QuickNoteNode> output)
    {
        // 先处理文件夹
        foreach (var dir in SafeEnumerateDirectories(directoryPath))
        {
            var name = Path.GetFileName(dir);

            // 跳过属于某篇文档的子文档容器目录（它由文档节点负责加载）
            // 目录名形如"笔记名.txt.children"，去掉 .children 后已经包含 .txt，不能再拼一次
            if (name.EndsWith(ChildContainerSuffix, StringComparison.OrdinalIgnoreCase))
            {
                var ownerDoc = name[..^ChildContainerSuffix.Length];
                if (File.Exists(Path.Combine(directoryPath, ownerDoc)))
                    continue;
            }

            var node = new QuickNoteNode
            {
                Name = name,
                FullPath = dir,
                NodeType = QuickNoteNodeType.Folder,
                Parent = parent
            };
            output.Add(node);
            BuildNodes(dir, node, node.Children);
        }

        // 再处理 txt 文档
        foreach (var file in SafeEnumerateFiles(directoryPath, "*.txt"))
        {
            var node = new QuickNoteNode
            {
                Name = Path.GetFileNameWithoutExtension(file),
                FullPath = file,
                NodeType = QuickNoteNodeType.Document,
                Parent = parent
            };
            output.Add(node);

            // 加载该文档的子文档容器
            var childDir = file + ChildContainerSuffix;
            if (Directory.Exists(childDir))
                BuildNodes(childDir, node, node.Children);
        }
    }

    /// <summary>安全地枚举子目录，忽略无权限等异常</summary>
    private static IEnumerable<string> SafeEnumerateDirectories(string path)
    {
        try
        {
            return Directory.GetDirectories(path).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        }
        catch
        {
            return [];
        }
    }

    /// <summary>安全地枚举指定后缀的文件，忽略无权限等异常</summary>
    private static IEnumerable<string> SafeEnumerateFiles(string path, string pattern,
        SearchOption option = SearchOption.TopDirectoryOnly)
    {
        try
        {
            return Directory.GetFiles(path, pattern, option)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        }
        catch
        {
            return [];
        }
    }

    /// <summary>新建文件夹。parentPath 为 null 或根目录时建在根下</summary>
    public string CreateFolder(string? parentPath, string name)
    {
        var dir = Path.Combine(NormalizeParent(parentPath), SanitizeName(name));
        dir = MakeUniquePath(dir, isDirectory: true);
        Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>新建 txt 文档，返回完整路径</summary>
    public string CreateDocument(string? parentPath, string name)
    {
        var dir = NormalizeParent(parentPath);
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, SanitizeName(name) + ".txt");
        file = MakeUniquePath(file, isDirectory: false);
        File.WriteAllText(file, string.Empty, TextEncoding);
        return file;
    }

    /// <summary>为某篇文档新建子文档，子文档存放在同名 .children 目录中</summary>
    public string CreateChildDocument(string documentPath, string name)
    {
        var childDir = documentPath + ChildContainerSuffix;
        Directory.CreateDirectory(childDir);
        var file = Path.Combine(childDir, SanitizeName(name) + ".txt");
        file = MakeUniquePath(file, isDirectory: false);
        File.WriteAllText(file, string.Empty, TextEncoding);
        return file;
    }

    /// <summary>读取文本内容（自动识别 BOM）</summary>
    public string ReadText(string path)
    {
        try
        {
            return File.ReadAllText(path, Encoding.UTF8);
        }
        catch
        {
            return string.Empty;
        }
    }

    /// <summary>写入文本内容</summary>
    public void WriteText(string path, string content)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(path, content, TextEncoding);
    }

    /// <summary>重命名节点（文件夹 / 文档），文档会同步处理子文档容器目录</summary>
    public void Rename(QuickNoteNode node, string newName)
    {
        var safeName = SanitizeName(newName);
        if (string.IsNullOrWhiteSpace(safeName))
            return;

        if (node.NodeType == QuickNoteNodeType.Folder)
        {
            var target = Path.Combine(Path.GetDirectoryName(node.FullPath)!, safeName);
            if (PathsEqual(target, node.FullPath)) return;
            target = MakeUniquePath(target, isDirectory: true, excludePath: node.FullPath);
            Directory.Move(node.FullPath, target);
            node.FullPath = target;
            node.Name = Path.GetFileName(target);
        }
        else
        {
            var dir = Path.GetDirectoryName(node.FullPath)!;
            var target = Path.Combine(dir, safeName + ".txt");
            if (!PathsEqual(target, node.FullPath))
            {
                target = MakeUniquePath(target, isDirectory: false, excludePath: node.FullPath);
                File.Move(node.FullPath, target);

                // 同步重命名子文档容器目录
                var oldChildDir = node.FullPath + ChildContainerSuffix;
                if (Directory.Exists(oldChildDir))
                    Directory.Move(oldChildDir, target + ChildContainerSuffix);

                node.FullPath = target;
                node.Name = Path.GetFileNameWithoutExtension(target);
            }
        }
    }

    /// <summary>删除节点。文档的 .children 目录会一并删除；文件夹递归删除</summary>
    public void Delete(QuickNoteNode node)
    {
        if (node.NodeType == QuickNoteNodeType.Folder)
        {
            if (Directory.Exists(node.FullPath))
                Directory.Delete(node.FullPath, recursive: true);
        }
        else
        {
            if (File.Exists(node.FullPath))
                File.Delete(node.FullPath);
            var childDir = node.FullPath + ChildContainerSuffix;
            if (Directory.Exists(childDir))
                Directory.Delete(childDir, recursive: true);
        }
    }

    /// <summary>判断节点对应的磁盘对象是否还存在</summary>
    public bool Exists(QuickNoteNode node)
    {
        return node.NodeType == QuickNoteNodeType.Folder
            ? Directory.Exists(node.FullPath)
            : File.Exists(node.FullPath);
    }

    /// <summary>获取相对根目录的显示路径，便于在搜索结果里标明笔记所在位置</summary>
    public string GetDisplayPath(string path)
    {
        try
        {
            var relative = Path.GetRelativePath(RootPath, path);
            return relative.StartsWith("..", StringComparison.Ordinal) ? Path.GetFileName(path) : relative;
        }
        catch
        {
            return Path.GetFileName(path);
        }
    }

    /// <summary>获取文件所在的文件夹路径（用于资源管理器打开）</summary>
    public string GetContainingFolder(string path)
    {
        var dir = Path.GetDirectoryName(path);
        return string.IsNullOrEmpty(dir) ? RootPath : dir;
    }

    // ===== 备份 / 恢复 / 搜索支持 =====

    /// <summary>
    /// 导出全部笔记文本，键为相对根目录的路径（统一用 / 分隔，便于跨机器恢复）。
    /// 包含 .children 子文档目录里的 txt，保持目录结构即可完整还原。
    /// </summary>
    public Dictionary<string, string> ExportAllTexts()
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(RootPath))
            return result;

        foreach (var file in SafeEnumerateFiles(RootPath, "*.txt", SearchOption.AllDirectories))
        {
            try
            {
                var relative = Path.GetRelativePath(RootPath, file).Replace('\\', '/');
                // 用 UTF8 读取可自动识别 BOM，写回时统一为无 BOM
                result[relative] = File.ReadAllText(file, Encoding.UTF8);
            }
            catch
            {
                // 单个文件读失败不影响整体备份
            }
        }
        return result;
    }

    /// <summary>
    /// 合并导入备份中的笔记文本。绝不删除本机已有文件：
    /// 同名且内容一致则跳过；内容不同则另存为"...(恢复冲突 时间).txt"，交给用户自行取舍。
    /// 返回 (新增数, 跳过数, 冲突另存数)。
    /// </summary>
    public (int Added, int Skipped, int Conflict) ImportTexts(IDictionary<string, string>? texts)
    {
        if (texts == null || texts.Count == 0)
            return (0, 0, 0);

        var root = Path.GetFullPath(RootPath);
        var rootPrefix = root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var added = 0;
        var skipped = 0;
        var conflict = 0;

        foreach (var pair in texts)
        {
            if (string.IsNullOrWhiteSpace(pair.Key))
                continue;

            // 备份里的路径统一用 /，这里转换回本机分隔符
            var relative = pair.Key.Replace('/', Path.DirectorySeparatorChar);
            string full;
            try
            {
                full = Path.GetFullPath(Path.Combine(root, relative));
            }
            catch
            {
                skipped++;
                continue;
            }

            // 防目录穿越：必须仍在 QuickNotes 根目录内
            if (!full.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
            {
                skipped++;
                continue;
            }

            try
            {
                var dir = Path.GetDirectoryName(full);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                if (!File.Exists(full))
                {
                    WriteText(full, pair.Value ?? string.Empty);
                    added++;
                    continue;
                }

                var existing = ReadText(full);
                if (string.Equals(existing, pair.Value ?? string.Empty, StringComparison.Ordinal))
                {
                    skipped++; // 内容一致，无需处理
                    continue;
                }

                // 内容不同：保留本机文件，备份内容另存一份
                var ext = Path.GetExtension(full);
                var nameWithoutExt = Path.GetFileNameWithoutExtension(full);
                var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                var conflictPath = Path.Combine(
                    Path.GetDirectoryName(full)!,
                    $"{nameWithoutExt}(恢复冲突 {stamp}){ext}");
                WriteText(conflictPath, pair.Value ?? string.Empty);
                conflict++;
            }
            catch
            {
                // 单个文件失败不影响其余笔记恢复
                skipped++;
            }
        }

        return (added, skipped, conflict);
    }

    /// <summary>
    /// 在全部笔记中搜索关键词，返回命中文件路径与摘要片段。
    /// 摘要取第一个命中位置前后各 40 个字符，并压平换行，便于在搜索结果里一行显示。
    /// </summary>
    public List<(string FilePath, string Title, string Excerpt)> Search(string keyword, int maxResults = 100)
    {
        var hits = new List<(string, string, string)>();
        if (string.IsNullOrWhiteSpace(keyword) || !Directory.Exists(RootPath))
            return hits;

        foreach (var file in SafeEnumerateFiles(RootPath, "*.txt", SearchOption.AllDirectories))
        {
            if (hits.Count >= maxResults)
                break;

            try
            {
                var text = File.ReadAllText(file, Encoding.UTF8);
                var index = text.IndexOf(keyword, StringComparison.OrdinalIgnoreCase);
                if (index < 0)
                    continue;

                var start = Math.Max(0, index - 40);
                var length = Math.Min(text.Length - start, keyword.Length + 80);
                var excerpt = text.Substring(start, length)
                    .Replace("\r", " ")
                    .Replace("\n", " ")
                    .Trim();
                if (start > 0) excerpt = "…" + excerpt;
                if (start + length < text.Length) excerpt += "…";

                hits.Add((file, Path.GetFileNameWithoutExtension(file), excerpt));
            }
            catch
            {
                // 单个文件读失败跳过
            }
        }
        return hits;
    }

    /// <summary>把父路径规范化到根目录范围内，避免越界访问</summary>
    private string NormalizeParent(string? parentPath)
    {
        if (string.IsNullOrWhiteSpace(parentPath))
            return RootPath;

        var full = Path.GetFullPath(parentPath);
        var root = Path.GetFullPath(RootPath) + Path.DirectorySeparatorChar;
        if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            return full;

        return RootPath;
    }

    /// <summary>清理文件名中的非法字符</summary>
    private static string SanitizeName(string name)
    {
        var trimmed = (name ?? string.Empty).Trim();
        foreach (var c in Path.GetInvalidFileNameChars())
            trimmed = trimmed.Replace(c, '_');
        return string.IsNullOrWhiteSpace(trimmed) ? "未命名" : trimmed;
    }

    /// <summary>若路径已存在则追加 (2)(3)... 生成唯一路径</summary>
    private static string MakeUniquePath(string path, bool isDirectory, string? excludePath = null)
    {
        if (!FileOrDirectoryExists(path, isDirectory))
            return path;
        if (excludePath != null && PathsEqual(path, excludePath))
            return path;

        var dir = Path.GetDirectoryName(path)!;
        var name = Path.GetFileNameWithoutExtension(path);
        var ext = isDirectory ? string.Empty : Path.GetExtension(path);

        for (var i = 2; ; i++)
        {
            var candidate = Path.Combine(dir, $"{name}({i}){ext}");
            if (!FileOrDirectoryExists(candidate, isDirectory))
                return candidate;
        }
    }

    private static bool FileOrDirectoryExists(string path, bool isDirectory)
    {
        return isDirectory ? Directory.Exists(path) : File.Exists(path);
    }

    private static bool PathsEqual(string a, string b)
    {
        return string.Equals(
            Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar),
            Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase);
    }
}
