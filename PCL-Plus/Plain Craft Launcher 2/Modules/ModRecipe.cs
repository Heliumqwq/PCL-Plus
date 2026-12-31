using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace PCL;

/// <summary>配方中的一种材料格（可能包含多个可选物品 / 标签）。</summary>
public sealed class RecipeIngredient
{
    /// <summary>可选物品或标签（例如 minecraft:oak_planks、#minecraft:planks）。</summary>
    public List<string> Options { get; init; } = [];

    /// <summary>该材料格需要的数量。</summary>
    public int Count { get; init; } = 1;

    public string Display => Count > 1
        ? $"{string.Join(" / ", Options)} ×{Count}"
        : string.Join(" / ", Options);
}

/// <summary>一条可解析的合成 / 加工配方。</summary>
public sealed class RecipeInfo
{
    public string Result { get; init; } = "";
    public int Count { get; init; } = 1;
    public string Type { get; init; } = "";
    public string Source { get; init; } = "";
    public List<RecipeIngredient> Ingredients { get; init; } = [];
}

/// <summary>合成树节点。</summary>
public sealed class RecipeNode
{
    public string Item { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public long Count { get; set; } = 1;
    public RecipeInfo? Recipe { get; set; }
    public string Note { get; set; } = "";
    public List<RecipeNode> Children { get; } = [];

    public string Label
    {
        get
        {
            var name = string.IsNullOrEmpty(DisplayName) ? "" : DisplayName + " ";
            var tail = string.IsNullOrEmpty(Note) ? "" : "  " + Note;
            return $"{name}×{Count} [{Item}]{tail}";
        }
    }
}

/// <summary>一次合成树展开结果。</summary>
public sealed class RecipeTreeResult
{
    public RecipeNode? Root { get; init; }
    public List<KeyValuePair<string, long>> BaseMaterials { get; init; } = [];
    public string Text { get; init; } = "";
    public string Message { get; init; } = "";
}

/// <summary>
///     合成配方查询与合成树展开（参考小众启动器 AMCL / BlockBox 的中文配方直查思路）。
///     纯本地解析当前实例 mods 与客户端 jar 中的 data/*/recipe(s)/*.json、tags 与 zh_cn 语言文件，
///     不联网、不修改游戏文件。核心逻辑不依赖 WPF，便于离线测试。
/// </summary>
public sealed class RecipeBook
{
    private static readonly string[] TypePriority =
    [
        "crafting_shaped", "crafting_shapeless", "smelting", "blasting", "smoking",
        "campfire_cooking", "stonecutting", "smithing_transform", "smithing"
    ];

    /// <summary>单个配方 / 标签 / 语言 JSON 条目允许解压的最大字节数，防止异常 jar 占用过多内存。</summary>
    private const long MaxEntryBytes = 16L * 1024 * 1024;

    private readonly Dictionary<string, List<RecipeInfo>> _byResult = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<string>> _tagRaw = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<string>> _tagResolved = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _tagVisiting = new(StringComparer.OrdinalIgnoreCase);

    public List<RecipeInfo> Recipes { get; } = [];
    public Dictionary<string, string> Names { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Warnings { get; } = [];
    public List<string> LoadedJars { get; } = [];

    /// <summary>读取若干 jar 中的配方、标签与中文名称。</summary>
    public static RecipeBook Load(IEnumerable<string> jarPaths)
    {
        var book = new RecipeBook();
        foreach (var jar in jarPaths)
        {
            if (string.IsNullOrWhiteSpace(jar) || !File.Exists(jar)) continue;
            book.LoadJar(jar);
        }

        book.BuildIndex();
        return book;
    }

    /// <summary>收集当前实例可用的配方来源：实例 mods 目录、实例目录顶层 jar 与继承的原版 jar。</summary>
    public static List<string> CollectInstanceJars(string instanceDir, string indieDir, string mcRoot)
    {
        var jars = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void AddJar(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            var full = Path.GetFullPath(path);
            if (File.Exists(full) && seen.Add(full)) jars.Add(full);
        }

        try
        {
            if (!string.IsNullOrWhiteSpace(indieDir))
            {
                var mods = Path.Combine(indieDir, "mods");
                if (Directory.Exists(mods))
                {
                    var list = Directory.GetFiles(mods, "*.jar")
                        .Where(p => !p.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase))
                        .OrderBy(p => p, StringComparer.OrdinalIgnoreCase);
                    foreach (var p in list) AddJar(p);
                }
            }

            if (!string.IsNullOrWhiteSpace(instanceDir) && Directory.Exists(instanceDir))
            {
                // 客户端 jar（版本目录顶层，排除 libraries 等子目录）
                foreach (var p in Directory.GetFiles(instanceDir, "*.jar")
                             .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                    AddJar(p);

                // 解析版本 JSON 中的 jar / inheritsFrom，补上被继承的原版 jar
                var jsonPath = Directory.GetFiles(instanceDir, "*.json")
                    .FirstOrDefault(p => string.Equals(Path.GetFileNameWithoutExtension(p),
                        Path.GetFileName(instanceDir.TrimEnd('\\', '/')), StringComparison.OrdinalIgnoreCase));
                if (jsonPath is not null)
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(File.ReadAllText(jsonPath));
                        var root = doc.RootElement;
                        foreach (var key in new[] { "jar", "inheritsFrom", "id" })
                        {
                            if (!root.TryGetProperty(key, out var v) || v.ValueKind != JsonValueKind.String) continue;
                            var refId = v.GetString();
                            if (string.IsNullOrWhiteSpace(refId) || string.IsNullOrWhiteSpace(mcRoot)) continue;
                            AddJar(Path.Combine(mcRoot, "versions", refId, refId + ".jar"));
                        }
                    }
                    catch
                    {
                        // 版本 JSON 不可解析时忽略，仅使用已收集的 jar
                    }
                }
            }
        }
        catch
        {
            // 目录不可读时忽略，保留已收集的 jar
        }

        return jars;
    }

    private void LoadJar(string jarPath)
    {
        LoadedJars.Add(jarPath);
        var fileName = Path.GetFileName(jarPath);
        try
        {
            using var zip = ZipFile.OpenRead(jarPath);
            // 先读语言与标签，再读配方（同一 jar 内顺序无关，最终统一 BuildIndex）
            foreach (var entry in zip.Entries)
            {
                if (!IsEntrySizeAllowed(entry, fileName)) continue;
                var name = entry.FullName.Replace('\\', '/');
                if (name.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && name.StartsWith("assets/", StringComparison.OrdinalIgnoreCase)
                    && name.EndsWith("/lang/zh_cn.json", StringComparison.OrdinalIgnoreCase))
                {
                    TryReadLang(entry);
                }
                else if (name.StartsWith("data/", StringComparison.OrdinalIgnoreCase)
                         && (name.Contains("/tags/item/", StringComparison.OrdinalIgnoreCase)
                             || name.Contains("/tags/items/", StringComparison.OrdinalIgnoreCase))
                         && name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                {
                    TryReadTag(entry, name);
                }
                else if (name.StartsWith("data/", StringComparison.OrdinalIgnoreCase)
                         && (name.Contains("/recipe/", StringComparison.OrdinalIgnoreCase)
                             || name.Contains("/recipes/", StringComparison.OrdinalIgnoreCase))
                         && name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                {
                    TryReadRecipe(entry, fileName);
                }
            }
        }
        catch (Exception ex)
        {
            Warnings.Add($"无法读取 {fileName}：{ex.Message}");
        }
    }

    private bool IsEntrySizeAllowed(ZipArchiveEntry entry, string jarName)
    {
        try
        {
            if (entry.Length <= MaxEntryBytes) return true;
            Warnings.Add($"{jarName} 中的 {entry.FullName} 过大（{entry.Length} 字节），已跳过。");
            return false;
        }
        catch
        {
            return false;
        }
    }

    private static JsonDocument? TryParse(Stream stream)
    {
        try
        {
            return JsonDocument.Parse(stream);
        }
        catch
        {
            return null;
        }
    }

    private void TryReadLang(ZipArchiveEntry entry)
    {
        try
        {
            using var stream = entry.Open();
            using var doc = JsonDocument.Parse(stream);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return;
            // 先读取的 jar（mods）优先；原版名称只填补空缺
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (prop.Value.ValueKind != JsonValueKind.String) continue;
                var key = prop.Name.Trim().ToLowerInvariant();
                var text = prop.Value.GetString()?.Trim() ?? "";
                if (text.Length == 0 || key.Length == 0) continue;
                Names.TryAdd(key, text);
            }
        }
        catch
        {
            // 损坏的语言文件不影响其他内容
        }
    }

    private void TryReadTag(ZipArchiveEntry entry, string path)
    {
        var idx = path.IndexOf("/tags/", StringComparison.OrdinalIgnoreCase);
        if (idx < 0) return;
        var ns = path.Substring("data/".Length, idx - "data/".Length);
        var afterTags = path[(idx + "/tags/".Length)..];
        var slash = afterTags.IndexOf('/');
        if (slash < 0) return;
        var tagPath = afterTags[(slash + 1)..];
        if (tagPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            tagPath = tagPath[..^".json".Length];
        var key = ns + ":" + tagPath.ToLowerInvariant();

        try
        {
            using var stream = entry.Open();
            using var doc = JsonDocument.Parse(stream);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return;
            if (doc.RootElement.TryGetProperty("replace", out var rep) && rep.ValueKind == JsonValueKind.True)
                _tagRaw[key] = [];
            if (!_tagRaw.TryGetValue(key, out var list))
            {
                list = [];
                _tagRaw[key] = list;
            }

            if (!doc.RootElement.TryGetProperty("values", out var values) || values.ValueKind != JsonValueKind.Array)
                return;
            foreach (var v in values.EnumerateArray())
            {
                string? raw = v.ValueKind switch
                {
                    JsonValueKind.String => v.GetString(),
                    JsonValueKind.Object when v.TryGetProperty("id", out var idv) && idv.ValueKind == JsonValueKind.String => idv.GetString(),
                    _ => null
                };
                if (string.IsNullOrWhiteSpace(raw)) continue;
                var normalized = NormalizeId(raw!);
                if (!list.Contains(normalized, StringComparer.OrdinalIgnoreCase)) list.Add(normalized);
            }
        }
        catch
        {
            // 忽略单个损坏的标签文件
        }
    }

    private void TryReadRecipe(ZipArchiveEntry entry, string source)
    {
        try
        {
            using var stream = entry.Open();
            using var doc = TryParse(stream) ?? throw new InvalidDataException("JSON 解析失败");
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return;

            var rawType = root.TryGetProperty("type", out var tv) && tv.ValueKind == JsonValueKind.String ? tv.GetString() ?? "" : "";
            var type = rawType.Contains(':') ? rawType[(rawType.IndexOf(':') + 1)..] : rawType;
            if (string.IsNullOrWhiteSpace(type)) return;

            var result = ReadResult(root, out var count);
            if (string.IsNullOrWhiteSpace(result)) return;

            var ingredients = new List<RecipeIngredient>();
            switch (type)
            {
                case "crafting_shaped":
                {
                    var slots = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                    if (root.TryGetProperty("key", out var keyObj) && keyObj.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var prop in keyObj.EnumerateObject())
                        {
                            var options = ReadOptions(prop.Value);
                            if (options.Count > 0) slots[prop.Name] = options;
                        }
                    }

                    var usage = new Dictionary<string, int>(StringComparer.Ordinal);
                    if (root.TryGetProperty("pattern", out var pattern) && pattern.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var row in pattern.EnumerateArray())
                        {
                            if (row.ValueKind != JsonValueKind.String) continue;
                            foreach (var ch in row.GetString() ?? "")
                            {
                                if (ch == ' ') continue;
                                var k = ch.ToString();
                                if (slots.ContainsKey(k)) usage[k] = usage.GetValueOrDefault(k) + 1;
                            }
                        }
                    }

                    // 防止纯数据包配方没有 pattern 时不显示材料
                    if (usage.Count == 0)
                    {
                        foreach (var k in slots.Keys) usage[k] = 1;
                    }

                    foreach (var (k, n) in usage)
                    {
                        var opt = slots[k];
                        ingredients.Add(new RecipeIngredient { Options = opt, Count = Math.Max(1, n) });
                    }

                    break;
                }
                default:
                {
                    if (root.TryGetProperty("ingredients", out var arr) && arr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in arr.EnumerateArray())
                        {
                            var opt = ReadOptions(item);
                            if (opt.Count == 0) continue;
                            var n = item.ValueKind == JsonValueKind.Object && item.TryGetProperty("count", out var cv) && cv.TryGetInt32(out var c)
                                ? Math.Max(1, c)
                                : 1;
                            ingredients.Add(new RecipeIngredient { Options = opt, Count = n });
                        }
                    }
                    else if (root.TryGetProperty("ingredient", out var single))
                    {
                        var opt = ReadOptions(single);
                        if (opt.Count > 0) ingredients.Add(new RecipeIngredient { Options = opt, Count = 1 });
                    }
                    else
                    {
                        // 锻造台：基座 / 添加物 / 模板
                        foreach (var field in new[] { "template", "base", "addition" })
                        {
                            if (!root.TryGetProperty(field, out var part)) continue;
                            var opt = ReadOptions(part);
                            if (opt.Count > 0) ingredients.Add(new RecipeIngredient { Options = opt, Count = 1 });
                        }
                    }

                    break;
                }
            }

            Recipes.Add(new RecipeInfo
            {
                Result = result,
                Count = Math.Max(1, count),
                Type = type,
                Source = source,
                Ingredients = ingredients
            });
        }
        catch
        {
            // 跳过无法解析的配方（模组可能使用自定义格式）
        }
    }

    private static string ReadResult(JsonElement root, out int count)
    {
        count = 1;
        if (!root.TryGetProperty("result", out var result)) return "";
        if (result.ValueKind == JsonValueKind.String)
            return NormalizeId(result.GetString() ?? "");
        if (result.ValueKind == JsonValueKind.Object)
        {
            string? id = null;
            if (result.TryGetProperty("id", out var idv) && idv.ValueKind == JsonValueKind.String) id = idv.GetString();
            else if (result.TryGetProperty("item", out var itemv) && itemv.ValueKind == JsonValueKind.String) id = itemv.GetString();
            if (result.TryGetProperty("count", out var cv) && cv.TryGetInt32(out var c)) count = Math.Max(1, c);
            return string.IsNullOrWhiteSpace(id) ? "" : NormalizeId(id!);
        }

        return "";
    }

    /// <summary>读取一个材料格（字符串 / 数组 / 对象 / children），返回可选物品或标签列表。</summary>
    private static List<string> ReadOptions(JsonElement el)
    {
        var list = new List<string>();
        switch (el.ValueKind)
        {
            case JsonValueKind.String:
            {
                var id = NormalizeId(el.GetString() ?? "");
                if (id.Length > 0) list.Add(id);
                break;
            }
            case JsonValueKind.Array:
            {
                foreach (var item in el.EnumerateArray())
                {
                    foreach (var opt in ReadOptions(item))
                    {
                        if (!list.Contains(opt, StringComparer.OrdinalIgnoreCase)) list.Add(opt);
                    }
                }

                break;
            }
            case JsonValueKind.Object:
            {
                if (el.TryGetProperty("item", out var iv) && iv.ValueKind == JsonValueKind.String)
                {
                    var id = NormalizeId(iv.GetString() ?? "");
                    if (id.Length > 0) list.Add(id);
                }
                else if (el.TryGetProperty("tag", out var tv) && tv.ValueKind == JsonValueKind.String)
                {
                    var tag = NormalizeId("#" + (tv.GetString() ?? ""));
                    if (tag.Length > 1) list.Add(tag);
                }
                else if (el.TryGetProperty("children", out var ch))
                {
                    foreach (var opt in ReadOptions(ch))
                    {
                        if (!list.Contains(opt, StringComparer.OrdinalIgnoreCase)) list.Add(opt);
                    }
                }

                break;
            }
        }

        return list;
    }

    private void BuildIndex()
    {
        _byResult.Clear();
        foreach (var recipe in Recipes)
        {
            if (!_byResult.TryGetValue(recipe.Result, out var list))
            {
                list = [];
                _byResult[recipe.Result] = list;
            }

            list.Add(recipe);
        }

        foreach (var list in _byResult.Values)
        {
            list.Sort((a, b) => TypeRank(a.Type).CompareTo(TypeRank(b.Type)));
        }
    }

    private static int TypeRank(string type)
    {
        var idx = Array.IndexOf(TypePriority, type);
        return idx >= 0 ? idx : TypePriority.Length;
    }

    /// <summary>规范化资源 ID：小写，补全 minecraft 命名空间；以 # 开头表示标签。</summary>
    public static string NormalizeId(string raw)
    {
        var s = (raw ?? "").Trim().ToLowerInvariant();
        if (s.Length == 0) return "";
        if (s.StartsWith("#"))
        {
            var inner = NormalizeId(s[1..]);
            return "#" + inner;
        }

        return s.Contains(':') ? s : "minecraft:" + s;
    }

    /// <summary>把标签展开为具体物品 ID（递归处理嵌套标签，含循环保护）。</summary>
    public List<string> ResolveTag(string tag)
    {
        var key = NormalizeId(tag).TrimStart('#');
        if (_tagResolved.TryGetValue(key, out var cached)) return cached;
        if (!_tagRaw.TryGetValue(key, out var raw)) return [];
        if (!_tagVisiting.Add(key)) return [];

        var result = new List<string>();
        foreach (var value in raw)
        {
            if (value.StartsWith("#"))
            {
                foreach (var nested in ResolveTag(value))
                {
                    if (!result.Contains(nested, StringComparer.OrdinalIgnoreCase)) result.Add(nested);
                }
            }
            else if (!result.Contains(value, StringComparer.OrdinalIgnoreCase))
            {
                result.Add(value);
            }
        }

        _tagVisiting.Remove(key);
        _tagResolved[key] = result;
        return result;
    }

    public string DisplayName(string id)
    {
        var normalized = NormalizeId(id);
        var colon = normalized.IndexOf(':');
        if (colon <= 0) return "";
        var ns = normalized[..colon];
        var path = normalized[(colon + 1)..];
        foreach (var prefix in new[] { "item", "block" })
        {
            if (Names.TryGetValue($"{prefix}.{ns}.{path}", out var name)) return name;
        }

        return Names.TryGetValue($"{ns}.{path}", out var direct) ? direct : "";
    }

    public List<RecipeInfo> GetRecipesFor(string itemId)
    {
        var id = NormalizeId(itemId).TrimStart('#');
        return _byResult.TryGetValue(id, out var list) ? list : [];
    }

    /// <summary>按产物 ID 或中文名模糊搜索配方（最多返回 limit 条）。</summary>
    public List<RecipeInfo> Search(string query, int limit = 120)
    {
        var q = (query ?? "").Trim().ToLowerInvariant();
        if (q.Length == 0) return [];

        var scored = new List<(RecipeInfo Recipe, int Score)>();
        foreach (var recipe in Recipes)
        {
            var id = recipe.Result.ToLowerInvariant();
            var name = DisplayName(recipe.Result);
            int score;
            if (id == q || name == query?.Trim()) score = 0;
            else if (id.EndsWith(":" + q) || id.EndsWith("/" + q)) score = 1;
            else if (id.Contains(q)) score = 2;
            else if (name.Length > 0 && name.Contains(q, StringComparison.OrdinalIgnoreCase)) score = 3;
            else if (q.StartsWith("#") && recipe.Ingredients.Any(i => i.Options.Any(o => o.Contains(q)))) score = 4;
            else continue;
            scored.Add((recipe, score));
        }

        return scored
            .OrderBy(t => t.Score)
            .ThenBy(t => t.Recipe.Result, StringComparer.OrdinalIgnoreCase)
            .ThenBy(t => TypeRank(t.Recipe.Type))
            .Take(Math.Max(1, limit))
            .Select(t => t.Recipe)
            .ToList();
    }

    /// <summary>按材料反查会消耗该物品 / 标签的配方（支持英文 ID、中文名与 #标签）。</summary>
    public List<RecipeInfo> SearchByIngredient(string query, int limit = 120)
    {
        var q = (query ?? "").Trim().ToLowerInvariant();
        if (q.Length == 0) return [];

        var scored = new List<(RecipeInfo Recipe, int Score)>();
        foreach (var recipe in Recipes)
        {
            var best = int.MaxValue;
            foreach (var slot in recipe.Ingredients)
            {
                foreach (var opt in slot.Options)
                {
                    if (opt.StartsWith("#"))
                    {
                        if (opt.Contains(q, StringComparison.OrdinalIgnoreCase)) best = Math.Min(best, 1);
                        foreach (var item in ResolveTag(opt))
                        {
                            var score = _IngredientScore(item, q);
                            if (score < best) best = score;
                        }
                    }
                    else
                    {
                        var score = _IngredientScore(opt, q);
                        if (score < best) best = score;
                    }
                }
            }

            if (best == int.MaxValue) continue;
            scored.Add((recipe, best));
        }

        return scored
            .OrderBy(t => t.Score)
            .ThenBy(t => DisplayName(t.Recipe.Result), StringComparer.OrdinalIgnoreCase)
            .ThenBy(t => t.Recipe.Result, StringComparer.OrdinalIgnoreCase)
            .ThenBy(t => TypeRank(t.Recipe.Type))
            .Take(Math.Max(1, limit))
            .Select(t => t.Recipe)
            .ToList();
    }

    private int _IngredientScore(string itemId, string q)
    {
        var id = itemId.ToLowerInvariant();
        if (id == q || id.EndsWith(":" + q)) return 0;
        if (id.Contains(q, StringComparison.OrdinalIgnoreCase)) return 2;
        var name = DisplayName(itemId);
        if (name.Length == 0) return int.MaxValue;
        if (name.Equals(q, StringComparison.OrdinalIgnoreCase)) return 0;
        if (name.Contains(q, StringComparison.OrdinalIgnoreCase)) return 3;
        return int.MaxValue;
    }

    /// <summary>把物品展开为合成树并汇总基础材料。</summary>
    public RecipeTreeResult BuildTree(string itemId, int maxDepth = 6)
    {
        var id = NormalizeId(itemId).TrimStart('#');
        if (id.Length == 0) return new RecipeTreeResult { Message = "请先选择或搜索一个物品。" };

        var baseMaterials = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        var ancestors = new List<string>();
        var root = BuildNode(id, 1, Math.Max(0, maxDepth), ancestors, baseMaterials) ??
                   new RecipeNode { Item = id, DisplayName = DisplayName(id), Note = "（没有可用配方）" };

        var sb = new StringBuilder();
        sb.AppendLine(root.Label);
        RenderChildren(root, "", sb);

        var bases = baseMaterials.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase).ToList();
        sb.AppendLine();
        sb.AppendLine("基础材料汇总：");
        if (bases.Count == 0)
        {
            sb.AppendLine("  （无需基础材料或无法继续展开）");
        }
        else
        {
            foreach (var kv in bases)
            {
                var name = DisplayName(kv.Key);
                sb.AppendLine(string.IsNullOrEmpty(name) ? $"  {kv.Key} ×{kv.Value}" : $"  {name} [{kv.Key}] ×{kv.Value}");
            }
        }

        return new RecipeTreeResult
        {
            Root = root,
            BaseMaterials = bases,
            Text = sb.ToString().TrimEnd(),
            Message = "展开完成"
        };
    }

    private RecipeNode? BuildNode(string itemId, long count, int depth, List<string> ancestors, Dictionary<string, long> bases)
    {
        var node = new RecipeNode { Item = itemId, DisplayName = DisplayName(itemId), Count = count };

        if (ancestors.Contains(itemId, StringComparer.OrdinalIgnoreCase))
        {
            node.Note = "（循环依赖，已截断）";
            bases[itemId] = bases.GetValueOrDefault(itemId) + count;
            return node;
        }

        var allRecipes = GetRecipesFor(itemId);
        // 跳过「拆解」型配方（例如 9 钻石 → 1 钻石块 的逆过程），避免合成树在方块与材料间循环
        var recipe = allRecipes.FirstOrDefault(r => !IsUnpackingRecipe(itemId, r));
        if (allRecipes.Count == 0 || recipe is null)
        {
            node.Note = "（基础材料 / 无配方）";
            bases[itemId] = bases.GetValueOrDefault(itemId) + count;
            return node;
        }

        if (depth <= 0)
        {
            node.Note = "（达到展开深度上限）";
            bases[itemId] = bases.GetValueOrDefault(itemId) + count;
            return node;
        }

        node.Recipe = recipe;
        if (recipe.Ingredients.Count == 0)
        {
            node.Note = "（该配方材料无法解析，可能由模组自定义逻辑提供）";
            return node;
        }

        if (allRecipes.Count > 1) node.Note = $"（共 {allRecipes.Count} 种配方，已选用 {recipe.Type}）";

        ancestors.Add(itemId);
        try
        {
            // 一次合成产出 recipe.Count 个，按所需数量向上取整计算需要合成几次
            var outCount = Math.Max(1, recipe.Count);
            var crafts = (count + outCount - 1) / outCount;
            foreach (var slot in recipe.Ingredients)
            {
                var slotTotal = crafts * Math.Max(1, slot.Count);
                foreach (var child in ExpandSlot(slot, slotTotal, depth - 1, ancestors, bases))
                    node.Children.Add(child);
            }
        }
        finally
        {
            ancestors.RemoveAt(ancestors.Count - 1);
        }

        return node;
    }

    /// <summary>
    ///     判断配方是否为「拆解型」：一次产出多个物品，且材料本身又需要消耗当前物品来合成（如钻石 → 钻石块）。
    /// </summary>
    private bool IsUnpackingRecipe(string itemId, RecipeInfo recipe)
    {
        if (recipe.Count <= 1 || recipe.Ingredients.Count == 0) return false;
        var anyIngredient = false;
        foreach (var slot in recipe.Ingredients)
        {
            var resolved = new List<string>();
            foreach (var opt in slot.Options)
            {
                if (opt.StartsWith("#")) resolved.AddRange(ResolveTag(opt));
                else resolved.Add(opt);
            }

            foreach (var ingredient in resolved)
            {
                if (string.Equals(ingredient, itemId, StringComparison.OrdinalIgnoreCase)) return false;
                anyIngredient = true;
                var backRecipes = GetRecipesFor(ingredient);
                var consumedByBack = backRecipes.Any(r => r.Ingredients.Any(s =>
                    s.Options.Any(o => string.Equals(o, itemId, StringComparison.OrdinalIgnoreCase)
                                       || (o.StartsWith("#") && ResolveTag(o).Contains(itemId, StringComparer.OrdinalIgnoreCase)))));
                if (!consumedByBack) return false;
            }
        }

        return anyIngredient;
    }

    private List<RecipeNode> ExpandSlot(RecipeIngredient slot, long total, int depth, List<string> ancestors, Dictionary<string, long> bases)
    {
        var children = new List<RecipeNode>();
        if (slot.Options.Count == 0) return children;

        // 先选拥有配方的具体物品；标签则展开为物品后挑选
        string? chosen = null;
        var candidates = new List<string>();
        foreach (var opt in slot.Options)
        {
            if (opt.StartsWith("#"))
            {
                var items = ResolveTag(opt);
                candidates.AddRange(items);
            }
            else
            {
                candidates.Add(opt);
            }
        }

        if (candidates.Count == 0) candidates.Add(slot.Options[0]);

        chosen = candidates.FirstOrDefault(c => GetRecipesFor(c).Count > 0) ?? candidates[0];

        var node = BuildNode(chosen, total, depth, ancestors, bases) ?? new RecipeNode { Item = chosen, DisplayName = DisplayName(chosen), Count = total };
        if (slot.Options.Count > 1 || (slot.Options.Count == 1 && slot.Options[0].StartsWith("#")))
        {
            // 多选一材料：优先按带配方物品展开，并标注其他可选物品
            var alt = candidates.Count > 1 ? candidates.Skip(1).Take(3).Select(c => DisplayName(c) is { Length: > 0 } n ? n : c) : [];
            node.Note = string.IsNullOrEmpty(node.Note) ? "" : node.Note;
            var altText = alt.Any() ? "可选：" + string.Join(" / ", alt) : "";
            if (slot.Options.Count > 1 && altText.Length > 0)
                node.Note = string.IsNullOrEmpty(node.Note) ? $"（{altText}）" : $"{node.Note}（{altText}）";
        }

        children.Add(node);
        return children;
    }

    private static void RenderChildren(RecipeNode node, string indent, StringBuilder sb)
    {
        for (var i = 0; i < node.Children.Count; i++)
        {
            var child = node.Children[i];
            var isLast = i == node.Children.Count - 1;
            sb.AppendLine($"{indent}{(isLast ? "└─ " : "├─ ")}{child.Label}");
            RenderChildren(child, indent + (isLast ? "   " : "│  "), sb);
        }
    }
}
