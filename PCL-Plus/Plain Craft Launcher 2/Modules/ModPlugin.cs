using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PCL.Core.App;

namespace PCL;

/// <summary>
///     声明式插件：插件文件只是 JSON（或包含多个 JSON 的 zip 包），不允许执行任意代码。
///     支持的能力有限但明确：主题（内置配色 + 明暗）、网页工具条目、检查规则。
/// </summary>
public class ModPlugin
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Version { get; init; } = "";
    public string Author { get; init; } = "";
    public string Description { get; init; } = "";
    public string? ColorMode { get; init; }
    public string? ColorTheme { get; init; }
    public List<(string Name, string Url, string Desc, string Group)> Links { get; init; } = [];
    public List<(string Keyword, string Advice)> Rules { get; init; } = [];

    /// <summary>插件来源文件（单个 json，或 zip 包）。</summary>
    public string SourceFile { get; init; } = "";

    /// <summary>包内条目名；单文件插件为空。</summary>
    public string EntryName { get; init; } = "";

    /// <summary>包内图标条目名（可选）。</summary>
    public string IconEntry { get; init; } = "";

    /// <summary>是否处于禁用状态（文件名以 .disabled 结尾）。</summary>
    public bool IsDisabled { get; init; }

    /// <summary>声明的权限；为空表示未声明（视为全部允许）。</summary>
    public List<string> Permissions { get; init; } = [];

    /// <summary>判断是否声明了某项权限。</summary>
    public bool HasPermission(string permission) =>
        Permissions.Count == 0 || Permissions.Contains(permission, StringComparer.OrdinalIgnoreCase);

    /// <summary>插件目录：PCL\Plugins（含子目录，递归扫描）。</summary>
    public static string PluginFolder => ModBase.exePath + @"PCL\Plugins\";

    public static readonly string[] SupportedExtensions = [".pclplugin", ".json", ".zip"];

    private const int MaxJsonChars = 512 * 1024;
    private const int MaxManifestChars = 64 * 1024;
    private const int MaxIconBytes = 2 * 1024 * 1024;

    /// <summary>严格校验 http(s) 绝对地址，避免 httpfoo: / http: 等伪装协议被当成链接。</summary>
    public static bool IsHttpUrl(string? url) =>
        Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    /// <summary>按上限读取文本，防止伪造 zip 条目长度或超大文件耗尽内存。</summary>
    internal static string ReadTextBounded(Stream stream, int maxChars)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, true);
        var buffer = new char[8192];
        var sb = new StringBuilder();
        while (true)
        {
            var read = reader.Read(buffer, 0, buffer.Length);
            if (read <= 0) break;
            if (sb.Length + read > maxChars)
                throw new InvalidDataException("插件定义文件过大");
            sb.Append(buffer, 0, read);
        }

        return sb.ToString();
    }

    /// <summary>去掉 .disabled 后缀，得到真实文件名。</summary>
    public static string EffectiveName(string path) =>
        path.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase) ? path[..^9] : path;

    public static bool IsDisabledFile(string path) =>
        path.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase);

    public static bool IsPluginFile(string path) =>
        SupportedExtensions.Contains(Path.GetExtension(EffectiveName(path)).ToLowerInvariant());

    /// <summary>判断是否 zip 容器：.zip 直接认定，.pclplugin 看文件头 PK。</summary>
    private static bool IsZip(string path)
    {
        var extension = Path.GetExtension(EffectiveName(path)).ToLowerInvariant();
        if (extension is ".zip") return true;
        if (extension is not ".pclplugin") return false;
        try
        {
            using var stream = File.OpenRead(path);
            return stream.ReadByte() == 0x50 && stream.ReadByte() == 0x4B;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    ///     递归扫描插件目录（含所有子文件夹），返回插件与解析失败的文件。
    /// </summary>
    public static (List<ModPlugin> Plugins, List<(string File, string Error)> Failures) LoadAll()
    {
        var plugins = new List<ModPlugin>();
        var failures = new List<(string, string)>();
        if (!Directory.Exists(PluginFolder)) return (plugins, failures);

        IEnumerable<string> files;
        try
        {
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System
            };
            files = Directory.EnumerateFiles(PluginFolder, "*", options)
                .Where(IsPluginFile)
                .Where(f => !Path.GetFileName(f).StartsWith('.'))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception ex)
        {
            failures.Add(("(目录)", ex.Message));
            return (plugins, failures);
        }

        foreach (var file in files)
        {
            var relative = Path.GetRelativePath(PluginFolder, file);
            var disabled = IsDisabledFile(file);
            var (loaded, error) = ParseFile(file);
            if (error is not null)
            {
                failures.Add((relative, error));
                continue;
            }

            foreach (var plugin in loaded)
                plugins.Add(disabled
                    ? new ModPlugin
                    {
                        Id = plugin.Id, Name = plugin.Name, Version = plugin.Version, Author = plugin.Author,
                        Description = plugin.Description, ColorMode = plugin.ColorMode, ColorTheme = plugin.ColorTheme,
                        Links = plugin.Links, Rules = plugin.Rules, SourceFile = plugin.SourceFile,
                        EntryName = plugin.EntryName, IconEntry = plugin.IconEntry, IsDisabled = true,
                        Permissions = plugin.Permissions
                    }
                    : plugin);
        }

        return (plugins, failures);
    }

    /// <summary>
    ///     解析插件文件：单个 JSON、JSON 数组，或包含多个 JSON 的 zip 包。
    /// </summary>
    public static (List<ModPlugin> Plugins, string? Error) ParseFile(string path)
    {
        try
        {
            return IsZip(path) ? ParseZip(path) : ParseJsonFile(path);
        }
        catch (Exception ex)
        {
            return ([], ex.GetType().Name + "：" + ex.Message);
        }
    }

    private static (List<ModPlugin>, string?) ParseJsonFile(string path)
    {
        using var stream = File.OpenRead(path);
        var text = ReadTextBounded(stream, MaxJsonChars);
        return ParseJsonText(text, path, "", Path.GetFileNameWithoutExtension(path));
    }

    private static (List<ModPlugin>, string?) ParseZip(string path)
    {
        var result = new List<ModPlugin>();
        using var archive = ZipFile.OpenRead(path);
        var entries = archive.Entries
            .Where(e => e.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            .Where(e => e.Length <= MaxJsonChars)
            .OrderBy(e => e.FullName, StringComparer.OrdinalIgnoreCase)
            .Take(20).ToList();

        if (entries.Count == 0) return (result, "压缩包里没有 .json 插件定义");

        // 包级清单（可选）：只用于展示包名
        var packName = Path.GetFileNameWithoutExtension(path);
        var manifest = archive.Entries.FirstOrDefault(e =>
            string.Equals(e.FullName, "manifest.json", StringComparison.OrdinalIgnoreCase));
        if (manifest is not null && manifest.Length <= MaxManifestChars)
        {
            try
            {
                var node = JsonNode.Parse(ReadTextBounded(manifest.Open(), MaxManifestChars));
                var name = node?["name"]?.ToString();
                if (!string.IsNullOrWhiteSpace(name)) packName = name!;
            }
            catch (Exception ex) when (ex is JsonException or InvalidDataException)
            {
                // 清单损坏不影响插件本体
            }
        }

        var errors = new StringBuilder();
        foreach (var entry in entries)
        {
            if (entry.FullName.Equals("manifest.json", StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                var (plugins, error) = ParseJsonText(ReadTextBounded(entry.Open(), MaxJsonChars), path, entry.FullName, packName);
                result.AddRange(plugins);
                if (error is not null) errors.Append(entry.FullName).Append("：").Append(error).Append("；");
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or JsonException)
            {
                errors.Append(entry.FullName).Append("：").Append(ex.Message).Append("；");
            }
        }

        if (result.Count == 0) return (result, errors.Length > 0 ? errors.ToString() : "包内没有有效的插件定义");
        return (result, null);
    }

    private static (List<ModPlugin>, string?) ParseJsonText(string text, string sourceFile, string entryName,
        string packName)
    {
        try
        {
            var node = JsonNode.Parse(text);
            var list = new List<ModPlugin>();
            switch (node)
            {
                case JsonArray array:
                    foreach (var item in array)
                        if (item is JsonObject obj)
                        {
                            var plugin = FromJson(obj, sourceFile, entryName, packName);
                            if (plugin is not null) list.Add(plugin);
                        }

                    break;
                case JsonObject single:
                {
                    var plugin = FromJson(single, sourceFile, entryName, packName);
                    if (plugin is not null) list.Add(plugin);
                    break;
                }
            }

            return list.Count == 0 ? ([], "没有有效的插件对象（需要 id 与 name）") : (list, null);
        }
        catch (JsonException ex)
        {
            return ([], "JSON 语法错误：" + ex.Message);
        }
    }

    private static ModPlugin? FromJson(JsonObject node, string sourceFile, string entryName, string packName)
    {
        var id = node["id"]?.ToString();
        var name = node["name"]?.ToString();
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name)) return null;

        var links = new List<(string, string, string, string)>();
        if (node["links"] is JsonArray linkArray)
            foreach (var item in linkArray)
            {
                var url = item?["url"]?.ToString()?.Trim();
                if (string.IsNullOrWhiteSpace(url)) continue;
                if (!IsHttpUrl(url)) continue; // 只允许标准 http / https 地址
                links.Add((
                    item?["name"]?.ToString() ?? url,
                    url,
                    item?["desc"]?.ToString() ?? "",
                    item?["group"]?.ToString() ?? "插件提供"));
            }

        var rules = new List<(string, string)>();
        if (node["rules"] is JsonArray ruleArray)
            foreach (var item in ruleArray)
            {
                var keyword = item?["keyword"]?.ToString();
                if (string.IsNullOrWhiteSpace(keyword) || keyword.Length < 2) continue;
                rules.Add((keyword, item?["advice"]?.ToString() ?? "命中该关键词"));
            }

        return new ModPlugin
        {
            Id = id,
            Name = name,
            Version = node["version"]?.ToString() ?? "1.0",
            Author = node["author"]?.ToString() ?? (entryName.Length > 0 ? packName : "未知"),
            Description = node["description"]?.ToString() ?? "",
            ColorMode = node["theme"]?["colorMode"]?.ToString(),
            ColorTheme = node["theme"]?["color"]?.ToString(),
            Links = links,
            Rules = rules,
            SourceFile = sourceFile,
            EntryName = entryName,
            IconEntry = node["icon"]?.ToString() ?? "",
            Permissions = node["permissions"] is JsonArray permissions
                ? permissions.Select(x => x?.ToString() ?? "").Where(x => x.Length > 0).ToList()
                : []
        };
    }

    /// <summary>
    ///     安装插件文件：校验通过后复制到插件目录（同名覆盖）。
    ///     支持单个 JSON、JSON 数组与 zip 包。
    /// </summary>
    public static (bool Ok, string Message) Install(string sourcePath)
    {
        if (!File.Exists(sourcePath)) return (false, "文件不存在");
        if (!IsPluginFile(sourcePath)) return (false, "只支持 .pclplugin / .json / .zip 文件");

        var (plugins, error) = ParseFile(sourcePath);
        if (error is not null) return (false, "插件格式有误：" + error);

        try
        {
            Directory.CreateDirectory(PluginFolder);
            var target = Path.Combine(PluginFolder, Path.GetFileName(sourcePath));
            if (!string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
                File.Copy(sourcePath, target, true);

            return (true, plugins.Count > 1
                ? $"已安装插件包：{Path.GetFileName(sourcePath)}（{plugins.Count} 个插件）"
                : $"已安装插件：{plugins[0].Name}（{plugins[0].Id}）");
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Plugin] 安装插件失败", ModBase.LogLevel.Debug);
            return (false, "安装失败：" + ex.Message);
        }
    }

    /// <summary>
    ///     卸载：删除该插件所属的来源文件（一个包内的插件会被一起移除），返回同包插件数量。
    /// </summary>
    public static (bool Ok, int Count) Remove(ModPlugin plugin)
    {
        try
        {
            var (siblings, _) = ParseFile(plugin.SourceFile);
            var count = siblings.Count;
            if (File.Exists(plugin.SourceFile)) File.Delete(plugin.SourceFile);
            return (true, count);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Plugin] 卸载插件失败", ModBase.LogLevel.Debug);
            return (false, 0);
        }
    }

    /// <summary>
    ///     应用插件主题：只能选择内置配色方案与明暗模式，不支持任意颜色。
    /// </summary>
    public bool ApplyTheme()
    {
        if (!HasPermission("theme")) return false;
        var theme = Config.Preference.Theme;
        if (Enum.TryParse<ColorMode>(ColorMode ?? "", true, out var mode)) theme.ColorMode = mode;
        if (Enum.TryParse<ColorTheme>(ColorTheme ?? "", true, out var color))
        {
            theme.LightColor = color;
            theme.DarkColor = color;
        }

        return true;
    }

    public static List<(string Name, string Url, string Desc, string Group)> CollectLinks()
    {
        var (plugins, _) = LoadAll();
        return plugins.Where(p => !p.IsDisabled && p.HasPermission("links")).SelectMany(p => p.Links).ToList();
    }

    public static List<(string Keyword, string Advice)> CollectRules()
    {
        var (plugins, _) = LoadAll();
        return plugins.Where(p => !p.IsDisabled && p.HasPermission("rules")).SelectMany(p => p.Rules).ToList();
    }

    /// <summary>
    ///     切换启用/禁用：给文件加或去掉 .disabled 后缀（整个包一起切换）。
    /// </summary>
    public static (bool Ok, string Message) Toggle(ModPlugin plugin)
    {
        try
        {
            var source = plugin.SourceFile;
            if (IsDisabledFile(source))
            {
                var target = EffectiveName(source);
                if (File.Exists(target)) return (false, "同名文件已存在，无法启用");
                File.Move(source, target);
                return (true, "已启用");
            }

            File.Move(source, source + ".disabled");
            return (true, "已禁用");
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Plugin] 切换插件状态失败", ModBase.LogLevel.Debug);
            return (false, "切换失败：" + ex.Message);
        }
    }

    /// <summary>
    ///     检测冲突：重复的插件 ID 与重复的规则关键词。
    /// </summary>
    public static (List<string> DuplicateIds, List<string> DuplicateRules) DetectConflicts(List<ModPlugin> plugins)
    {
        var active = plugins.Where(p => !p.IsDisabled).ToList();
        var duplicateIds = active.GroupBy(p => p.Id, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key}（{g.Count()} 个）")
            .ToList();

        var duplicateRules = active.SelectMany(p => p.Rules.Select(r => r.Keyword))
            .GroupBy(k => k, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key}（{g.Count()} 处）")
            .ToList();

        return (duplicateIds, duplicateRules);
    }

    /// <summary>
    ///     把包内图标提取到缓存目录，返回本地路径；单文件插件或没有图标时返回 null。
    /// </summary>
    public string? ExtractIcon()
    {
        try
        {
            if (!IsZip(SourceFile)) return null;

            using var archive = ZipFile.OpenRead(SourceFile);
            var candidates = new List<string>();
            if (IconEntry.Length > 0) candidates.Add(IconEntry.Replace('\\', '/'));
            candidates.Add("icon.png");
            candidates.Add("logo.png");

            var entry = archive.Entries.FirstOrDefault(e =>
                candidates.Any(c => string.Equals(e.FullName, c, StringComparison.OrdinalIgnoreCase)));
            if (entry is null || entry.Length > MaxIconBytes) return null;

            var cacheFolder = Path.Combine(PluginFolder, ".cache");
            Directory.CreateDirectory(cacheFolder);
            // 缓存键包含来源文件大小与修改时间：插件包更新图标后不会继续命中旧缓存
            var info = new FileInfo(SourceFile);
            var cacheSeed = $"{SourceFile}|{info.Length}|{info.LastWriteTimeUtc.Ticks}|{entry.FullName}";
            var hash = Convert.ToHexString(
                System.Security.Cryptography.SHA1.HashData(Encoding.UTF8.GetBytes(cacheSeed)))[..16];
            var target = Path.Combine(cacheFolder, hash + Path.GetExtension(entry.Name));

            if (!File.Exists(target))
            {
                using var source = entry.Open();
                using var buffer = new MemoryStream();
                var chunk = new byte[81920];
                while (true)
                {
                    var read = source.Read(chunk, 0, chunk.Length);
                    if (read <= 0) break;
                    if (buffer.Length + read > MaxIconBytes) return null;
                    buffer.Write(chunk, 0, read);
                }

                var temp = target + ".pcltmp";
                File.WriteAllBytes(temp, buffer.ToArray());
                if (File.Exists(target)) File.Delete(target);
                File.Move(temp, target);
            }

            return target;
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Plugin] 提取插件图标失败", ModBase.LogLevel.Debug);
            return null;
        }
    }

    /// <summary>单文件插件模板。</summary>
    public static string SampleJson =>
        """
        {
          "id": "example-pack",
          "name": "示例插件",
          "version": "1.0.0",
          "author": "你的名字",
          "description": "主题 + 网页链接 + 检查规则",
          "theme": { "colorMode": "Light", "color": "SkyBlue" },
          "links": [
            { "name": "示例站点", "url": "https://example.com", "desc": "说明文字", "group": "插件提供" }
          ],
          "rules": [
            { "keyword": "optifine", "advice": "与其他模组可能存在兼容问题" }
          ]
        }
        """;

    /// <summary>插件包结构说明（页面展示用）。</summary>
    public static string PackageHelp =>
        """
        插件包是一个 zip（扩展名可为 .pclplugin 或 .zip）：
          我的插件包.zip
          ├─ manifest.json   可选，仅用于显示包名 { "name": "我的插件包" }
          ├─ theme.json      一个插件定义
          └─ links.json      另一个插件定义

        规则：
          · 包内每个 .json 可以是一个插件对象，或插件对象数组；
          · 单个 .json 里放数组，也等于一个多插件文件；
          · 每个插件至少要有 id 与 name；
          · 子文件夹会被递归读取，方便把定义与资源分开存放。
        """;
}
