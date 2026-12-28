using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text.Json;
using PCL.Core.Minecraft.Profile.Models;

namespace PCL;

/// <summary>披风库中的一个条目。</summary>
public sealed record CapeItem(string Id, string Name, string Description, string FilePath, bool BuiltIn, bool IsPreset);

/// <summary>披风应用结果。</summary>
public sealed record CapeApplyResult(bool Success, string Message, string? TargetPath);

/// <summary>
///     离线账号披风管理：内置官方风格预设（本地生成，不下载第三方素材）、自定义披风上传与校验、
///     按离线档案 UUID 保存当前披风；仅改变启动器内展示与本地搭配，不影响正版账号服务器披风数据。
/// </summary>
public static class ModCapeLibrary
{
    private const int TextureWidth = 64;
    private const int TextureHeight = 32;

    public static string LibraryRoot => Path.Combine(ModBase.exePath, "PCL", "CustomCapes");
    public static string ActiveRoot => Path.Combine(ModBase.exePath, "PCL", "CustomCape");
    private static string IndexPath => Path.Combine(LibraryRoot, "library.json");

    private sealed record LibraryFile(List<CapeItem> Items);

    /// <summary>内置官方风格披风预设；纹理由代码绘制，不含第三方图片文件。</summary>
    public static IReadOnlyList<(string Id, string Name, string Description)> Presets { get; } =
    [
        ("classic-red", "经典红（Mojang 风格）", "红色底 + 白色 M 标志，最经典的披风外观"),
        ("founder", "创办者（金色风格）", "深色底 + 金色镶边与标志"),
        ("minecon-2011", "Minecon 2011（蓝色风格）", "蓝色底 + 白色年份标记"),
        ("migrator", "迁跃者（青色风格）", "青色底 + 白色双翼图案"),
        ("halloween", "万圣节（南瓜风格）", "橙色底 + 黑色南瓜脸"),
        ("rainbow", "彩虹披风", "横向彩虹条纹，适合搭配彩色皮肤"),
        ("cobalt", "钴蓝渐变", "蓝色到紫色的纵向渐变")
    ];

    /// <summary>获取全部可用披风：内置预设 + 用户上传。</summary>
    public static List<CapeItem> GetAll()
    {
        Directory.CreateDirectory(LibraryRoot);
        var result = new List<CapeItem>();
        foreach (var preset in Presets)
        {
            var path = Path.Combine(LibraryRoot, "preset-" + preset.Id.Trim() + ".png");
            try
            {
                if (!File.Exists(path)) File.WriteAllBytes(path, GeneratePreset(preset.Id.Trim()));
                result.Add(new CapeItem(preset.Id.Trim(), preset.Name, preset.Description, path, true, true));
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Cape] 生成内置披风失败：" + preset.Name, ModBase.LogLevel.Debug);
            }
        }

        try
        {
            if (File.Exists(IndexPath))
            {
                var data = JsonSerializer.Deserialize<LibraryFile>(File.ReadAllText(IndexPath)) ??
                           new LibraryFile([]);
                foreach (var item in data.Items)
                    if (!item.BuiltIn && IsInsideLibrary(item.FilePath) && File.Exists(item.FilePath))
                        result.Add(item with { IsPreset = false });
            }
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Cape] 读取披风库失败", ModBase.LogLevel.Debug);
        }

        return result;
    }

    /// <summary>上传/添加自定义披风材质：仅接受 PNG，64×32 或 64×64，最大 512 KB。</summary>
    public static CapeApplyResult AddCustom(string sourcePath, string? name = null)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
                return new CapeApplyResult(false, "找不到所选披风文件。", null);
            var info = new FileInfo(sourcePath);
            if (info.Length > 512 * 1024)
                return new CapeApplyResult(false, "披风文件过大（上限 512 KB）。", null);
            // 校验完成后立即释放源文件句柄，避免复制时与 GDI+ 文件锁冲突
            using (var image = Image.FromFile(sourcePath))
            {
                if (image.RawFormat.Guid != System.Drawing.Imaging.ImageFormat.Png.Guid)
                    return new CapeApplyResult(false, "披风材质必须是 PNG 格式。", null);
                if (image.Width != TextureWidth || (image.Height != TextureHeight && image.Height != 64))
                    return new CapeApplyResult(false,
                        $"披风尺寸不符合要求：应为 64×32 或 64×64，当前为 {image.Width}×{image.Height}。", null);
            }

            Directory.CreateDirectory(LibraryRoot);
            var id = "custom-" + Guid.NewGuid().ToString("N")[..12];
            var target = Path.Combine(LibraryRoot, id + ".png");
            File.Copy(sourcePath, target, true);
            var item = new CapeItem(id, string.IsNullOrWhiteSpace(name) ? Path.GetFileNameWithoutExtension(sourcePath) : name!,
                "自定义披风材质", target, false, false);
            var items = GetAll().Where(x => !x.BuiltIn).ToList();
            items.Add(item);
            try
            {
                SaveIndex(items);
            }
            catch
            {
                try { if (File.Exists(target)) File.Delete(target); } catch { }
                throw;
            }

            return new CapeApplyResult(true, "已添加到披风库：" + item.Name, target);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Cape] 添加自定义披风失败", ModBase.LogLevel.Debug);
            return new CapeApplyResult(false, "添加失败：" + ex.Message, null);
        }
    }

    /// <summary>删除用户上传的披风（内置预设不可删除）。</summary>
    public static bool RemoveCustom(CapeItem item)
    {
        if (item.BuiltIn) return false;
        try
        {
            var items = GetAll().Where(x => !x.BuiltIn && x.Id != item.Id).ToList();
            SaveIndex(items);
            if (IsInsideLibrary(item.FilePath) && File.Exists(item.FilePath)) File.Delete(item.FilePath);
            return true;
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Cape] 删除披风失败", ModBase.LogLevel.Debug);
            return false;
        }
    }

    private static void SaveIndex(IEnumerable<CapeItem> items)
    {
        var temp = IndexPath + ".pcltmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(new LibraryFile(items.ToList()),
                new JsonSerializerOptions { WriteIndented = true }));
            if (File.Exists(IndexPath)) File.Replace(temp, IndexPath, null);
            else File.Move(temp, IndexPath);
        }
        catch
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
            throw;
        }
    }

    private static bool IsInsideLibrary(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        try
        {
            var root = Path.GetFullPath(LibraryRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                       + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(path);
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>把披风应用到指定离线档案（保存到 PCL\CustomCape\&lt;uuid&gt;.png）。</summary>
    public static CapeApplyResult Apply(McProfile? profile, CapeItem? item)
    {
        if (profile is null || profile.ProfileType != ProfileType.Offline)
            return new CapeApplyResult(false, "只能为离线账号设置本地披风。", null);
        if (item is null)
        {
            try
            {
                var old = Path.Combine(ActiveRoot, profile.Uuid + ".png");
                var meta = Path.Combine(ActiveRoot, profile.Uuid + ".json");
                if (File.Exists(old)) File.Delete(old);
                if (File.Exists(meta)) File.Delete(meta);
                return new CapeApplyResult(true, "已清除该离线账号的本地披风。", null);
            }
            catch (Exception ex)
            {
                return new CapeApplyResult(false, "清除失败：" + ex.Message, null);
            }
        }

        try
        {
            if (!File.Exists(item.FilePath)) return new CapeApplyResult(false, "披风文件不存在。", null);
            Directory.CreateDirectory(ActiveRoot);
            var target = Path.Combine(ActiveRoot, profile.Uuid + ".png");
            CopyIfDifferent(item.FilePath, target);
            File.WriteAllText(Path.Combine(ActiveRoot, profile.Uuid + ".json"),
                JsonSerializer.Serialize(new { item.Id, item.Name, item.BuiltIn }));
            return new CapeApplyResult(true, $"已为「{profile.UserName}」设置披风：{item.Name}。预览会在下次打开档案页时刷新。", target);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Cape] 应用披风失败", ModBase.LogLevel.Debug);
            return new CapeApplyResult(false, "设置失败：" + ex.Message, null);
        }
    }

    public static CapeItem? GetActive(McProfile? profile)
    {
        if (profile is null) return null;
        var active = Path.Combine(ActiveRoot, profile.Uuid + ".png");
        if (!File.Exists(active)) return null;
        var name = Path.GetFileNameWithoutExtension(profile.Uuid);
        try
        {
            var metaPath = Path.Combine(ActiveRoot, profile.Uuid + ".json");
            if (File.Exists(metaPath))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(metaPath));
                var builtIn = doc.RootElement.TryGetProperty("BuiltIn", out var b) &&
                              b.ValueKind is JsonValueKind.True;
                if (doc.RootElement.TryGetProperty("Id", out var id) && doc.RootElement.TryGetProperty("Name", out var n))
                    return new CapeItem(id.GetString() ?? "", n.GetString() ?? name, "当前使用", active,
                        builtIn, builtIn);
            }
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Cape] 披风元数据损坏，仍按图片加载", ModBase.LogLevel.Debug);
        }

        return new CapeItem("current", name, "当前使用", active, false, false);
    }

    private static void CopyIfDifferent(string source, string target)
    {
        var src = Path.GetFullPath(source);
        var dst = Path.GetFullPath(target);
        if (string.Equals(src, dst, StringComparison.OrdinalIgnoreCase)) return;
        File.Copy(source, target, true);
    }

    /// <summary>按预设 id 本地生成 64×32 披风纹理（像素风格，仅用于启动器预览与本地搭配）。</summary>
    private static byte[] GeneratePreset(string id)
    {
        using var bitmap = new Bitmap(TextureWidth, TextureHeight, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bitmap);
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.SmoothingMode = SmoothingMode.None;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.Clear(Color.Transparent);
        // 披风图案通常绘制在纹理的 x=8..56, y=4..28 区域，边缘留空避免接缝
        var r = new Rectangle(8, 4, 48, 24);
        switch (id)
        {
            case "classic-red":
                FillRect(g, r, "#A82A2A");
                _DrawLetters(g, "M", 8, 8, 4, Color.FromArgb(255, 245, 245, 245));
                break;
            case "founder":
                FillRect(g, r, "#23252B");
                using (var pen = new Pen(Color.FromArgb(255, 220, 175, 70), 2)) g.DrawRectangle(pen, r);
                _DrawLetters(g, "M", 12, 9, 3, Color.FromArgb(255, 225, 180, 80));
                break;
            case "minecon-2011":
                FillRect(g, r, "#3D6CB5");
                _DrawLetters(g, "2011", 11, 11, 3, Color.FromArgb(255, 245, 245, 245));
                break;
            case "migrator":
                FillRect(g, r, "#2FA6A8");
                using (var brush = Bricks("#F2F2F2"))
                    g.FillPolygon(brush,
                        [new Point(16, 20), new Point(28, 9), new Point(32, 16), new Point(36, 9), new Point(48, 20), new Point(32, 25)]);
                break;
            case "halloween":
                FillRect(g, r, "#E07B18");
                using (var dark = Bricks("#24150A"))
                {
                    g.FillEllipse(dark, new Rectangle(24, 10, 16, 15));
                    g.FillRectangle(dark, new Rectangle(28, 6, 8, 5));
                }
                using (var light = Bricks("#F7B733"))
                {
                    g.FillPolygon(light, [new Point(28, 15), new Point(32, 18), new Point(28, 21)]);
                    g.FillPolygon(light, [new Point(36, 15), new Point(32, 18), new Point(36, 21)]);
                }
                break;
            case "rainbow":
            {
                var colors = new[] { "#E85A5A", "#E8A24A", "#E8DC4A", "#68C96A", "#5BC5E8", "#6A78E0", "#B96AE0" };
                for (var i = 0; i < colors.Length; i++)
                {
                    var y = 4 + i * 24 / colors.Length;
                    var nextY = 4 + (i + 1) * 24 / colors.Length;
                    using var brush = Bricks(colors[i]);
                    g.FillRectangle(brush, new Rectangle(8, y, 48, Math.Max(1, nextY - y)));
                }
                break;
            }
            case "cobalt":
            {
                for (var y = r.Top; y < r.Bottom; y++)
                {
                    var t = (y - r.Top) / (double)r.Height;
                    var color = Color.FromArgb(255, (int)(48 + 60 * t), (int)(90 - 40 * t), (int)(200 - 60 * t));
                    using var brush = new SolidBrush(color);
                    g.FillRectangle(brush, new Rectangle(r.Left, y, r.Width, 1));
                }
                break;
            }
        }

        using var ms = new MemoryStream();
        bitmap.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
        return ms.ToArray();
    }

    private static void FillRect(Graphics g, Rectangle rect, string hex)
    {
        using var brush = Bricks(hex);
        g.FillRectangle(brush, rect);
    }

    private static SolidBrush Bricks(string hex)
    {
        var c = ColorTranslator.FromHtml(hex);
        return new SolidBrush(Color.FromArgb(255, c.R, c.G, c.B));
    }

    // 简易 3×5 像素字体，仅用于内置披风上的文字标记
    private static readonly Dictionary<char, string[]> PixelFont = new()
    {
        ['M'] = ["10101", "11111", "11111", "10101", "10101"],
        ['2'] = ["11110", "00010", "11110", "10000", "11110"],
        ['0'] = ["01110", "10001", "10001", "10001", "01110"],
        ['1'] = ["00100", "01100", "00100", "00100", "01110"]
    };

    private static void _DrawLetters(Graphics g, string text, int x, int y, int scale, Color color)
    {
        using var brush = new SolidBrush(color);
        var cursor = x;
        foreach (var ch in text)
        {
            if (!PixelFont.TryGetValue(ch, out var glyph)) continue;
            for (var row = 0; row < glyph.Length; row++)
                for (var col = 0; col < glyph[row].Length; col++)
                    if (glyph[row][col] == '1')
                        g.FillRectangle(brush, new Rectangle(cursor + col * scale, y + row * scale, scale, scale));
            cursor += (glyph[0].Length + 1) * scale;
        }
    }
}
