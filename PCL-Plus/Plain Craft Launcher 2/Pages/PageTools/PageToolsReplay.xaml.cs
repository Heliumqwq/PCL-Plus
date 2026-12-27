using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace PCL;

/// <summary>
///     ReplayMod / Flashback 回放快捷查看：扫描实例回放目录、展示元数据、定位与导入。
/// </summary>
public partial class PageToolsReplay
{
    private readonly List<ReplayEntry> _entries = [];
    private string _indie = "";
    private bool _init;
    private bool _refreshing;
    private int _scanVersion;

    public PageToolsReplay()
    {
        InitializeComponent();
        _init = true;
        ComboReplay.SelectionChanged += (_, _) =>
        {
            if (!_refreshing) _ShowDetail();
        };
        PageEnter += () => _ = _RefreshAsync(false);
    }

    private async Task _RefreshAsync(bool keepExternal)
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            _entries.Clear();
            _indie = "";
            _refreshing = true;
            ComboReplay.Items.Clear();
            _refreshing = false;
            LabInstance.Text = "当前未选择实例，请先在启动页选择实例。";
            LabDetail.Text = "没有可查看的回放。";
            LabList.Text = "";
            return;
        }

        _indie = instance.PathIndie;
        var previous = SelectedEntry()?.FilePath;
        var externals = keepExternal ? _entries.Where(e => e.IsExternal).ToList() : [];
        var version = ++_scanVersion;
        LabDetail.Text = "正在读取回放元数据……";
        try
        {
            var scanned = await Task.Run(() => ModReplayLibrary.Scan(_indie));
            if (version != _scanVersion) return;
            _entries.Clear();
            _entries.AddRange(scanned);
            foreach (var ext in externals)
                if (_entries.All(e => !e.FilePath.Equals(ext.FilePath, StringComparison.OrdinalIgnoreCase)))
                    _entries.Add(ext);

            _refreshing = true;
            ComboReplay.Items.Clear();
            foreach (var entry in _entries) ComboReplay.Items.Add(new MyComboBoxItem { Content = entry.ShortLabel });
            var selected = _entries.FindIndex(e => e.FilePath.Equals(previous, StringComparison.OrdinalIgnoreCase));
            if (selected < 0) selected = _entries.Count > 0 ? 0 : -1;
            if (selected >= 0) ComboReplay.SelectedIndex = selected;
            _refreshing = false;

            var custom = ModReplayLibrary.GetFlashbackCustomFolder(_indie);
            var folders = new List<string>
            {
                $"ReplayMod：{ModReplayLibrary.ReplayModFolder(_indie)}" + (Directory.Exists(ModReplayLibrary.ReplayModFolder(_indie)) ? "" : "（尚未创建）"),
                $"Flashback：{(custom ?? ModReplayLibrary.FlashbackFolder(_indie))}" + (Directory.Exists(custom ?? ModReplayLibrary.FlashbackFolder(_indie)) ? "" : "（尚未创建）")
            };
            LabInstance.Text = $"当前实例：{instance.Name}\n" + string.Join("\n", folders);

            if (_entries.Count == 0)
            {
                LabDetail.Text = "没有找到回放文件。\n\n" +
                                 "• ReplayMod 的回放保存在 replay_recordings 文件夹（.mcpr 文件）；\n" +
                                 "• Flashback 的回放默认保存在 flashback/replays 文件夹（若安装了 Flashback Settings，可在 config/flashbacksettings.json 中自定义目录）。\n\n" +
                                 "录制一次回放后再点击「刷新回放列表」，或用「浏览外部回放文件…」直接打开别处的回放。";
                LabList.Text = "";
                return;
            }

            _ShowDetail();
            var rmCount = _entries.Count(e => e.Kind == ReplayKind.ReplayMod);
            var fbCount = _entries.Count - rmCount;
            LabList.Text = $"共 {_entries.Count} 个回放：ReplayMod {rmCount} 个，Flashback {fbCount} 个。\n" +
                           string.Join("\n", _entries.Take(80).Select((e, i) =>
                               $"{i + 1,2}. [{e.KindName}] {e.Name}　{e.DurationText}　{e.DateText}　{e.SizeText}" +
                               (e.IsExternal ? "　[外部]" : "") + (string.IsNullOrEmpty(e.McVersion) ? "" : $"　MC {e.McVersion}")));
        }
        catch (Exception ex)
        {
            if (version != _scanVersion) return;
            _refreshing = false;
            ModBase.Log(ex, "[Replay] 扫描回放失败", ModBase.LogLevel.Debug);
            LabDetail.Text = "读取回放列表失败：" + ex.Message;
        }
    }

    private ReplayEntry? SelectedEntry()
    {
        var index = ComboReplay.SelectedIndex;
        return index >= 0 && index < _entries.Count ? _entries[index] : null;
    }

    private void _ShowDetail()
    {
        var entry = SelectedEntry();
        if (entry is null)
        {
            LabDetail.Text = "没有选中的回放。";
            return;
        }

        var singleplayer = entry.Singleplayer switch
        {
            true => "单人游戏",
            false => "多人游戏",
            _ => "未知"
        };
        var lines = new List<string>
        {
            $"名称：{entry.Name}",
            $"类型：{entry.KindName}（{(entry.IsExternal ? "外部文件" : "实例回放目录")}）",
            $"路径：{entry.FilePath}",
            $"大小：{entry.SizeText}　时长：{entry.DurationText}　录制时间：{entry.DateText}",
            $"游戏版本：{(string.IsNullOrEmpty(entry.McVersion) ? "未知" : entry.McVersion)}　世界/服务器：{(string.IsNullOrEmpty(entry.WorldOrServer) ? "未记录" : entry.WorldOrServer)}　模式：{singleplayer}"
        };
        if (!string.IsNullOrEmpty(entry.Generator)) lines.Add($"生成器 / 格式：{entry.Generator}");
        if (entry.Players.Count > 0)
            lines.Add($"玩家（{entry.Players.Count}）：{string.Join("、", entry.Players.Take(12))}{(entry.Players.Count > 12 ? " …" : "")}");
        if (!string.IsNullOrEmpty(entry.Note)) lines.Add($"说明：{entry.Note}");
        lines.Add(entry.Kind == ReplayKind.ReplayMod
            ? "观看方式：启动当前实例 → 主菜单点击 Replay Viewer（或按 R 键绑定入口）→ 在列表中选择该回放。"
            : "观看方式：启动当前实例 → 打开 Flashback 的回放列表（主菜单或快捷键，取决于模组版本）→ 在列表中选择该回放。");
        LabDetail.Text = string.Join("\n", lines);
    }

    private async void BtnRefresh_Click(object sender, MouseButtonEventArgs e)
    {
        await _RefreshAsync(false);
    }

    private void BtnLaunch_Click(object sender, MouseButtonEventArgs e)
    {
        if (ModInstanceList.McMcInstanceSelected is null)
        {
            HintService.Hint("请先选择一个实例。", HintType.Error);
            return;
        }

        HintService.Hint("已请求启动当前实例。进入游戏后打开 ReplayMod 的 Replay Viewer 或 Flashback 回放列表，即可观看这里列出的回放。", HintType.Success);
        ModLaunch.McLaunchStart();
    }

    private void _OpenFolder(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Replay] 打开回放文件夹失败", ModBase.LogLevel.Debug);
            HintService.Hint("打开文件夹失败：" + ex.Message, HintType.Error);
        }
    }

    private void BtnOpenRm_Click(object sender, MouseButtonEventArgs e)
    {
        if (_indie.Length == 0)
        {
            HintService.Hint("请先选择一个实例。", HintType.Error);
            return;
        }

        _OpenFolder(ModReplayLibrary.ReplayModFolder(_indie));
    }

    private void BtnOpenFb_Click(object sender, MouseButtonEventArgs e)
    {
        if (_indie.Length == 0)
        {
            HintService.Hint("请先选择一个实例。", HintType.Error);
            return;
        }

        _OpenFolder(ModReplayLibrary.GetFlashbackCustomFolder(_indie) ?? ModReplayLibrary.FlashbackFolder(_indie));
    }

    private void BtnBrowse_Click(object sender, MouseButtonEventArgs e)
    {
        var path = PCL.Core.UI.SystemDialogs.SelectFile("回放文件|*.mcpr;*.flashback;*.zip|所有文件|*.*", "选择回放文件");
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            var entry = ModReplayLibrary.ReadFile(path, null, true);
            if (entry is null)
            {
                HintService.Hint("无法读取该文件。", HintType.Error);
                return;
            }

            _entries.Insert(0, entry);
            _refreshing = true;
            ComboReplay.Items.Insert(0, new MyComboBoxItem { Content = entry.ShortLabel });
            ComboReplay.SelectedIndex = 0;
            _refreshing = false;
            _ShowDetail();
            HintService.Hint("已读取外部回放元数据（仅本次查看，不会修改文件）。", HintType.Success);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Replay] 读取外部回放失败", ModBase.LogLevel.Debug);
            HintService.Hint("读取失败：" + ex.Message, HintType.Error);
        }
    }

    private async void BtnImport_Click(object sender, MouseButtonEventArgs e)
    {
        if (_indie.Length == 0)
        {
            HintService.Hint("请先选择一个实例。", HintType.Error);
            return;
        }

        var path = PCL.Core.UI.SystemDialogs.SelectFile("回放文件|*.mcpr;*.flashback;*.zip|所有文件|*.*", "选择要导入的回放文件");
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            var entry = ModReplayLibrary.ReadFile(path, null, true) ?? throw new InvalidDataException("无法读取该文件");
            var targetFolder = entry.Kind == ReplayKind.ReplayMod
                ? ModReplayLibrary.ReplayModFolder(_indie)
                : ModReplayLibrary.GetFlashbackCustomFolder(_indie) ?? ModReplayLibrary.FlashbackFolder(_indie);
            if (Path.GetDirectoryName(path)?.TrimEnd('\\', '/').Equals(targetFolder.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase) == true)
            {
                HintService.Hint("该文件已经在实例的回放目录中，无需导入。", HintType.Info);
                return;
            }

            Directory.CreateDirectory(targetFolder);
            var target = Path.Combine(targetFolder, Path.GetFileName(path));
            if (File.Exists(target) && ModMain.MyMsgBox($"目标位置已存在同名文件：\n{target}\n\n是否覆盖？", "导入回放", "覆盖", "取消") != 1)
                return;
            File.Copy(path, target, true);
            HintService.Hint($"已导入到 {(entry.Kind == ReplayKind.ReplayMod ? "ReplayMod" : "Flashback")} 回放目录，启动游戏后即可在回放列表看到。", HintType.Success);
            await _RefreshAsync(false);
            var index = _entries.FindIndex(x => x.FilePath.Equals(target, StringComparison.OrdinalIgnoreCase));
            if (index >= 0)
            {
                _refreshing = true;
                ComboReplay.SelectedIndex = index;
                _refreshing = false;
                _ShowDetail();
            }
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Replay] 导入回放失败", ModBase.LogLevel.Debug);
            HintService.Hint("导入失败：" + ex.Message, HintType.Error);
        }
    }

    private void BtnCopyPath_Click(object sender, MouseButtonEventArgs e)
    {
        var entry = SelectedEntry();
        if (entry is null) return;
        try
        {
            Clipboard.SetText(entry.FilePath);
            HintService.Hint("已复制回放文件路径。", HintType.Success);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Replay] 复制路径失败", ModBase.LogLevel.Debug);
        }
    }

    private void BtnOpenLocation_Click(object sender, MouseButtonEventArgs e)
    {
        var entry = SelectedEntry();
        if (entry is null || !File.Exists(entry.FilePath))
        {
            HintService.Hint("回放文件不存在，可能已被移动或删除。", HintType.Info);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{entry.FilePath}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Replay] 打开所在位置失败", ModBase.LogLevel.Debug);
        }
    }
}
