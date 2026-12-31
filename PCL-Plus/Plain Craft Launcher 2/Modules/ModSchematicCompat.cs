using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PCL;

/// <summary>某一模组命名空间的兼容性匹配结果。</summary>
public sealed class SchematicNamespaceMatch
{
    public string Namespace { get; init; } = "";
    public long Blocks { get; init; }
    public int Types { get; init; }
    public string ModName { get; init; } = "";
    public string ModFile { get; init; } = "";
    public List<(string Block, int Count)> TopBlocks { get; } = [];
}

/// <summary>蓝图 / 结构兼容性检查结果。</summary>
public sealed class SchematicCompatResult
{
    public bool HasModsFolder { get; init; }
    public bool HasInstance { get; init; }
    public long VanillaBlocks { get; init; }
    public int VanillaTypes { get; init; }
    public long ModBlocks { get; init; }
    public int ModTypes { get; init; }
    public int TotalBlocks { get; init; }
    public int TotalTypes { get; init; }
    public List<SchematicNamespaceMatch> Matched { get; init; } = [];
    public List<SchematicNamespaceMatch> Missing { get; init; } = [];
    public string Report { get; init; } = "";
}

/// <summary>
///     蓝图兼容性检查（参考 XMCL Blueprint Preview 的兼容性思路）：
///     把投影 / 结构中的方块命名空间与当前实例 mods 目录内各模组 jar 提供的 assets/data 命名空间、
///     fabric/quilt 模组 ID、Forge/NeoForge modId 进行匹配，列出已安装与缺失的模组方块。
///     只读扫描，不修改任何文件。
/// </summary>
public static class ModSchematicCompat
{
    private static readonly Regex TomlModIdRegex = new(@"^\s*modId\s*=\s*""([^""]+)""", RegexOptions.Multiline | RegexOptions.Compiled);
    private static readonly Regex TomlDisplayNameRegex = new(@"^\s*displayName\s*=\s*""([^""]+)""", RegexOptions.Multiline | RegexOptions.Compiled);

    public sealed record ModProvide(string Name, string File);

    /// <summary>分析投影方的块与当前实例模组的匹配情况并生成文本报告。</summary>
    public static SchematicCompatResult Analyze(SchematicVolume volume, string? modsFolder)
    {
        ArgumentNullException.ThrowIfNull(volume);
        var stats = volume.GetStatistics();
        var hasInstance = !string.IsNullOrWhiteSpace(modsFolder);
        var hasModsFolder = hasInstance && Directory.Exists(modsFolder);
        var modMap = hasModsFolder ? ScanMods(modsFolder!) : new Dictionary<string, ModProvide>(StringComparer.OrdinalIgnoreCase);

        // 按命名空间汇总方块数量与种类（使用引用类型，避免值元组副本导致计数未写回）
        var groups = new Dictionary<string, NamespaceGroup>(StringComparer.OrdinalIgnoreCase);
        long vanillaBlocks = 0, modBlocks = 0;
        var vanillaTypes = 0;
        foreach (var (rawName, count) in stats)
        {
            var name = NormalizeBlockName(rawName);
            var ns = GetNamespace(name);
            if (!groups.TryGetValue(ns, out var g))
            {
                g = new NamespaceGroup();
                groups[ns] = g;
            }

            g.BlocksByName[name] = g.BlocksByName.GetValueOrDefault(name) + count;
            g.Blocks += count;
            if (ns == "minecraft")
            {
                vanillaBlocks += count;
                vanillaTypes++;
            }
            else modBlocks += count;
        }

        var modTypes = stats.Count - vanillaTypes;
        var matched = new List<SchematicNamespaceMatch>();
        var missing = new List<SchematicNamespaceMatch>();
        foreach (var (ns, group) in groups.Where(kv => kv.Key != "minecraft")
                     .OrderByDescending(kv => kv.Value.Blocks).ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase))
        {
            var top = group.BlocksByName.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                .Take(3).Select(kv => (kv.Key, kv.Value)).ToList();
            if (modMap.TryGetValue(ns, out var mod))
            {
                var item = new SchematicNamespaceMatch
                {
                    Namespace = ns, Blocks = group.Blocks, Types = group.BlocksByName.Count,
                    ModName = mod.Name, ModFile = mod.File
                };
                item.TopBlocks.AddRange(top);
                matched.Add(item);
            }
            else
            {
                var item = new SchematicNamespaceMatch
                {
                    Namespace = ns, Blocks = group.Blocks, Types = group.BlocksByName.Count
                };
                item.TopBlocks.AddRange(top);
                missing.Add(item);
            }
        }

        var report = BuildReport(stats.Count, vanillaTypes, vanillaBlocks, modTypes, modBlocks, matched, missing,
            hasInstance, hasModsFolder, modMap.Count);
        return new SchematicCompatResult
        {
            HasInstance = hasInstance,
            HasModsFolder = hasModsFolder,
            VanillaBlocks = vanillaBlocks,
            VanillaTypes = vanillaTypes,
            ModBlocks = modBlocks,
            ModTypes = modTypes,
            TotalBlocks = (int)volume.NonAirCount,
            TotalTypes = stats.Count,
            Matched = matched,
            Missing = missing,
            Report = report
        };
    }

    private sealed class NamespaceGroup
    {
        public long Blocks;
        public Dictionary<string, int> BlocksByName { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>去掉方块状态属性（如 [facing=north]）并统一小写。</summary>
    public static string NormalizeBlockName(string blockName)
    {
        var name = (blockName ?? "").Trim();
        var bracket = name.IndexOf('[');
        if (bracket >= 0) name = name[..bracket];
        return name.ToLowerInvariant();
    }

    /// <summary>取得方块命名空间；未写命名空间时按 minecraft 处理。</summary>
    public static string GetNamespace(string normalizedBlockName)
    {
        var name = NormalizeBlockName(normalizedBlockName);
        var colon = name.IndexOf(':');
        return colon > 0 ? name[..colon] : "minecraft";
    }

    /// <summary>扫描 mods 目录内已启用 jar，收集其提供的命名空间 / 模组 ID 与显示名。</summary>
    public static Dictionary<string, ModProvide> ScanMods(string modsFolder)
    {
        var map = new Dictionary<string, ModProvide>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(modsFolder) || !Directory.Exists(modsFolder)) return map;
        List<string> jars;
        try
        {
            jars = Directory.EnumerateFiles(modsFolder, "*.jar", SearchOption.TopDirectoryOnly)
                .Where(f => !f.EndsWith(".jar.disabled", StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[SchematicCompat] 无法读取 mods 目录：" + modsFolder, ModBase.LogLevel.Debug);
            return map;
        }

        foreach (var jar in jars)
        {
            try
            {
                ScanOneJar(jar, map);
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[SchematicCompat] 读取模组 jar 失败：" + Path.GetFileName(jar), ModBase.LogLevel.Debug);
            }
        }

        return map;
    }

    private static void ScanOneJar(string jarPath, Dictionary<string, ModProvide> map)
    {
        using var zip = ZipFile.OpenRead(jarPath);
        var fileName = Path.GetFileName(jarPath);
        var namespaces = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        ZipArchiveEntry? fabricEntry = null, quiltEntry = null, modsToml = null, neoToml = null, mcmodInfo = null;
        foreach (var entry in zip.Entries)
        {
            var full = entry.FullName.Replace('\\', '/');
            if (full.StartsWith("assets/", StringComparison.OrdinalIgnoreCase) ||
                full.StartsWith("data/", StringComparison.OrdinalIgnoreCase))
            {
                var rest = full[(full.IndexOf('/') + 1)..];
                var slash = rest.IndexOf('/');
                if (slash > 0)
                {
                    var ns = rest[..slash].Trim();
                    if (ns.Length > 0) namespaces.Add(ns.ToLowerInvariant());
                }
            }
            else if (full.Equals("fabric.mod.json", StringComparison.OrdinalIgnoreCase)) fabricEntry = entry;
            else if (full.Equals("quilt.mod.json", StringComparison.OrdinalIgnoreCase)) quiltEntry = entry;
            else if (full.Equals("META-INF/neoforge.mods.toml", StringComparison.OrdinalIgnoreCase)) neoToml = entry;
            else if (full.Equals("META-INF/mods.toml", StringComparison.OrdinalIgnoreCase)) modsToml = entry;
            else if (full.Equals("mcmod.info", StringComparison.OrdinalIgnoreCase)) mcmodInfo = entry;
        }

        var ids = new List<string>();
        var displayNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string? fallbackName = null;
        try
        {
            if (fabricEntry is not null)
            {
                using var doc = JsonDocument.Parse(ReadEntry(fabricEntry));
                var root = doc.RootElement;
                var id = root.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
                var name = root.TryGetProperty("name", out var nEl) ? nEl.GetString() : null;
                if (!string.IsNullOrWhiteSpace(id))
                {
                    ids.Add(id!);
                    if (!string.IsNullOrWhiteSpace(name)) displayNames[id!] = name!;
                }

                if (root.TryGetProperty("provides", out var provides) && provides.ValueKind == JsonValueKind.Array)
                    foreach (var p in provides.EnumerateArray())
                        if (p.GetString() is { Length: > 0 } provided) ids.Add(provided);
                fallbackName = name;
            }

            if (quiltEntry is not null)
            {
                using var doc = JsonDocument.Parse(ReadEntry(quiltEntry));
                var loader = doc.RootElement.TryGetProperty("quilt_loader", out var ql) ? ql : default;
                if (loader.ValueKind == JsonValueKind.Object)
                {
                    var id = loader.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
                    var name = loader.TryGetProperty("metadata", out var meta) && meta.TryGetProperty("name", out var nEl)
                        ? nEl.GetString() : null;
                    if (!string.IsNullOrWhiteSpace(id))
                    {
                        ids.Add(id!);
                        if (!string.IsNullOrWhiteSpace(name)) displayNames[id!] = name!;
                    }

                    fallbackName ??= name;
                }
            }

            foreach (var tomlEntry in new[] { neoToml, modsToml })
            {
                if (tomlEntry is null) continue;
                var text = ReadEntry(tomlEntry);
                var idsInToml = TomlModIdRegex.Matches(text).Select(m => m.Groups[1].Value).Where(s => s.Length > 0).ToList();
                var namesInToml = TomlDisplayNameRegex.Matches(text).Select(m => m.Groups[1].Value).ToList();
                for (var i = 0; i < idsInToml.Count; i++)
                {
                    ids.Add(idsInToml[i]);
                    if (i < namesInToml.Count && !string.IsNullOrWhiteSpace(namesInToml[i]))
                        displayNames[idsInToml[i]] = namesInToml[i];
                }

                if (idsInToml.Count > 0) fallbackName ??= displayNames.GetValueOrDefault(idsInToml[0]);
            }

            if (ids.Count == 0 && mcmodInfo is not null)
            {
                try
                {
                    using var doc = JsonDocument.Parse(ReadEntry(mcmodInfo));
                    var arr = doc.RootElement.ValueKind == JsonValueKind.Array
                        ? doc.RootElement
                        : doc.RootElement.TryGetProperty("modList", out var ml) && ml.ValueKind == JsonValueKind.Array
                            ? ml
                            : default;
                    if (arr.ValueKind == JsonValueKind.Array)
                        foreach (var item in arr.EnumerateArray())
                        {
                            var id = item.TryGetProperty("modid", out var idEl) ? idEl.GetString() : null;
                            var name = item.TryGetProperty("name", out var nEl) ? nEl.GetString() : null;
                            if (string.IsNullOrWhiteSpace(id)) continue;
                            ids.Add(id!);
                            if (!string.IsNullOrWhiteSpace(name)) displayNames[id!] = name!;
                        }
                }
                catch
                {
                    // mcmod.info 解析失败时仅按文件名兜底
                }
            }
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[SchematicCompat] 解析模组元数据失败：" + fileName, ModBase.LogLevel.Debug);
        }

        var primaryId = ids.FirstOrDefault();
        var display = primaryId is not null && displayNames.TryGetValue(primaryId, out var n) && !string.IsNullOrWhiteSpace(n)
            ? n
            : fallbackName ?? Path.GetFileNameWithoutExtension(fileName);
        var provide = new ModProvide(display, fileName);
        foreach (var ns in namespaces)
            if (!map.ContainsKey(ns)) map[ns] = provide;
        foreach (var id in ids)
            if (!map.ContainsKey(id)) map[id] = provide;
    }

    /// <summary>单个模组元数据条目允许读取的最大字节数，防止异常 jar 占用过多内存。</summary>
    private const long MaxEntryBytes = 4L * 1024 * 1024;

    private static string ReadEntry(ZipArchiveEntry entry)
    {
        if (entry.Length > MaxEntryBytes)
            throw new InvalidDataException("模组元数据文件过大：" + entry.FullName);
        using var stream = entry.Open();
        using var reader = new StreamReader(stream, Encoding.UTF8, true);
        return reader.ReadToEnd();
    }

    private static string BuildReport(int totalTypes, int vanillaTypes, long vanillaBlocks, int modTypes, long modBlocks,
        List<SchematicNamespaceMatch> matched, List<SchematicNamespaceMatch> missing, bool hasInstance, bool hasModsFolder,
        int providedCount)
    {
        var sb = new StringBuilder();
        sb.AppendLine("蓝图兼容性检查（只读）");
        sb.AppendLine($"方块合计 {vanillaBlocks + modBlocks:N0} 个 / {totalTypes} 种（原版 {vanillaBlocks:N0} 个 / {vanillaTypes} 种，模组 {modBlocks:N0} 个 / {modTypes} 种）");
        if (!hasInstance)
            sb.AppendLine("当前未选择实例：无法核对已安装模组，以下非原版方块按未匹配列出。");
        else if (!hasModsFolder)
            sb.AppendLine("当前实例没有 mods 目录：以下非原版方块按未匹配列出。");
        else
            sb.AppendLine($"已从 mods 目录读取到 {providedCount} 个命名空间 / 模组 ID 映射。");

        if (matched.Count == 0 && missing.Count == 0)
        {
            sb.AppendLine("结论：该蓝图只包含原版方块，没有模组兼容性要求。");
            return sb.ToString().TrimEnd();
        }

        if (matched.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine($"已匹配命名空间（{matched.Count} 个）：");
            foreach (var m in matched)
            {
                sb.AppendLine($"  ✔ {m.Namespace} → {m.ModName}（{m.ModFile}）：{m.Blocks:N0} 个方块 / {m.Types} 种");
                if (m.TopBlocks.Count > 0)
                    sb.AppendLine("      代表方块：" + string.Join("，", m.TopBlocks.Select(b => $"{b.Block} ×{b.Count}")));
            }
        }

        if (missing.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine($"缺少命名空间（{missing.Count} 个，未安装对应模组或命名空间不匹配）：");
            foreach (var m in missing)
            {
                sb.AppendLine($"  ✘ {m.Namespace}：{m.Blocks:N0} 个方块 / {m.Types} 种");
                if (m.TopBlocks.Count > 0)
                    sb.AppendLine("      缺少方块：" + string.Join("，", m.TopBlocks.Select(b => $"{b.Block} ×{b.Count}")));
            }

            sb.AppendLine();
            sb.AppendLine($"结论：缺少 {missing.Count} 个模组命名空间（涉及 {missing.Sum(m => m.Blocks):N0} 个方块），放入游戏后这些方块会丢失或被替换；请先安装对应模组，或替换为已安装模组的方块。");
        }
        else
        {
            sb.AppendLine();
            sb.AppendLine("结论：蓝图中的模组方块都能在当前实例找到对应命名空间（仍建议确认模组版本与方块状态兼容）。");
        }

        return sb.ToString().TrimEnd();
    }
}
