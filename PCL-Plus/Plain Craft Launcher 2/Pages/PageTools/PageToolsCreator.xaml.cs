using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Text;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using PCL.Core.App;

namespace PCL;

/// <summary>
///     创作者工具：原版资源提取、资源包打包、音效试听、文字图片生成、命令生成、皮肤渲染与格式化代码速查。
/// </summary>
public partial class PageToolsCreator
{
    private static readonly (string Label, string Code, Color Color)[] ColorCodes =
    [
        ("黑", "§0", Color.FromArgb(0, 0, 0)),
        ("深蓝", "§1", Color.FromArgb(0, 0, 170)),
        ("深绿", "§2", Color.FromArgb(0, 170, 0)),
        ("深青", "§3", Color.FromArgb(0, 170, 170)),
        ("深红", "§4", Color.FromArgb(170, 0, 0)),
        ("紫", "§5", Color.FromArgb(170, 0, 170)),
        ("金", "§6", Color.FromArgb(255, 170, 0)),
        ("灰", "§7", Color.FromArgb(170, 170, 170)),
        ("深灰", "§8", Color.FromArgb(85, 85, 85)),
        ("蓝", "§9", Color.FromArgb(85, 85, 255)),
        ("绿", "§a", Color.FromArgb(85, 255, 85)),
        ("青", "§b", Color.FromArgb(85, 255, 255)),
        ("红", "§c", Color.FromArgb(255, 85, 85)),
        ("粉", "§d", Color.FromArgb(255, 85, 255)),
        ("黄", "§e", Color.FromArgb(255, 255, 85)),
        ("白", "§f", Color.FromArgb(255, 255, 255)),
    ];

    private static readonly (string Label, string Code)[] StyleCodes =
    [
        ("随机", "§k"), ("加粗", "§l"), ("删除线", "§m"), ("下划线", "§n"), ("斜体", "§o"), ("重置", "§r"),
    ];

    private static readonly string[] CommandTypes = ["give（给予物品）", "summon（生成实体）", "tellraw（发送文本）"];

    private static string CreatorRoot => ModBase.exePath + @"PCL\Creator\";
    private static string TextOutputRoot => CreatorRoot + @"Text\";
    private static string PackOutputRoot => CreatorRoot + @"Packs\";
    private static string SkinOutputRoot => CreatorRoot + @"Skins\";

    private Bitmap? _skinSource;
    private Bitmap? _skinPreview;
    private string _builtCommand = "";

    public PageToolsCreator()
    {
        InitializeComponent();
        Loaded += (_, _) => Reload();
        _BuildColorChips();
        _BuildStyleChips();
        _BuildColorCombo();
        _BuildCommandCombo();
        SliderGenScale.Value = 4;
        SliderSkinScale.Value = 10;
        SliderSkinScale.Change += (_, user) =>
        {
            if (!user || _skinSource is null) return;
            _RefreshSkinPreview();
        };
        CheckGenShadow.Checked = true;
    }

    private void Reload()
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        LabInstanceInfo.Text = instance is null
            ? "当前未选择游戏实例，资源提取与位图字体均不可用。"
            : $"当前实例：{instance.Name}（{instance.PathInstance}）";
    }

    #region 原版资源提取

    private void BtnExtractTexture_Click(object sender, MouseButtonEventArgs e) =>
        _Extract("assets/minecraft/textures/", "textures");

    private void BtnExtractSound_Click(object sender, MouseButtonEventArgs e) =>
        _Extract("assets/minecraft/sounds/", "sounds");

    private void BtnExtractLang_Click(object sender, MouseButtonEventArgs e) =>
        _Extract("assets/minecraft/lang/", "lang");

    private void _Extract(string entryPrefix, string folder)
    {
        var jar = _GetJarPath();
        if (jar is null) return;

        var instance = ModInstanceList.McMcInstanceSelected!;
        var target = CreatorRoot + instance.Name + @"\" + folder + @"\";
        try
        {
            Directory.CreateDirectory(target);
            var count = 0;
            using var archive = ZipFile.OpenRead(jar);
            foreach (var entry in archive.Entries)
            {
                if (!entry.FullName.StartsWith(entryPrefix, StringComparison.OrdinalIgnoreCase) ||
                    string.IsNullOrEmpty(entry.Name))
                    continue;
                var relative = entry.FullName[entryPrefix.Length..];
                var destination = Path.Combine(target, relative.Replace('/', '\\'));
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                entry.ExtractToFile(destination, true);
                count++;
            }

            if (count == 0)
            {
                HintService.Hint("没有在该实例的 jar 中找到对应的原版资源。", HintType.Warning);
                return;
            }

            ModBase.Log($"[Creator] 已从 {jar} 提取 {count} 个文件到 {target}");
            if (ModMain.MyMsgBox($"{count} 个文件已提取到：\n{target}", "提取完成", "打开文件夹", "关闭") == 1)
                ModBase.OpenExplorer(target);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Creator] 提取原版资源失败", ModBase.LogLevel.Msgbox, userSummary: "提取原版资源失败");
        }
    }

    private void BtnOpenCreatorFolder_Click(object sender, MouseButtonEventArgs e)
    {
        Directory.CreateDirectory(CreatorRoot);
        ModBase.OpenExplorer(CreatorRoot);
    }

    private static string? _GetJarPath()
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先在启动页选择一个游戏实例。", HintType.Error);
            return null;
        }

        var jar = instance.PathInstance + instance.Name + ".jar";
        if (File.Exists(jar)) return jar;
        HintService.Hint("该实例没有可用的游戏本体 jar（可能是未安装完成的版本）。", HintType.Error);
        return null;
    }

    #endregion

    #region 音效试听

    private System.Windows.Media.MediaPlayer? _player;

    private void BtnPreviewSound_Click(object sender, MouseButtonEventArgs e)
    {
        var path = PCL.Core.UI.SystemDialogs.SelectFile("音频文件|*.ogg;*.wav;*.mp3", "选择要试听的音效");
        if (string.IsNullOrWhiteSpace(path)) return;

        try
        {
            _player ??= new System.Windows.Media.MediaPlayer();
            _player.MediaFailed += (_, _) =>
                LabSoundInfo.Text = "播放失败：系统缺少该格式的解码器（ogg 需要系统自带的 Vorbis 解码支持）。";
            _player.Open(new Uri(path));
            _player.Play();
            LabSoundInfo.Text = "正在播放：" + Path.GetFileName(path);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Creator] 试听音效失败", ModBase.LogLevel.Msgbox, userSummary: "试听音效失败");
        }
    }

    private void BtnStopSound_Click(object sender, MouseButtonEventArgs e)
    {
        _player?.Stop();
        LabSoundInfo.Text = "已停止播放。";
    }

    #endregion

    #region 资源包打包

    private void BtnPackFolder_Click(object sender, MouseButtonEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "选择要打包的资源包文件夹" };
        if (dialog.ShowDialog() != true) return;
        var folder = dialog.FolderName;
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            return;

        var format = int.TryParse(TextPackFormat.Text?.Trim(), out var parsed) ? parsed : 34;
        var description = string.IsNullOrWhiteSpace(TextPackDesc.Text) ? "PCL+ Resource Pack" : TextPackDesc.Text!.Trim();
        var name = Path.GetFileName(folder.TrimEnd('\\'));
        if (string.IsNullOrWhiteSpace(name)) name = "pack";

        try
        {
            Directory.CreateDirectory(PackOutputRoot);
            var output = PackOutputRoot + name + ".zip";
            if (File.Exists(output)) output = PackOutputRoot + name + "-" + DateTime.Now.ToString("HHmmss") + ".zip";

            using (var archive = ZipFile.Open(output, ZipArchiveMode.Create))
            {
                var meta = archive.CreateEntry("pack.mcmeta");
                using (var writer = new StreamWriter(meta.Open()))
                    writer.Write(
                        $"{{\n  \"pack\": {{\n    \"pack_format\": {format},\n    \"description\": \"{description.Replace("\"", "\\\"")}\"\n  }}\n}}");

                foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                {
                    var relative = Path.GetRelativePath(folder, file).Replace('\\', '/');
                    if (relative.Equals("pack.mcmeta", StringComparison.OrdinalIgnoreCase)) continue;
                    archive.CreateEntryFromFile(file, relative);
                }
            }

            ModBase.Log($"[Creator] 已打包资源包：{output}");
            if (ModMain.MyMsgBox($"资源包已生成：\n{output}", "打包完成", "打开文件夹", "关闭") == 1)
                ModBase.OpenExplorer(PackOutputRoot);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Creator] 打包资源包失败", ModBase.LogLevel.Msgbox, userSummary: "打包资源包失败");
        }
    }

    /// <summary>
    ///     把任意图片居中裁切为 64×64，生成资源包图标 pack.png。
    /// </summary>
    private void BtnPackIcon_Click(object sender, MouseButtonEventArgs e)
    {
        var imagePath = PCL.Core.UI.SystemDialogs.SelectFile("图片文件|*.png;*.jpg;*.jpeg;*.bmp",
            "选择用作 pack.png 的图片");
        if (string.IsNullOrWhiteSpace(imagePath)) return;

        try
        {
            Directory.CreateDirectory(PackOutputRoot);
            using var source = new Bitmap(imagePath);
            var side = Math.Min(source.Width, source.Height);
            var crop = new Rectangle((source.Width - side) / 2, (source.Height - side) / 2, side, side);
            using var icon = new Bitmap(64, 64, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(icon))
            {
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.DrawImage(source, new Rectangle(0, 0, 64, 64), crop, GraphicsUnit.Pixel);
            }

            var target = PCL.Core.UI.SystemDialogs.SelectSaveFile("保存 pack.png", "pack.png", "PNG 图片|*.png",
                PackOutputRoot);
            if (string.IsNullOrWhiteSpace(target))
                target = PackOutputRoot + "pack.png";
            icon.Save(target, ImageFormat.Png);
            if (ModMain.MyMsgBox($"图标已生成：\n{target}\n\n把它放到资源包根目录即可与资源包一起打包。", "生成完成", "打开文件夹", "关闭") == 1)
                ModBase.OpenExplorer(Path.GetDirectoryName(target)!);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Creator] 生成 pack.png 失败", ModBase.LogLevel.Msgbox, userSummary: "生成 pack.png 失败");
        }
    }

    /// <summary>
    ///     把 zip 资源包解包到当前实例的 resourcepacks 目录，便于直接修改材质。
    /// </summary>
    private void BtnUnpackPack_Click(object sender, MouseButtonEventArgs e)
    {
        var zip = PCL.Core.UI.SystemDialogs.SelectFile("资源包|*.zip", "选择要解包的资源包");
        if (string.IsNullOrWhiteSpace(zip) || !File.Exists(zip)) return;

        var instance = ModInstanceList.McMcInstanceSelected;
        var folder = instance is not null ? instance.PathIndie + @"resourcepacks\" : PackOutputRoot;
        var name = Path.GetFileNameWithoutExtension(zip);
        try
        {
            Directory.CreateDirectory(folder);
            var target = Path.Combine(folder, name);
            if (Directory.Exists(target))
            {
                target += "-" + DateTime.Now.ToString("HHmmss");
                if (ModMain.MyMsgBox($"同名文件夹已存在，将解包为：\n{Path.GetFileName(target)}\n\n是否继续？",
                        "解包资源包", "继续", "取消") != 1)
                    return;
            }

            ZipFile.ExtractToDirectory(zip, target, true);
            ModBase.Log($"[Creator] 已解包资源包 {zip} -> {target}");
            if (ModMain.MyMsgBox($"已解包到：\n{target}", "解包完成", "打开文件夹", "关闭") == 1)
                ModBase.OpenExplorer(target);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Creator] 解包资源包失败", ModBase.LogLevel.Msgbox, userSummary: "解包资源包失败");
        }
    }

    private void BtnOpenPackFolder_Click(object sender, MouseButtonEventArgs e)
    {
        Directory.CreateDirectory(PackOutputRoot);
        ModBase.OpenExplorer(PackOutputRoot);
    }

    #endregion

    #region 文字图片生成

    private void _BuildColorCombo()
    {
        foreach (var (label, _, _) in ColorCodes)
            ComboGenColor.Items.Add(new MyComboBoxItem { Content = label });
        ComboGenColor.SelectedIndex = 15;
    }

    private void BtnGenText_Click(object sender, MouseButtonEventArgs e)
    {
        var text = TextGenInput.Text;
        if (string.IsNullOrWhiteSpace(text))
        {
            HintService.Hint("请先输入要生成的文字。", HintType.Error);
            return;
        }

        var scale = Math.Clamp(SliderGenScale.Value, 1, 12);
        var colorIndex = Math.Clamp(ComboGenColor.SelectedIndex, 0, ColorCodes.Length - 1);
        var color = ColorCodes[colorIndex].Color;

        try
        {
            Directory.CreateDirectory(TextOutputRoot);
            var file = TextOutputRoot + "text-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".png";
            _RenderText(text, scale, color, CheckGenShadow.Checked == true, file);
            ModBase.Log("[Creator] 已生成文字图片：" + file);
            if (ModMain.MyMsgBox($"图片已生成：\n{file}", "生成完成", "打开文件夹", "关闭") == 1)
                ModBase.OpenExplorer(TextOutputRoot);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Creator] 生成文字图片失败", ModBase.LogLevel.Msgbox, userSummary: "生成文字图片失败");
        }
    }

    private void BtnOpenTextFolder_Click(object sender, MouseButtonEventArgs e)
    {
        Directory.CreateDirectory(TextOutputRoot);
        ModBase.OpenExplorer(TextOutputRoot);
    }

    /// <summary>
    ///     使用游戏自带位图字体渲染文字；若无法取得字体则回退到系统字体。
    /// </summary>
    private static void _RenderText(string text, int scale, Color color, bool shadow, string output)
    {
        using var font = _TryLoadBitmapFont();
        const int advance = 6;
        var width = Math.Max(1, text.Length * advance * scale + (shadow ? scale : 0));
        var height = 9 * scale + (shadow ? scale : 0);

        using var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.Transparent);
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        graphics.SmoothingMode = SmoothingMode.None;

        if (font is not null)
        {
            for (var pass = shadow ? 0 : 1; pass < 2; pass++)
            {
                var offset = pass == 0 ? scale : 0;
                var tint = pass == 0 ? _ScaleColor(color, 0.25f) : color;
                using var attributes = _BuildTint(tint);
                for (var i = 0; i < text.Length; i++)
                {
                    var code = text[i];
                    if (code is < ' ' or > '~') continue;
                    var destination = new Rectangle(i * advance * scale + offset, offset, 8 * scale, 8 * scale);
                    graphics.DrawImage(font, destination, code % 16 * 8, code / 16 * 8, 8, 8, GraphicsUnit.Pixel,
                        attributes);
                }
            }
        }
        else
        {
            using var fontFamily = new FontFamily("Microsoft YaHei");
            using var fontObj = new Font(fontFamily, 8 * scale, System.Drawing.FontStyle.Bold, GraphicsUnit.Pixel);
            using var back = new SolidBrush(_ScaleColor(color, 0.25f));
            using var fore = new SolidBrush(color);
            if (shadow) graphics.DrawString(text, fontObj, back, scale, scale);
            graphics.DrawString(text, fontObj, fore, 0, 0);
        }

        bitmap.Save(output, ImageFormat.Png);
    }

    private static Bitmap? _TryLoadBitmapFont()
    {
        var jar = ModInstanceList.McMcInstanceSelected is null ? null : _GetJarPathSilent();
        if (jar is null) return null;
        try
        {
            using var archive = ZipFile.OpenRead(jar);
            var entry = archive.GetEntry("assets/minecraft/textures/font/ascii.png");
            if (entry is null) return null;
            using var stream = entry.Open();
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            memory.Position = 0;
            return new Bitmap(memory);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Creator] 读取位图字体失败", ModBase.LogLevel.Debug);
            return null;
        }
    }

    private static string? _GetJarPathSilent()
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null) return null;
        var jar = instance.PathInstance + instance.Name + ".jar";
        return File.Exists(jar) ? jar : null;
    }

    private static ImageAttributes _BuildTint(Color color)
    {
        var matrix = new ColorMatrix([
            [0f, 0f, 0f, 0f, 0f],
            [0f, 0f, 0f, 0f, 0f],
            [0f, 0f, 0f, 0f, 0f],
            [0f, 0f, 0f, 1f, 0f],
            [color.R / 255f, color.G / 255f, color.B / 255f, 0f, 1f],
        ]);
        var attributes = new ImageAttributes();
        attributes.SetColorMatrix(matrix);
        return attributes;
    }

    private static Color _ScaleColor(Color color, float factor) =>
        Color.FromArgb(color.A, (int)(color.R * factor), (int)(color.G * factor), (int)(color.B * factor));

    #endregion

    #region 资源包结构校验与合并

    private void BtnValidatePack_Click(object sender, MouseButtonEventArgs e)
    {
        var path = PCL.Core.UI.SystemDialogs.SelectFile("资源包|*.zip", "选择要校验的资源包");
        if (string.IsNullOrWhiteSpace(path)) return;

        try
        {
            using var archive = ZipFile.OpenRead(path);
            var entries = archive.Entries.Where(x => !string.IsNullOrEmpty(x.Name)).ToList();
            var issues = new List<string>();
            var notes = new List<string>();

            var hasMeta = entries.Any(x => x.FullName.Equals("pack.mcmeta", StringComparison.OrdinalIgnoreCase));
            var hasAssets = entries.Any(x => x.FullName.StartsWith("assets/", StringComparison.OrdinalIgnoreCase));
            var hasData = entries.Any(x => x.FullName.StartsWith("data/", StringComparison.OrdinalIgnoreCase));
            var kind = hasData && !hasAssets ? "数据包" : hasAssets && !hasData ? "资源包" : hasAssets ? "资源包（同时含 data）" : "未知类型";
            notes.Add("识别为：" + kind);

            if (!hasMeta) issues.Add("根目录缺少 pack.mcmeta（游戏会判定为无效资源包）");
            if (!hasAssets && !hasData) issues.Add("根目录没有 assets/ 或 data/ 目录");

            // 检测是否多套了一层文件夹（打包时常见错误）
            var topLevel = entries.Select(x => x.FullName.Split('/')[0]).Distinct().ToList();
            if (topLevel.Count == 1 && entries.All(x => x.FullName.Contains('/')))
                issues.Add($"所有内容都在「{topLevel[0]}/」下，多套了一层文件夹，游戏无法识别");

            if (hasMeta)
            {
                var meta = archive.GetEntry("pack.mcmeta");
                if (meta is not null)
                    using (var reader = new StreamReader(meta.Open()))
                    {
                        var text = reader.ReadToEnd();
                        try
                        {
                            using var doc = JsonDocument.Parse(text);
                            var pack = doc.RootElement.TryGetProperty("pack", out var p) ? p : default;
                            if (pack.ValueKind != JsonValueKind.Object) issues.Add("pack.mcmeta 缺少 pack 对象");
                            else if (!pack.TryGetProperty("pack_format", out _) &&
                                     !pack.TryGetProperty("min_format", out _))
                                issues.Add("pack.mcmeta 既没有 pack_format 也没有 min_format");
                            else notes.Add("pack.mcmeta 结构正常");
                        }
                        catch (JsonException)
                        {
                            issues.Add("pack.mcmeta 不是合法 JSON");
                        }
                    }
            }

            notes.Add($"条目数：{entries.Count}");
            notes.Add($"顶层项：{string.Join("、", topLevel.Take(6))}");

            var builder = new StringBuilder();
            builder.AppendLine($"校验：{Path.GetFileName(path)}");
            foreach (var note in notes) builder.AppendLine("  · " + note);
            if (issues.Count == 0) builder.AppendLine("结论：结构正常，可被游戏识别。");
            else
            {
                builder.AppendLine("发现问题：");
                foreach (var issue in issues) builder.AppendLine("  ✗ " + issue);
            }

            LabPackOps.Text = builder.ToString();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Creator] 校验资源包失败", ModBase.LogLevel.Msgbox, userSummary: "校验资源包失败");
        }
    }

    private void BtnMergePack_Click(object sender, MouseButtonEventArgs e)
    {
        var top = PCL.Core.UI.SystemDialogs.SelectFile("资源包|*.zip", "选择「优先」的资源包（后加载，会覆盖同名文件）");
        if (string.IsNullOrWhiteSpace(top)) return;
        var bottom = PCL.Core.UI.SystemDialogs.SelectFile("资源包|*.zip", "选择「基础」的资源包（先加载，被覆盖）");
        if (string.IsNullOrWhiteSpace(bottom)) return;
        if (string.Equals(top, bottom, StringComparison.OrdinalIgnoreCase))
        {
            HintService.Hint("两次选择了同一个文件。", HintType.Warning);
            return;
        }

        try
        {
            var topEntries = _ReadZipEntries(top);
            var bottomEntries = _ReadZipEntries(bottom);
            var merged = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var (name, data) in bottomEntries) merged[name] = data;

            var overwritten = 0;
            foreach (var (name, data) in topEntries)
            {
                if (merged.ContainsKey(name)) overwritten++;
                merged[name] = data;
            }

            Directory.CreateDirectory(PackOutputRoot);
            var fileName = Path.GetFileNameWithoutExtension(top) + "-merged-" + DateTime.Now.ToString("HHmmss") + ".zip";
            var output = PackOutputRoot + fileName;
            using (var archive = ZipFile.Open(output, ZipArchiveMode.Create))
                foreach (var (entryName, data) in merged)
                {
                    var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
                    using var stream = entry.Open();
                    stream.Write(data, 0, data.Length);
                }

            LabPackOps.Text = $"已合并：{Path.GetFileName(top)} 覆盖 {Path.GetFileName(bottom)}\n" +
                              $"共 {merged.Count} 个文件，其中被覆盖 {overwritten} 个。\n输出：{output}";
            if (ModMain.MyMsgBox($"资源包已合并：\n{output}\n\n是否打开所在文件夹？", "合并完成", "打开", "关闭") == 1)
                ModBase.OpenExplorer(PackOutputRoot);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Creator] 合并资源包失败", ModBase.LogLevel.Msgbox, userSummary: "合并资源包失败");
        }
    }

    private static Dictionary<string, byte[]> _ReadZipEntries(string path)
    {
        var result = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        using var archive = ZipFile.OpenRead(path);
        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name)) continue;
            using var stream = entry.Open();
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            result[entry.FullName] = memory.ToArray();
        }

        return result;
    }

    #endregion

    #region 配色提取

    private void BtnExtractPalette_Click(object sender, MouseButtonEventArgs e)
    {
        var path = PCL.Core.UI.SystemDialogs.SelectFile("图片|*.png;*.jpg;*.jpeg;*.bmp", "选择要提取配色的图片");
        if (string.IsNullOrWhiteSpace(path)) return;

        try
        {
            using var source = new Bitmap(path);
            using var small = new Bitmap(source, new System.Drawing.Size(Math.Min(96, source.Width), Math.Min(96, source.Height)));
            var buckets = new Dictionary<int, (int Count, int R, int G, int B)>();
            var total = 0;

            for (var y = 0; y < small.Height; y++)
            for (var x = 0; x < small.Width; x++)
            {
                var pixel = small.GetPixel(x, y);
                if (pixel.A < 24) continue;
                total++;
                // 每通道量化到 6 档，聚合同类颜色
                var key = pixel.R / 43 << 16 | pixel.G / 43 << 8 | pixel.B / 43;
                if (buckets.TryGetValue(key, out var current))
                    buckets[key] = (current.Count + 1, current.R + pixel.R, current.G + pixel.G, current.B + pixel.B);
                else
                    buckets[key] = (1, pixel.R, pixel.G, pixel.B);
            }

            if (total == 0)
            {
                LabPaletteInfo.Text = "图片没有可用的不透明像素。";
                return;
            }

            var palette = buckets.Values
                .OrderByDescending(b => b.Count)
                .Take(6)
                .Select(b => (Color: Color.FromArgb(b.R / b.Count, b.G / b.Count, b.B / b.Count),
                    Share: b.Count / (double)total))
                .ToList();

            PanPalette.Children.Clear();
            foreach (var (color, share) in palette)
            {
                var hex = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
                var panel = new StackPanel { Width = 88, Margin = new Thickness(0, 0, 10, 10) };

                var block = new Border
                {
                    Height = 44,
                    CornerRadius = new CornerRadius(4),
                    Background = new System.Windows.Media.SolidColorBrush(
                        System.Windows.Media.Color.FromRgb(color.R, color.G, color.B)),
                    ToolTip = $"点击复制 {hex}"
                };
                block.MouseLeftButtonUp += (_, _) =>
                {
                    Clipboard.SetText(hex);
                    HintService.Hint($"已复制 {hex}", HintType.Success);
                };
                panel.Children.Add(block);

                panel.Children.Add(new TextBlock
                {
                    Text = hex,
                    FontSize = 11,
                    Opacity = 0.8,
                    Margin = new Thickness(0, 4, 0, 0)
                });
                panel.Children.Add(new TextBlock
                {
                    Text = $"{share:P0}",
                    FontSize = 10,
                    Opacity = 0.55
                });
                PanPalette.Children.Add(panel);
            }

            LabPaletteInfo.Text = $"{Path.GetFileName(path)}：共分析 {total} 个像素，主要配色如下（点击色块复制 HEX）。";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Creator] 提取配色失败", ModBase.LogLevel.Msgbox, userSummary: "提取配色失败");
        }
    }

    #endregion

    #region 数据包打包

    // 数据包格式表（与资源包不同，例如 26.3 = 121.0）
    private static readonly (string Version, int Major, int Minor)[] DataPackFormatTable =
    [
        ("26.3", 121, 0), ("26.2", 107, 1), ("26.1", 101, 1), ("1.21.11", 94, 1), ("1.21.9", 88, 0),
        ("1.21.7", 81, 0), ("1.21.6", 80, 0), ("1.21.5", 71, 0), ("1.21.4", 61, 0), ("1.21.2", 57, 0),
        ("1.21", 48, 0), ("1.20.5", 41, 0), ("1.20.3", 26, 0), ("1.20.2", 18, 0), ("1.20", 15, 0)
    ];

    private void BtnPackDatapack_Click(object sender, MouseButtonEventArgs e)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            HintService.Hint("请先选择一个游戏实例，以便确定数据包的 pack_format。", HintType.Error);
            return;
        }

        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "选择数据包文件夹（顶层应为 data 目录）" };
        if (dialog.ShowDialog() != true) return;
        var folder = dialog.FolderName;
        if (!Directory.Exists(folder)) return;

        if (!Directory.Exists(Path.Combine(folder, "data")))
        {
            if (ModMain.MyMsgBox("该文件夹下没有 data 目录，可能不是数据包。仍然继续打包？", "打包数据包", "继续", "取消") != 1)
                return;
        }

        try
        {
            var (major, minor) = _GetDataPackFormat(instance.Info.vanilla);
            var newStyle = major >= 82; // 1.21.9 起数据包改用 min_format / max_format
            var description = string.IsNullOrWhiteSpace(TextPackDesc.Text) ? "PCL+ Data Pack" : TextPackDesc.Text!.Trim();
            var name = Path.GetFileName(folder.TrimEnd('\\'));
            if (string.IsNullOrWhiteSpace(name)) name = "datapack";

            Directory.CreateDirectory(PackOutputRoot);
            var output = PackOutputRoot + name + "-data.zip";
            if (File.Exists(output)) output = PackOutputRoot + name + "-data-" + DateTime.Now.ToString("HHmmss") + ".zip";

            using (var archive = ZipFile.Open(output, ZipArchiveMode.Create))
            {
                var meta = archive.CreateEntry("pack.mcmeta");
                using (var writer = new StreamWriter(meta.Open()))
                {
                    var mcmeta = newStyle
                        ? $"{{\n  \"pack\": {{\n    \"description\": \"{description.Replace("\"", "\\\"")}\",\n    \"min_format\": [{major}, {minor}],\n    \"max_format\": {major}\n  }}\n}}"
                        : $"{{\n  \"pack\": {{\n    \"description\": \"{description.Replace("\"", "\\\"")}\",\n    \"pack_format\": {major}\n  }}\n}}";
                    writer.Write(mcmeta);
                }

                foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                {
                    var relative = Path.GetRelativePath(folder, file).Replace('\\', '/');
                    if (relative.Equals("pack.mcmeta", StringComparison.OrdinalIgnoreCase)) continue;
                    archive.CreateEntryFromFile(file, relative);
                }
            }

            LabPackOps.Text = $"数据包已生成：{output}\n游戏版本 {instance.Info.vanilla} → 数据包格式 " +
                              (newStyle ? $"{major}.{minor}" : major.ToString());
            if (ModMain.MyMsgBox($"数据包已生成：\n{output}\n\n是否打开所在文件夹？", "打包完成", "打开", "关闭") == 1)
                ModBase.OpenExplorer(PackOutputRoot);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Creator] 打包数据包失败", ModBase.LogLevel.Msgbox, userSummary: "打包数据包失败");
        }
    }

    private static (int Major, int Minor) _GetDataPackFormat(Version gameVersion)
    {
        foreach (var (version, major, minor) in DataPackFormatTable)
            if (Version.TryParse(version, out var parsed) && gameVersion >= parsed)
                return (major, minor);
        return (15, 0);
    }

    #endregion

    #region 贴图尺寸纠正

    private void BtnNormalizeTextures_Click(object sender, MouseButtonEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "选择要纠正贴图尺寸的文件夹" };
        if (dialog.ShowDialog() != true) return;
        var folder = dialog.FolderName;
        if (!Directory.Exists(folder)) return;

        try
        {
            var files = Directory.EnumerateFiles(folder, "*.png", SearchOption.AllDirectories).Take(2000).ToList();
            var targets = new List<(string Path, int OldW, int OldH, int NewW, int NewH)>();
            foreach (var file in files)
                try
                {
                    using var image = new Bitmap(file);
                    if (image.Width % 16 == 0 && image.Height % 16 == 0) continue;
                    var newW = Math.Max(16, (int)Math.Round(image.Width / 16d) * 16);
                    var newH = Math.Max(16, (int)Math.Round(image.Height / 16d) * 16);
                    targets.Add((file, image.Width, image.Height, newW, newH));
                }
                catch (Exception)
                {
                    // 无法读取的图片跳过
                }

            if (targets.Count == 0)
            {
                LabPackOps.Text = $"检查了 {files.Count} 张 PNG，尺寸都已是 16 的倍数，无需处理。";
                return;
            }

            var preview = string.Join("\n", targets.Take(8).Select(t =>
                $"  {Path.GetFileName(t.Path)}：{t.OldW}×{t.OldH} → {t.NewW}×{t.NewH}"));
            if (ModMain.MyMsgBox(
                    $"共检查 {files.Count} 张，其中 {targets.Count} 张不是 16 的倍数：\n\n{preview}\n\n" +
                    "将用最近邻方式缩放到 16 的倍数，并把原图备份到 PCL\\Creator\\TexturesOld 后覆盖。是否继续？",
                    "贴图尺寸批量纠正", "开始处理", "取消") != 1)
                return;

            var backup = CreatorRoot + @"TexturesOld\" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + @"\";
            var ok = 0;
            var fail = 0;
            foreach (var (path, _, _, newW, newH) in targets)
            {
                try
                {
                    var relative = Path.GetRelativePath(folder, path);
                    var backupPath = Path.Combine(backup, relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(backupPath)!);
                    File.Copy(path, backupPath, true);

                    using var source = new Bitmap(path);
                    using var resized = new Bitmap(newW, newH, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    using (var graphics = Graphics.FromImage(resized))
                    {
                        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                        graphics.PixelOffsetMode = PixelOffsetMode.Half;
                        graphics.DrawImage(source, new Rectangle(0, 0, newW, newH));
                    }

                    resized.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                    ok++;
                }
                catch (Exception ex)
                {
                    fail++;
                    ModBase.Log(ex, $"[Creator] 纠正贴图尺寸失败：{path}", ModBase.LogLevel.Debug);
                }
            }

            LabPackOps.Text = $"已处理 {ok} 张{(fail > 0 ? $"，{fail} 张失败（详见日志）" : "")}。\n原图备份：{backup}";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Creator] 批量纠正贴图尺寸失败", ModBase.LogLevel.Msgbox, userSummary: "纠正贴图尺寸失败");
        }
    }

    #endregion

    #region 贴图灰度与放大

    private void BtnGrayTextures_Click(object sender, MouseButtonEventArgs e) => _BatchProcessTextures("gray");

    private void BtnUpscaleTextures_Click(object sender, MouseButtonEventArgs e) => _BatchProcessTextures("upscale");

    /// <summary>
    ///     批量处理贴图：gray = 灰度化，upscale = 最近邻放大 2 倍。均会先备份原图。
    /// </summary>
    private void _BatchProcessTextures(string mode)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = mode == "gray" ? "选择要灰度化的贴图文件夹" : "选择要放大 2 倍的贴图文件夹"
        };
        if (dialog.ShowDialog() != true) return;
        var folder = dialog.FolderName;
        if (!Directory.Exists(folder)) return;

        var files = Directory.EnumerateFiles(folder, "*.png", SearchOption.AllDirectories).Take(2000).ToList();
        if (files.Count == 0)
        {
            LabPackOps.Text = "该文件夹下没有 PNG。";
            return;
        }

        var actionText = mode == "gray" ? "灰度化" : "放大到 2 倍";
        if (ModMain.MyMsgBox($"将对 {files.Count} 张 PNG 执行「{actionText}」，原图会备份到 PCL\\Creator\\TexturesOld 后再覆盖。是否继续？",
                actionText, "开始", "取消") != 1)
            return;

        var backup = CreatorRoot + @"TexturesOld\" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + @"\";
        LabPackOps.Text = $"正在处理 {files.Count} 张图片……";

        // 放到后台线程，避免大批量处理时界面无响应
        Task.Run(() =>
        {
            var ok = 0;
            var fail = 0;
            foreach (var path in files)
            {
                try
                {
                    var relative = Path.GetRelativePath(folder, path);
                    var backupPath = Path.Combine(backup, relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(backupPath)!);
                    File.Copy(path, backupPath, true);

                    using var source = new Bitmap(path);
                    if (mode == "gray")
                    {
                        using var gray = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
                        using (var graphics = Graphics.FromImage(gray))
                        {
                            var matrix = new ColorMatrix(new[]
                            {
                                new[] { 0.299f, 0.299f, 0.299f, 0f, 0f },
                                new[] { 0.587f, 0.587f, 0.587f, 0f, 0f },
                                new[] { 0.114f, 0.114f, 0.114f, 0f, 0f },
                                new[] { 0f, 0f, 0f, 1f, 0f },
                                new[] { 0f, 0f, 0f, 0f, 1f }
                            });
                            using var attributes = new ImageAttributes();
                            attributes.SetColorMatrix(matrix);
                            graphics.DrawImage(source, new Rectangle(0, 0, source.Width, source.Height), 0, 0,
                                source.Width, source.Height, GraphicsUnit.Pixel, attributes);
                        }

                        gray.Save(path, ImageFormat.Png);
                    }
                    else
                    {
                        using var big = new Bitmap(source.Width * 2, source.Height * 2, PixelFormat.Format32bppArgb);
                        using (var graphics = Graphics.FromImage(big))
                        {
                            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                            graphics.PixelOffsetMode = PixelOffsetMode.Half;
                            graphics.DrawImage(source, new Rectangle(0, 0, big.Width, big.Height));
                        }

                        big.Save(path, ImageFormat.Png);
                    }

                    ok++;
                }
                catch (Exception ex)
                {
                    fail++;
                    ModBase.Log(ex, $"[Creator] 贴图批处理失败：{path}", ModBase.LogLevel.Debug);
                }
            }

            ModBase.RunInUi(() =>
                LabPackOps.Text = $"已完成 {ok} 张{(fail > 0 ? $"，{fail} 张失败（详见日志）" : "")}。\n原图备份：{backup}");
        });
    }

    #endregion

    #region 语言文件对比

    private void BtnLangCompare_Click(object sender, MouseButtonEventArgs e)
    {
        var basePath = PCL.Core.UI.SystemDialogs.SelectFile("语言文件|*.json", "选择基准语言文件（例如 en_us.json）");
        if (string.IsNullOrWhiteSpace(basePath)) return;
        var targetPath = PCL.Core.UI.SystemDialogs.SelectFile("语言文件|*.json", "选择待检查的语言文件");
        if (string.IsNullOrWhiteSpace(targetPath)) return;

        try
        {
            var (baseKeys, baseError) = _ReadLangKeys(basePath);
            var (targetKeys, targetError) = _ReadLangKeys(targetPath);

            var builder = new StringBuilder();
            builder.AppendLine($"基准：{Path.GetFileName(basePath)}（{baseKeys.Count} 个键）");
            builder.AppendLine($"待检：{Path.GetFileName(targetPath)}（{targetKeys.Count} 个键）");
            if (baseError is not null) builder.AppendLine($"基准文件解析失败：{baseError}");
            if (targetError is not null) builder.AppendLine($"待检文件解析失败：{targetError}");

            if (baseKeys.Count > 0 && targetKeys.Count > 0)
            {
                var missing = baseKeys.Except(targetKeys, StringComparer.Ordinal).OrderBy(k => k).ToList();
                var extra = targetKeys.Except(baseKeys, StringComparer.Ordinal).OrderBy(k => k).ToList();

                builder.AppendLine();
                builder.AppendLine($"缺少 {missing.Count} 个键，多出 {extra.Count} 个键。");
                if (missing.Count > 0)
                {
                    builder.AppendLine("缺少（待检文件里没有）：");
                    foreach (var key in missing.Take(25)) builder.AppendLine("  " + key);
                    if (missing.Count > 25) builder.AppendLine($"  ……另有 {missing.Count - 25} 个");
                }

                if (extra.Count > 0)
                {
                    builder.AppendLine("多出（基准文件里没有）：");
                    foreach (var key in extra.Take(15)) builder.AppendLine("  " + key);
                    if (extra.Count > 15) builder.AppendLine($"  ……另有 {extra.Count - 15} 个");
                }
            }

            LabLang.Text = builder.ToString();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Creator] 对比语言文件失败", ModBase.LogLevel.Debug);
            LabLang.Text = "对比失败，请查看日志。";
        }
    }

    /// <summary>
    ///     读取语言文件的全部键（扁平化为 a.b.c 形式），并返回 JSON 语法错误信息。
    /// </summary>
    private static (HashSet<string> Keys, string? Error) _ReadLangKeys(string path)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            Walk(document.RootElement, "", keys);
            return (keys, null);
        }
        catch (JsonException ex)
        {
            return (keys, ex.Message);
        }
        catch (Exception ex)
        {
            return (keys, ex.Message);
        }
    }

    private static void Walk(JsonElement element, string prefix, HashSet<string> keys)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                    Walk(property.Value, prefix.Length == 0 ? property.Name : prefix + "." + property.Name, keys);
                break;
            case JsonValueKind.Array:
                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    Walk(item, $"{prefix}[{index}]", keys);
                    index++;
                }

                break;
            default:
                if (prefix.Length > 0) keys.Add(prefix);
                break;
        }
    }

    #endregion

    #region 材质预览

    private void BtnPreviewZip_Click(object sender, MouseButtonEventArgs e)
    {
        var path = PCL.Core.UI.SystemDialogs.SelectFile("资源包|*.zip", "选择要预览的资源包");
        if (string.IsNullOrWhiteSpace(path)) return;
        _ShowTextures(path, true);
    }

    private void BtnPreviewFolder_Click(object sender, MouseButtonEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "选择资源包文件夹" };
        if (dialog.ShowDialog() != true) return;
        _ShowTextures(dialog.FolderName, false);
    }

    /// <summary>
    ///     列出资源包内 textures 目录下的贴图并生成缩略图。
    /// </summary>
    private void _ShowTextures(string path, bool isZip)
    {
        PanTextures.Children.Clear();
        var previews = new List<(string Name, Func<System.IO.Stream> Open)>();

        try
        {
            if (isZip)
            {
                using var archive = ZipFile.OpenRead(path);
                foreach (var entry in archive.Entries)
                {
                    if (!entry.FullName.Contains("/textures/", StringComparison.OrdinalIgnoreCase) ||
                        !entry.FullName.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                        continue;
                    var name = Path.GetFileName(entry.FullName);
                    var copy = entry.FullName;
                    previews.Add((copy, () =>
                    {
                        using var source = ZipFile.OpenRead(path);
                        var item = source.GetEntry(copy);
                        var memory = new MemoryStream();
                        item?.Open().CopyTo(memory);
                        memory.Position = 0;
                        return memory;
                    }));
                    if (previews.Count >= 60) break;
                }
            }
            else
            {
                foreach (var file in Directory.EnumerateFiles(path, "*.png", SearchOption.AllDirectories).Take(400))
                {
                    if (!file.Replace('\\', '/').Contains("/textures/", StringComparison.OrdinalIgnoreCase)) continue;
                    var copy = file;
                    previews.Add((Path.GetRelativePath(path, file).Replace('\\', '/'), () => File.OpenRead(copy)));
                    if (previews.Count >= 60) break;
                }
            }
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Creator] 读取资源包贴图失败", ModBase.LogLevel.Msgbox, userSummary: "读取资源包贴图失败");
            return;
        }

        if (previews.Count == 0)
        {
            LabPreviewInfo.Text = "没有在该资源包中找到 textures 目录下的 PNG 贴图。";
            return;
        }

        LabPreviewInfo.Text = $"共显示 {previews.Count} 张贴图（最多 60 张），来自 {Path.GetFileName(path)}。";
        foreach (var (name, open) in previews)
        {
            try
            {
                using var stream = open();
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = stream;
                image.EndInit();
                image.Freeze();

                var panel = new StackPanel { Width = 72, Margin = new Thickness(0, 0, 8, 12) };
                panel.Children.Add(new System.Windows.Controls.Image
                {
                    Source = image,
                    Width = 48,
                    Height = 48,
                    Stretch = System.Windows.Media.Stretch.Uniform,
                    ToolTip = name
                });
                panel.Children.Add(new TextBlock
                {
                    Text = Path.GetFileName(name),
                    FontSize = 10,
                    Opacity = 0.65,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    ToolTip = name
                });
                PanTextures.Children.Add(panel);
            }
            catch (Exception)
            {
                // 单张贴图损坏时跳过
            }
        }
    }

    #endregion

    #region 命令生成

    private void _BuildCommandCombo()
    {
        foreach (var type in CommandTypes)
            ComboCmdType.Items.Add(new MyComboBoxItem { Content = type });
        ComboCmdType.SelectedIndex = 0;
        ComboCmdType.SelectionChanged += (_, _) =>
        {
            var suggested = ComboCmdType.SelectedIndex == 1 ? "minecraft:zombie" : "minecraft:stone";
            if (string.IsNullOrWhiteSpace(TextCmdId.Text) ||
                TextCmdId.Text!.StartsWith("minecraft:", StringComparison.Ordinal))
                TextCmdId.Text = suggested;
            TextCmdCount.IsEnabled = ComboCmdType.SelectedIndex == 0;
        };
    }

    private void BtnCmdGenerate_Click(object sender, MouseButtonEventArgs e)
    {
        var target = string.IsNullOrWhiteSpace(TextCmdTarget.Text) ? "@p" : TextCmdTarget.Text!.Trim();
        var id = TextCmdId.Text?.Trim() ?? "";
        var count = TextCmdCount.Text?.Trim() ?? "";
        var extra = TextCmdExtra.Text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(id))
        {
            HintService.Hint("请先填写物品或实体 ID。", HintType.Error);
            return;
        }

        _builtCommand = ComboCmdType.SelectedIndex switch
        {
            1 => $"/summon {id} ~ ~ ~" + (extra.StartsWith('{') ? extra : ""),
            2 => $"/tellraw {target} {{\"text\":\"{_Escape(string.IsNullOrWhiteSpace(extra) ? id : extra)}\"}}",
            _ => $"/give {target} {id}{(extra.StartsWith('{') ? extra : "")}" +
                 (string.IsNullOrWhiteSpace(count) ? "" : " " + count)
        };

        LabCmdResult.Text = _builtCommand;
        Clipboard.SetText(_builtCommand);
        HintService.Hint("命令已生成并复制到剪贴板。", HintType.Success);
    }

    private void BtnCmdCopy_Click(object sender, MouseButtonEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_builtCommand))
        {
            HintService.Hint("请先生成命令。", HintType.Error);
            return;
        }

        Clipboard.SetText(_builtCommand);
        HintService.Hint("命令已复制到剪贴板。", HintType.Success);
    }

    private static string _Escape(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"");

    #endregion

    #region 皮肤渲染

    private void BtnSkinPick_Click(object sender, MouseButtonEventArgs e)
    {
        var path = PCL.Core.UI.SystemDialogs.SelectFile("皮肤文件|*.png", "选择皮肤文件");
        if (string.IsNullOrWhiteSpace(path)) return;

        try
        {
            using var source = new Bitmap(path);
            if (source.Width != 64 || (source.Height != 64 && source.Height != 32))
            {
                HintService.Hint("皮肤尺寸不符合要求：应为 64×64 或 64×32。", HintType.Error);
                return;
            }

            _skinSource?.Dispose();
            _skinSource = new Bitmap(source);
            LabSkinInfo.Text = $"{Path.GetFileName(path)}（{source.Width}×{source.Height}）";
            _RefreshSkinPreview();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Creator] 读取皮肤失败", ModBase.LogLevel.Msgbox, userSummary: "读取皮肤失败");
        }
    }

    private void _RefreshSkinPreview()
    {
        if (_skinSource is null) return;
        _skinPreview?.Dispose();
        _skinPreview = _RenderSkin(_skinSource, Math.Clamp(SliderSkinScale.Value, 2, 32));
        ImgSkinPreview.Source = _ToBitmapSource(_skinPreview);
    }

    /// <summary>
    ///     渲染皮肤的正面立绘；64×32 皮肤缺失的左侧肢体由右侧镜像补齐。
    /// </summary>
    private static Bitmap _RenderSkin(Bitmap skin, int scale)
    {
        var modern = skin.Height >= 64;
        var canvas = new Bitmap(16 * scale, 32 * scale, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(canvas);
        graphics.Clear(Color.Transparent);
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        graphics.SmoothingMode = SmoothingMode.None;

        void Draw(Rectangle source, Rectangle destination) =>
            graphics.DrawImage(skin,
                new Rectangle(destination.X * scale, destination.Y * scale, destination.Width * scale,
                    destination.Height * scale), source, GraphicsUnit.Pixel);

        void DrawMirrored(Rectangle source, Rectangle destination)
        {
            using var part = skin.Clone(source, skin.PixelFormat);
            part.RotateFlip(RotateFlipType.RotateNoneFlipX);
            graphics.DrawImage(part,
                new Rectangle(destination.X * scale, destination.Y * scale, destination.Width * scale,
                    destination.Height * scale), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel);
        }

        Draw(new Rectangle(8, 8, 8, 8), new Rectangle(4, 0, 8, 8)); // 头部
        Draw(new Rectangle(20, 20, 8, 12), new Rectangle(4, 8, 8, 12)); // 身体
        Draw(new Rectangle(44, 20, 4, 12), new Rectangle(0, 8, 4, 12)); // 右手
        Draw(new Rectangle(4, 20, 4, 12), new Rectangle(4, 20, 4, 12)); // 右腿

        if (modern)
        {
            Draw(new Rectangle(36, 52, 4, 12), new Rectangle(12, 8, 4, 12)); // 左手
            Draw(new Rectangle(20, 52, 4, 12), new Rectangle(8, 20, 4, 12)); // 左腿
        }
        else
        {
            DrawMirrored(new Rectangle(44, 20, 4, 12), new Rectangle(12, 8, 4, 12));
            DrawMirrored(new Rectangle(4, 20, 4, 12), new Rectangle(8, 20, 4, 12));
        }

        return canvas;
    }

    private void BtnSkinSave_Click(object sender, MouseButtonEventArgs e)
    {
        if (_skinPreview is null)
        {
            HintService.Hint("请先选择皮肤并预览。", HintType.Error);
            return;
        }

        try
        {
            Directory.CreateDirectory(SkinOutputRoot);
            var file = SkinOutputRoot + "skin-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".png";
            _skinPreview.Save(file, ImageFormat.Png);
            if (ModMain.MyMsgBox($"立绘已导出：\n{file}", "导出完成", "打开文件夹", "关闭") == 1)
                ModBase.OpenExplorer(SkinOutputRoot);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Creator] 导出皮肤立绘失败", ModBase.LogLevel.Msgbox, userSummary: "导出皮肤立绘失败");
        }
    }

    /// <summary>
    ///     把头部（含第二层叠加）放大导出为头像。
    /// </summary>
    private void BtnSkinAvatar_Click(object sender, MouseButtonEventArgs e)
    {
        if (_skinSource is null)
        {
            HintService.Hint("请先选择皮肤文件。", HintType.Error);
            return;
        }

        try
        {
            Directory.CreateDirectory(SkinOutputRoot);
            const int scale = 16;
            using var avatar = new Bitmap(8 * scale, 8 * scale, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(avatar))
            {
                graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                graphics.PixelOffsetMode = PixelOffsetMode.Half;
                graphics.DrawImage(_skinSource, new Rectangle(0, 0, 8 * scale, 8 * scale),
                    new Rectangle(8, 8, 8, 8), GraphicsUnit.Pixel);
                if (_skinSource.Height >= 64)
                    graphics.DrawImage(_skinSource, new Rectangle(0, 0, 8 * scale, 8 * scale),
                        new Rectangle(40, 8, 8, 8), GraphicsUnit.Pixel);
            }

            var file = SkinOutputRoot + "avatar-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".png";
            avatar.Save(file, ImageFormat.Png);
            if (ModMain.MyMsgBox($"头像已导出：\n{file}", "导出完成", "打开文件夹", "关闭") == 1)
                ModBase.OpenExplorer(SkinOutputRoot);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Creator] 导出头像失败", ModBase.LogLevel.Msgbox, userSummary: "导出头像失败");
        }
    }

    /// <summary>
    ///     检查皮肤文件的基本情况：尺寸、第二层、透明像素比例。
    /// </summary>
    private void BtnSkinCheck_Click(object sender, MouseButtonEventArgs e)
    {
        if (_skinSource is null)
        {
            HintService.Hint("请先选择皮肤文件。", HintType.Error);
            return;
        }

        try
        {
            var builder = new StringBuilder();
            builder.AppendLine($"尺寸：{_skinSource.Width}×{_skinSource.Height}" +
                               (_skinSource.Height >= 64 ? "（现代皮肤，含第二层与左右肢体）" : "（旧版皮肤，无第二层）"));

            long transparent = 0;
            long total = 0;
            for (var y = 0; y < _skinSource.Height; y++)
            for (var x = 0; x < _skinSource.Width; x++)
            {
                total++;
                if (_skinSource.GetPixel(x, y).A < 255) transparent++;
            }

            var ratio = total == 0 ? 0 : transparent / (double)total;
            builder.AppendLine($"透明像素：{ratio:P1}（透明区域用于帽子、外套等第二层）");
            builder.AppendLine(ratio > 0.7
                ? "透明比例偏高，如果游戏里看起来缺块，检查是否把第二层当成了本体。"
                : "透明比例正常。");
            builder.AppendLine("提示：披风不在皮肤文件里，需要单独上传到正版档案。");

            LabSkinInfo.Text = builder.ToString();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Creator] 检查皮肤失败", ModBase.LogLevel.Debug);
            LabSkinInfo.Text = "检查失败，请查看日志。";
        }
    }

    private static BitmapSource _ToBitmapSource(Bitmap bitmap)
    {
        using var memory = new MemoryStream();
        bitmap.Save(memory, ImageFormat.Png);
        memory.Position = 0;
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = memory;
        image.EndInit();
        image.Freeze();
        return image;
    }

    #endregion

    #region 格式化代码

    private void _BuildColorChips()
    {
        foreach (var (label, code, color) in ColorCodes)
            PanColorChips.Children.Add(_CreateChip($"{label} {code}", code, color));
    }

    private void _BuildStyleChips()
    {
        foreach (var (label, code) in StyleCodes)
            PanStyleChips.Children.Add(_CreateChip($"{label} {code}", code, Color.FromArgb(120, 120, 120)));
    }

    /// <summary>
    ///     构造与原版一致的按钮：左侧小色块 + 标准 MyButton。
    /// </summary>
    private FrameworkElement _CreateChip(string text, string code, Color color)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 0, 15, 15)
        };
        panel.Children.Add(new Border
        {
            Width = 14,
            Height = 14,
            CornerRadius = new CornerRadius(3),
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(color.R, color.G, color.B))
        });

        var button = new MyButton
        {
                Height = 35, MinWidth = 140, Padding = new Thickness(13, 0, 13, 0),
            Text = text,
            Margin = new Thickness(0)
        };
        button.Click += (_, _) =>
        {
            Clipboard.SetText(code);
            HintService.Hint($"已复制 {code}", HintType.Success);
        };
        panel.Children.Add(button);
        return panel;
    }

    #endregion
}
