using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;

namespace PCL;

public enum ReplayKind
{
    ReplayMod = 0,
    Flashback = 1
}

public sealed class ReplayEntry
{
    public ReplayKind Kind { get; set; }
    public string Name { get; set; } = "";
    public string FilePath { get; set; } = "";
    public long FileSize { get; set; }
    public long? DurationMs { get; set; }
    public DateTimeOffset? RecordedAt { get; set; }
    public string McVersion { get; set; } = "";
    public string WorldOrServer { get; set; } = "";
    public string Generator { get; set; } = "";
    public bool? Singleplayer { get; set; }
    public List<string> Players { get; } = [];
    public string Note { get; set; } = "";
    public bool IsExternal { get; set; }

    public string KindName => Kind == ReplayKind.ReplayMod ? "ReplayMod" : "Flashback";

    public string DurationText
    {
        get
        {
            if (DurationMs is null or < 0) return "时长未知";
            var span = TimeSpan.FromMilliseconds(DurationMs.Value);
            return span.TotalHours >= 1
                ? $"{(int)span.TotalHours}:{span.Minutes:00}:{span.Seconds:00}"
                : $"{span.Minutes:00}:{span.Seconds:00}";
        }
    }

    public string DateText => RecordedAt?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? "日期未知";

    public string SizeText => FileSize switch
    {
        >= 1024 * 1024 * 1024 => $"{FileSize / 1024.0 / 1024.0 / 1024.0:0.00} GB",
        >= 1024 * 1024 => $"{FileSize / 1024.0 / 1024.0:0.0} MB",
        >= 1024 => $"{FileSize / 1024.0:0.0} KB",
        _ => $"{FileSize} B"
    };

    public string ShortLabel => $"[{KindName}] {Name} · {DurationText} · {DateText} · {SizeText}";
}

/// <summary>
///     ReplayMod（.mcpr，zip 容器内 metaData.json + recording.tmcpr）与 Flashback（默认 flashback/replays）回放库扫描与元数据读取。
/// </summary>
public static class ModReplayLibrary
{
    public static string ReplayModFolder(string indie) => Path.Combine(indie, "replay_recordings");
    public static string FlashbackFolder(string indie) => Path.Combine(indie, "flashback", "replays");

    /// <summary>读取 Flashback Settings 模组配置的自定义回放目录（config/flashbacksettings.json → settings.replay_folder）。</summary>
    public static string? GetFlashbackCustomFolder(string indie)
    {
        try
        {
            var config = Path.Combine(indie, "config", "flashbacksettings.json");
            if (!File.Exists(config)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(config));
            if (doc.RootElement.TryGetProperty("settings", out var settings) &&
                settings.TryGetProperty("replay_folder", out var folder) &&
                folder.ValueKind == JsonValueKind.String)
            {
                var value = folder.GetString() ?? "";
                if (value.Length == 0) return null;
                // 相对路径按游戏目录解析
                return Path.IsPathRooted(value) ? value : Path.GetFullPath(Path.Combine(indie, value));
            }
        }
        catch
        {
            // 配置损坏或不存在时忽略
        }

        return null;
    }

    public static List<string> GetScanFolders(string indie)
    {
        var folders = new List<string>
        {
            ReplayModFolder(indie),
            FlashbackFolder(indie)
        };
        var legacyReplayMod = Path.Combine(indie, "replays");
        if (Directory.Exists(legacyReplayMod)) folders.Add(legacyReplayMod);
        var custom = GetFlashbackCustomFolder(indie);
        if (!string.IsNullOrWhiteSpace(custom) && !folders.Contains(custom, StringComparer.OrdinalIgnoreCase))
            folders.Add(custom);
        return folders;
    }

    public static List<ReplayEntry> Scan(string indie)
    {
        var result = new List<ReplayEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var folder in GetScanFolders(indie))
        {
            if (result.Count >= 400) break;
            if (!Directory.Exists(folder)) continue;
            List<string> files;
            try
            {
                // ReplayMod 目录只取 .mcpr；Flashback 目录取其中的回放文件（排除明显非回放文件）
                if (folder.Equals(ReplayModFolder(indie), StringComparison.OrdinalIgnoreCase))
                    files = Directory.GetFiles(folder, "*.mcpr").ToList();
                else
                    files = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                        .Where(f =>
                        {
                            var ext = Path.GetExtension(f);
                            return !ext.Equals(".json", StringComparison.OrdinalIgnoreCase) &&
                                   !ext.Equals(".tmp", StringComparison.OrdinalIgnoreCase) &&
                                   !ext.Equals(".log", StringComparison.OrdinalIgnoreCase) &&
                                   !Path.GetFileName(f).StartsWith(".", StringComparison.Ordinal);
                        }).ToList();
            }
            catch
            {
                // 目录不可读或遍历中途失败时跳过该目录，避免整个扫描抛出异常
                continue;
            }

            foreach (var file in files)
            {
                if (result.Count >= 400) break;
                if (!seen.Add(file)) continue;
                try
                {
                    var entry = ReadFile(file, null, false);
                    if (entry is not null) result.Add(entry);
                }
                catch
                {
                    // 单个损坏文件跳过
                }
            }
        }

        return result.OrderByDescending(e => e.RecordedAt ?? DateTimeOffset.MinValue)
            .ThenByDescending(e => e.FileSize).ToList();
    }

    /// <summary>zip 内元数据条目允许读取的最大字节数，防止异常回放文件占用过多内存。</summary>
    private const long MaxMetaBytes = 4L * 1024 * 1024;

    private static bool IsMetaSizeAllowed(ZipArchiveEntry entry)
    {
        try
        {
            return entry.Length <= MaxMetaBytes;
        }
        catch
        {
            return false;
        }
    }

    public static ReplayEntry? ReadFile(string path, ReplayKind? hintKind = null, bool isExternal = true)
    {
        if (!File.Exists(path)) return null;
        var info = new FileInfo(path);
        var ext = info.Extension.ToLowerInvariant();
        var kind = hintKind ?? (ext == ".mcpr"
            ? ReplayKind.ReplayMod
            : ext == ".flashback" || path.Contains("flashback", StringComparison.OrdinalIgnoreCase)
                ? ReplayKind.Flashback
                : ReplayKind.Flashback);
        var entry = new ReplayEntry
        {
            Kind = kind,
            Name = Path.GetFileNameWithoutExtension(path),
            FilePath = path,
            FileSize = info.Length,
            IsExternal = isExternal
        };

        byte[] header = new byte[4];
        using (var fs = File.OpenRead(path))
        {
            var read = fs.Read(header, 0, 4);
            if (read < 4) header = header[..read];
        }

        try
        {
            if (header.Length >= 2 && header[0] == (byte)'P' && header[1] == (byte)'K')
            {
                using var zip = ZipFile.OpenRead(path);
                // .mcpr 的特征是包含 metaData.json 与 recording.tmcpr
                var metaEntry = zip.Entries.FirstOrDefault(e => e.FullName.Equals("metaData.json", StringComparison.OrdinalIgnoreCase))
                                ?? zip.Entries.FirstOrDefault(e => e.FullName.EndsWith("metaData.json", StringComparison.OrdinalIgnoreCase));
                var hasRecording = zip.Entries.Any(e => e.FullName.EndsWith("recording.tmcpr", StringComparison.OrdinalIgnoreCase));
                if (ext == ".mcpr" || metaEntry is not null && hasRecording)
                {
                    entry.Kind = ReplayKind.ReplayMod;
                    if (metaEntry is not null && !IsMetaSizeAllowed(metaEntry))
                    {
                        entry.Note = "ReplayMod 回放（metaData.json 过大，仅显示文件信息）";
                    }
                    else if (metaEntry is not null)
                    {
                        using var stream = metaEntry.Open();
                        using var doc = JsonDocument.Parse(stream);
                        _ReadReplayModMeta(doc.RootElement, entry);
                        entry.Note = "ReplayMod 回放（zip 容器：metaData.json + recording.tmcpr）";
                    }
                    else
                    {
                        entry.Note = "ReplayMod 回放（未找到 metaData.json，仅显示文件信息）";
                    }

                    return entry;
                }

                // 其余 zip 尝试按 Flashback 容器读取元数据
                entry.Kind = hintKind ?? (ext == ".flashback" || path.Contains("flashback", StringComparison.OrdinalIgnoreCase)
                    ? ReplayKind.Flashback
                    : ReplayKind.Flashback);
                var fbMeta = zip.Entries.FirstOrDefault(e =>
                    e.FullName.EndsWith(".json", StringComparison.OrdinalIgnoreCase) &&
                    (e.FullName.Contains("meta", StringComparison.OrdinalIgnoreCase) ||
                     e.FullName.Contains("replay", StringComparison.OrdinalIgnoreCase)));
                if (fbMeta is not null)
                {
                    try
                    {
                        if (!IsMetaSizeAllowed(fbMeta))
                        {
                            entry.Note = "Flashback 回放（zip 容器，元数据文件过大）";
                        }
                        else
                        {
                            using var stream = fbMeta.Open();
                            using var doc = JsonDocument.Parse(stream);
                            _ReadFlashbackJsonMeta(doc.RootElement, entry);
                            entry.Note = $"Flashback 回放（zip 容器，元数据：{fbMeta.FullName}）";
                        }
                    }
                    catch
                    {
                        entry.Note = "Flashback 回放（zip 容器，元数据无法解析）";
                    }
                }
                else
                {
                    entry.Note = "Flashback 回放（zip 容器，未找到可识别的元数据）";
                }

                return entry;
            }

            // gzip / 未压缩 NBT（兼容极少数以 NBT 保存元数据的回放）
            if (header.Length >= 2 && header[0] == 0x1F && header[1] == 0x8B || header.Length >= 1 && header[0] == 10)
            {
                var root = ModNbt.ReadFile(path);
                if (root is not null)
                {
                    var meta = root.GetCompound("metaData") ?? root.GetCompound("metadata") ?? root;
                    entry.Kind = ReplayKind.Flashback;
                    _ReadNbtMeta(meta, entry);
                    entry.Note = "Flashback 回放（NBT 元数据）";
                    return entry;
                }
            }
        }
        catch (Exception ex)
        {
            entry.Note = "元数据读取失败（" + ex.Message + "），按文件基础信息展示";
            return entry;
        }

        entry.Note = "已按 Flashback 回放文件展示基础信息（未识别到可解析的元数据）";
        return entry;
    }

    private static long _AsLong(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt64(out var l)) return l;
        if (element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out var d)) return (long)d;
        if (element.ValueKind == JsonValueKind.String && long.TryParse(element.GetString(), out var s)) return s;
        return 0;
    }

    private static DateTimeOffset? _FromEpoch(long value)
    {
        try
        {
            if (value <= 0) return null;
            if (value < 100_000_000_000L) value *= 1000; // 秒 → 毫秒
            return DateTimeOffset.FromUnixTimeMilliseconds(value);
        }
        catch
        {
            return null;
        }
    }

    private static void _ReadReplayModMeta(JsonElement root, ReplayEntry entry)
    {
        if (root.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(name.GetString()))
            entry.Name = name.GetString()!;
        if (root.TryGetProperty("duration", out var duration)) entry.DurationMs = _AsLong(duration);
        if (root.TryGetProperty("date", out var date)) entry.RecordedAt = _FromEpoch(_AsLong(date));
        if (root.TryGetProperty("mcversion", out var mc)) entry.McVersion = mc.ToString();
        if (root.TryGetProperty("generator", out var gen)) entry.Generator = gen.ValueKind == JsonValueKind.String ? gen.GetString() ?? "" : gen.ToString();
        if (root.TryGetProperty("serverName", out var server) && server.ValueKind == JsonValueKind.String)
            entry.WorldOrServer = server.GetString() ?? "";
        if (root.TryGetProperty("singleplayer", out var sp) &&
            (sp.ValueKind == JsonValueKind.True || sp.ValueKind == JsonValueKind.False))
            entry.Singleplayer = sp.GetBoolean();
        if (root.TryGetProperty("players", out var players) && players.ValueKind == JsonValueKind.Array)
            foreach (var p in players.EnumerateArray())
            {
                if (p.ValueKind == JsonValueKind.String) entry.Players.Add(p.GetString() ?? "");
                else if (p.ValueKind == JsonValueKind.Object && p.TryGetProperty("name", out var pn)) entry.Players.Add(pn.GetString() ?? "");
            }

        if (root.TryGetProperty("fileFormat", out var ff) && ff.ValueKind == JsonValueKind.String) entry.Generator += (entry.Generator.Length > 0 ? " / " : "") + ff.GetString();
    }

    private static void _ReadFlashbackJsonMeta(JsonElement root, ReplayEntry entry)
    {
        string? GetString(params string[] names)
        {
            foreach (var n in names)
                if (root.TryGetProperty(n, out var el) && el.ValueKind == JsonValueKind.String)
                    return el.GetString();
            return null;
        }

        var name = GetString("name", "title", "replayName");
        if (!string.IsNullOrWhiteSpace(name)) entry.Name = name!;
        foreach (var key in new[] { "duration", "durationMs", "length" })
            if (root.TryGetProperty(key, out var el) && el.ValueKind == JsonValueKind.Number)
            {
                entry.DurationMs = _AsLong(el);
                break;
            }

        foreach (var key in new[] { "date", "timestamp", "createdAt", "recordedAt", "time" })
            if (root.TryGetProperty(key, out var el))
            {
                if (el.ValueKind == JsonValueKind.Number) entry.RecordedAt = _FromEpoch(_AsLong(el));
                else if (el.ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(el.GetString(), out var dt)) entry.RecordedAt = dt;
                if (entry.RecordedAt is not null) break;
            }

        entry.McVersion = GetString("mcversion", "minecraftVersion", "mcVersion", "version") ?? "";
        entry.WorldOrServer = GetString("worldName", "serverName", "world", "levelName") ?? "";
        if (root.TryGetProperty("players", out var players) && players.ValueKind == JsonValueKind.Array)
            foreach (var p in players.EnumerateArray())
            {
                if (p.ValueKind == JsonValueKind.String) entry.Players.Add(p.GetString() ?? "");
                else if (p.ValueKind == JsonValueKind.Object && p.TryGetProperty("name", out var pn)) entry.Players.Add(pn.GetString() ?? "");
            }
    }

    private static void _ReadNbtMeta(Dictionary<string, object?>? meta, ReplayEntry entry)
    {
        if (meta is null) return;
        var name = meta.GetString("name");
        if (!string.IsNullOrWhiteSpace(name)) entry.Name = name!;
        var duration = meta.GetValueOrDefault("duration");
        if (duration is not null) entry.DurationMs = Convert.ToInt64(duration is byte or short or int or long ? duration : 0);
        var date = meta.GetValueOrDefault("date") ?? meta.GetValueOrDefault("timestamp");
        if (date is not null) entry.RecordedAt = _FromEpoch(Convert.ToInt64(date));
        entry.McVersion = meta.GetString("mcversion") ?? meta.GetString("minecraftVersion") ?? "";
        entry.WorldOrServer = meta.GetString("serverName") ?? meta.GetString("worldName") ?? "";
    }
}
