using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace PCL;

/// <summary>
///     Minecraft 文字生成+：渐变色、格式开关、多种输出语法、原生预览与一键复制。
/// </summary>
public partial class PageToolsTextGen
{
    private bool _init;
    private TextGenResult _result = new("", [], 0, "", "");

    private static readonly string[] SyntaxLabels =
    [
        "原版十六进制（§x§R§R§G§G§B§B，聊天框直接可用）",
        "简写十六进制（§#RRGGBB，需服务端支持）",
        "插件格式（&x&R&R&G&G&B&B，聊天插件 / MOTD 常用）",
        "经典 16 色（§0 – §f，兼容性最高）",
        "JSON 文本组件（tellraw / 物品名 / 数据包）"
    ];

    private static readonly string[] SpacingLabels = ["无间距", "1 个空格", "2 个空格", "3 个空格", "4 个空格"];

    public PageToolsTextGen()
    {
        InitializeComponent();

        foreach (var label in SyntaxLabels)
            ComboSyntax.Items.Add(new MyComboBoxItem { Content = label });
        ComboSyntax.SelectedIndex = 0;
        foreach (var label in SpacingLabels)
            ComboSpacing.Items.Add(new MyComboBoxItem { Content = label });
        ComboSpacing.SelectedIndex = 0;

        _init = true;
        TextInput.TextChanged += (_, _) => Refresh();
        TextColorStart.TextChanged += (_, _) => Refresh();
        TextColorMiddle.TextChanged += (_, _) => Refresh();
        TextColorEnd.TextChanged += (_, _) => Refresh();
        ComboSyntax.SelectionChanged += (_, _) => Refresh();
        ComboSpacing.SelectionChanged += (_, _) => Refresh();
        Refresh();
    }

    private void Setting_Change(object sender, bool user) => Refresh();

    private void Refresh()
    {
        if (!_init) return;
        TextColorMiddle.IsEnabled = CheckMiddle.Checked == true;
        _UpdateSwatch(SwatchStart, TextColorStart.Text, Color.FromRgb(0xFF, 0x55, 0x55));
        _UpdateSwatch(SwatchEnd, TextColorEnd.Text, Color.FromRgb(0x55, 0x55, 0xFF));
        _UpdateSwatch(SwatchMiddle, CheckMiddle.Checked == true ? TextColorMiddle.Text : "",
            Color.FromRgb(0xFF, 0xFF, 0x55), CheckMiddle.Checked != true);

        var colors = new List<Color>();
        if (TryParseColorStrict(TextColorStart.Text, out var start)) colors.Add(start);
        if (CheckMiddle.Checked == true && TryParseColorStrict(TextColorMiddle.Text, out var middle)) colors.Add(middle);
        if (TryParseColorStrict(TextColorEnd.Text, out var end)) colors.Add(end);

        var options = new TextGenOptions
        {
            Text = TextInput.Text ?? "",
            Colors = colors,
            Bold = CheckBold.Checked == true,
            Italic = CheckItalic.Checked == true,
            Underline = CheckUnderline.Checked == true,
            Strikethrough = CheckStrike.Checked == true,
            Obfuscated = CheckObfuscated.Checked == true,
            Syntax = (TextGenSyntax)Math.Clamp(ComboSyntax.SelectedIndex, 0, 4),
            CharacterSpacing = Math.Clamp(ComboSpacing.SelectedIndex, 0, 4)
        };
        _result = ModTextGenerator.Generate(options);

        TextOutput.Text = _result.Output;
        LabStats.Text = $"可见字符 {_result.VisibleCount} 个 · 输出 {_result.OutputLength} 字符 · 格式：{SyntaxLabels[(int)options.Syntax].Split('（')[0]}";
        LabNotice.Text = _result.Notice;
        _RenderPreview(_result);
    }

    private static bool TryParseColorStrict(string? text, out Color color) =>
        ModTextGenerator.TryParseColor(text, out color);

    private void _UpdateSwatch(Border swatch, string? text, Color fallback, bool dim = false)
    {
        var ok = ModTextGenerator.TryParseColor(text, out var color);
        swatch.Background = new SolidColorBrush(ok ? color : fallback);
        swatch.BorderBrush = new SolidColorBrush(Color.FromArgb((byte)(dim ? 60 : 150), 160, 160, 170));
        swatch.Opacity = dim ? 0.4 : 1;
        swatch.ToolTip = ok ? ModTextGenerator.ToHex(color) : "颜色格式无效，使用默认值预览";
    }

    private void _RenderPreview(TextGenResult result)
    {
        TextPreview.Inlines.Clear();
        TextShadowPreview.Inlines.Clear();
        foreach (var unit in result.Units)
        {
            var color = unit.Color ?? Color.FromRgb(220, 220, 220);
            var shadow = ModTextGenerator.GetShadowColor(color);
            TextPreview.Inlines.Add(_MakeRun(unit, color, false));
            TextShadowPreview.Inlines.Add(_MakeRun(unit, shadow, true));
        }
    }

    private static Run _MakeRun(TextGenUnit unit, Color color, bool shadow)
    {
        var run = new Run(unit.Text)
        {
            Foreground = new SolidColorBrush(color)
        };
        if (!shadow)
        {
            if (unit.Bold) run.FontWeight = FontWeights.Bold;
            if (unit.Italic) run.FontStyle = FontStyles.Italic;
            if (unit.Underline) run.TextDecorations.Add(TextDecorations.Underline);
            if (unit.Strikethrough) run.TextDecorations.Add(TextDecorations.Strikethrough);
            if (unit.Obfuscated) run.FontFamily = new FontFamily("Consolas");
        }

        return run;
    }

    private void BtnPreset_Click(object sender, MouseButtonEventArgs e)
    {
        var name = (sender as MyButton)?.Tag?.ToString();
        var preset = ModTextGenerator.Presets.FirstOrDefault(p => p.Name == name);
        if (preset.Name is null) return;
        _init = false;
        TextColorStart.Text = preset.Colors[0];
        if (preset.Colors.Length > 2)
        {
            CheckMiddle.Checked = true;
            TextColorMiddle.Text = preset.Colors[preset.Colors.Length / 2];
            TextColorEnd.Text = preset.Colors[^1];
        }
        else
        {
            CheckMiddle.Checked = false;
            TextColorEnd.Text = preset.Colors[^1];
        }

        _init = true;
        Refresh();
    }

    private void BtnRandom_Click(object sender, MouseButtonEventArgs e)
    {
        static string RandomColor()
        {
            var bytes = new byte[3];
            Random.Shared.NextBytes(bytes);
            // 限制亮度范围，避免生成接近纯黑或纯白的颜色
            for (var i = 0; i < 3; i++) bytes[i] = (byte)(80 + bytes[i] % 176);
            return "#" + bytes[0].ToString("X2") + bytes[1].ToString("X2") + bytes[2].ToString("X2");
        }

        _init = false;
        TextColorStart.Text = RandomColor();
        TextColorEnd.Text = RandomColor();
        CheckMiddle.Checked = Random.Shared.Next(2) == 0;
        if (CheckMiddle.Checked == true) TextColorMiddle.Text = RandomColor();
        _init = true;
        Refresh();
    }

    private void BtnCopy_Click(object sender, MouseButtonEventArgs e)
    {
        if (string.IsNullOrEmpty(_result.Output))
        {
            HintService.Hint("没有可复制的内容，请先输入文字。", HintType.Info);
            return;
        }

        try
        {
            Clipboard.SetText(_result.Output);
            HintService.Hint($"已复制 {_result.OutputLength} 个字符，粘贴到 Minecraft 即可使用。", HintType.Success);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[TextGen] 复制失败", ModBase.LogLevel.Debug);
            HintService.Hint("复制到剪贴板失败，请手动选中结果框中的内容复制。", HintType.Error);
        }
    }

    private void BtnCopyPlain_Click(object sender, MouseButtonEventArgs e)
    {
        if (string.IsNullOrEmpty(_result.PlainText))
        {
            HintService.Hint("没有可复制的内容，请先输入文字。", HintType.Info);
            return;
        }

        try
        {
            Clipboard.SetText(_result.PlainText);
            HintService.Hint("已复制原始文字（不含颜色代码）。", HintType.Success);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[TextGen] 复制纯文本失败", ModBase.LogLevel.Debug);
            HintService.Hint("复制到剪贴板失败，请手动选中输入框中的内容复制。", HintType.Error);
        }
    }

    private void BtnClear_Click(object sender, MouseButtonEventArgs e)
    {
        _init = false;
        TextInput.Text = "";
        _init = true;
        Refresh();
    }
}
