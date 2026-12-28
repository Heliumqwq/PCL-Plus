using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PCL;

/// <summary>从其他启动器扫描到的实例条目。</summary>
public sealed class LauncherInstance
{
    public string Name { get; set; } = "";
    public string Source { get; set; } = "";
    /// <summary>实例在来源启动器中的根目录。</summary>
    public string Root { get; set; } = "";
    /// <summary>实际要复制到 PCL+ 的实例内容目录。</summary>
    public string GameDir { get; set; } = "";
    public bool IsVersionFolder { get; set; }
    public string VersionHint { get; set; } = "";
    public string LoaderHint { get; set; } = "";
    public long Bytes { get; set; }
    public int Files { get; set; }
    public string Note { get; set; } = "";

    public string DisplayTitle
    {
        get
        {
            var extra = new List<string>();
            if (!string.IsNullOrEmpty(VersionHint)) extra.Add(VersionHint);
            if (!string.IsNullOrEmpty(LoaderHint)) extra.Add(LoaderHint);
            var hint = extra.Count > 0 ? " · " + string.Join(" / ", extra) : "";
            return $"{Name}　[{Source}]{hint}";
        }
    }

    public string Detail
    {
        get
        {
            var size = Bytes > 0 ? $"{Bytes / 1024d / 1024d:0.##} MB / {Files} 个文件" : "未统计体积";
            return $"来源：{Source}\n目录：{GameDir}\n体积：{size}" +
                   (string.IsNullOrEmpty(Note) ? "" : $"\n提示：{Note}");
        }
    }
}

/// <summary>单个实例的导入结果。</summary>
public sealed class LauncherImportResult
{
    public bool Success { get; init; }
    public string TargetName { get; init; } = "";
    public string TargetPath { get; init; } = "";
    public int CopiedFiles { get; init; }
    public long CopiedBytes { get; init; }
    public List<string> Warnings { get; init; } = [];
    public string Message { get; init; } = "";
}

/// <summary>
///     启动器迁移+（参考方块盒子 / MoLaunch 的跨启动器导入思路）：
///     只读扫描 Prism / MultiMC / HMCL / 原版 .minecraft 等目录中的实例，安全复制到 PCL+ 当前游戏目录，
///     源目录保持原样不动。核心逻辑不依赖 WPF，便于离线测试。
/// </summary>
public static class ModLauncherImport
{
    private static readonly string[] SkippedDirs = ["libraries", "assets", ".git", "cache", "webcache"];

    /// <summary>自动探测常见其他启动器目录（排除当前 PCL+ 游戏目录）。</summary>
    public static List<string> DiscoverDefaultRoots(string currentMcFolder)
    {
        var roots = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var current = SafeFullPath(currentMcFolder);

        void Add(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            var full = SafeFullPath(path);
            if (full.Length == 0 || full == current) return;
            if (!Directory.Exists(full)) return;
            if (seen.Add(full)) roots.Add(full);
        }

        try
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            Add(Path.Combine(appData, "PrismLauncher", "instances"));
            Add(Path.Combine(appData, "MultiMC", "instances"));
            Add(Path.Combine(appData, "HMCL", ".minecraft"));
            Add(Path.Combine(appData, ".minecraft"));
            Add(Path.Combine(userProfile, ".minecraft"));
            Add(Path.Combine(userProfile, ".hmcl"));
        }
        catch
        {
            // 无法读取系统目录时保留已有结果
        }

        return roots;
    }

    /// <summary>扫描若干根目录下的其他启动器实例（只读）。</summary>
    public static List<LauncherInstance> Discover(IEnumerable<string> roots, string currentMcFolder)
    {
        var result = new List<LauncherInstance>();
        var seenDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var current = SafeFullPath(currentMcFolder);
        var currentVersions = current.Length > 0 ? SafeFullPath(Path.Combine(current, "versions")) : "";

        bool IsInsideCurrent(string dir)
        {
            var full = SafeFullPath(dir);
            if (full.Length == 0 || currentVersions.Length == 0) return false;
            return full.Equals(currentVersions, StringComparison.OrdinalIgnoreCase)
                   || full.StartsWith(currentVersions + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }

        void Add(LauncherInstance item)
        {
            if (IsInsideCurrent(item.GameDir) || IsInsideCurrent(item.Root)) return;
            var key = SafeFullPath(item.GameDir);
            if (key.Length == 0 || !seenDirs.Add(key)) return;
            result.Add(item);
        }

        foreach (var rawRoot in roots ?? [])
        {
            if (string.IsNullOrWhiteSpace(rawRoot) || !Directory.Exists(rawRoot)) continue;
            var root = SafeFullPath(rawRoot);
            if (root.Length == 0) continue;

            try
            {
                // 1) Prism / MultiMC：根目录可能是 instances 目录，也可能是包含 instances 子目录的启动器数据目录
                if (LooksLikeInstancesContainer(root))
                {
                    var container = root;
                    var rootName = Path.GetFileName(root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                    if (!rootName.Equals("instances", StringComparison.OrdinalIgnoreCase))
                    {
                        var nested = Path.Combine(root, "instances");
                        if (Directory.Exists(nested)) container = nested;
                    }

                    foreach (var dir in SafeDirs(container))
                        TryAddMultiMcLike(dir, container, Add);
                    continue;
                }

                // 2) 普通 .minecraft 布局：versions 与 instances
                var versions = Path.Combine(root, "versions");
                if (Directory.Exists(versions))
                {
                    foreach (var dir in SafeDirs(versions))
                        TryAddVersionFolder(dir, root, Add);
                }

                var instances = Path.Combine(root, "instances");
                if (Directory.Exists(instances) && SafeFullPath(instances) != root)
                {
                    foreach (var dir in SafeDirs(instances))
                    {
                        if (LooksLikeMultiMcInstance(dir)) TryAddMultiMcLike(dir, instances, Add);
                        else TryAddSimpleInstanceFolder(dir, root, Add);
                    }
                }
            }
            catch
            {
                // 单个根目录不可读时跳过
            }
        }

        return result
            .OrderBy(i => i.Source, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool LooksLikeInstancesContainer(string root)
    {
        var name = Path.GetFileName(root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (name.Equals("instances", StringComparison.OrdinalIgnoreCase)) return true;
        // Prism 根目录
        return File.Exists(Path.Combine(root, "prismlauncher.cfg"))
               || File.Exists(Path.Combine(root, "multimc.cfg"));
    }

    private static bool LooksLikeMultiMcInstance(string dir)
    {
        return File.Exists(Path.Combine(dir, "instance.cfg"))
               || File.Exists(Path.Combine(dir, "mmc-pack.json"))
               || Directory.Exists(Path.Combine(dir, "minecraft"))
               || Directory.Exists(Path.Combine(dir, ".minecraft"));
    }

    private static void TryAddMultiMcLike(string dir, string containerRoot, Action<LauncherInstance> add)
    {
        if (!LooksLikeMultiMcInstance(dir)) return;
        var gameDir = Directory.Exists(Path.Combine(dir, "minecraft")) ? Path.Combine(dir, "minecraft")
            : Directory.Exists(Path.Combine(dir, ".minecraft")) ? Path.Combine(dir, ".minecraft")
            : dir;
        var name = ReadIniValue(Path.Combine(dir, "instance.cfg"), "name");
        if (string.IsNullOrWhiteSpace(name)) name = Path.GetFileName(dir);

        var source = DetectSource(rootHint: containerRoot, dirHint: dir, hasMultiMcFiles: true);
        var version = "";
        var loader = "";
        try
        {
            var pack = Path.Combine(dir, "mmc-pack.json");
            if (File.Exists(pack))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(pack));
                if (doc.RootElement.TryGetProperty("components", out var comps) && comps.ValueKind == JsonValueKind.Array)
                {
                    foreach (var c in comps.EnumerateArray())
                    {
                        var uid = c.TryGetProperty("uid", out var u) && u.ValueKind == JsonValueKind.String ? u.GetString() ?? "" : "";
                        var ver = c.TryGetProperty("version", out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
                        if (uid.Equals("net.minecraft", StringComparison.OrdinalIgnoreCase)) version = ver;
                        else if (uid.Contains("fabric", StringComparison.OrdinalIgnoreCase)) loader = "Fabric";
                        else if (uid.Contains("quilt", StringComparison.OrdinalIgnoreCase)) loader = "Quilt";
                        else if (uid.Contains("neoforge", StringComparison.OrdinalIgnoreCase)) loader = "NeoForge";
                        else if (uid.Contains("forge", StringComparison.OrdinalIgnoreCase)) loader = "Forge";
                    }
                }
            }
        }
        catch
        {
            // mmc-pack 解析失败时忽略版本提示
        }

        var hasJson = File.Exists(Path.Combine(gameDir, name + ".json"));
        add(new LauncherInstance
        {
            Name = name!,
            Source = source,
            Root = dir,
            GameDir = gameDir,
            IsVersionFolder = hasJson,
            VersionHint = version,
            LoaderHint = loader,
            Note = hasJson ? "" : "Prism / MultiMC 实例可能缺少版本 JSON，导入后若无法启动需补全版本"
        });
    }

    private static void TryAddVersionFolder(string dir, string root, Action<LauncherInstance> add)
    {
        var folderName = Path.GetFileName(dir);
        var jsonPath = Path.Combine(dir, folderName + ".json");
        var jarPath = Path.Combine(dir, folderName + ".jar");
        var hasJson = File.Exists(jsonPath);
        var hasJar = File.Exists(jarPath);
        // 有些实例只有存档 / 模组目录且带版本描述文件的情况较少，必须有 json 或 jar 才认作版本
        if (!hasJson && !hasJar) return;

        var version = "";
        var loader = "";
        if (hasJson)
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(jsonPath));
                var r = doc.RootElement;
                if (r.TryGetProperty("inheritsFrom", out var inh) && inh.ValueKind == JsonValueKind.String)
                    version = inh.GetString() ?? "";
                else if (r.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String)
                    version = id.GetString() ?? "";
                if (r.TryGetProperty("libraries", out var libs) && libs.ValueKind == JsonValueKind.Array)
                {
                    var names = libs.EnumerateArray()
                        .Select(l => l.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() ?? "" : "")
                        .ToList();
                    if (names.Any(n => n.Contains("fabric-loader", StringComparison.OrdinalIgnoreCase))) loader = "Fabric";
                    else if (names.Any(n => n.Contains("quilt-loader", StringComparison.OrdinalIgnoreCase))) loader = "Quilt";
                    else if (names.Any(n => n.Contains("neoforge", StringComparison.OrdinalIgnoreCase))) loader = "NeoForge";
                    else if (names.Any(n => n.Contains("forge", StringComparison.OrdinalIgnoreCase))) loader = "Forge";
                    else if (names.Any(n => n.Contains("optifine", StringComparison.OrdinalIgnoreCase))) loader = "OptiFine";
                }
            }
            catch
            {
                // 描述文件损坏时仍允许导入
            }
        }

        var source = DetectSource(rootHint: root, dirHint: dir, hasMultiMcFiles: false, hasHmclMarker: File.Exists(Path.Combine(dir, "hmclversion.cfg")));
        add(new LauncherInstance
        {
            Name = folderName,
            Source = source,
            Root = dir,
            GameDir = dir,
            IsVersionFolder = hasJson,
            VersionHint = version,
            LoaderHint = loader,
            Note = hasJson ? "" : "缺少 " + folderName + ".json，导入后无法直接启动"
        });
    }

    private static void TryAddSimpleInstanceFolder(string dir, string root, Action<LauncherInstance> add)
    {
        // HMCL 的 instances/<name> 独立实例目录，或普通版本隔离文件夹
        var folderName = Path.GetFileName(dir);
        var hasHmclMarker = File.Exists(Path.Combine(dir, "hmclversion.cfg"));
        var hasVersionJson = File.Exists(Path.Combine(dir, folderName + ".json"));
        var hasContent = Directory.Exists(Path.Combine(dir, "mods")) || Directory.Exists(Path.Combine(dir, "saves"))
                         || Directory.Exists(Path.Combine(dir, "config"));
        if (!hasHmclMarker && !hasVersionJson && !hasContent) return;

        var version = "";
        if (hasHmclMarker)
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "hmclversion.cfg")));
                if (doc.RootElement.TryGetProperty("version", out var v) && v.ValueKind == JsonValueKind.String)
                    version = v.GetString() ?? "";
            }
            catch
            {
                // 忽略
            }
        }

        add(new LauncherInstance
        {
            Name = folderName,
            Source = DetectSource(rootHint: root, dirHint: dir, hasMultiMcFiles: false, hasHmclMarker: hasHmclMarker),
            Root = dir,
            GameDir = dir,
            IsVersionFolder = hasVersionJson,
            VersionHint = version,
            Note = hasVersionJson ? "" : "该目录不含同名版本 JSON，导入后可能需要重新补全版本"
        });
    }

    private static string DetectSource(string rootHint, string dirHint, bool hasMultiMcFiles, bool hasHmclMarker = false)
    {
        var combined = (rootHint + "|" + dirHint).ToLowerInvariant();
        if (combined.Contains("prism")) return "Prism Launcher";
        if (combined.Contains("multimc")) return "MultiMC";
        if (combined.Contains("hmcl") || hasHmclMarker) return "HMCL";
        if (hasMultiMcFiles) return "Prism / MultiMC";
        if (combined.Contains(".minecraft")) return "原版 .minecraft / 其他启动器";
        return "其他启动器";
    }

    /// <summary>统计实例目录体积与文件数（只读，跳过符号链接循环）。</summary>
    public static void Measure(LauncherInstance instance)
    {
        long bytes = 0;
        var files = 0;
        try
        {
            if (!Directory.Exists(instance.GameDir)) return;
            foreach (var f in EnumerateFilesSafe(instance.GameDir))
            {
                try
                {
                    bytes += new FileInfo(f).Length;
                    files++;
                }
                catch
                {
                    // 单个文件不可读时跳过
                }
            }
        }
        catch
        {
            // 忽略统计错误
        }

        instance.Bytes = bytes;
        instance.Files = files;
    }

    private static IEnumerable<string> EnumerateFilesSafe(string dir)
    {
        var stack = new Stack<string>();
        stack.Push(dir);
        while (stack.Count > 0)
        {
            var cur = stack.Pop();
            string[] files;
            string[] subs;
            try
            {
                files = Directory.GetFiles(cur);
                subs = Directory.GetDirectories(cur);
            }
            catch
            {
                continue;
            }

            foreach (var f in files) yield return f;
            foreach (var s in subs)
            {
                try
                {
                    if ((File.GetAttributes(s) & FileAttributes.ReparsePoint) != 0) continue;
                }
                catch
                {
                    continue;
                }

                stack.Push(s);
            }
        }
    }

    /// <summary>把来源实例安全复制到目标版本的 versions 目录下，源目录不做任何修改。</summary>
    public static LauncherImportResult Import(LauncherInstance instance, string versionsFolder, string? preferredName = null)
    {
        if (instance is null || string.IsNullOrWhiteSpace(instance.GameDir) || !Directory.Exists(instance.GameDir))
            return new LauncherImportResult { Success = false, Message = "来源实例目录不存在，可能已被移动或删除。" };
        if (string.IsNullOrWhiteSpace(versionsFolder))
            return new LauncherImportResult { Success = false, Message = "未找到当前游戏目录的 versions 文件夹。" };

        var source = SafeFullPath(instance.GameDir);
        if (source.Length == 0)
            return new LauncherImportResult { Success = false, Message = "来源路径无效。" };

        var versionsFull = SafeFullPath(versionsFolder);
        if (versionsFull.Length == 0)
            return new LauncherImportResult { Success = false, Message = "目标目录无效。" };
        if (source.Equals(versionsFull, StringComparison.OrdinalIgnoreCase)
            || source.StartsWith(versionsFull + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return new LauncherImportResult { Success = false, Message = "来源已在当前启动器的版本目录内，无需重复导入。" };

        var baseName = SanitizeName(string.IsNullOrWhiteSpace(preferredName) ? instance.Name : preferredName!);
        var targetName = baseName;
        var targetPath = Path.Combine(versionsFull, targetName);
        var attempt = 1;
        while (Directory.Exists(targetPath) || File.Exists(targetPath))
        {
            targetName = attempt == 1 ? $"{baseName}-imported" : $"{baseName}-imported{attempt}";
            targetPath = Path.Combine(versionsFull, targetName);
            attempt++;
        }

        var warnings = new List<string>();
        var copiedFiles = 0;
        long copiedBytes = 0;
        var created = false;
        try
        {
            Directory.CreateDirectory(targetPath);
            created = true;

            foreach (var file in EnumerateFilesSafe(source))
            {
                var rel = Path.GetRelativePath(source, file);
                var relParts = rel.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (relParts.Length > 1 && SkippedDirs.Contains(relParts[0], StringComparer.OrdinalIgnoreCase))
                    continue;

                var destFile = Path.Combine(targetPath, rel);
                var destDir = Path.GetDirectoryName(destFile);
                if (!string.IsNullOrEmpty(destDir)) Directory.CreateDirectory(destDir);
                File.Copy(file, destFile, overwrite: true);
                copiedFiles++;
                try
                {
                    copiedBytes += new FileInfo(destFile).Length;
                }
                catch
                {
                    // 忽略大小统计失败
                }
            }

            if (copiedFiles == 0)
            {
                TryDeleteEmptyDir(targetPath);
                return new LauncherImportResult { Success = false, Message = "来源实例目录为空，没有可导入的文件。" };
            }

            // 版本目录：若目标名称变化，把 <旧名>.json / <旧名>.jar 改名并同步 JSON 里的 id
            if (instance.IsVersionFolder)
            {
                var oldName = Path.GetFileName(source.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                if (!string.Equals(oldName, targetName, StringComparison.OrdinalIgnoreCase))
                {
                    var oldJson = Path.Combine(targetPath, oldName + ".json");
                    var newJson = Path.Combine(targetPath, targetName + ".json");
                    if (File.Exists(oldJson) && !File.Exists(newJson))
                    {
                        File.Move(oldJson, newJson);
                        TryPatchVersionId(newJson, targetName, warnings);
                    }

                    var oldJar = Path.Combine(targetPath, oldName + ".jar");
                    var newJar = Path.Combine(targetPath, targetName + ".jar");
                    if (File.Exists(oldJar) && !File.Exists(newJar))
                        File.Move(oldJar, newJar);
                }
                else
                {
                    var json = Path.Combine(targetPath, targetName + ".json");
                    if (File.Exists(json)) TryPatchVersionId(json, targetName, warnings);
                }
            }

            if (!string.IsNullOrEmpty(instance.Note))
                warnings.Add(instance.Note);

            var message = $"已导入「{instance.Name}」→ {targetName}（{copiedFiles} 个文件，{copiedBytes / 1024d / 1024d:0.##} MB）。";
            return new LauncherImportResult
            {
                Success = true,
                TargetName = targetName,
                TargetPath = targetPath,
                CopiedFiles = copiedFiles,
                CopiedBytes = copiedBytes,
                Warnings = warnings,
                Message = message
            };
        }
        catch (Exception ex)
        {
            if (created)
            {
                try
                {
                    if (Directory.Exists(targetPath)) Directory.Delete(targetPath, recursive: true);
                }
                catch
                {
                    // 清理失败时保留现场
                }
            }

            return new LauncherImportResult { Success = false, Message = "导入失败：" + ex.Message, Warnings = warnings };
        }
    }

    private static void TryPatchVersionId(string jsonPath, string newId, List<string> warnings)
    {
        try
        {
            var raw = File.ReadAllText(jsonPath);
            var node = JsonNode.Parse(raw) as JsonObject;
            if (node is null) return;
            node["id"] = newId;
            File.WriteAllText(jsonPath, node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            warnings.Add($"已重命名版本文件，但更新 JSON 内的 id 失败：{ex.Message}");
        }
    }

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    private static string SanitizeName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = (name ?? "").Trim().Select(c => invalid.Contains(c) ? '_' : c).ToArray();
        var cleaned = new string(chars).Trim();
        // Windows 会忽略结尾的点与空格，保留它们会导致目录名异常或与预期不一致
        cleaned = cleaned.TrimEnd('.', ' ').Trim();
        if (cleaned.Length > 64) cleaned = cleaned[..64].TrimEnd('.', ' ').Trim();
        if (cleaned.Length == 0) cleaned = "ImportedInstance";
        var stem = cleaned.Split('.')[0];
        if (ReservedNames.Contains(stem)) cleaned = "_" + cleaned;
        return cleaned;
    }

    private static string ReadIniValue(string path, string key)
    {
        try
        {
            if (!File.Exists(path)) return "";
            foreach (var line in File.ReadLines(path))
            {
                var idx = line.IndexOf('=');
                if (idx <= 0) continue;
                if (!line[..idx].Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) continue;
                return line[(idx + 1)..].Trim();
            }
        }
        catch
        {
            // 忽略读取失败
        }

        return "";
    }

    private static IEnumerable<string> SafeDirs(string dir)
    {
        string[] dirs;
        try
        {
            dirs = Directory.GetDirectories(dir);
        }
        catch
        {
            yield break;
        }

        foreach (var d in dirs.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0) continue;
            }
            catch
            {
                continue;
            }

            yield return d;
        }
    }

    private static void TryDeleteEmptyDir(string dir)
    {
        try
        {
            if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
                Directory.Delete(dir);
        }
        catch
        {
            // 忽略
        }
    }

    private static string SafeFullPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        try
        {
            return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return "";
        }
    }
}
