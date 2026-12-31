using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PCL;

public sealed class ModMeta
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Version { get; set; } = "";
    public string Loader { get; set; } = "";
    public string FileName { get; set; } = "";
    public List<string> Required { get; } = [];
    public List<string> Optional { get; } = [];
    public List<string> Provides { get; } = [];
    public List<string> Breaks { get; } = [];
    public List<string> Discouraged { get; } = [];
    public bool IsDuplicate { get; set; }
    public bool HasConflict { get; set; }
    public bool HasMissingDep { get; set; }
}

public sealed class ModIssue
{
    public string Severity { get; set; } = "提示";
    public string Kind { get; set; } = "";
    public string Message { get; set; } = "";
    public List<string> Mods { get; } = [];
}

public sealed class ModTreeItem
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Version { get; set; } = "";
    public string Loader { get; set; } = "";
    public string FileName { get; set; } = "";
    public bool IsMissing { get; set; }
    public bool IsOptionalEdge { get; set; }
    public bool IsDuplicate { get; set; }
    public bool HasConflict { get; set; }
    public bool HasMissingDep { get; set; }
    public bool GrowRight { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public uint BranchColor { get; set; }
    public List<ModTreeItem> Children { get; } = [];
    public double CenterY => Y + ModModGraph.BoxH / 2.0;
}

public sealed class ModGraphResult
{
    public string ModsFolder { get; set; } = "";
    public int JarCount { get; set; }
    public int ModCount { get; set; }
    public int EdgeCount { get; set; }
    public int MissingCount { get; set; }
    public int ConflictCount { get; set; }
    public int InstanceCount { get; set; }
    public List<ModMeta> Mods { get; } = [];
    public List<ModIssue> Issues { get; } = [];
    public List<ModTreeItem> Roots { get; } = [];
    public double CanvasWidth { get; set; }
    public double CanvasHeight { get; set; }
    public double CenterX { get; set; }
    public double CenterY { get; set; }
    public int LeftDepth { get; set; }
    public int RightDepth { get; set; }
}

/// <summary>
///     模组依赖关系分析：解析各加载器元数据，生成思维导图布局，并检测依赖缺失、重复、显式与已知冲突。
/// </summary>
public static class ModModGraph
{
    public const double BoxW = 178;
    public const double BoxH = 34;
    private const double RowGap = 12;
    private const double ColGap = 220;
    private const double Margin = 32;
    private const int MaxTreeItems = 120;
    private const int MaxDepth = 9;

    private static readonly HashSet<string> BuiltinIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "minecraft", "java", "fabricloader", "fabric", "quilt_loader", "quilt_base", "forge", "neoforge",
        "fml", "neoforge_loader", "fabric-loader", "quilt-loader"
    };

    private static readonly (string A, string B, string Reason)[] KnownConflicts =
    [
        ("optifine", "sodium", "OptiFine 与 Sodium 的渲染管线互不兼容，同时安装容易黑屏或崩溃"),
        ("optifine", "iris", "OptiFine 与 Iris 同时安装会争抢光影与渲染钩子"),
        ("sodium", "rubidium", "Rubidium 是 Sodium 的 Forge 移植版，二者不要同时安装"),
        ("sodium", "embeddium", "Embeddium 是 Sodium 的 Forge 移植版，二者不要同时安装"),
        ("embeddium", "rubidium", "Embeddium 与 Rubidium 同属 Sodium 系移植，互相冲突"),
        ("lithium", "canary", "Canary 与 Lithium 都修改游戏逻辑引擎，功能重叠且可能冲突"),
        ("lithium", "radium", "Radium 是 Lithium 的 Forge 移植版，二者不要同时安装"),
        ("iris", "oculus", "Oculus 是 Iris 的 Forge 移植版，二者不要同时安装"),
        ("phosphor", "starlight", "Phosphor 与 Starlight 都替换光照引擎，互相不兼容"),
        ("optifine", "betterfps", "BetterFPS 与 OptiFine 的优化模块存在冲突"),
        ("optifine", "foamfix", "FoamFix 与 OptiFine 同时安装可能导致启动失败")
    ];

    private static readonly uint[] BranchPalette =
    [
        0xFF4C8DF6, 0xFF2FB89A, 0xFFE0A23C, 0xFFD06BC9, 0xFF62B24B, 0xFFE06C5A, 0xFF6C8FE8, 0xFFB08A4A
    ];

    #region 解析

    private static string _NormalizeId(string id)
    {
        id = (id ?? "").Trim().ToLowerInvariant();
        var at = id.IndexOf('@');
        if (at > 0) id = id[..at];
        return id;
    }

    private static void _AddRangeUnique(List<string> target, IEnumerable<string> items)
    {
        foreach (var item in items)
        {
            var id = _NormalizeId(item);
            if (id.Length == 0 || target.Contains(id, StringComparer.OrdinalIgnoreCase)) continue;
            target.Add(id);
        }
    }

    private static ModMeta? _ParseJar(string jar)
    {
        var fileName = Path.GetFileName(jar);
        try
        {
            using var archive = ZipFile.OpenRead(jar);
            var fabric = archive.GetEntry("fabric.mod.json");
            if (fabric is not null) return _ParseFabric(fabric, fileName);
            var quilt = archive.GetEntry("quilt.mod.json");
            if (quilt is not null) return _ParseQuilt(quilt, fileName);
            foreach (var name in new[] { "META-INF/neoforge.mods.toml", "META-INF/mods.toml" })
            {
                var toml = archive.GetEntry(name);
                if (toml is not null) return _ParseToml(toml, fileName);
            }

            var legacy = archive.GetEntry("mcmod.info");
            if (legacy is not null) return _ParseLegacy(legacy, fileName);
        }
        catch (Exception)
        {
            // 损坏或加密的 jar 跳过
        }

        return null;
    }

    private static void _ReadJsonDeps(JsonElement root, string requiredName, string optionalName, ModMeta meta)
    {
        if (root.TryGetProperty(requiredName, out var deps) && deps.ValueKind == JsonValueKind.Object)
            foreach (var prop in deps.EnumerateObject())
                _AddRangeUnique(meta.Required, [prop.Name]);
        if (root.TryGetProperty(optionalName, out var rec) && rec.ValueKind == JsonValueKind.Object)
            foreach (var prop in rec.EnumerateObject())
                _AddRangeUnique(meta.Optional, [prop.Name]);
    }

    /// <summary>单个模组元数据条目允许读取的最大字节数，防止异常 jar 占用过多内存。</summary>
    private const long MaxEntryBytes = 4L * 1024 * 1024;

    private static string _ReadEntryText(ZipArchiveEntry entry)
    {
        if (entry.Length > MaxEntryBytes)
            throw new InvalidDataException("模组元数据文件过大：" + entry.FullName);
        using var reader = new StreamReader(entry.Open());
        return reader.ReadToEnd();
    }

    private static ModMeta? _ParseFabric(ZipArchiveEntry entry, string fileName)
    {
        using var doc = JsonDocument.Parse(_ReadEntryText(entry));
        var root = doc.RootElement;
        var id = _NormalizeId(root.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? "" : "");
        if (id.Length == 0) return null;
        var meta = new ModMeta
        {
            Id = id,
            Name = root.TryGetProperty("name", out var nameEl) ? nameEl.GetString() ?? id : id,
            Version = root.TryGetProperty("version", out var verEl) ? verEl.GetString() ?? "" : "",
            Loader = "Fabric",
            FileName = fileName
        };
        _ReadJsonDeps(root, "depends", "recommends", meta);
        if (root.TryGetProperty("suggests", out var suggests) && suggests.ValueKind == JsonValueKind.Object)
            foreach (var prop in suggests.EnumerateObject()) _AddRangeUnique(meta.Optional, [prop.Name]);
        if (root.TryGetProperty("provides", out var provides) && provides.ValueKind == JsonValueKind.Array)
            foreach (var item in provides.EnumerateArray())
                if (item.ValueKind == JsonValueKind.String) _AddRangeUnique(meta.Provides, [item.GetString() ?? ""]);
        if (root.TryGetProperty("breaks", out var breaks) && breaks.ValueKind == JsonValueKind.Object)
            foreach (var prop in breaks.EnumerateObject()) _AddRangeUnique(meta.Breaks, [prop.Name]);
        if (root.TryGetProperty("conflicts", out var conflicts) && conflicts.ValueKind == JsonValueKind.Object)
            foreach (var prop in conflicts.EnumerateObject()) _AddRangeUnique(meta.Breaks, [prop.Name]);
        return meta;
    }

    private static ModMeta? _ParseQuilt(ZipArchiveEntry entry, string fileName)
    {
        using var doc = JsonDocument.Parse(_ReadEntryText(entry));
        var root = doc.RootElement;
        if (!root.TryGetProperty("quilt_loader", out var loader)) return null;
        var id = _NormalizeId(loader.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? "" : "");
        if (id.Length == 0) return null;
        var name = id;
        if (loader.TryGetProperty("metadata", out var metadata) &&
            metadata.TryGetProperty("name", out var nameEl)) name = nameEl.GetString() ?? id;
        var meta = new ModMeta
        {
            Id = id,
            Name = name,
            Version = loader.TryGetProperty("version", out var verEl) ? verEl.GetString() ?? "" : "",
            Loader = "Quilt",
            FileName = fileName
        };
        if (loader.TryGetProperty("depends", out var depends) && depends.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in depends.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    _AddRangeUnique(meta.Required, [item.GetString() ?? ""]);
                }
                else if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("id", out var did))
                {
                    var optional = item.TryGetProperty("optional", out var opt) && opt.ValueKind == JsonValueKind.True;
                    _AddRangeUnique(optional ? meta.Optional : meta.Required, [did.GetString() ?? ""]);
                }
            }
        }

        if (loader.TryGetProperty("provides", out var provides) && provides.ValueKind == JsonValueKind.Array)
            foreach (var item in provides.EnumerateArray())
                if (item.ValueKind == JsonValueKind.String) _AddRangeUnique(meta.Provides, [item.GetString() ?? ""]);
        if (loader.TryGetProperty("breaks", out var breaks) && breaks.ValueKind == JsonValueKind.Array)
            foreach (var item in breaks.EnumerateArray())
                if (item.ValueKind == JsonValueKind.String) _AddRangeUnique(meta.Breaks, [item.GetString() ?? ""]);
        return meta;
    }

    private static ModMeta? _ParseToml(ZipArchiveEntry entry, string fileName)
    {
        var text = _ReadEntryText(entry);
        var idMatch = Regex.Match(text, "^\\s*modId\\s*=\\s*\"([^\"]+)\"", RegexOptions.Multiline);
        if (!idMatch.Success) return null;
        var id = _NormalizeId(idMatch.Groups[1].Value);
        if (id.Length == 0) return null;
        var nameMatch = Regex.Match(text, "^\\s*displayName\\s*=\\s*\"([^\"]+)\"", RegexOptions.Multiline);
        var verMatch = Regex.Match(text, "^\\s*version\\s*=\\s*\"([^\"]+)\"", RegexOptions.Multiline);
        var meta = new ModMeta
        {
            Id = id,
            Name = nameMatch.Success ? nameMatch.Groups[1].Value : id,
            Version = verMatch.Success ? verMatch.Groups[1].Value : "",
            Loader = entry.FullName.Contains("neoforge", StringComparison.OrdinalIgnoreCase) ? "NeoForge" : "Forge",
            FileName = fileName
        };

        foreach (Match block in Regex.Matches(text, @"\[\[dependencies(?:\.[^\]]+)?\]\]([\s\S]*?)(?=\[\[|\z)"))
        {
            var body = block.Groups[1].Value;
            var depMatch = Regex.Match(body, "modId\\s*=\\s*\"([^\"]+)\"");
            if (!depMatch.Success) continue;
            var depId = _NormalizeId(depMatch.Groups[1].Value);
            if (depId.Length == 0 || depId == id) continue;
            var typeMatch = Regex.Match(body, "type\\s*=\\s*\"(required|optional|incompatible|discouraged)\"", RegexOptions.IgnoreCase);
            var mandatoryMatch = Regex.Match(body, "mandatory\\s*=\\s*(true|false)", RegexOptions.IgnoreCase);
            if (typeMatch.Success)
            {
                switch (typeMatch.Groups[1].Value.ToLowerInvariant())
                {
                    case "required":
                        _AddRangeUnique(meta.Required, [depId]);
                        break;
                    case "optional":
                        _AddRangeUnique(meta.Optional, [depId]);
                        break;
                    case "incompatible":
                        _AddRangeUnique(meta.Breaks, [depId]);
                        break;
                    case "discouraged":
                        _AddRangeUnique(meta.Discouraged, [depId]);
                        break;
                }
            }
            else if (!mandatoryMatch.Success || mandatoryMatch.Groups[1].Value.Equals("true", StringComparison.OrdinalIgnoreCase))
            {
                _AddRangeUnique(meta.Required, [depId]);
            }
            else
            {
                _AddRangeUnique(meta.Optional, [depId]);
            }
        }

        return meta;
    }

    private static ModMeta? _ParseLegacy(ZipArchiveEntry entry, string fileName)
    {
        var text = _ReadEntryText(entry);
        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement[0] : doc.RootElement;
            var id = _NormalizeId(root.TryGetProperty("modid", out var idEl) ? idEl.GetString() ?? "" : "");
            if (id.Length == 0) return null;
            var meta = new ModMeta
            {
                Id = id,
                Name = root.TryGetProperty("name", out var nameEl) ? nameEl.GetString() ?? id : id,
                Version = root.TryGetProperty("version", out var verEl) ? verEl.GetString() ?? "" : "",
                Loader = "旧版",
                FileName = fileName
            };
            if (root.TryGetProperty("dependencies", out var deps) && deps.ValueKind == JsonValueKind.Array)
                foreach (var item in deps.EnumerateArray())
                {
                    var dep = item.GetString() ?? "";
                    if (dep.StartsWith("after:", StringComparison.OrdinalIgnoreCase) ||
                        dep.StartsWith("before:", StringComparison.OrdinalIgnoreCase)) continue;
                    if (dep.Contains('@')) dep = dep[..dep.IndexOf('@')];
                    _AddRangeUnique(meta.Required, [dep]);
                }

            if (root.TryGetProperty("requiredMods", out var req) && req.ValueKind == JsonValueKind.Array)
                foreach (var item in req.EnumerateArray()) _AddRangeUnique(meta.Required, [item.GetString() ?? ""]);
            return meta;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    #endregion

    #region 分析与布局

    public static ModGraphResult Analyze(string modsFolder, bool includeOptional = true)
    {
        var result = new ModGraphResult { ModsFolder = modsFolder };
        if (!Directory.Exists(modsFolder))
            throw new DirectoryNotFoundException("该实例没有 mods 目录");

        var jars = Directory.GetFiles(modsFolder, "*.jar");
        result.JarCount = jars.Length;
        var metas = new List<ModMeta>();
        foreach (var jar in jars)
        {
            var meta = _ParseJar(jar);
            if (meta is not null) metas.Add(meta);
        }

        // 重复 ModID
        var groups = metas.GroupBy(m => m.Id, StringComparer.OrdinalIgnoreCase).ToList();
        var primary = new Dictionary<string, ModMeta>(StringComparer.OrdinalIgnoreCase);
        foreach (var group in groups)
        {
            var list = group.OrderBy(m => m.FileName, StringComparer.OrdinalIgnoreCase).ToList();
            primary[group.Key] = list[0];
            if (list.Count <= 1) continue;
            foreach (var m in list) m.IsDuplicate = true;
            var issue = new ModIssue
            {
                Severity = "冲突",
                Kind = "重复 ModID",
                Message = $"模组 {list[0].Name}（{group.Key}）安装了 {list.Count} 个版本，游戏只能加载其中一个，请删除多余版本"
            };
            issue.Mods.AddRange(list.Select(m => m.FileName));
            result.Issues.Add(issue);
        }

        // 已安装与 provides
        var providedBy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in metas)
        foreach (var p in m.Provides)
            providedBy.TryAdd(p, m.Id);

        bool IsAvailable(string depId) =>
            BuiltinIds.Contains(depId) || primary.ContainsKey(depId) || providedBy.ContainsKey(depId);

        // 缺失依赖
        var missingOwners = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var installedMods = metas.Where(m => ReferenceEquals(primary.GetValueOrDefault(m.Id), m)).ToList();
        foreach (var m in installedMods)
        {
            foreach (var dep in m.Required)
            {
                if (IsAvailable(dep)) continue;
                m.HasMissingDep = true;
                if (!missingOwners.TryGetValue(dep, out var owners)) missingOwners[dep] = owners = [];
                if (!owners.Contains(m.Name)) owners.Add(m.Name);
            }
        }

        foreach (var (dep, owners) in missingOwners.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase))
        {
            var issue = new ModIssue
            {
                Severity = "缺失",
                Kind = "缺少前置",
                Message = $"缺少必需前置 {dep}，被 {string.Join("、", owners.Take(4))} 依赖"
            };
            issue.Mods.AddRange(owners);
            result.Issues.Add(issue);
            result.MissingCount++;
        }

        // 显式不兼容（breaks / incompatible）
        void AddConflict(ModMeta owner, string targetId, string reason, bool discouraged = false)
        {
            if (owner.Id.Equals(targetId, StringComparison.OrdinalIgnoreCase)) return;
            if (!primary.ContainsKey(targetId)) return;
            owner.HasConflict = true;
            primary[targetId].HasConflict = true;
            var issue = new ModIssue
            {
                Severity = discouraged ? "警告" : "冲突",
                Kind = discouraged ? "不推荐共存" : "模组不兼容",
                Message = $"{owner.Name} 声明与 {primary[targetId].Name} 不兼容：{reason}"
            };
            issue.Mods.Add(owner.FileName);
            issue.Mods.Add(primary[targetId].FileName);
            result.Issues.Add(issue);
        }

        foreach (var m in installedMods)
        foreach (var broken in m.Breaks)
        {
            var target = primary.GetValueOrDefault(broken)?.Id ?? providedBy.GetValueOrDefault(broken);
            if (target is not null) AddConflict(m, target, "模组元数据中的 breaks / incompatible 声明");
        }

        foreach (var m in installedMods)
        foreach (var dis in m.Discouraged)
        {
            var target = primary.GetValueOrDefault(dis)?.Id ?? providedBy.GetValueOrDefault(dis);
            if (target is not null) AddConflict(m, target, "作者声明不推荐同时安装", discouraged: true);
        }

        // 已知冲突组合
        foreach (var (a, b, reason) in KnownConflicts)
        {
            if (!primary.TryGetValue(a, out var ma) || !primary.TryGetValue(b, out var mb)) continue;
            // 避免与显式声明重复
            if (result.Issues.Any(i => i.Kind == "模组不兼容" && i.Mods.Contains(ma.FileName) && i.Mods.Contains(mb.FileName))) continue;
            ma.HasConflict = true;
            mb.HasConflict = true;
            var issue = new ModIssue
            {
                Severity = "警告",
                Kind = "已知冲突组合",
                Message = $"{ma.Name} 与 {mb.Name} 是已知的冲突组合：{reason}"
            };
            issue.Mods.Add(ma.FileName);
            issue.Mods.Add(mb.FileName);
            result.Issues.Add(issue);
        }

        // 循环依赖检测
        var cycleReported = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var visitState = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        void DetectCycle(string id, List<string> stack)
        {
            if (!primary.TryGetValue(id, out var node)) return;
            if (visitState.GetValueOrDefault(id) == 1)
            {
                var idx = stack.FindIndex(s => s.Equals(id, StringComparison.OrdinalIgnoreCase));
                var cycle = idx >= 0 ? stack.Skip(idx).Append(id).ToList() : [id, id];
                var key = string.Join(">", cycle.OrderBy(s => s, StringComparer.OrdinalIgnoreCase));
                if (cycleReported.Add(key))
                    result.Issues.Add(new ModIssue
                    {
                        Severity = "警告",
                        Kind = "循环依赖",
                        Message = "检测到循环依赖：" + string.Join(" → ", cycle.Select(c => primary.GetValueOrDefault(c)?.Name ?? c))
                    });
                return;
            }

            if (visitState.GetValueOrDefault(id) == 2) return;
            visitState[id] = 1;
            stack.Add(id);
            foreach (var dep in node.Required)
            {
                var target = primary.GetValueOrDefault(dep)?.Id ?? providedBy.GetValueOrDefault(dep);
                if (target is not null) DetectCycle(target, stack);
            }

            stack.RemoveAt(stack.Count - 1);
            visitState[id] = 2;
        }

        foreach (var m in installedMods) DetectCycle(m.Id, []);

        result.ConflictCount = result.Issues.Count(i => i.Kind is "重复 ModID" or "模组不兼容" or "已知冲突组合");
        result.Mods.AddRange(metas.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase));
        result.ModCount = primary.Count;

        // 构建思维导图树
        var depended = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in installedMods)
        foreach (var dep in m.Required)
        {
            var target = primary.GetValueOrDefault(dep)?.Id ?? providedBy.GetValueOrDefault(dep);
            if (target is not null && !target.Equals(m.Id, StringComparison.OrdinalIgnoreCase)) depended.Add(target);
        }

        // 依赖边总数（含可选已安装）
        var edgeSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in installedMods)
        foreach (var dep in m.Required.Concat(includeOptional ? m.Optional : []))
        {
            var target = primary.GetValueOrDefault(dep)?.Id ?? providedBy.GetValueOrDefault(dep);
            if (target is not null) edgeSet.Add(m.Id + ">" + target);
        }

        result.EdgeCount = edgeSet.Count;
        var roots = installedMods.Where(m => !depended.Contains(m.Id)).ToList();
        if (roots.Count == 0 && installedMods.Count > 0) roots.AddRange(installedMods);
        roots = roots.OrderByDescending(m => m.HasConflict || m.HasMissingDep)
            .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();

        var counter = 0;
        var rootItems = new List<ModTreeItem>();
        foreach (var root in roots)
        {
            if (counter >= MaxTreeItems) break;
            var item = _CreateTreeItem(root, [], 0, false, includeOptional, ref counter, primary, providedBy);
            rootItems.Add(item);
        }

        result.Roots.AddRange(rootItems);

        // 左右分配：按子树规模平衡
        var right = new List<ModTreeItem>();
        var left = new List<ModTreeItem>();
        var rightWeight = 0;
        var leftWeight = 0;
        foreach (var root in rootItems.OrderByDescending(Weight))
        {
            if (rightWeight <= leftWeight)
            {
                right.Add(root);
                rightWeight += Weight(root);
            }
            else
            {
                left.Add(root);
                leftWeight += Weight(root);
            }
        }

        // 保持原始顺序
        var order = rootItems.Select((item, index) => (item, index)).ToDictionary(x => x.item, x => x.index);
        right.Sort((a, b) => order[a].CompareTo(order[b]));
        left.Sort((a, b) => order[a].CompareTo(order[b]));

        result.LeftDepth = left.Count == 0 ? 0 : MaxLevel(left);
        result.RightDepth = right.Count == 0 ? 0 : MaxLevel(right);
        var leftWidth = 54 + result.LeftDepth * ColGap + BoxW;
        var rightWidth = 54 + result.RightDepth * ColGap + BoxW;
        result.CenterX = leftWidth;
        result.CanvasWidth = leftWidth + rightWidth;

        var cursorRight = Margin;
        _LayoutSide(right, result.CenterX, true, 1, ref cursorRight);
        var cursorLeft = Margin;
        _LayoutSide(left, result.CenterX, false, 1, ref cursorLeft);
        result.CanvasHeight = Math.Max(240, Math.Max(cursorRight, cursorLeft)) + 10;
        result.CenterY = result.CanvasHeight / 2.0;
        result.InstanceCount = counter;

        // 若根节点未设置分支色，则统一分配
        var paletteIndex = 0;
        foreach (var root in rootItems) _PaintBranch(root, BranchPalette[paletteIndex++ % BranchPalette.Length]);

        // 提示类信息
        if (metas.Count == 0 && jars.Length > 0)
            result.Issues.Add(new ModIssue
            {
                Severity = "提示",
                Kind = "未识别模组",
                Message = $"发现 {jars.Length} 个 jar，但无法从元数据识别出模组 ID（可能是整合包内置库或非模组 jar）"
            });
        if (installedMods.Count > 0 && roots.Count == 0)
            result.Issues.Add(new ModIssue { Severity = "提示", Kind = "结构", Message = "所有模组都互相依赖形成环，已把全部模组作为顶层节点展示" });

        // 排序：冲突/缺失优先
        var sortedIssues = result.Issues
            .OrderBy(i => i.Severity switch { "冲突" => 0, "缺失" => 1, "警告" => 2, _ => 3 })
            .ToList();
        result.Issues.Clear();
        result.Issues.AddRange(sortedIssues);
        return result;
    }

    private static ModMeta? _ResolveTarget(string dep, Dictionary<string, ModMeta> primary,
        Dictionary<string, string> providedBy)
    {
        var target = primary.GetValueOrDefault(dep);
        if (target is null && providedBy.TryGetValue(dep, out var provider))
            target = primary.GetValueOrDefault(provider);
        return target;
    }

    private static ModTreeItem _CreateTreeItem(ModMeta meta, HashSet<string> path, int depth, bool optionalEdge,
        bool includeOptional, ref int counter, Dictionary<string, ModMeta> primary,
        Dictionary<string, string> providedBy)
    {
        counter++;
        var item = new ModTreeItem
        {
            Id = meta.Id,
            Name = meta.Name,
            Version = meta.Version,
            Loader = meta.Loader,
            FileName = meta.FileName,
            IsOptionalEdge = optionalEdge,
            IsDuplicate = meta.IsDuplicate,
            HasConflict = meta.HasConflict,
            HasMissingDep = meta.HasMissingDep
        };
        if (depth >= MaxDepth || counter >= MaxTreeItems) return item;
        var nextPath = new HashSet<string>(path, StringComparer.OrdinalIgnoreCase) { meta.Id };
        var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var dep in meta.Required)
        {
            if (BuiltinIds.Contains(dep) || nextPath.Contains(dep)) continue;
            if (!added.Add(dep)) continue;
            if (counter >= MaxTreeItems) break;
            // 查找已安装模组（含 provides）
            var target = _ResolveTarget(dep, primary, providedBy);
            var child = target is not null
                ? _CreateTreeItem(target, nextPath, depth + 1, false, includeOptional, ref counter, primary, providedBy)
                : new ModTreeItem
                {
                    Id = dep,
                    Name = dep,
                    Version = "未安装",
                    IsMissing = true,
                    FileName = ""
                };
            if (target is null) counter++;
            item.Children.Add(child);
        }

        if (includeOptional)
        {
            foreach (var dep in meta.Optional)
            {
                if (BuiltinIds.Contains(dep) || nextPath.Contains(dep)) continue;
                if (!added.Add(dep)) continue;
                var target = _ResolveTarget(dep, primary, providedBy);
                if (target is null) continue; // 可选前置未安装不算问题
                if (counter >= MaxTreeItems) break;
                item.Children.Add(_CreateTreeItem(target, nextPath, depth + 1, true, includeOptional, ref counter, primary, providedBy));
            }
        }

        return item;
    }

    private static int Weight(ModTreeItem item) => 1 + item.Children.Sum(Weight);

    private static int MaxLevel(List<ModTreeItem> items)
    {
        var max = 0;
        void Walk(ModTreeItem item, int level)
        {
            max = Math.Max(max, level);
            foreach (var child in item.Children) Walk(child, level + 1);
        }

        foreach (var item in items) Walk(item, 1);
        return max;
    }

    private static void _LayoutSide(List<ModTreeItem> items, double centerX, bool growRight, int level, ref double cursor)
    {
        foreach (var item in items) _LayoutItem(item, centerX, growRight, level, ref cursor);
    }

    private static void _LayoutItem(ModTreeItem item, double centerX, bool growRight, int level, ref double cursor)
    {
        item.GrowRight = growRight;
        item.X = growRight
            ? centerX + 132 + (level - 1) * ColGap
            : centerX - 132 - BoxW - (level - 1) * ColGap;
        if (item.Children.Count == 0)
        {
            item.Y = cursor;
            cursor += BoxH + RowGap;
            return;
        }

        var start = cursor;
        foreach (var child in item.Children) _LayoutItem(child, centerX, growRight, level + 1, ref cursor);
        var end = cursor - RowGap;
        item.Y = (start + end) / 2.0 - BoxH / 2.0;
    }

    private static void _PaintBranch(ModTreeItem item, uint color)
    {
        item.BranchColor = color;
        foreach (var child in item.Children) _PaintBranch(child, color);
    }

    #endregion
}
