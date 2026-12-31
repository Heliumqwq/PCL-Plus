using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace PCL;

[Flags]
public enum VersionPackComponents
{
    None = 0,
    GameCore = 1,
    Mods = 2,
    ResourcePacks = 4,
    ShaderPacks = 8,
    Config = 16,
    Saves = 32,
    JavaRuntime = 64,
    All = GameCore | Mods | ResourcePacks | ShaderPacks | Config | Saves | JavaRuntime
}

public sealed class VersionPackOptions
{
    public string PackName { get; init; } = "";
    public string InstanceName { get; init; } = "";
    /// <summary>版本文件夹（通常为 versions/&lt;name&gt;\），末尾可带反斜杠。</summary>
    public string InstanceDir { get; init; } = "";
    /// <summary>实例隔离目录（游戏目录），末尾可带反斜杠。</summary>
    public string IndieDir { get; init; } = "";
    /// <summary>Minecraft 根目录，末尾可带反斜杠。</summary>
    public string McRoot { get; init; } = "";
    public VersionPackComponents Components { get; init; } = VersionPackComponents.GameCore;
    public string? JavaHome { get; init; }
    public string? StubExePath { get; init; }
}

public sealed class VersionPackFile
{
    public string SourcePath { get; init; } = "";
    public string EntryPath { get; init; } = "";
    public string Component { get; init; } = "";
    public long Size { get; init; }
}

public sealed class VersionPackNativeExtract
{
    public string JarPath { get; init; } = "";
    public string EntryName { get; init; } = "";
    public string TargetName { get; init; } = "";
    public long Size { get; init; }
}

public sealed class VersionPackLaunchInfo
{
    public string MainClass { get; set; } = "";
    public List<string> Classpath { get; set; } = [];
    public List<string> JvmArgs { get; set; } = [];
    public List<string> GameArgs { get; set; } = [];
    public string VersionName { get; set; } = "";
    public string AssetsIndexName { get; set; } = "";
    public string JavaRelativePath { get; set; } = "";
}

public sealed class VersionPackPlan
{
    public string PackName { get; set; } = "";
    public string PackId { get; set; } = "";
    public string VersionName { get; set; } = "";
    public VersionPackComponents Components { get; set; }
    public List<VersionPackFile> Files { get; } = [];
    public List<VersionPackNativeExtract> NativeExtracts { get; } = [];
    public List<string> Warnings { get; } = [];
    public VersionPackLaunchInfo Launch { get; set; } = new();
    public long TotalBytes => Files.Sum(f => f.Size) + NativeExtracts.Sum(n => n.Size);
}

public sealed record VersionPackProgress(string Stage, double Percent, string Message, long BytesDone = 0, long BytesTotal = 0);

public sealed class VersionPackResult
{
    public string OutputPath { get; init; } = "";
    public string LogPath { get; init; } = "";
    public string PackId { get; init; } = "";
    public long OriginalBytes { get; init; }
    public long OutputBytes { get; init; }
    public long StubBytes { get; init; }
    public int FileCount { get; init; }
    public string Sha256 { get; init; } = "";
    public List<string> Warnings { get; init; } = [];
}

public sealed class VersionPackInspectResult
{
    public bool Valid { get; init; }
    public string Error { get; init; } = "";
    public string PackName { get; init; } = "";
    public string VersionName { get; init; } = "";
    public string Components { get; init; } = "";
    public string MainClass { get; init; } = "";
    public int EntryCount { get; init; }
    public long UncompressedBytes { get; init; }
    public long PayloadBytes { get; init; }
    public long FileBytes { get; init; }
    public string Sha256 { get; init; } = "";
}

public sealed class VersionPackTrailer
{
    public long PayloadOffset { get; init; }
    public long PayloadLength { get; init; }
    public byte[] PayloadSha256 { get; init; } = [];
    public string PayloadShaHex => Convert.ToHexString(PayloadSha256).ToLowerInvariant();
}

/// <summary>
///     游戏版本打包核心（纯 BCL，可离线测试）：
///     解析版本与继承依赖、收集所选组件、生成单文件自解压 EXE 并附带打包日志。
/// </summary>
public static class ModVersionPack
{
    public const string TrailerMagic = "PCLPACK1";
    public const int TrailerSize = 8 + 8 + 32;
    public const string ManifestEntryName = "pack-manifest.json";
    public const string ReadyMarkerName = ".pclpack-ready";
    private const int MaxVersionChain = 12;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    #region 计划构建

    public static VersionPackPlan BuildPlan(VersionPackOptions options)
    {
        if (options is null) throw new ArgumentNullException(nameof(options));
        if (options.Components == VersionPackComponents.None)
            throw new InvalidOperationException("请至少勾选一个需要打包的组件。");
        if (string.IsNullOrWhiteSpace(options.InstanceDir) || !Directory.Exists(options.InstanceDir))
            throw new DirectoryNotFoundException("找不到版本文件夹：" + options.InstanceDir);

        var instanceDir = Path.GetFullPath(options.InstanceDir).TrimEnd('\\', '/');
        var indieDir = Path.GetFullPath(string.IsNullOrWhiteSpace(options.IndieDir) ? instanceDir : options.IndieDir)
            .TrimEnd('\\', '/');
        var mcRoot = Path.GetFullPath(string.IsNullOrWhiteSpace(options.McRoot)
            ? Directory.GetParent(Path.GetDirectoryName(instanceDir)!)?.FullName ?? instanceDir
            : options.McRoot).TrimEnd('\\', '/');
        var instanceName = string.IsNullOrWhiteSpace(options.InstanceName)
            ? Path.GetFileName(instanceDir)
            : options.InstanceName.Trim();
        var packName = string.IsNullOrWhiteSpace(options.PackName) ? instanceName : options.PackName.Trim();

        var jsonPath = Path.Combine(instanceDir, instanceName + ".json");
        if (!File.Exists(jsonPath))
            throw new FileNotFoundException("找不到版本 JSON 文件：" + jsonPath);

        var plan = new VersionPackPlan
        {
            PackName = packName,
            VersionName = instanceName,
            Components = options.Components
        };

        var chain = new List<(string Id, string Dir, string JsonPath, JsonDocument Doc)>();
        var currentId = instanceName;
        var currentDir = instanceDir;
        var currentJson = jsonPath;
        for (var depth = 0; depth < MaxVersionChain; depth++)
        {
            if (!File.Exists(currentJson))
            {
                plan.Warnings.Add($"缺少版本 JSON：{currentJson}");
                break;
            }

            var doc = JsonDocument.Parse(File.ReadAllText(currentJson));
            chain.Add((currentId, currentDir, currentJson, doc));
            var root = doc.RootElement;
            var parent = root.TryGetProperty("inheritsFrom", out var p) ? p.GetString() : null;
            if (string.IsNullOrWhiteSpace(parent)) break;
            currentId = parent;
            currentDir = Path.Combine(mcRoot, "versions", parent);
            currentJson = Path.Combine(currentDir, parent + ".json");
        }

        try
        {
            var merged = MergeVersionChain(chain, plan);
            if (options.Components.HasFlag(VersionPackComponents.GameCore))
                CollectGameCore(plan, options, chain, merged, mcRoot, instanceDir, instanceName);
            if (options.Components.HasFlag(VersionPackComponents.Mods))
                AddDirectory(plan, Path.Combine(indieDir, "mods"), "mods", "Mods");
            if (options.Components.HasFlag(VersionPackComponents.ResourcePacks))
                AddDirectory(plan, Path.Combine(indieDir, "resourcepacks"), "resourcepacks", "ResourcePacks");
            if (options.Components.HasFlag(VersionPackComponents.ShaderPacks))
                AddDirectory(plan, Path.Combine(indieDir, "shaderpacks"), "shaderpacks", "ShaderPacks");
            if (options.Components.HasFlag(VersionPackComponents.Config))
            {
                AddDirectory(plan, Path.Combine(indieDir, "config"), "config", "Config");
                foreach (var file in new[]
                         {
                             "options.txt", "optionsshaders.txt", "servers.dat", "customoptions.txt",
                             "realms_persistence.json"
                         })
                {
                    var path = Path.Combine(indieDir, file);
                    if (File.Exists(path)) AddFile(plan, path, file, "Config");
                }
            }
            if (options.Components.HasFlag(VersionPackComponents.Saves))
                AddDirectory(plan, Path.Combine(indieDir, "saves"), "saves", "Saves");
            if (options.Components.HasFlag(VersionPackComponents.JavaRuntime))
                CollectJavaRuntime(plan, options);
        }
        finally
        {
            foreach (var item in chain) item.Doc.Dispose();
        }

        // 去重（同一目标路径只保留首个）
        var dedup = new List<VersionPackFile>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in plan.Files)
        {
            var key = file.EntryPath.Replace('\\', '/');
            if (!seen.Add(key)) continue;
            dedup.Add(new VersionPackFile
            {
                SourcePath = file.SourcePath,
                EntryPath = key,
                Component = file.Component,
                Size = file.Size
            });
        }
        plan.Files.Clear();
        plan.Files.AddRange(dedup);

        plan.Launch.VersionName = instanceName;
        plan.PackId = ComputePackId(plan);
        return plan;
    }

    private sealed class MergedVersion
    {
        public string MainClass = "";
        public string AssetsIndexId = "";
        public string AssetsRoot = "";
        public string Type = "";
        public string MinecraftArguments = "";
        public List<JsonElement> Libraries = [];
    }

    private static MergedVersion MergeVersionChain(
        List<(string Id, string Dir, string JsonPath, JsonDocument Doc)> chain, VersionPackPlan plan)
    {
        var merged = new MergedVersion();
        // chain 为 子 -> 父，参数按 父 -> 子 顺序拼接
        for (var i = chain.Count - 1; i >= 0; i--)
        {
            var root = chain[i].Doc.RootElement;
            if (root.TryGetProperty("mainClass", out var mc) && mc.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(mc.GetString()))
                merged.MainClass = mc.GetString()!;
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(assets.GetString()))
                merged.AssetsRoot = assets.GetString()!;
            if (root.TryGetProperty("assetIndex", out var ai) && ai.ValueKind == JsonValueKind.Object &&
                ai.TryGetProperty("id", out var aiId) && aiId.ValueKind == JsonValueKind.String)
                merged.AssetsIndexId = aiId.GetString()!;
            if (root.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String)
                merged.Type = type.GetString()!;
            if (root.TryGetProperty("minecraftArguments", out var ma) && ma.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(ma.GetString()))
                merged.MinecraftArguments = ma.GetString()!;
            if (root.TryGetProperty("libraries", out var libs) && libs.ValueKind == JsonValueKind.Array)
                merged.Libraries.AddRange(libs.EnumerateArray().Select(e => e.Clone()));
        }

        return merged;
    }

    private static void CollectGameCore(VersionPackPlan plan, VersionPackOptions options,
        List<(string Id, string Dir, string JsonPath, JsonDocument Doc)> chain, MergedVersion merged,
        string mcRoot, string instanceDir, string instanceName)
    {
        var classpath = new List<string>();

        // 1. 版本目录（json / jar / 本地文件）
        for (var i = 0; i < chain.Count; i++)
        {
            var item = chain[i];
            var entryVersionId = i == 0 ? instanceName : item.Id;
            AddDirectory(plan, item.Dir, $"versions/{entryVersionId}", "GameCore");
            var jarName = i == 0 ? instanceName : item.Id;
            var versionJar = Path.Combine(item.Dir, jarName + ".jar");
            if (File.Exists(versionJar)) classpath.Add($"versions/{entryVersionId}/{jarName}.jar");
        }

        // 2. 依赖库
        var seenLibs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var libRoot = Path.Combine(mcRoot, "libraries");
        foreach (var lib in merged.Libraries)
        {
            if (lib.ValueKind != JsonValueKind.Object) continue;
            if (!IsRuleAllowed(lib, plan)) continue;
            var name = lib.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
            var artifactRel = "";
            if (lib.TryGetProperty("downloads", out var downloads) && downloads.ValueKind == JsonValueKind.Object &&
                downloads.TryGetProperty("artifact", out var artifact) && artifact.ValueKind == JsonValueKind.Object &&
                artifact.TryGetProperty("path", out var artPath) && artPath.ValueKind == JsonValueKind.String)
                artifactRel = artPath.GetString() ?? "";
            if (string.IsNullOrWhiteSpace(artifactRel) && !string.IsNullOrWhiteSpace(name))
                artifactRel = MavenToPath(name);
            if (!string.IsNullOrWhiteSpace(artifactRel))
            {
                var rel = artifactRel.Replace('\\', '/');
                var source = Path.Combine(libRoot, rel.Replace('/', '\\'));
                if (File.Exists(source))
                {
                    if (seenLibs.Add(rel))
                    {
                        AddFile(plan, source, "libraries/" + rel, "GameCore");
                        classpath.Add("libraries/" + rel);
                        CollectNatives(plan, source);
                    }
                }
                else
                {
                    plan.Warnings.Add("缺少依赖库：" + rel);
                }
            }

            if (lib.TryGetProperty("downloads", out var dl2) && dl2.ValueKind == JsonValueKind.Object &&
                dl2.TryGetProperty("classifiers", out var classifiers) && classifiers.ValueKind == JsonValueKind.Object)
            {
                foreach (var cls in classifiers.EnumerateObject())
                {
                    if (!cls.Name.Contains("windows", StringComparison.OrdinalIgnoreCase)) continue;
                    if (cls.Value.ValueKind != JsonValueKind.Object ||
                        !cls.Value.TryGetProperty("path", out var cp) || cp.ValueKind != JsonValueKind.String)
                        continue;
                    var rel = (cp.GetString() ?? "").Replace('\\', '/');
                    if (rel.Length == 0 || !seenLibs.Add(rel)) continue;
                    var source = Path.Combine(libRoot, rel.Replace('/', '\\'));
                    if (File.Exists(source))
                    {
                        AddFile(plan, source, "libraries/" + rel, "GameCore");
                        CollectNatives(plan, source);
                    }
                    else
                    {
                        plan.Warnings.Add("缺少依赖库：" + rel);
                    }
                }
            }
        }

        // 3. 资源文件
        var assetsIndex = merged.AssetsIndexId;
        if (string.IsNullOrWhiteSpace(assetsIndex)) assetsIndex = merged.AssetsRoot;
        if (!string.IsNullOrWhiteSpace(assetsIndex))
        {
            var indexPath = Path.Combine(mcRoot, "assets", "indexes", assetsIndex + ".json");
            if (File.Exists(indexPath))
            {
                AddFile(plan, indexPath, $"assets/indexes/{assetsIndex}.json", "GameCore");
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(indexPath));
                    if (doc.RootElement.TryGetProperty("objects", out var objects) &&
                        objects.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var obj in objects.EnumerateObject())
                        {
                            if (obj.Value.ValueKind != JsonValueKind.Object ||
                                !obj.Value.TryGetProperty("hash", out var hashEl) ||
                                hashEl.ValueKind != JsonValueKind.String)
                                continue;
                            var hash = hashEl.GetString() ?? "";
                            if (hash.Length < 2) continue;
                            var rel = $"objects/{hash[..2]}/{hash}";
                            var source = Path.Combine(mcRoot, "assets", rel.Replace('/', '\\'));
                            if (File.Exists(source)) AddFile(plan, source, "assets/" + rel, "GameCore");
                            else plan.Warnings.Add("缺少资源文件：" + rel);
                        }
                    }
                }
                catch (Exception ex)
                {
                    plan.Warnings.Add("资源索引解析失败：" + ex.Message);
                }
            }
            else
            {
                plan.Warnings.Add("缺少资源索引：" + indexPath);
            }

            var virtualDir = Path.Combine(mcRoot, "assets", "virtual", assetsIndex);
            if (Directory.Exists(virtualDir))
                AddDirectory(plan, virtualDir, $"assets/virtual/{assetsIndex}", "GameCore");
        }

        // 4. 启动参数模板
        var jvmArgs = new List<string>();
        var gameArgs = new List<string>();
        // 重新按 父->子 遍历 arguments 与 minecraftArguments，保持顺序
        foreach (var item in chain.AsEnumerable().Reverse())
        {
            var root = item.Doc.RootElement;
            if (root.TryGetProperty("arguments", out var args) && args.ValueKind == JsonValueKind.Object)
            {
                if (args.TryGetProperty("jvm", out var jvm) && jvm.ValueKind == JsonValueKind.Array)
                    jvmArgs.AddRange(ExtractStringEntries(jvm, plan));
                if (args.TryGetProperty("game", out var game) && game.ValueKind == JsonValueKind.Array)
                    gameArgs.AddRange(ExtractStringEntries(game, plan));
            }
        }
        if (!string.IsNullOrWhiteSpace(merged.MinecraftArguments))
        {
            foreach (var token in SplitArguments(merged.MinecraftArguments))
                if (!gameArgs.Contains(token, StringComparer.Ordinal)) gameArgs.Add(token);
        }

        if (!jvmArgs.Any(a => a.Contains("java.library.path", StringComparison.Ordinal)))
            jvmArgs.Insert(0, "-Djava.library.path=${natives_directory}");
        if (!jvmArgs.Any(a => a.Contains("${classpath}", StringComparison.Ordinal)))
        {
            jvmArgs.Add("-cp");
            jvmArgs.Add("${classpath}");
        }
        if (!gameArgs.Any(a => a.Contains("${assets_root}", StringComparison.Ordinal) ||
                               a.Contains("${game_assets}", StringComparison.Ordinal) ||
                               a.Contains("--assetsDir", StringComparison.Ordinal)) &&
            !string.IsNullOrWhiteSpace(assetsIndex))
        {
            gameArgs.Add("--assetsDir");
            gameArgs.Add("${assets_root}");
            gameArgs.Add("--assetIndex");
            gameArgs.Add("${assets_index_name}");
        }

        plan.Launch.MainClass = merged.MainClass;
        plan.Launch.Classpath = classpath;
        plan.Launch.JvmArgs = jvmArgs;
        plan.Launch.GameArgs = gameArgs;
        plan.Launch.AssetsIndexName = assetsIndex;
        if (string.IsNullOrWhiteSpace(merged.MainClass))
            plan.Warnings.Add("版本 JSON 缺少 mainClass，打包后的启动器可能无法启动游戏。");
        if (classpath.Count == 0)
            plan.Warnings.Add("未收集到任何依赖库，请确认实例已补全依赖。");
    }

    private static List<string> ExtractStringEntries(JsonElement array, VersionPackPlan plan)
    {
        var list = new List<string>();
        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                list.Add(item.GetString() ?? "");
            }
            else if (item.ValueKind == JsonValueKind.Object && IsRuleAllowed(item, plan) &&
                     item.TryGetProperty("value", out var value))
            {
                if (value.ValueKind == JsonValueKind.String) list.Add(value.GetString() ?? "");
                else if (value.ValueKind == JsonValueKind.Array)
                    foreach (var v in value.EnumerateArray())
                        if (v.ValueKind == JsonValueKind.String) list.Add(v.GetString() ?? "");
            }
        }
        return list.Where(s => s.Length > 0).ToList();
    }

    private static bool IsRuleAllowed(JsonElement element, VersionPackPlan plan)
    {
        if (!element.TryGetProperty("rules", out var rules) || rules.ValueKind != JsonValueKind.Array)
            return true;
        var allowed = false;
        foreach (var rule in rules.EnumerateArray())
        {
            if (rule.ValueKind != JsonValueKind.Object) continue;
            var action = rule.TryGetProperty("action", out var a) ? a.GetString() : "allow";
            var matches = true;
            if (rule.TryGetProperty("os", out var os) && os.ValueKind == JsonValueKind.Object)
            {
                if (os.TryGetProperty("name", out var osName) && osName.ValueKind == JsonValueKind.String)
                {
                    var name = osName.GetString() ?? "";
                    if (!string.Equals(name, "windows", StringComparison.OrdinalIgnoreCase)) matches = false;
                }
                if (os.TryGetProperty("arch", out var osArch) && osArch.ValueKind == JsonValueKind.String)
                {
                    var arch = osArch.GetString() ?? "";
                    if (arch.Equals("x86", StringComparison.OrdinalIgnoreCase) ||
                        arch.Equals("arm64", StringComparison.OrdinalIgnoreCase))
                        matches = false;
                }
            }
            if (rule.TryGetProperty("features", out var features) && features.ValueKind == JsonValueKind.Object)
            {
                foreach (var f in features.EnumerateObject())
                {
                    // 打包启动不启用 demo、自定义分辨率、自定义标题等特性
                    if (f.Value.ValueKind == JsonValueKind.True) matches = false;
                }
            }
            if (!matches) continue;
            allowed = !string.Equals(action, "disallow", StringComparison.OrdinalIgnoreCase);
        }
        return allowed;
    }

    private static void CollectNatives(VersionPackPlan plan, string jarPath)
    {
        try
        {
            using var zip = ZipFile.OpenRead(jarPath);
            foreach (var entry in zip.Entries)
            {
                if (!entry.FullName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) continue;
                var name = Path.GetFileName(entry.FullName);
                if (string.IsNullOrWhiteSpace(name)) continue;
                plan.NativeExtracts.Add(new VersionPackNativeExtract
                {
                    JarPath = jarPath,
                    EntryName = entry.FullName,
                    TargetName = name,
                    Size = entry.Length
                });
            }
        }
        catch
        {
            // 非 zip 或损坏的库跳过本地库提取
        }
    }

    private static void CollectJavaRuntime(VersionPackPlan plan, VersionPackOptions options)
    {
        var javaHome = options.JavaHome;
        if (string.IsNullOrWhiteSpace(javaHome) || !Directory.Exists(javaHome))
            throw new InvalidOperationException("已勾选 Java 运行时，但未找到可用的 Java 目录。");
        javaHome = Path.GetFullPath(javaHome).TrimEnd('\\', '/');
        var javaw = Path.Combine(javaHome, "bin", "javaw.exe");
        var java = Path.Combine(javaHome, "bin", "java.exe");
        if (!File.Exists(javaw) && !File.Exists(java))
            throw new InvalidOperationException("Java 目录中缺少 bin\\javaw.exe 或 bin\\java.exe：" + javaHome);
        AddDirectory(plan, javaHome, "runtime", "JavaRuntime");
        plan.Launch.JavaRelativePath = File.Exists(javaw) ? "runtime/bin/javaw.exe" : "runtime/bin/java.exe";
    }

    public static string MavenToPath(string name)
    {
        var ext = "jar";
        var at = name.IndexOf('@');
        if (at > 0)
        {
            ext = name[(at + 1)..];
            name = name[..at];
        }
        var parts = name.Split(':');
        if (parts.Length < 3) return "";
        var group = parts[0].Replace('.', '/');
        var artifact = parts[1];
        var version = parts[2];
        var classifier = parts.Length > 3 ? "-" + parts[3] : "";
        return $"{group}/{artifact}/{version}/{artifact}-{version}{classifier}.{ext}";
    }

    private static void AddDirectory(VersionPackPlan plan, string sourceDir, string entryPrefix, string component)
    {
        if (!Directory.Exists(sourceDir)) return;
        var root = Path.GetFullPath(sourceDir).TrimEnd('\\', '/');
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                     .OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var rel = Path.GetRelativePath(root, file).Replace('\\', '/');
            AddFile(plan, file, entryPrefix + "/" + rel, component);
        }
    }

    private static void AddFile(VersionPackPlan plan, string sourcePath, string entryPath, string component)
    {
        try
        {
            var info = new FileInfo(sourcePath);
            if (!info.Exists) return;
            plan.Files.Add(new VersionPackFile
            {
                SourcePath = info.FullName,
                EntryPath = entryPath.Replace('\\', '/'),
                Component = component,
                Size = info.Length
            });
        }
        catch
        {
            // 忽略无法访问的文件
        }
    }

    private static string ComputePackId(VersionPackPlan plan)
    {
        var sb = new StringBuilder();
        sb.Append(plan.PackName).Append('|').Append(plan.VersionName).Append('|').Append((int)plan.Components);
        foreach (var f in plan.Files.OrderBy(f => f.EntryPath, StringComparer.Ordinal))
            sb.Append('|').Append(f.EntryPath).Append(':').Append(f.Size);
        foreach (var n in plan.NativeExtracts.OrderBy(n => n.TargetName, StringComparer.Ordinal))
            sb.Append("|n:").Append(n.TargetName).Append(':').Append(n.Size);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()))).ToLowerInvariant()[..16];
    }

    private static List<string> SplitArguments(string text)
    {
        var result = new List<string>();
        var sb = new StringBuilder();
        var quote = '\0';
        foreach (var ch in text)
        {
            if (quote != '\0')
            {
                if (ch == quote) quote = '\0';
                else sb.Append(ch);
            }
            else if (ch == '"' || ch == '\'')
            {
                quote = ch;
            }
            else if (char.IsWhiteSpace(ch))
            {
                if (sb.Length > 0)
                {
                    result.Add(sb.ToString());
                    sb.Clear();
                }
            }
            else
            {
                sb.Append(ch);
            }
        }
        if (sb.Length > 0) result.Add(sb.ToString());
        return result;
    }

    public static string EstimateOutputSize(long originalBytes, long stubBytes)
    {
        // 已压缩资源（jar / png / ogg）占多数，按 0.9 的保守压缩率估算
        return FormatSize(stubBytes + (long)Math.Ceiling(originalBytes * 0.9));
    }

    public static string FormatSize(long bytes)
    {
        if (bytes < 1024) return bytes + " B";
        if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.0") + " KB";
        if (bytes < 1024L * 1024 * 1024) return (bytes / 1024.0 / 1024.0).ToString("0.00") + " MB";
        return (bytes / 1024.0 / 1024.0 / 1024.0).ToString("0.00") + " GB";
    }

    #endregion

    #region 打包

    public static async Task<VersionPackResult> CreatePackAsync(
        VersionPackOptions options,
        string outputPath,
        IProgress<VersionPackProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(outputPath))
            throw new ArgumentException("输出路径不能为空。", nameof(outputPath));
        var stubPath = options.StubExePath;
        if (string.IsNullOrWhiteSpace(stubPath)) stubPath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(stubPath) || !File.Exists(stubPath))
            throw new FileNotFoundException("找不到用于生成版本包的启动器模板 EXE。", stubPath);
        if (string.Equals(Path.GetFullPath(stubPath), Path.GetFullPath(outputPath), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("输出路径不能与启动器模板相同。");

        var outputFull = Path.GetFullPath(outputPath);
        var dir = Path.GetDirectoryName(outputFull);
        if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
        var logPath = outputFull + ".log";
        var log = new StringBuilder();
        void Log(string message)
        {
            var line = $"[{DateTime.Now:HH:mm:ss}] {message}";
            log.AppendLine(line);
            ModBase.Log("[Pack] " + message);
        }

        var tempPath = outputFull + ".building";
        var tempPayload = outputFull + ".payload.tmp";
        try
        {
            progress?.Report(new VersionPackProgress("计划", 0, "正在解析版本与依赖…"));
            var plan = BuildPlan(options);
            var stubBytes = new FileInfo(stubPath).Length;
            Log($"开始打包：{plan.PackName}（版本 {plan.VersionName}，ID {plan.PackId}）");
            Log($"已选组件：{DescribeComponents(plan.Components)}");
            Log($"模板 EXE：{stubPath}（{FormatSize(stubBytes)}）");
            Log($"计划文件数：{plan.Files.Count}，原始大小：{FormatSize(plan.TotalBytes)}，预估输出：{EstimateOutputSize(plan.TotalBytes, stubBytes)}");
            foreach (var w in plan.Warnings) Log("警告：" + w);
            var componentStats = plan.Files.GroupBy(f => f.Component)
                .Select(g => $"{g.Key} {g.Count()} 个 / {FormatSize(g.Sum(f => f.Size))}");
            Log("组件明细：" + string.Join("；", componentStats));

            if (File.Exists(tempPath)) File.Delete(tempPath);
            if (File.Exists(tempPayload)) File.Delete(tempPayload);
            var totalBytes = Math.Max(1, plan.TotalBytes);
            long doneBytes = 0;
            var entryIndex = 0;
            var fileCount = plan.Files.Count + plan.NativeExtracts.Count;
            progress?.Report(new VersionPackProgress("写入", 0, "正在生成自解压 EXE…", 0, totalBytes));

            await Task.Run(() =>
            {
                // 1. 先在独立文件中生成 ZIP 负载，保证 ZIP 内部偏移从 0 开始
                using (var payloadStream = new FileStream(tempPayload, FileMode.Create, FileAccess.ReadWrite, FileShare.None,
                           1024 * 1024, FileOptions.SequentialScan))
                using (var zip = new ZipArchive(payloadStream, ZipArchiveMode.Create, leaveOpen: true))
                {
                    WriteManifestEntry(zip, plan, options, log);
                    foreach (var file in plan.Files)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        entryIndex++;
                        try
                        {
                            var entry = zip.CreateEntry(file.EntryPath, CompressionLevel.Fastest);
                            entry.LastWriteTime = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
                            using var dst = entry.Open();
                            using var src = new FileStream(file.SourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite,
                                1024 * 1024, FileOptions.SequentialScan);
                            src.CopyTo(dst, 1024 * 1024);
                            doneBytes += file.Size;
                        }
                        catch (Exception ex)
                        {
                            Log($"跳过无法读取的文件 {file.EntryPath}：{ex.Message}");
                            doneBytes += file.Size;
                        }

                        if (entryIndex % 8 == 0 || entryIndex == plan.Files.Count)
                        {
                            var percent = 5 + 80.0 * doneBytes / totalBytes;
                            progress?.Report(new VersionPackProgress("写入", Math.Clamp(percent, 0, 90),
                                $"正在写入 {entryIndex}/{fileCount}：{file.EntryPath}", doneBytes, totalBytes));
                        }
                    }

                    // 2. 提取本地库（natives）到 natives/
                    var seenNatives = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var native in plan.NativeExtracts)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        if (!seenNatives.Add(native.TargetName)) continue;
                        try
                        {
                            using var jar = ZipFile.OpenRead(native.JarPath);
                            var nativeEntry = jar.GetEntry(native.EntryName);
                            if (nativeEntry is null) continue;
                            var entry = zip.CreateEntry("natives/" + native.TargetName, CompressionLevel.Fastest);
                            using var dst = entry.Open();
                            using var src = nativeEntry.Open();
                            src.CopyTo(dst, 256 * 1024);
                        }
                        catch (Exception ex)
                        {
                            Log($"提取本地库失败 {native.TargetName}：{ex.Message}");
                        }
                        doneBytes += native.Size;
                    }
                }

                // 3. 拼接：启动器模板 + ZIP 负载 + 尾部（标记 + 长度 + SHA-256）
                var payloadLength = new FileInfo(tempPayload).Length;
                byte[] payloadHash;
                using (var payloadRead = new FileStream(tempPayload, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    payloadHash = SHA256.HashData(payloadRead);
                }
                using (var output = new FileStream(tempPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None,
                           1024 * 1024, FileOptions.SequentialScan))
                {
                    progress?.Report(new VersionPackProgress("写入", 92, "正在合并启动器模板与负载…"));
                    using (var stub = File.OpenRead(stubPath))
                    {
                        stub.CopyTo(output, 1024 * 1024);
                    }
                    using (var payloadRead = new FileStream(tempPayload, FileMode.Open, FileAccess.Read, FileShare.Read,
                               1024 * 1024, FileOptions.SequentialScan))
                    {
                        payloadRead.CopyTo(output, 1024 * 1024);
                    }
                    var trailer = new byte[TrailerSize];
                    Encoding.ASCII.GetBytes(TrailerMagic).CopyTo(trailer, 0);
                    BitConverter.GetBytes(payloadLength).CopyTo(trailer, 8);
                    payloadHash.CopyTo(trailer, 16);
                    output.Write(trailer, 0, trailer.Length);
                    output.Flush(true);
                }
                try { if (File.Exists(tempPayload)) File.Delete(tempPayload); } catch { }
            }, cancellationToken).ConfigureAwait(false);

            progress?.Report(new VersionPackProgress("校验", 96, "正在校验生成的 EXE…"));
            var outputInfo = new FileInfo(tempPath);
            var outputLength = outputInfo.Length;
            var sha = ComputeFileSha256(tempPath);
            if (File.Exists(outputFull)) File.Delete(outputFull);
            File.Move(tempPath, outputFull);
            var result = new VersionPackResult
            {
                OutputPath = outputFull,
                LogPath = logPath,
                PackId = plan.PackId,
                OriginalBytes = plan.TotalBytes,
                OutputBytes = outputLength,
                StubBytes = stubBytes,
                FileCount = plan.Files.Count,
                Sha256 = sha,
                Warnings = plan.Warnings
            };
            Log($"打包完成：{outputFull}");
            Log($"输出大小：{FormatSize(outputLength)}（{outputLength} 字节），SHA-256：{sha}");
            Log($"校验：尾部标记 {TrailerMagic}，负载已写入并计算哈希。");
            File.WriteAllText(logPath, log.ToString(), new UTF8Encoding(false));
            progress?.Report(new VersionPackProgress("完成", 100, "打包完成：" + Path.GetFileName(outputFull)));
            return result;
        }
        catch (OperationCanceledException)
        {
            Log("打包已取消。");
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            try { if (File.Exists(tempPayload)) File.Delete(tempPayload); } catch { }
            try { File.WriteAllText(logPath, log.ToString(), new UTF8Encoding(false)); } catch { }
            throw;
        }
        catch (Exception ex)
        {
            Log("打包失败：" + ex);
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            try { if (File.Exists(tempPayload)) File.Delete(tempPayload); } catch { }
            try { File.WriteAllText(logPath, log.ToString(), new UTF8Encoding(false)); } catch { }
            throw;
        }
    }

    private static void WriteManifestEntry(ZipArchive zip, VersionPackPlan plan, VersionPackOptions options,
        StringBuilder log)
    {
        var manifest = new
        {
            format = 1,
            packName = plan.PackName,
            packId = plan.PackId,
            versionName = plan.VersionName,
            components = plan.Components.ToString(),
            createdAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            launch = plan.Launch
        };
        var entry = zip.CreateEntry(ManifestEntryName, CompressionLevel.Optimal);
        entry.LastWriteTime = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
        using var stream = entry.Open();
        using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        writer.Write(JsonSerializer.Serialize(manifest, JsonOptions));
        log.AppendLine("已写入清单 " + ManifestEntryName + "，mainClass=" + plan.Launch.MainClass +
                       "，classpath=" + plan.Launch.Classpath.Count + " 项");
    }

    public static string DescribeComponents(VersionPackComponents components)
    {
        var parts = new List<string>();
        if (components.HasFlag(VersionPackComponents.GameCore)) parts.Add("游戏本体");
        if (components.HasFlag(VersionPackComponents.Mods)) parts.Add("Mod");
        if (components.HasFlag(VersionPackComponents.ResourcePacks)) parts.Add("材质包");
        if (components.HasFlag(VersionPackComponents.ShaderPacks)) parts.Add("光影包");
        if (components.HasFlag(VersionPackComponents.Config)) parts.Add("配置文件");
        if (components.HasFlag(VersionPackComponents.Saves)) parts.Add("存档");
        if (components.HasFlag(VersionPackComponents.JavaRuntime)) parts.Add("Java 运行时");
        return parts.Count == 0 ? "无" : string.Join("、", parts);
    }

    private static byte[] ComputeHashRange(FileStream stream, long offset, long length, CancellationToken ct)
    {
        using var sha = SHA256.Create();
        stream.Position = offset;
        var buffer = new byte[1024 * 1024];
        long remaining = length;
        while (remaining > 0)
        {
            ct.ThrowIfCancellationRequested();
            var toRead = (int)Math.Min(buffer.Length, remaining);
            var read = stream.Read(buffer, 0, toRead);
            if (read <= 0) break;
            sha.TransformBlock(buffer, 0, read, null, 0);
            remaining -= read;
        }
        sha.TransformFinalBlock([], 0, 0);
        return sha.Hash ?? [];
    }

    public static string ComputeFileSha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    #endregion

    #region 读取与解包

    public static bool TryReadTrailer(string exePath, out VersionPackTrailer? trailer)
    {
        trailer = null;
        try
        {
            using var fs = new FileStream(exePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (fs.Length < TrailerSize) return false;
            fs.Position = fs.Length - TrailerSize;
            var buf = new byte[TrailerSize];
            var read = fs.Read(buf, 0, TrailerSize);
            if (read != TrailerSize) return false;
            if (Encoding.ASCII.GetString(buf, 0, 8) != TrailerMagic) return false;
            var length = BitConverter.ToInt64(buf, 8);
            if (length <= 0 || length > fs.Length - TrailerSize) return false;
            var hash = new byte[32];
            Array.Copy(buf, 16, hash, 0, 32);
            trailer = new VersionPackTrailer
            {
                PayloadOffset = fs.Length - TrailerSize - length,
                PayloadLength = length,
                PayloadSha256 = hash
            };
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool VerifyPayload(string exePath, VersionPackTrailer trailer)
    {
        try
        {
            using var fs = new FileStream(exePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var hash = ComputeHashRange(fs, trailer.PayloadOffset, trailer.PayloadLength, CancellationToken.None);
            return hash.AsSpan().SequenceEqual(trailer.PayloadSha256);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>校验已有版本包 EXE 并读取清单摘要（不修改任何文件）。</summary>
    public static VersionPackInspectResult InspectPack(string exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
            return new VersionPackInspectResult { Valid = false, Error = "找不到文件：" + exePath };
        if (!TryReadTrailer(exePath, out var trailer) || trailer is null)
            return new VersionPackInspectResult { Valid = false, Error = "不是有效的 PCL+ 版本包（未找到 PCLPACK1 尾部标记）。" };
        if (!VerifyPayload(exePath, trailer))
            return new VersionPackInspectResult
            {
                Valid = false,
                Error = "版本包负载校验失败，文件可能已损坏或被修改。",
                PayloadBytes = trailer.PayloadLength,
                FileBytes = new FileInfo(exePath).Length,
                Sha256 = trailer.PayloadShaHex
            };
        try
        {
            using var fs = new FileStream(exePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var payload = new OffsetReadStream(fs, trailer.PayloadOffset, trailer.PayloadLength);
            using var zip = new ZipArchive(payload, ZipArchiveMode.Read);
            var entries = zip.Entries.Where(e => !string.IsNullOrEmpty(e.Name)).ToList();
            var manifestEntry = zip.GetEntry(ManifestEntryName);
            string packName = "", versionName = "", components = "", mainClass = "";
            if (manifestEntry is not null)
            {
                if (manifestEntry.Length > 1024 * 1024)
                    return new VersionPackInspectResult { Valid = false, Error = "版本包清单异常过大。" };
                using var reader = new StreamReader(manifestEntry.Open(), Encoding.UTF8);
                using var doc = JsonDocument.Parse(reader.ReadToEnd());
                var root = doc.RootElement;
                packName = root.TryGetProperty("packName", out var pn) ? pn.GetString() ?? "" : "";
                versionName = root.TryGetProperty("versionName", out var vn) ? vn.GetString() ?? "" : "";
                components = root.TryGetProperty("components", out var cp) ? cp.GetString() ?? "" : "";
                if (Enum.TryParse<VersionPackComponents>(components, true, out var parsedComponents))
                    components = DescribeComponents(parsedComponents);
                if (root.TryGetProperty("launch", out var launch) && launch.ValueKind == JsonValueKind.Object &&
                    launch.TryGetProperty("mainClass", out var mc))
                    mainClass = mc.GetString() ?? "";
            }

            return new VersionPackInspectResult
            {
                Valid = true,
                PackName = packName,
                VersionName = versionName,
                Components = components,
                MainClass = mainClass,
                EntryCount = entries.Count,
                UncompressedBytes = entries.Sum(e => e.Length),
                PayloadBytes = trailer.PayloadLength,
                FileBytes = new FileInfo(exePath).Length,
                Sha256 = trailer.PayloadShaHex
            };
        }
        catch (Exception ex)
        {
            return new VersionPackInspectResult { Valid = false, Error = "读取版本包失败：" + ex.Message };
        }
    }

    /// <summary>把已有版本包 EXE 的负载解包到指定目录（用于恢复独立游戏目录）。</summary>
    public static async Task ExtractExistingPackAsync(string exePath, string targetDir,
        IProgress<VersionPackProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        if (!TryReadTrailer(exePath, out var trailer) || trailer is null)
            throw new InvalidDataException("不是有效的 PCL+ 版本包（未找到 PCLPACK1 尾部标记）。");
        await ExtractPayloadAsync(exePath, trailer, targetDir, progress, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>把打包 EXE 中的负载解压到目标目录，返回是否成功。</summary>
    public static async Task ExtractPayloadAsync(string exePath, VersionPackTrailer trailer, string targetDir,
        IProgress<VersionPackProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(targetDir);
        await Task.Run(async () =>
        {
            progress?.Report(new VersionPackProgress("校验", 0, "正在校验版本包完整性…"));
            if (!VerifyPayload(exePath, trailer))
                throw new InvalidDataException("版本包负载校验失败，文件可能已损坏。");

            using var fs = new FileStream(exePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var payload = new OffsetReadStream(fs, trailer.PayloadOffset, trailer.PayloadLength);
            using var zip = new ZipArchive(payload, ZipArchiveMode.Read, leaveOpen: false);
            var root = Path.GetFullPath(targetDir).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            var entries = zip.Entries.Where(e => !string.IsNullOrEmpty(e.Name)).ToList();
            var total = Math.Max(1L, entries.Sum(e => e.Length));
            long done = 0;
            var index = 0;
            foreach (var entry in entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                index++;
                var rel = entry.FullName.Replace('\\', '/').TrimStart('/');
                if (rel.Length == 0) continue;
                var dest = Path.GetFullPath(Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar)));
                if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("版本包包含非法路径：" + entry.FullName);
                var parent = Path.GetDirectoryName(dest);
                if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                await using (var src = entry.Open())
                await using (var dst = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None, 1024 * 1024))
                {
                    await src.CopyToAsync(dst, 1024 * 1024, cancellationToken).ConfigureAwait(false);
                }
                done += entry.Length;
                if (index % 8 == 0 || index == entries.Count)
                {
                    var percent = 100.0 * done / total;
                    progress?.Report(new VersionPackProgress("解压", Math.Clamp(percent, 0, 100),
                        $"正在解压 {index}/{entries.Count}：{entry.FullName}", done, total));
                }
            }

            File.WriteAllText(Path.Combine(root, ReadyMarkerName), trailer.PayloadShaHex);
        }, cancellationToken).ConfigureAwait(false);
    }

    public static bool IsExtractedReady(string targetDir, VersionPackTrailer trailer)
    {
        try
        {
            var marker = Path.Combine(targetDir, ReadyMarkerName);
            return File.Exists(marker) &&
                   string.Equals(File.ReadAllText(marker).Trim(), trailer.PayloadShaHex, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public static VersionPackLaunchInfo? ReadManifest(string extractedRoot)
    {
        try
        {
            var path = Path.Combine(extractedRoot, ManifestEntryName);
            if (!File.Exists(path)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            if (!root.TryGetProperty("launch", out var launch) || launch.ValueKind != JsonValueKind.Object) return null;
            var info = new VersionPackLaunchInfo
            {
                MainClass = launch.TryGetProperty("mainClass", out var mc) ? mc.GetString() ?? "" : "",
                VersionName = launch.TryGetProperty("versionName", out var vn) ? vn.GetString() ?? "" : "",
                AssetsIndexName = launch.TryGetProperty("assetsIndexName", out var ai) ? ai.GetString() ?? "" : "",
                JavaRelativePath = launch.TryGetProperty("javaRelativePath", out var jr) ? jr.GetString() ?? "" : ""
            };
            if (launch.TryGetProperty("classpath", out var cp) && cp.ValueKind == JsonValueKind.Array)
                info.Classpath = cp.EnumerateArray().Select(e => e.GetString() ?? "").Where(s => s.Length > 0).ToList();
            if (launch.TryGetProperty("jvmArgs", out var jvm) && jvm.ValueKind == JsonValueKind.Array)
                info.JvmArgs = jvm.EnumerateArray().Select(e => e.GetString() ?? "").Where(s => s.Length > 0).ToList();
            if (launch.TryGetProperty("gameArgs", out var game) && game.ValueKind == JsonValueKind.Array)
                info.GameArgs = game.EnumerateArray().Select(e => e.GetString() ?? "").Where(s => s.Length > 0).ToList();
            return info;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>替换启动参数占位符，返回可直接传给进程的参数列表。</summary>
    public static List<string> BuildLaunchArguments(VersionPackLaunchInfo launch, string rootDir,
        string javaExePath, string playerName = "Player")
    {
        var root = Path.GetFullPath(rootDir).TrimEnd('\\', '/');
        var classpath = string.Join(";", launch.Classpath.Select(rel =>
            Path.GetFullPath(Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar)))));
        var uuid = Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes("OfflinePlayer:" + playerName)))
            .ToLowerInvariant();
        var map = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["${natives_directory}"] = Path.Combine(root, "natives"),
            ["${launcher_name}"] = "PCLPlusPack",
            ["${launcher_version}"] = "1.0",
            ["${classpath}"] = classpath,
            ["${classpath_separator}"] = ";",
            ["${library_directory}"] = Path.Combine(root, "libraries"),
            ["${version_name}"] = launch.VersionName,
            ["${game_directory}"] = root,
            ["${assets_root}"] = Path.Combine(root, "assets"),
            ["${game_assets}"] = Path.Combine(root, "assets"),
            ["${assets_index_name}"] = launch.AssetsIndexName,
            ["${auth_player_name}"] = playerName,
            ["${auth_uuid}"] = uuid,
            ["${auth_access_token}"] = "0",
            ["${auth_session}"] = "token:0:" + uuid,
            ["${user_type}"] = "legacy",
            ["${version_type}"] = "PCLPlusPack",
            ["${user_properties}"] = "{}",
            ["${resolution_width}"] = "854",
            ["${resolution_height}"] = "480",
            ["${primary_jar}"] = launch.Classpath.FirstOrDefault() ?? ""
        };
        string Replace(string text)
        {
            foreach (var pair in map) text = text.Replace(pair.Key, pair.Value, StringComparison.Ordinal);
            return text;
        }

        var args = new List<string>();
        foreach (var arg in launch.JvmArgs) args.Add(Replace(arg));
        if (!args.Any(a => a.Contains("java.library.path", StringComparison.Ordinal)))
            args.Add("-Djava.library.path=" + map["${natives_directory}"]);
        args.Add(launch.MainClass);
        foreach (var arg in launch.GameArgs) args.Add(Replace(arg));
        return args;
    }

    public static string? FindJavaExecutable(string? preferredJavaHome = null)
    {
        if (!string.IsNullOrWhiteSpace(preferredJavaHome))
        {
            var candidate = FindJavaInHome(preferredJavaHome);
            if (candidate is not null) return candidate;
        }
        var javaHome = Environment.GetEnvironmentVariable("JAVA_HOME");
        var fromHome = FindJavaInHome(javaHome);
        if (fromHome is not null) return fromHome;

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in pathEnv.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            try
            {
                var javaw = Path.Combine(dir, "javaw.exe");
                if (File.Exists(javaw)) return javaw;
                var java = Path.Combine(dir, "java.exe");
                if (File.Exists(java)) return java;
            }
            catch { }
        }

        foreach (var baseDir in new[]
                 {
                     Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Java"),
                     Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Eclipse Adoptium"),
                     Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft"),
                     Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Java")
                 })
        {
            try
            {
                if (!Directory.Exists(baseDir)) continue;
                foreach (var dir in Directory.EnumerateDirectories(baseDir).OrderByDescending(d => d))
                {
                    var candidate = FindJavaInHome(dir);
                    if (candidate is not null) return candidate;
                }
            }
            catch { }
        }
        return null;
    }

    private static string? FindJavaInHome(string? home)
    {
        if (string.IsNullOrWhiteSpace(home)) return null;
        try
        {
            var javaw = Path.Combine(home, "bin", "javaw.exe");
            if (File.Exists(javaw)) return javaw;
            var java = Path.Combine(home, "bin", "java.exe");
            if (File.Exists(java)) return java;
        }
        catch { }
        return null;
    }

    public static string? FindJavaHome()
    {
        var exe = FindJavaExecutable();
        if (string.IsNullOrWhiteSpace(exe)) return null;
        var bin = Path.GetDirectoryName(exe);
        var home = string.IsNullOrWhiteSpace(bin) ? null : Path.GetDirectoryName(bin);
        return string.IsNullOrWhiteSpace(home) ? null : home;
    }

    #endregion

    /// <summary>只读、有界的负载流，用于从 EXE 尾部读取 ZIP 负载。</summary>
    private sealed class OffsetReadStream : Stream
    {
        private readonly Stream _inner;
        private readonly long _start;
        private readonly long _length;
        private long _position;

        public OffsetReadStream(Stream inner, long start, long length)
        {
            _inner = inner;
            _start = start;
            _length = length;
        }

        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length => _length;

        public override long Position
        {
            get => _position;
            set => _position = Math.Clamp(value, 0, _length);
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var remaining = _length - _position;
            if (remaining <= 0) return 0;
            var toRead = (int)Math.Min(count, remaining);
            _inner.Position = _start + _position;
            var read = _inner.Read(buffer, offset, toRead);
            _position += read;
            return read;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            _position = origin switch
            {
                SeekOrigin.Begin => offset,
                SeekOrigin.Current => _position + offset,
                SeekOrigin.End => _length + offset,
                _ => _position
            };
            _position = Math.Clamp(_position, 0, _length);
            return _position;
        }

        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
