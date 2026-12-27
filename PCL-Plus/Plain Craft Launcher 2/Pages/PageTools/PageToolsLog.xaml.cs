using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace PCL;

/// <summary>
///     游戏日志查看：读取实例日志/崩溃报告，内置翻译与常见日志释义。
/// </summary>
public partial class PageToolsLog
{
    private readonly List<(string Label, string Path)> _files = [];
    private bool _init;
    private bool _refreshing;
    private string _instanceIndie = "";
    private string _loadedPath = "";
    private string[] _originalLines = [];
    private string[]? _translatedLines;
    private bool _showTranslation;
    private int _loadVersion;
    private bool _truncated;
    private bool _capped;
    private int _loadCount;

    private static readonly Regex ErrorLineRegex = new(
        @"\b(?:ERROR|FATAL|WARN|WARNING|SEVERE)\b|Exception|Caused by:|Crash report|Mixin apply failed|错误|异常",
        RegexOptions.Compiled);

    public PageToolsLog()
    {
        InitializeComponent();
        _init = true;
        ComboLogFile.SelectionChanged += (_, _) =>
        {
            if (!_init || _refreshing) return;
            var index = ComboLogFile.SelectedIndex;
            if (index >= 0 && index < _files.Count) _ = _LoadFileAsync(_files[index].Path);
        };
        PageEnter += () =>
        {
            _RefreshFiles();
            var index = ComboLogFile.SelectedIndex;
            if (index >= 0 && index < _files.Count && _files[index].Path != _loadedPath)
                _ = _LoadFileAsync(_files[index].Path);
            else if (_files.Count == 0 && ModInstanceList.McMcInstanceSelected is not null)
            {
                _originalLines = [];
                _translatedLines = null;
                ApplyEmpty("该实例还没有日志。启动一次游戏后，logs 目录会自动生成 latest.log。");
            }
        };
    }

    private void ApplyEmpty(string message)
    {
        TextLog.Text = "";
        LabLogInfo.Text = message;
        LabExplain.Text = "没有可分析的日志。";
        _loadedPath = "";
    }

    private void _RefreshFiles()
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        var previous = _loadedPath;
        _refreshing = true;
        ComboLogFile.Items.Clear();
        _files.Clear();

        if (instance is null)
        {
            _refreshing = false;
            LabInstance.Text = "当前未选择实例，请先在启动页选择要查看日志的实例。";
            BtnTranslate.IsEnabled = false;
            return;
        }

        var indie = instance.PathIndie;
        var instanceChanged = indie != _instanceIndie;
        _instanceIndie = indie;
        LabInstance.Text = $"当前实例：{instance.Name}　日志目录：{indie}logs";
        var candidates = new List<(string Path, string Label, int Priority, DateTime Time)>();
        var logs = Path.Combine(indie, "logs");
        if (Directory.Exists(logs))
        {
            try
            {
                foreach (var file in Directory.GetFiles(logs, "*.log"))
                    candidates.Add((file, Path.GetFileName(file), Path.GetFileName(file).Equals("latest.log", StringComparison.OrdinalIgnoreCase) ? 0 : 1, File.GetLastWriteTime(file)));
                foreach (var file in Directory.GetFiles(logs, "*.log.gz"))
                    candidates.Add((file, Path.GetFileName(file), 2, File.GetLastWriteTime(file)));
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[LogView] 枚举日志失败", ModBase.LogLevel.Debug);
            }
        }

        var crashes = Path.Combine(indie, "crash-reports");
        if (Directory.Exists(crashes))
        {
            try
            {
                foreach (var file in Directory.GetFiles(crashes, "*.txt"))
                    candidates.Add((file, "崩溃报告 / " + Path.GetFileName(file), 3, File.GetLastWriteTime(file)));
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[LogView] 枚举崩溃报告失败", ModBase.LogLevel.Debug);
            }
        }

        foreach (var item in candidates.OrderBy(c => c.Priority).ThenByDescending(c => c.Time))
        {
            _files.Add((item.Label, item.Path));
            ComboLogFile.Items.Add(new MyComboBoxItem { Content = item.Label });
        }

        var selected = -1;
        if (!instanceChanged && !string.IsNullOrEmpty(previous))
            selected = _files.FindIndex(f => f.Path.Equals(previous, StringComparison.OrdinalIgnoreCase));
        if (selected < 0) selected = _files.Count > 0 ? 0 : -1;
        if (selected >= 0) ComboLogFile.SelectedIndex = selected;
        _refreshing = false;
        BtnTranslate.IsEnabled = _files.Count > 0;
    }

    private async void BtnRefresh_Click(object sender, MouseButtonEventArgs e)
    {
        _RefreshFiles();
        var index = ComboLogFile.SelectedIndex;
        if (index >= 0 && index < _files.Count) await _LoadFileAsync(_files[index].Path);
    }

    private async void BtnLoad_Click(object sender, MouseButtonEventArgs e)
    {
        var index = ComboLogFile.SelectedIndex;
        if (index < 0 || index >= _files.Count) return;
        await _LoadFileAsync(_files[index].Path);
    }

    private static (string[] Lines, bool Truncated, bool Capped, int TotalLines) _ReadLogFile(string path)
    {
        string text;
        if (path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
        {
            using var file = File.OpenRead(path);
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var reader = new StreamReader(gzip, Encoding.UTF8, true);
            text = reader.ReadToEnd();
        }
        else
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream, Encoding.UTF8, true);
            text = reader.ReadToEnd();
        }

        var truncated = false;
        const int maxChars = 1_500_000;
        if (text.Length > maxChars)
        {
            text = text[^maxChars..];
            var nl = text.IndexOf('\n');
            if (nl >= 0) text = text[(nl + 1)..];
            truncated = true;
        }

        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var total = lines.Length;
        const int maxLines = 5000;
        var capped = false;
        if (lines.Length > maxLines)
        {
            lines = lines[^maxLines..];
            capped = true;
        }

        return (lines, truncated, capped, total);
    }

    private async Task _LoadFileAsync(string path)
    {
        var version = ++_loadVersion;
        _loadedPath = path;
        _translatedLines = null;
        _showTranslation = false;
        BtnTranslate.Text = "翻译日志";
        BtnTranslate.ColorType = MyButton.ColorState.Highlight;
        BtnTranslate.IsEnabled = false;
        LabLogInfo.Text = "正在读取日志……";
        TextLog.Text = "";

        try
        {
            var read = await Task.Run(() => _ReadLogFile(path));
            if (version != _loadVersion) return;
            _originalLines = read.Lines;
            _truncated = read.Truncated;
            _capped = read.Capped;
            _loadCount = read.TotalLines;
            var hits = ModLogTranslator.ExplainLog(_originalLines);
            _ApplyExplain(hits);
            ApplyDisplay();
            BtnTranslate.IsEnabled = true;
        }
        catch (Exception ex)
        {
            if (version != _loadVersion) return;
            ModBase.Log(ex, "[LogView] 读取日志失败", ModBase.LogLevel.Debug);
            _originalLines = [];
            TextLog.Text = "";
            LabLogInfo.Text = "读取日志失败：" + ex.Message;
            LabExplain.Text = "无法分析该文件：" + ex.Message;
            BtnTranslate.IsEnabled = false;
        }
    }

    private void _ApplyExplain(List<LogExplanationHit> hits)
    {
        if (_originalLines.Length == 0)
        {
            LabExplain.Text = "日志文件为空，没有可解释的内容。";
            return;
        }

        if (hits.Count == 0)
        {
            LabExplain.Text = "当前日志没有命中常见错误关键词，通常是正常日志。\n\n" +
                              "如果游戏仍然崩溃或卡住，请翻到日志末尾查看第一个 Caused by 与异常堆栈，或到「实例工具 → 崩溃报告」读取 crash-reports 里的摘要。";
            return;
        }

        var sb = new StringBuilder();
        foreach (var hit in hits.Take(10))
        {
            sb.AppendLine($"● {hit.Explanation.Title}（命中 {hit.Count} 次）");
            sb.AppendLine($"含义：{hit.Explanation.Meaning}");
            sb.AppendLine($"建议：{hit.Explanation.Suggestion}");
            sb.AppendLine($"示例：{hit.Example}");
            sb.AppendLine();
        }

        if (hits.Count > 10)
            sb.AppendLine($"……另有 {hits.Count - 10} 类常见问题未在此展开。");
        sb.Append("提示：同一行只归入最具体的一条解释；释义基于内置规则，仅依据日志关键字判断，供排查参考。");
        LabExplain.Text = sb.ToString();
    }

    private bool _IsErrorLine(string line) => ErrorLineRegex.IsMatch(line);

    private List<string> _BuildVisibleLines(out int errorCount)
    {
        var showTranslation = _showTranslation && _translatedLines is not null && _translatedLines.Length == _originalLines.Length;
        var source = showTranslation ? _translatedLines! : _originalLines;
        var errorsOnly = CheckErrorsOnly.Checked == true;
        var result = new List<string>();
        errorCount = 0;
        var inErrorBlock = false;
        for (var i = 0; i < _originalLines.Length; i++)
        {
            var original = _originalLines[i];
            var isError = _IsErrorLine(original);
            if (isError) errorCount++;
            if (!errorsOnly)
            {
                result.Add(source[i]);
                continue;
            }

            var trimmed = original.TrimStart();
            var isContinuation = trimmed.StartsWith("at ", StringComparison.Ordinal) ||
                                 trimmed.StartsWith("Caused by:", StringComparison.Ordinal) ||
                                 trimmed.StartsWith("... ", StringComparison.Ordinal) ||
                                 trimmed.StartsWith("Suppressed:", StringComparison.Ordinal) ||
                                 trimmed.StartsWith("More details", StringComparison.Ordinal);
            if (isError)
            {
                inErrorBlock = true;
                result.Add(source[i]);
            }
            else if (inErrorBlock && (isContinuation || trimmed.Contains('(') && trimmed.Contains(".java:")))
            {
                result.Add(source[i]);
            }
            else if (string.IsNullOrWhiteSpace(original))
            {
                inErrorBlock = false;
            }
            else
            {
                inErrorBlock = false;
            }
        }

        return result;
    }

    private void ApplyDisplay()
    {
        if (_originalLines.Length == 0)
        {
            TextLog.Text = "";
            return;
        }

        var visible = _BuildVisibleLines(out var errorCount);
        TextLog.Text = string.Join("\n", visible);
        TextLog.CaretIndex = 0;
        TextLog.ScrollToHome();
        var fileName = Path.GetFileName(_loadedPath);
        var notes = new List<string>();
        if (_truncated) notes.Add("文件过大，只显示末尾部分");
        if (_capped) notes.Add($"最多显示最后 5000 行，读取时共 {_loadCount} 行");
        var mode = _showTranslation ? "中文翻译" : "英文原文";
        var filter = CheckErrorsOnly.Checked == true ? $"，仅错误/警告（{visible.Count} 行）" : "";
        LabLogInfo.Text = $"文件：{fileName}　读取 {_originalLines.Length} 行　错误/警告/异常相关 {errorCount} 条　显示 {visible.Count} 行　模式：{mode}{filter}" +
                          (notes.Count > 0 ? "　（" + string.Join("；", notes) + "）" : "");
    }

    private async void BtnTranslate_Click(object sender, MouseButtonEventArgs e)
    {
        if (_originalLines.Length == 0) return;
        if (_showTranslation)
        {
            _showTranslation = false;
            BtnTranslate.Text = "翻译日志";
            BtnTranslate.ColorType = MyButton.ColorState.Highlight;
            ApplyDisplay();
            return;
        }

        if (_translatedLines is null)
        {
            BtnTranslate.IsEnabled = false;
            LabLogInfo.Text = "正在用内置术语表翻译日志……";
            var snapshot = _originalLines;
            var version = _loadVersion;
            try
            {
                var translated = await Task.Run(() => ModLogTranslator.TranslateLines(snapshot));
                if (version != _loadVersion) return;
                _translatedLines = translated;
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[LogView] 翻译日志失败", ModBase.LogLevel.Debug);
                LabLogInfo.Text = "翻译失败：" + ex.Message;
                BtnTranslate.IsEnabled = true;
                return;
            }

            BtnTranslate.IsEnabled = true;
        }

        _showTranslation = true;
        BtnTranslate.Text = "显示英文原文";
        BtnTranslate.ColorType = MyButton.ColorState.Normal;
        ApplyDisplay();
    }

    private void CheckErrorsOnly_Change(object sender, bool user)
    {
        if (_init) ApplyDisplay();
    }

    private void BtnCopy_Click(object sender, MouseButtonEventArgs e)
    {
        if (string.IsNullOrEmpty(TextLog.Text))
        {
            HintService.Hint("当前没有可复制的日志内容。", HintType.Info);
            return;
        }

        try
        {
            Clipboard.SetText(TextLog.Text);
            HintService.Hint("已复制当前显示的日志内容。", HintType.Success);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[LogView] 复制日志失败", ModBase.LogLevel.Debug);
        }
    }
}
