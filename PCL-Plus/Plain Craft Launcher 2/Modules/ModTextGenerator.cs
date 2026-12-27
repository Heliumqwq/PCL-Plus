using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Media;

namespace PCL;

/// <summary>文字生成器的输出语法。</summary>
public enum TextGenSyntax
{
    /// <summary>原版 1.16+ 十六进制：§x§R§R§G§G§B§B，聊天框直接可用。</summary>
    VanillaHex = 0,

    /// <summary>扩展简写：§#RRGGBB，部分服务端插件支持。</summary>
    ShortHex = 1,

    /// <summary>聊天插件常用：&amp;x&amp;R&amp;R&amp;G&amp;G&amp;B&amp;B。</summary>
    AmpHex = 2,

    /// <summary>经典 16 色：§0 – §f，兼容性最高但只有 16 种颜色。</summary>
    Classic16 = 3,

    /// <summary>JSON 文本组件：tellraw / title / 自定义物品名可直接使用。</summary>
    Json = 4
}

/// <summary>可预览的一个字符（代理对会作为一个整体处理）。</summary>
public sealed record TextGenUnit(string Text, Color? Color, bool Bold, bool Italic, bool Underline,
    bool Strikethrough, bool Obfuscated, bool IsNewLine)
{
    public bool IsVisible => !IsNewLine && !string.IsNullOrWhiteSpace(Text);
}

/// <summary>文字生成参数。</summary>
public sealed record TextGenOptions
{
    public string Text { get; init; } = "";
    public IReadOnlyList<Color> Colors { get; init; } = [];
    public bool Bold { get; init; }
    public bool Italic { get; init; }
    public bool Underline { get; init; }
    public bool Strikethrough { get; init; }
    public bool Obfuscated { get; init; }
    public TextGenSyntax Syntax { get; init; }
    public int CharacterSpacing { get; init; }
}

/// <summary>生成结果：可直接复制的文本 + 用于原生预览的逐字符信息。</summary>
public sealed record TextGenResult(string Output, IReadOnlyList<TextGenUnit> Units, int VisibleCount,
    string Notice, string PlainText)
{
    public int OutputLength => Output.Length;
}

/// <summary>
///     Minecraft 文字生成器核心：按可见字符做等距线性渐变插值，输出多种可粘贴的颜色代码格式，
///     同时保留逐字符颜色与格式信息供 WPF 原生预览使用。空白字符不着色也不消耗渐变进度。
/// </summary>
public static class ModTextGenerator
{
    /// <summary>预设配色（名称 → 颜色停靠点）。</summary>
    public static IReadOnlyList<(string Name, string[] Colors)> Presets { get; } =
    [
        ("彩虹", ["#FF5555", "#FFAA00", "#FFFF55", "#55FF55", "#55FFFF", "#5555FF", "#FF55FF"]),
        ("火焰", ["#FFFF55", "#FFAA00", "#FF5555", "#AA0000"]),
        ("冰霜", ["#FFFFFF", "#AAEEFF", "#55AAFF", "#2255AA"]),
        ("紫绿", ["#A855F7", "#22C55E"]),
        ("粉白", ["#FF69B4", "#FFFFFF"]),
        ("黄金", ["#FFFF55", "#FFAA00", "#FF8800"])
    ];

    private static readonly (char Code, Color Color)[] ClassicColors =
    [
        ('0', Color.FromRgb(0x00, 0x00, 0x00)), ('1', Color.FromRgb(0x00, 0x00, 0xAA)),
        ('2', Color.FromRgb(0x00, 0xAA, 0x00)), ('3', Color.FromRgb(0x00, 0xAA, 0xAA)),
        ('4', Color.FromRgb(0xAA, 0x00, 0x00)), ('5', Color.FromRgb(0xAA, 0x00, 0xAA)),
        ('6', Color.FromRgb(0xAA, 0xAA, 0x00)), ('7', Color.FromRgb(0xAA, 0xAA, 0xAA)),
        ('8', Color.FromRgb(0x55, 0x55, 0x55)), ('9', Color.FromRgb(0x55, 0x55, 0xFF)),
        ('a', Color.FromRgb(0x55, 0xFF, 0x55)), ('b', Color.FromRgb(0x55, 0xFF, 0xFF)),
        ('c', Color.FromRgb(0xFF, 0x55, 0x55)), ('d', Color.FromRgb(0xFF, 0x55, 0xFF)),
        ('e', Color.FromRgb(0xFF, 0xFF, 0x55)), ('f', Color.FromRgb(0xFF, 0xFF, 0xFF))
    ];

    /// <summary>解析 #RGB / RGB / #RRGGBB / RRGGBB，忽略大小写与前后空白。</summary>
    public static bool TryParseColor(string? input, out Color color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(input)) return false;
        var hex = input.Trim().TrimStart('#');
        if (hex.Length == 3)
            hex = string.Concat(hex.Select(c => $"{c}{c}"));
        if (hex.Length != 6) return false;
        if (!int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value)) return false;
        color = Color.FromRgb((byte)((value >> 16) & 0xFF), (byte)((value >> 8) & 0xFF), (byte)(value & 0xFF));
        return true;
    }

    public static string ToHex(Color color) =>
        "#" + color.R.ToString("X2", CultureInfo.InvariantCulture) +
        color.G.ToString("X2", CultureInfo.InvariantCulture) +
        color.B.ToString("X2", CultureInfo.InvariantCulture);

    /// <summary>按原版渲染规则计算同色相、同饱和度、亮度 = 最大通道 / 4 的阴影色，仅用于预览。</summary>
    public static Color GetShadowColor(Color color)
    {
        var r = color.R / 255d;
        var g = color.G / 255d;
        var b = color.B / 255d;
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var delta = max - min;
        var l = max / 4d;
        double s = max <= 0 || delta <= 0 ? 0 : delta / max;
        double h;
        if (delta <= 0) h = 0;
        else if (max == r) h = 60 * (((g - b) / delta) % 6);
        else if (max == g) h = 60 * ((b - r) / delta + 2);
        else h = 60 * ((r - g) / delta + 4);
        if (h < 0) h += 360;

        var c = (1 - Math.Abs(2 * l - 1)) * s;
        var x = c * (1 - Math.Abs((h / 60) % 2 - 1));
        var m = l - c / 2;
        double rr = 0, gg = 0, bb = 0;
        if (h < 60) (rr, gg, bb) = (c, x, 0);
        else if (h < 120) (rr, gg, bb) = (x, c, 0);
        else if (h < 180) (rr, gg, bb) = (0, c, x);
        else if (h < 240) (rr, gg, bb) = (0, x, c);
        else if (h < 300) (rr, gg, bb) = (x, 0, c);
        else (rr, gg, bb) = (c, 0, x);
        return Color.FromRgb((byte)Math.Round((rr + m) * 255), (byte)Math.Round((gg + m) * 255),
            (byte)Math.Round((bb + m) * 255));
    }

    public static TextGenResult Generate(TextGenOptions options)
    {
        var stops = options.Colors.Where(c => c.A > 0).ToList();
        var units = _SplitToUnits(options.Text ?? "", options);
        var visibleCount = units.Count(u => u.IsVisible);
        var colored = _AssignColors(units, stops);

        var notice = options.Syntax switch
        {
            TextGenSyntax.VanillaHex => "原版 1.16+ 十六进制格式，聊天框、告示牌（部分服务端）与命令可直接粘贴。",
            TextGenSyntax.ShortHex => "§#RRGGBB 简写需要服务端或资源包支持；原版聊天框可能只显示字符。建议优先选「原版十六进制」。",
            TextGenSyntax.AmpHex => "&x&R&R&G&G&B&B 常用于聊天插件、MOTD 与部分告示牌插件；原版不会把 & 当作颜色符号。",
            TextGenSyntax.Classic16 => "仅使用原版 16 色，兼容性最高；渐变会被量化到最接近的颜色。",
            _ => "JSON 文本组件适用于 tellraw、title、物品名与数据包；不能直接粘贴进普通聊天框。"
        };
        if (stops.Count == 0) notice += "　（未填写有效颜色，输出为无颜色文本）";

        var output = options.Syntax == TextGenSyntax.Json
            ? _BuildJson(colored, options)
            : _BuildCodes(colored, options);
        return new TextGenResult(output, colored, visibleCount, notice, options.Text ?? "");
    }

    private static List<TextGenUnit> _SplitToUnits(string text, TextGenOptions options)
    {
        var result = new List<TextGenUnit>();
        var normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
        foreach (var rune in normalized.EnumerateRunes())
        {
            if (rune.Value == '\n')
            {
                result.Add(new TextGenUnit("\n", null, false, false, false, false, false, true));
                continue;
            }

            var s = rune.ToString();
            result.Add(new TextGenUnit(s, null, options.Bold, options.Italic, options.Underline,
                options.Strikethrough, options.Obfuscated, false));
        }

        return result;
    }

    private static List<TextGenUnit> _AssignColors(List<TextGenUnit> units, IReadOnlyList<Color> stops)
    {
        if (stops.Count == 0) return units;
        var visible = units.Where(u => u.IsVisible).ToList();
        var n = visible.Count;
        if (n == 0) return units;

        for (var i = 0; i < n; i++)
        {
            Color color;
            if (stops.Count == 1 || n == 1)
            {
                color = stops[0];
            }
            else
            {
                var t = i / (double)(n - 1) * (stops.Count - 1);
                var index = Math.Min(stops.Count - 2, (int)Math.Floor(t));
                var frac = t - index;
                var a = stops[index];
                var b = stops[index + 1];
                color = Color.FromArgb(255,
                    (byte)Math.Round(a.R + (b.R - a.R) * frac),
                    (byte)Math.Round(a.G + (b.G - a.G) * frac),
                    (byte)Math.Round(a.B + (b.B - a.B) * frac));
            }

            var target = visible[i];
            var idx = units.FindIndex(u => ReferenceEquals(u, target));
            if (idx >= 0) units[idx] = target with { Color = color };
        }

        return units;
    }

    private static string _BuildCodes(IReadOnlyList<TextGenUnit> units, TextGenOptions options)
    {
        var sb = new StringBuilder();
        var spacing = Math.Clamp(options.CharacterSpacing, 0, 4);
        var visibleTotal = units.Count(u => u.IsVisible);
        var visibleIndex = 0;
        foreach (var unit in units)
        {
            if (unit.IsNewLine)
            {
                sb.Append('\n');
                continue;
            }

            if (!unit.IsVisible || unit.Color is null)
            {
                sb.Append(unit.Text);
                continue;
            }

            var color = unit.Color.Value;
            switch (options.Syntax)
            {
                case TextGenSyntax.VanillaHex:
                    sb.Append('§').Append('x');
                    foreach (var ch in ToHex(color)[1..]) sb.Append('§').Append(ch);
                    break;
                case TextGenSyntax.ShortHex:
                    sb.Append('§').Append(ToHex(color));
                    break;
                case TextGenSyntax.AmpHex:
                    sb.Append("&x");
                    foreach (var ch in ToHex(color)[1..]) sb.Append('&').Append(ch);
                    break;
                case TextGenSyntax.Classic16:
                    sb.Append('§').Append(_NearestClassic(color));
                    break;
            }

            sb.Append(_FormatCodes(unit, options.Syntax == TextGenSyntax.AmpHex ? '&' : '§'));
            sb.Append(unit.Text);
            if (spacing > 0 && ++visibleIndex < visibleTotal)
                sb.Append(' ', spacing);
        }

        return sb.ToString();
    }

    private static string _BuildJson(IReadOnlyList<TextGenUnit> units, TextGenOptions options)
    {
        var parts = new List<string>();
        var spacing = Math.Clamp(options.CharacterSpacing, 0, 4);
        var visible = units.Count(u => u.IsVisible);
        var index = 0;
        foreach (var unit in units)
        {
            if (unit.IsNewLine)
            {
                parts.Add("{\"text\":\"\\n\"}");
                continue;
            }

            if (!unit.IsVisible || unit.Color is null)
            {
                parts.Add("{\"text\":\"" + _EscapeJson(unit.Text) + "\"}");
                continue;
            }

            var sb = new StringBuilder();
            sb.Append("{\"text\":\"").Append(_EscapeJson(unit.Text)).Append("\",\"color\":\"")
                .Append(ToHex(unit.Color.Value)).Append('"');
            if (unit.Bold) sb.Append(",\"bold\":true");
            if (unit.Italic) sb.Append(",\"italic\":true");
            if (unit.Underline) sb.Append(",\"underlined\":true");
            if (unit.Strikethrough) sb.Append(",\"strikethrough\":true");
            if (unit.Obfuscated) sb.Append(",\"obfuscated\":true");
            sb.Append('}');
            parts.Add(sb.ToString());
            if (spacing > 0 && ++index < visible)
                parts.Add("{\"text\":\"" + new string(' ', spacing) + "\"}");
        }

        return "[" + string.Join(",", parts) + "]";
    }

    private static string _EscapeJson(string text)
    {
        var sb = new StringBuilder();
        foreach (var ch in text)
        {
            switch (ch)
            {
                case '\\': sb.Append("\\\\"); break;
                case '"': sb.Append("\\\""); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (ch < 0x20) sb.Append("\\u").Append(((int)ch).ToString("X4"));
                    else sb.Append(ch);
                    break;
            }
        }

        return sb.ToString();
    }

    private static string _FormatCodes(TextGenUnit unit, char control)
    {
        var sb = new StringBuilder();
        if (unit.Bold) sb.Append(control).Append('l');
        if (unit.Italic) sb.Append(control).Append('o');
        if (unit.Underline) sb.Append(control).Append('n');
        if (unit.Strikethrough) sb.Append(control).Append('m');
        if (unit.Obfuscated) sb.Append(control).Append('k');
        return sb.ToString();
    }

    private static char _NearestClassic(Color color)
    {
        var best = ClassicColors[0];
        var bestDistance = double.MaxValue;
        foreach (var candidate in ClassicColors)
        {
            var dr = candidate.Color.R - color.R;
            var dg = candidate.Color.G - color.G;
            var db = candidate.Color.B - color.B;
            var distance = dr * dr * 0.30 + dg * dg * 0.59 + db * db * 0.11;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = candidate;
            }
        }

        return best.Code;
    }
}
