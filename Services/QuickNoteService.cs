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
using System.Text.Json;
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

    /// <summary>
    /// 回收站目录。特意放在 RootPath **之外**，这样目录树、搜索、备份都不会扫描到已删除内容。
    /// </summary>
    public string TrashPath { get; }

    /// <summary>回收站容器内的元数据文件名</summary>
    private const string TrashMetaFileName = "kitetodo-trash-meta.json";

    public QuickNoteService()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        RootPath = Path.Combine(appData, "KiteTodo", "QuickNotes");
        TrashPath = Path.Combine(appData, "KiteTodo", "QuickNotesTrash");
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
        var file = Path.Combine(dir, SanitizeDocumentName(name) + ".txt");
        file = MakeUniquePath(file, isDirectory: false);
        File.WriteAllText(file, string.Empty, TextEncoding);
        return file;
    }

    /// <summary>为某篇文档新建子文档，子文档存放在同名 .children 目录中</summary>
    public string CreateChildDocument(string documentPath, string name)
    {
        var childDir = documentPath + ChildContainerSuffix;
        Directory.CreateDirectory(childDir);
        var file = Path.Combine(childDir, SanitizeDocumentName(name) + ".txt");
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
        // 文档名要走「文档名」清洗（去掉用户误输的 .txt 尾巴），文件夹用普通名称
        var safeName = node.NodeType == QuickNoteNodeType.Folder
            ? SanitizeName(newName)
            : SanitizeDocumentName(newName);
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

    /// <summary>
    /// 删除节点：整体移入回收站（而不是真删），文档的 .children 目录随行。
    /// 返回元数据条目，便于界面提示"已移入回收站，可恢复"。
    /// </summary>
    public QuickNoteTrashItem MoveToTrash(QuickNoteNode node)
    {
        EnsureTrash();

        var id = DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + Guid.NewGuid().ToString("N")[..6];
        var container = Path.Combine(TrashPath, id);
        Directory.CreateDirectory(container);

        var storedName = Path.GetFileName(node.FullPath);
        var storedPath = Path.Combine(container, storedName);
        var isFolder = node.NodeType == QuickNoteNodeType.Folder;

        if (isFolder)
        {
            if (Directory.Exists(node.FullPath))
                Directory.Move(node.FullPath, storedPath);
        }
        else
        {
            if (File.Exists(node.FullPath))
                File.Move(node.FullPath, storedPath);

            // 子文档容器目录跟着一起搬走
            var childDir = node.FullPath + ChildContainerSuffix;
            if (Directory.Exists(childDir))
                Directory.Move(childDir, storedPath + ChildContainerSuffix);
        }

        var item = new QuickNoteTrashItem
        {
            Id = id,
            Name = isFolder ? storedName : Path.GetFileNameWithoutExtension(storedName),
            RelativePath = Path.GetRelativePath(RootPath, node.FullPath),
            StoredName = storedName,
            IsFolder = isFolder,
            DeletedAt = DateTime.Now
        };

        File.WriteAllText(
            Path.Combine(container, TrashMetaFileName),
            JsonSerializer.Serialize(item),
            TextEncoding);
        return item;
    }

    /// <summary>确保回收站目录存在</summary>
    private void EnsureTrash()
    {
        Directory.CreateDirectory(TrashPath);
    }

    /// <summary>列出回收站条目，按删除时间倒序；元数据丢失时按目录内容兜底解析</summary>
    public List<QuickNoteTrashItem> ListTrash()
    {
        EnsureTrash();
        var items = new List<QuickNoteTrashItem>();

        foreach (var dir in SafeEnumerateDirectories(TrashPath))
        {
            var metaPath = Path.Combine(dir, TrashMetaFileName);
            try
            {
                if (File.Exists(metaPath))
                {
                    var item = JsonSerializer.Deserialize<QuickNoteTrashItem>(File.ReadAllText(metaPath, Encoding.UTF8));
                    if (item != null)
                    {
                        item.Id = Path.GetFileName(dir);
                        items.Add(item);
                        continue;
                    }
                }

                // 元数据损坏：用容器里第一个非元数据项兜底
                var fallback = Directory.GetFileSystemEntries(dir)
                    .FirstOrDefault(p => !string.Equals(Path.GetFileName(p), TrashMetaFileName, StringComparison.OrdinalIgnoreCase));
                if (fallback == null)
                    continue;

                items.Add(new QuickNoteTrashItem
                {
                    Id = Path.GetFileName(dir),
                    Name = Path.GetFileNameWithoutExtension(fallback),
                    RelativePath = Path.GetFileName(fallback),
                    StoredName = Path.GetFileName(fallback),
                    IsFolder = Directory.Exists(fallback),
                    DeletedAt = Directory.GetCreationTime(dir)
                });
            }
            catch
            {
                // 单个条目损坏不影响列表
            }
        }

        return items.OrderByDescending(x => x.DeletedAt).ToList();
    }

    /// <summary>
    /// 从回收站恢复条目到原相对路径。若原位已被占用，自动追加 (2)(3)... 避免失败。
    /// 返回实际恢复到磁盘的完整路径。
    /// </summary>
    public string RestoreFromTrash(string id)
    {
        var container = Path.Combine(TrashPath, id);
        if (!Directory.Exists(container))
            throw new DirectoryNotFoundException("回收站条目不存在");

        var metaPath = Path.Combine(container, TrashMetaFileName);
        var item = File.Exists(metaPath)
            ? JsonSerializer.Deserialize<QuickNoteTrashItem>(File.ReadAllText(metaPath, Encoding.UTF8))
            : null;

        var relative = item?.RelativePath ?? string.Empty;
        var storedName = item?.StoredName ?? string.Empty;
        if (string.IsNullOrWhiteSpace(storedName))
        {
            storedName = Directory.GetFileSystemEntries(container)
                .Select(Path.GetFileName)
                .FirstOrDefault(n => !string.Equals(n, TrashMetaFileName, StringComparison.OrdinalIgnoreCase))
                ?? string.Empty;
        }

        var source = Path.Combine(container, storedName);
        var isFolder = item?.IsFolder ?? Directory.Exists(source);
        var relativeFull = string.IsNullOrWhiteSpace(relative)
            ? storedName
            : relative.Replace('/', Path.DirectorySeparatorChar);

        var target = Path.GetFullPath(Path.Combine(RootPath, relativeFull));
        var rootPrefix = Path.GetFullPath(RootPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!target.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
            target = Path.Combine(RootPath, storedName); // 防越界，退回根目录

        var dir = Path.GetDirectoryName(target);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        target = MakeUniquePath(target, isDirectory: isFolder);
        if (isFolder)
        {
            Directory.Move(source, target);
        }
        else
        {
            File.Move(source, target);
            var childSource = source + ChildContainerSuffix;
            if (Directory.Exists(childSource))
                Directory.Move(childSource, target + ChildContainerSuffix);
        }

        Directory.Delete(container, recursive: true);
        return target;
    }

    /// <summary>永久删除单条回收站条目</summary>
    public void PurgeTrashItem(string id)
    {
        var container = Path.Combine(TrashPath, id);
        if (Directory.Exists(container))
            Directory.Delete(container, recursive: true);
    }

    /// <summary>清空回收站</summary>
    public void EmptyTrash()
    {
        EnsureTrash();
        foreach (var dir in SafeEnumerateDirectories(TrashPath))
        {
            try { Directory.Delete(dir, recursive: true); }
            catch { /* 单个条目占用时跳过 */ }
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
    /// 判断是否为程序自动生成的副本（外部修改备份 / 恢复冲突另存）。
    /// 这类文件不该再被备份或搜索重复收录，否则备份会越滚越大、搜索会出现重复结果。
    /// 目录树仍会显示它们，方便用户查看或手动删除。
    /// </summary>
    private static bool IsGeneratedCopy(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        return name.Contains("(外部修改 ", StringComparison.Ordinal)
               || name.Contains("(恢复冲突 ", StringComparison.Ordinal);
    }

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
            // 自动副本不进备份，避免每次备份都把上一轮的副本再装一遍
            if (IsGeneratedCopy(file))
                continue;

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

            // 自动副本内容与他人重复，不参与搜索
            if (IsGeneratedCopy(file))
                continue;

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

    /// <summary>
    /// 保存前检测外部修改：磁盘内容与"本标签上次写入的内容"不一致时，
    /// 说明文件被其他编辑器改过，先把磁盘版本另存为副本再让调用方写回，避免静默覆盖。
    /// 返回是否生成了副本。
    /// </summary>
    public bool BackupExternalVersion(string path, string lastSavedContent)
    {
        try
        {
            if (!File.Exists(path))
                return false;

            var diskContent = File.ReadAllText(path, Encoding.UTF8);
            if (string.Equals(diskContent, lastSavedContent, StringComparison.Ordinal))
                return false;

            var dir = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(dir))
                return false;

            var name = Path.GetFileNameWithoutExtension(path);
            var ext = Path.GetExtension(path);
            var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var copy = Path.Combine(dir, $"{name}(外部修改 {stamp}){ext}");
            for (var i = 2; File.Exists(copy); i++)
                copy = Path.Combine(dir, $"{name}(外部修改 {stamp} {i}){ext}");

            File.Copy(path, copy);
            return true;
        }
        catch
        {
            return false;
        }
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

    /// <summary>
    /// 清理文件夹/文件名：过滤非法字符、结尾的点与空格、Windows 保留设备名，
    /// 并避开 .children 这个子文档容器专用后缀（否则该文件夹会被目录树当成容器而"消失"）。
    /// </summary>
    private static string SanitizeName(string name)
    {
        var trimmed = (name ?? string.Empty).Trim();
        foreach (var c in Path.GetInvalidFileNameChars())
            trimmed = trimmed.Replace(c, '_');

        // Windows 会静默忽略结尾的点/空格，导致返回的路径与磁盘实际名字不一致
        trimmed = trimmed.TrimEnd('.', ' ');

        // CON / NUL / COM1 等保留设备名不在 InvalidFileNameChars 里，
        // 直接拿去写文件会写到设备上，文件其实不存在（实测 CON.txt 写入后查不到）
        var stem = trimmed;
        var dot = stem.IndexOf('.');
        if (dot >= 0)
            stem = stem[..dot];
        if (IsReservedDeviceName(stem))
            trimmed = "_" + trimmed;

        // .children 结尾的普通文件夹会被 BuildNodes 当成某篇文档的子文档容器跳过
        if (trimmed.EndsWith(ChildContainerSuffix, StringComparison.OrdinalIgnoreCase))
            trimmed += "_";

        return string.IsNullOrWhiteSpace(trimmed) ? "未命名" : trimmed;
    }

    /// <summary>文档名清洗：在通用清洗之上，去掉用户手输的 .txt 尾巴，避免出现 笔记.txt.txt</summary>
    private static string SanitizeDocumentName(string name)
    {
        var safe = SanitizeName(name);
        if (safe.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            safe = safe[..^4].TrimEnd('.', ' ');
        return string.IsNullOrWhiteSpace(safe) ? "未命名" : safe;
    }

    /// <summary>判断是否为 Windows 保留设备名（大小写不敏感）</summary>
    private static bool IsReservedDeviceName(string stem)
    {
        if (string.IsNullOrEmpty(stem))
            return false;

        var upper = stem.ToUpperInvariant();
        if (upper is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$")
            return true;

        // COM1..COM9 / LPT1..LPT9
        return upper.Length == 4
               && (upper.StartsWith("COM", StringComparison.Ordinal)
                   || upper.StartsWith("LPT", StringComparison.Ordinal))
               && upper[3] >= '1' && upper[3] <= '9';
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
